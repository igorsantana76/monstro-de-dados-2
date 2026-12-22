using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Net;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// The run in 3D: floor, structures, bodies and effects. The simulation stays flat: its x and y are x and z here.
public sealed partial class GameApp
{
    private static readonly Color Fire = new(248, 120, 48, 255);
    private static readonly Color Spark = new(255, 240, 150, 255);
    private static readonly Color Cold = new(150, 215, 255, 255);
    private static readonly Color Danger = new(232, 70, 100, 255);
    private static readonly Color Glitch = new(200, 100, 240, 255);
    private static readonly Color Toxic = new(128, 220, 104, 255);
    private static readonly Color Ash = new(90, 90, 110, 255);
    // Life, fire, thunder, ice, leaf and rose: the light each monster carries.
    private static readonly Color[] Auras = [new(255, 140, 60, 255), new(255, 220, 90, 255), new(130, 200, 255, 255), new(130, 230, 110, 255), new(255, 120, 160, 255)];

    private sealed record WorldModels(Model3D[] Floors, Model3D[] Walls, Model3D[] Props);

    private Model3D[][] _monsters = null!;
    private Model3D[] _enemies = null!, _towers = null!, _pickups = null!;
    private WorldModels[] _worlds = null!;
    private Model3D _shock = null!, _sand = null!, _ice = null!, _fan = null!, _fanBlades = null!, _portal = null!, _zip = null!, _cache = null!,
        _orb = null!, _shot = null!, _shotEnemy = null!, _crown = null!, _bigTank = null!, _copier = null!, _contact = null!, _boomerang = null!,
        _saw = null!, _bolt = null!, _drone = null!, _mine = null!, _node = null!, _backup = null!, _guardian = null!, _meteor = null!, _shard = null!;
    private readonly Particles _particles = new();
    /// <summary>What the drawing remembers about each hero from one frame to the next.</summary>
    private sealed class HeroLook
    {
        public float Walking, SmoothHp = 1, WalkShown;
        public int Form, WalkTick;
        public double FormAt = -9;
        public Vector2 Shown, Dust, Drift;
        public bool Ghost, Placed;
    }

    private HeroLook[] _looks = [];
    private float _stepTime;       // simulated seconds since the last frame

    private void LoadModels()
    {
        ModelLibrary m = _stage.Models;
        _stickBase = _atlas.Get("stick_base");
        _stickKnob = _atlas.Get("stick_knob");
        _button = _atlas.Get("button");
        (_shock, _sand, _ice, _fan, _fanBlades) = (m.Get("tile_shock"), m.Get("tile_sand"), m.Get("tile_ice"), m.Get("tile_fan"), m.Get("fan_blades"));
        (_portal, _zip, _cache, _copier, _contact) = (m.Get("portal"), m.Get("zip"), m.Get("cache"), m.Get("copier"), m.Get("contact"));
        (_node, _backup, _guardian, _crown, _bigTank) = (m.Get("goal_node"), m.Get("goal_backup"), m.Get("goal_guardian"), m.Get("crown"), m.Get("e_bigtank"));
        (_shot, _shotEnemy, _boomerang, _saw, _bolt) = (m.Get("shot"), m.Get("shot_enemy"), m.Get("boomerang"), m.Get("saw"), m.Get("bolt"));
        (_orb, _drone, _mine, _meteor, _shard) = (m.Get("orb"), m.Get("drone"), m.Get("mine"), m.Get("meteor"), m.Get("shard"));
        _monsters = [.. _content.Monsters.Select(x => Enumerable.Range(0, 5).Select(i => m.Get($"{x.Id}_{i}")).ToArray())];
        _enemies = [.. _content.Enemies.Select(e => m.Get(e.Sprite))];
        _towers = [.. new[] { "upload", "mining", "download", "sync", "pirate", "quarantine" }.Select(t => m.Get("tower_" + t))];
        _pickups = [.. Enum.GetNames<PickupKind>().Select(n => m.Get("p_" + n.ToLowerInvariant()))];
        _worlds = [.. _content.Maps.Select(w => new WorldModels(
            [.. Enumerable.Range(0, 5).Select(i => m.Get($"floor_{w.Id}_{i}"))],
            [.. Enumerable.Range(0, 5).Select(i => m.Get($"wall_{w.Id}_{i}"))],
            [.. Enumerable.Range(0, 3).Select(i => m.Get($"prop_{w.Id}_{i}"))]))];
    }

    private static int FormOf(Simulation sim)
    {
        PlayerState p = sim.Player;
        // Forms 1-2 are the level 10 branches, 3-4 the level 20 ones.
        return p.Stage == 0 ? 0 : p.Stage == 1 ? 1 + p.First : 3 + (p.Second - 2);
    }

    private int KindOf(Simulation sim) => Array.IndexOf(_content.Monsters, sim.Monster);

    private void PlayFrame(InputSnapshot input, int steps)
    {
        Simulation sim = _sim!;
        bool paused = sim.AnyDecision;
        _moved |= input.Move != Vector2.Zero;

        // In Idle, tapping a structure sends the monster there.
        if (sim.Idle && !paused && _input.Tap is { } tap && tap.Y > 52)
        {
            Vector3 floor = _stage.OnFloor(tap, 6);
            if (sim.Map.Structures.FirstOrDefault(s => !s.Used && Vector2.Distance(s.Position, new(floor.X, floor.Z)) < 24) is { } target)
                Do(sim, CommandKind.Order, sim.Map.Structures.IndexOf(target));
        }

        if (!InCoop)
        {
            NoteBefore();
            bool pressed = input.Roll || input.Ult;
            for (int i = 0; i < steps; i++) sim.Step(i == 0 ? input : input with { Roll = false, Ult = false });
            if (pressed && steps == 0 && !paused) sim.Step(input);
        }
        _stepTime = (sim.StepCount - _before.Step) * Simulation.StepSeconds;
        if (sim.Player.Hp < _before.Hp - 1 && sim.StepCount - _lastHurtSound is > 20 or < 0)
        {
            _lastHurtSound = (int)sim.StepCount;
            _shake = 0.15f;
            Play("hit");
            _particles.Burst(At(sim.Player.Position, 9), 10, 60, Danger, 1.8f);
        }
        if (sim.Player.UltCooldown > _before.Ult + 1) _shake = 0.4f;
        foreach (string key in sim.Messages)
        {
            _message = _content.Text(key);
            _messageUntil = _now + 2.2;
            if (key is "bossComing" or "format" or "horde" or "miniboss" or "guardian" or "bossFell") { Play("warn"); _shake = 0.4f; }
            if (key is "objectiveDone" or "ultReady" or "ultUp") Play("level");
        }
        sim.Messages.Clear();
        if (_profile.NoShake) _shake = 0;

        DrawWorld(sim, paused ? 1 : InCoop ? _coop!.Alpha : _clock.Alpha);
        _shake = MathF.Max(0, _shake - steps * Simulation.StepSeconds);
        DrawHud(sim);
        if (InCoop) DrawWaiting(sim);
        else if (sim.Outcome != Outcome.Running)
        {
            _earned = _profile.Finish(sim, _content);
            Persist();
            _scene = Scene.Result;
            return;
        }
        if (Choosing(sim)) DrawCards(sim, sim.Decision!);
        else if (!sim.Idle && !sim.AnyDecision && !sim.Player.Downed) DrawGamepad(sim);
    }

    private (float Hp, float Ult, long Step) _before;

    /// <summary>Remembers the player before the steps of this frame, to react to what they change.</summary>
    private void NoteBefore()
    {
        if (_sim is { } sim) _before = (sim.Player.Hp, sim.Player.UltCooldown, sim.StepCount);
    }

    /// <summary>
    /// Where a hero is drawn. In co-op, this device's own hero answers to the controls at once: it is drawn where it will be
    /// when the host confirms the inputs.
    /// </summary>
    private Vector2 Place(Simulation sim, PlayerState p, float alpha)
    {
        HeroLook look = _looks[p.Index];
        PlayerState? ghost = InCoop && p.Index == sim.Local ? _coop!.Ghost : null;
        Vector2 at = ghost is null ? Vector2.Lerp(p.Previous, p.Position, alpha)
            : Vector2.Lerp(ghost.Previous, ghost.Position, _coop!.GhostAlpha) + _coop.GhostOffset;
        // Switching between the two glides.
        if (look.Placed && ghost is not null != look.Ghost) look.Drift = look.Shown - at;
        if (look.Drift.Length() > 48) look.Drift = Vector2.Zero;
        look.Drift *= MathF.Exp(-_delta * 12);
        (look.Ghost, look.Placed, look.Shown) = (ghost is not null, true, at + look.Drift);
        return look.Shown;
    }

    private static Vector3 At(Vector2 place, float height = 0) => new(place.X, height, place.Y);
    private Vector2 Screen(Vector2 place, float height = 0) => _stage.Project(At(place, height));

    private bool Seen(Vector2 place, float margin = 26)
    {
        if (_stage.Chasing) return ChaseSees(place, margin);
        Vector2 at = Screen(place);
        return at.X > -margin && at.Y > -margin && at.X < _view.Width + margin && at.Y < _view.Height + margin * 2.4f;
    }

    /// <summary>A steady number from 0 to 1 for a tile.</summary>
    private static float Chance(int x, int y, int salt)
    {
        uint h = (uint)(x * 73856093 ^ y * 19349663 ^ salt * 83492791);
        h = (h ^ h >> 13) * 0x5bd1e995;
        return ((h ^ h >> 15) & 0xFFFF) / 65536f;
    }

    private void DrawWorld(Simulation sim, float alpha)
    {
        Graphics g = _content.Graphics;
        _theme = _content.Themes.First(t => t.Id == sim.Area.Id);
        // Everything below is drawn at this in-between moment, not at the last simulated step.
        float ahead = alpha * Simulation.StepSeconds, time = sim.Time + ahead;
        foreach (PlayerState p in sim.Players) Place(sim, p, alpha);
        Vector2 focus = _looks[sim.Local].Shown;
        Vector3 shake = Vector3.Zero;
        if (_shake > 0 && _scene == Scene.Play)
        {
            float power = g.ShakePower * MathF.Min(1, _shake * 5);
            shake = new Vector3(MathF.Sin((float)_now * 71), 0, MathF.Sin((float)_now * 59 + 1)) * power;
        }
        if (ChaseView) ChaseCamera(g, focus, shake);
        else _stage.Camera(At(focus, 6) + shake, SeenWidth(g), g.CameraPitch, 0, g.CameraFov);
        _particles.Limit(_quality.Particles);
        if (_scene == Scene.Play && !sim.AnyDecision) _particles.Advance(_delta);

        foreach (PlayerState p in sim.Players)
        {
            // The rules below ask the simulation about "the player": lend it each one in turn.
            sim.Use(p.Index);
            DrawPlayer(sim, _looks[p.Index].Shown, alpha, ahead);
        }
        sim.Use(sim.Local);
        foreach (Effect effect in sim.Effects) DrawEffect(sim, effect, ahead);
        foreach (Zone zone in sim.Zones) DrawZone(zone, ahead, time);
        foreach (Zone strike in sim.Strikes)
        {
            float left = Math.Clamp((strike.Life - ahead) / sim.Combat.BossStrikeDelay, 0, 1);
            _stage.Disc(At(strike.Position, 0.5f), strike.Radius * (1 - left), Danger, 0.45f);
            _stage.Ring(At(strike.Position, 0.8f), strike.Radius, Danger, 2, time);
            _stage.Add(_shard, Matrix4x4.CreateScale(1.8f) * Matrix4x4.CreateTranslation(At(strike.Position, 6 + left * left * 130)), [], new Look(Danger, 0, 0.6f));
        }
        if (sim.ArenaLeft > 0) DrawArena(sim, time);
        DrawStructures(sim, time);
        DrawPickups(sim, alpha, time);
        DrawEnemies(sim, alpha, ahead);
        DrawShots(sim, alpha, time);
        DrawTiles(sim, focus, time);
        DrawMotes(focus, time);
        _particles.Draw(_stage);
        Probe?.Text.Clear(); // names and numbers of the world are not part of the panel
    }

    // ---- The ground ----------------------------------------------------------------------------------------------

    /// <summary>World units across the screen. A wide window sees further to the sides and less up and down.</summary>
    private float SeenWidth(Graphics g) =>
        _view.Wide ? MathF.Min(g.CameraWideMax, g.CameraWideHeight * _view.Width / _view.Height) : g.CameraWidth * MathF.Max(1, _view.Width / 240f);

    private void DrawTiles(Simulation sim, Vector2 focus, float time)
    {
        WorldModels world = _worlds[sim.MapIndex];
        if (_stage.Chasing)
        {
            float sight = _content.Graphics.ChaseFogEnd + 12;
            (int left, int back) = Map.TileOf(focus - new Vector2(sight));
            (int right, int front) = Map.TileOf(focus + new Vector2(sight));
            for (int y = back; y <= front; y++)
                for (int x = left; x <= right; x++)
                    if (Vector2.DistanceSquared(Map.Center(x, y), focus) < sight * sight && ChaseSees(Map.Center(x, y), 14)) DrawTile(sim, world, x, y, focus, time);
            return;
        }
        Vector3 farLeft = _stage.OnFloor(Vector2.Zero), farRight = _stage.OnFloor(new(_view.Width, 0)), near = _stage.OnFloor(new(0, _view.Height + 30));
        int top = (int)MathF.Floor(farLeft.Z / 16), bottom = (int)MathF.Floor(near.Z / 16) + 1;
        for (int ty = top; ty <= bottom; ty++)
        {
            // The view is a trapezoid: rows far away are wider.
            float k = Math.Clamp((ty * 16 - farLeft.Z) / MathF.Max(1, near.Z - farLeft.Z), 0, 1);
            float half = (farRight.X - farLeft.X) / 2 * (1 - k) + (focus.X - near.X) * k + 20;
            for (int tx = (int)MathF.Floor((focus.X - half) / 16); tx <= (int)MathF.Floor((focus.X + half) / 16); tx++)
                DrawTile(sim, world, tx, ty, focus, time);
        }
    }

    private void DrawTile(Simulation sim, WorldModels world, int tx, int ty, Vector2 focus, float time)
    {
        float swayTime = (float)_now;
        Vector2 center = Map.Center(tx, ty);
        float roll = Chance(tx, ty, 1), turn = (int)(Chance(tx, ty, 2) * 4) * MathF.PI / 2;
        switch (sim.Map[tx, ty])
        {
            case Tile.Cable: DrawWall(sim, world, tx, ty, center, roll, focus, swayTime); break;
            case Tile.Shock:
            {
                Flat(_shock, center, 0);
                // A spark runs over live floor now and then.
                float beat = (time * 1.7f + roll * 9) % 1;
                if (beat < 0.22f)
                {
                    float a = roll * 40 + MathF.Floor(time * 1.7f + roll * 9) * 2.4f;
                    Vector3 from = At(center, 1) + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 6, to = At(center, 1) - new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 6;
                    Vector3 mid = (from + to) / 2 + new Vector3(0, 3 + beat * 20, 0);
                    _stage.Rod(from, mid, 0.9f, Spark);
                    _stage.Rod(mid, to, 0.9f, Spark);
                }
                break;
            }
            case Tile.Sand: Flat(_sand, center, turn * 0); break;
            case Tile.Ice: Flat(_ice, center, turn); break;
            case Tile.Fan:
            {
                Flat(_fan, center, 0);
                _stage.Add(_fanBlades, At(center, 0.4f), 0, time, Look.Plain, 1.25f);
                Vector2 way = Map.FanDirection(tx, ty);
                for (int i = 0; i < 2; i++)
                {
                    float t = (time * 1.3f + roll * 3 + i * 0.5f) % 1;
                    _stage.Cube(At(center + way * (t * 22 - 8) + new Vector2(way.Y, way.X) * ((i - 0.5f) * 7), 3 + t * 6),
                        new Vector3(MathF.Abs(way.X) * 5 + 0.7f, 0.7f, MathF.Abs(way.Y) * 5 + 0.7f), Cold, MathF.Sin(t * MathF.PI) * 0.8f);
                }
                break;
            }
            default:
                Flat(world.Floors[roll < 0.56f ? 0 : 1 + (int)((roll - 0.56f) / 0.44f * 4)], center, turn);
                if (_quality.Details > 0 && Chance(tx, ty, 5) < 0.07f)
                {
                    Vector2 spot = center + new Vector2(Chance(tx, ty, 6) - 0.5f, Chance(tx, ty, 7) - 0.5f) * 8;
                    _stage.Add(world.Props[(int)(Chance(tx, ty, 8) * 3)], At(spot), turn, swayTime + roll * 7, Look.Plain);
                }
                break;
        }
    }

    private void DrawWall(Simulation sim, WorldModels world, int tx, int ty, Vector2 center, float roll, Vector2 focus, float time)
    {
        bool open = sim.Map[tx, ty - 1] != Tile.Cable || sim.Map[tx, ty - 2] != Tile.Cable;
        // Tall landmarks stand where little is hidden behind them.
        bool tall = roll < (open ? 0.05f : 0.2f);
        int variant = tall ? 3 + (int)(Chance(tx, ty, 3) * 2) : (int)(Chance(tx, ty, 4) * 3);
        bool across = sim.Map[tx - 1, ty] != Tile.Cable && sim.Map[tx + 1, ty] != Tile.Cable;
        float yaw = tall ? Chance(tx, ty, 2) * MathF.Tau * 0 : across ? MathF.PI / 2 : 0;
        Vector2 off = center - focus;
        float opacity = _stage.Chasing ? ChaseOpacity(center, focus) : tall && off.Y is > 0 and < 58 && MathF.Abs(off.X) < 24 ? _content.Graphics.TreeFade : 1;
        if (opacity < 1 && _stage.Chasing) Flat(world.Floors[0], center, 0); // or there would be a hole
        if (opacity <= 0) return;
        _stage.Add(world.Walls[variant], At(center), yaw, time + roll * 30, new Look(Color.White, 0, 0, opacity, false));
    }

    private void Flat(Model3D tile, Vector2 center, float yaw, Look? look = null)
    {
        Matrix4x4 m = Matrix4x4.CreateRotationY(yaw);
        m.Translation = At(center);
        Look how = look ?? Look.Plain;
        tile.Meshes[0]!.Add(m, how.TintBits, how.Bits);
    }

    /// <summary>Dust of light floating around the camera, the same everywhere so it never pops.</summary>
    private void DrawMotes(Vector2 focus, float time)
    {
        if (_quality.Details < 2) return;
        (float r, float g, float b) = ThemeDef.Color(_theme.Motes);
        var color = new Color((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), (byte)255);
        float box = _view.Wide ? 380 : 260;
        for (int i = 0; i < 34; i++)
        {
            float x = Chance(i, 1, 9) * box + time * (3 + i % 5), z = Chance(i, 2, 9) * box + MathF.Sin(time * 0.5f + i) * 8, life = (Chance(i, 3, 9) + time * 0.06f) % 1;
            x = focus.X + ((x - focus.X) % box + box) % box - box / 2;
            z = focus.Y + ((z - focus.Y) % box + box) % box - box / 2;
            _stage.Cube(new Vector3(x, 4 + life * 46, z), new Vector3(1.1f), color, MathF.Sin(life * MathF.PI), time + i, time);
        }
    }

    // ---- Bodies --------------------------------------------------------------------------------------------------

    private void DrawPlayer(Simulation sim, Vector2 focus, float alpha, float ahead)
    {
        PlayerState p = sim.Player, motion = p.Index == sim.Local && InCoop ? _coop!.Ghost ?? p : p;
        if (motion != p) alpha = _coop!.GhostAlpha;
        HeroLook look = _looks[p.Index];
        bool local = p.Index == sim.Local;
        if (sim.Coop && !Seen(focus, 60)) return;
        Graphics g = _content.Graphics;
        int kind = KindOf(sim), form = FormOf(sim);
        Model3D body = _monsters[kind][form];
        Color aura = Auras[kind % Auras.Length];
        if (form != look.Form)
        {
            look.Form = form;
            look.FormAt = _now;
            if (local) _shake = MathF.Max(_shake, 0.4f);
            _particles.Burst(At(focus, 10), 46, 130, aura, 2.6f, 1);
        }
        if (sim.Coop)
        {
            Vector2 tag = Screen(focus, body.Height + 5);
            if (!local) _font.Center(p.Name, tag.X, tag.Y - 8, PlayerColors[p.Index]);
            _stage.Ring(At(focus, 0.7f), 9, PlayerColors[p.Index], 1.2f, 0, 0.7f);
        }
        if (p.Downed)
        {
            // Lies on the floor; the circle fills while a friend helps.
            Coop rules = sim.Content.Coop;
            Matrix4x4 fallen = Matrix4x4.CreateRotationX(-MathF.PI * 0.42f) * Matrix4x4.CreateRotationY(p.Yaw) * Matrix4x4.CreateTranslation(At(focus, 3));
            _stage.Add(body, fallen, [new Play(body.Clip("lose", "idle"), Held, 1)], new Look(Ash));
            _stage.Ring(At(focus, 0.8f), rules.ReviveRadius, Danger, 1.6f, (float)_now * 0.5f);
            _stage.Disc(At(focus, 0.5f), rules.ReviveRadius * MathF.Min(1, p.Rescue / rules.ReviveSeconds), Ui.Bright, 0.35f);
            _stage.Lamp(At(focus, 14), 60, Danger, 0.6f + 0.2f * MathF.Sin((float)_now * 5));
            look.SmoothHp = 0;
            return;
        }
        float evolving = (float)Math.Clamp((_now - look.FormAt) / 0.9, 0, 1);

        // Weights glide instead of switching, so the body never jumps from one clip to another.
        bool moving = motion.WalkTime > 0;
        look.Walking += ((moving ? 1 : 0) - look.Walking) * (1 - MathF.Exp(-_delta / (g.BlendSeconds * 0.6f)));
        // The pose is held between animation frames; the place, the turn and the effects are not.
        float clock = sim.Time + ahead, held = AnimationClock.Hold(clock, AnimationStep), lag = clock - held;
        int tick = AnimationClock.Tick(clock, AnimationStep);
        if (tick != look.WalkTick || AnimationStep <= 0) (look.WalkTick, look.WalkShown) = (tick, look.Walking);
        float then = ahead - lag;
        float attack = body.Clip("attack") is { } hit ? Pulse(p.AttackAge + then, hit.Seconds) * (motion.RollTime > 0 ? 0 : 0.85f) : 0;
        float ult = body.Clip("ult") is { } big ? Pulse(p.UltAge + then, big.Seconds) : 0;
        float rolled = sim.Balance.RollSeconds > 0 && motion.RollTime > 0 ? Math.Clamp(1 - (motion.RollTime - then) / sim.Balance.RollSeconds, 0, 1) : 0;
        float roll = motion.RollTime > 0 ? MathF.Min(1, MathF.Sin(rolled * MathF.PI) * 4) : 0;
        float rest = (1 - roll) * (1 - ult) * (1 - attack);
        float walkTime = (moving ? MathF.Max(0, motion.WalkTime + then) : held) * g.WalkRate;
        Span<Play> plays =
        [
            new(body.Clip("idle"), held, rest * (1 - look.WalkShown)), new(body.Clip("walk"), walkTime, rest * look.WalkShown),
            new(body.Clip("attack"), p.AttackAge + then, (1 - roll) * (1 - ult) * attack), new(body.Clip("ult"), p.UltAge + then, (1 - roll) * ult),
            new(body.Clip("roll"), rolled, roll), new(body.Clips.GetValueOrDefault("always"), held, 1, true),
        ];

        float yaw = Angles.Lerp(motion.PreviousYaw, motion.Yaw, alpha);
        Matrix4x4 world = Matrix4x4.Identity;
        if (motion.RollTime > 0)
        {
            // A full forward somersault around the middle of the body.
            float middle = body.Height * 0.42f;
            world = Matrix4x4.CreateTranslation(0, -middle, 0) * Matrix4x4.CreateRotationX(Ease(rolled) * MathF.Tau)
                * Matrix4x4.CreateTranslation(0, middle + MathF.Sin(rolled * MathF.PI) * 5, 0);
        }
        if (evolving < 1)
        {
            float beat = 1 + MathF.Sin(evolving * MathF.PI * 5) * 0.22f * (1 - evolving);
            world *= Matrix4x4.CreateScale(beat, 2 - beat, beat);
            _stage.Ring(At(focus, 2), 8 + Ease(evolving) * 60, aura, 2.4f, evolving * 4, 1 - evolving);
            _stage.Rod(At(focus, 0), At(focus, 150), 14 * (1 - evolving), aura, 0.6f * (1 - evolving));
        }
        world *= Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(At(focus));

        // Hits blink smoothly; safety after a roll shimmers.
        float flash = MathF.Max(MathF.Max(0, p.Flash - ahead) / 0.15f * 0.8f, 1 - evolving);
        Color tint = p.Flash > 0 ? new Color(255, 150, 150, 255) : p.Invulnerable > 0.6f ? Cold : Color.White;
        _stage.Add(body, world, plays, new Look(tint, flash));

        bool casting = p.UltTime > 0;
        _stage.Lamp(At(focus, 16), casting ? 150 : 74, aura, casting ? 1.1f : p.AttackAge < 0.2f ? 0.8f : 0.45f);
        if (casting)
        {
            _stage.Ring(At(focus, 1), 16 + MathF.Sin((float)_now * 9) * 2, aura, 1.6f, (float)_now * 3);
            if (sim.Ult.Kind is "blizzard" or "storm") _stage.Ring(At(focus, 1), sim.Ult.Radius * sim.Stats.Area, aura, 1.6f, (float)_now, 0.6f);
        }

        Vector2 at = Screen(focus);
        look.SmoothHp += (p.Hp / sim.MaxHp - look.SmoothHp) * (1 - MathF.Exp(-_delta * 14));
        Bar((int)at.X - 10, (int)at.Y + 9, 20, look.SmoothHp, new Color(100, 220, 100, 255));
        if (motion.RollCooldown > 0) Bar((int)at.X - 10, (int)at.Y + 12, 20, 1 - (motion.RollCooldown - ahead) / sim.Balance.RollCooldown, Ui.Soft);
        if (p.Shield > 0 || p.Proxy > 0)
        {
            _stage.Ball(At(focus, body.Height * 0.42f), body.Height * 0.72f, Cold, 0.16f + 0.05f * MathF.Sin((float)_now * 4));
            _stage.Ring(At(focus, 1), body.Height * 0.72f, Cold, 1.2f, (float)_now);
        }

        // Footsteps and the trail of a roll.
        if (_stepTime > 0 && Vector2.Distance(focus, look.Dust) > (motion.RollTime > 0 ? 5 : 11))
        {
            look.Dust = focus;
            if (motion.RollTime > 0) _particles.Burst(At(focus, 6), 3, 26, aura, 2.2f, 0.35f, 0);
            else if (moving) _particles.Burst(At(focus, 1), 2, 16, new Color(190, 200, 220, 255), 1.3f, 0.35f, 40);
        }

        float t = sim.Time + ahead;
        foreach (PowerSlot slot in p.Powers)
        {
            int count = slot.Def.Behavior is "drone" or "orbit" ? WeaponSystem.Count(sim, slot) : 0;
            for (int k = 0; k < count; k++)
                if (slot.Def.Behavior == "drone")
                {
                    float a = t * 1.4f + k * MathF.Tau / count;
                    Vector3 spot = At(focus, 19 + MathF.Sin(t * 3 + k) * 1.5f) + new Vector3(MathF.Cos(a) * 20, 0, MathF.Sin(a) * 12 - 10);
                    _stage.Add(_drone, spot, a, t, Look.Plain);
                }
                else
                {
                    float a = t * sim.Combat.OrbitSpeed + k * MathF.Tau / count;
                    _stage.Add(_orb, At(focus, 8) + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * WeaponSystem.OrbitRadius(sim, slot.Def), a, t + k * 0.1f, Look.Plain);
                }
        }
    }

    /// <summary>How present a one-shot clip is: in quickly, out softly.</summary>
    private static float Pulse(float age, float seconds)
    {
        float t = age / seconds;
        if (t is < 0 or >= 1) return 0;
        return MathF.Min(1, MathF.Min(t / 0.12f, (1 - t) / 0.3f));
    }

    private static float Ease(float t) => t * t * (3 - 2 * t);

    /// <summary>The action that shows an enemy's state.</summary>
    private string ActionOf(EnemyDef def, int state)
    {
        if (def.Behavior == "boss")
        {
            foreach (BossDef boss in _content.Bosses)
                if (boss.Id == def.Id)
                    return boss.Attacks[state % boss.Attacks.Length] switch { "charge" => "charge", "strikes" or "summon" => "slam", _ => "cast" };
            return "move";
        }
        return state switch
        {
            1 when def.Behavior is "explode" or "charger" => "windup",
            2 when def.Behavior == "charger" => "charge",
            EnemySystem.Down => "down",
            _ => "move",
        };
    }

    private void DrawEnemies(Simulation sim, float alpha, float ahead)
    {
        Graphics g = _content.Graphics;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Enemy e = ref enemies[i];
                Vector2 at = Vector2.Lerp(previous[i].Value, positions[i].Value, alpha);
                EnemyDef def = _content.Enemies[e.Type];
                bool boss = def.Behavior == "boss";
                if (!Seen(at, boss ? 90 : 26)) continue;
                Model3D body = e.Miniboss ? _bigTank : _enemies[e.Type];
                float age = e.Age + ahead, stride = (e.Stride + (e.Still ? 0 : ahead)) * g.EnemyRate, offset = chunk.Entity(i).Id * 0.37f;
                // Each one changes pose at its own moment, so a crowd does not tick together.
                float clock = sim.Time + ahead + offset, held = AnimationClock.Hold(clock, AnimationStep), then = ahead - (clock - held);
                int tick = AnimationClock.Tick(clock, AnimationStep);
                if (tick != e.PoseTick || AnimationStep <= 0) (e.PoseTick, e.PoseStride) = (tick, stride);
                stride = e.PoseStride;
                float mix = Ease(Math.Clamp((e.StateAge + then) / g.BlendSeconds, 0, 1));
                // Bosses walk between attacks: the attack shows while its timer runs.
                float calm = boss ? 0.25f : 0;
                Span<Play> plays =
                [
                    new(body.Clip(ActionOf(def, e.FormerState)), stride + offset, (1 - mix) * (1 - calm)), new(body.Clip(ActionOf(def, e.ShownState)), e.State is 0 && !boss ? stride + offset : MathF.Max(0, e.StateAge + then), mix * (1 - calm)),
                    new(boss ? body.Clip("move") : null, stride, calm), new(body.Clips.GetValueOrDefault("always"), held, 1, true),
                ];

                float size = e.Elite ? sim.Balance.EliteSize : 1, opacity = Math.Clamp(age / g.SpawnFade, 0, 1), lift = 0;
                if (e.State == EnemySystem.Rising)
                {
                    float up = Math.Clamp(age / sim.Combat.PopupWarning, 0, 1);
                    lift = (Ease(up) - 1) * body.Height;
                    opacity = 1;
                }
                // A blow squashes the body, which springs back.
                float blow = Math.Clamp((e.Flash - ahead) / 0.08f, 0, 1), squash = blow * g.HitSquash;
                Matrix4x4 world = Matrix4x4.CreateScale(size * (1 + squash * 0.7f), size * (1 - squash), size * (1 + squash * 0.7f))
                    * Matrix4x4.CreateRotationY(Angles.Lerp(e.PreviousYaw, e.Yaw, alpha)) * Matrix4x4.CreateTranslation(At(at, lift));
                bool frozen = e.Freeze > 0 || sim.FreezeAll > 0;
                Color tint = e.State == EnemySystem.Down ? Ash : e.Poison > 0 ? new Color(160, 255, 120, 255) : frozen || e.Slow > 0 ? Cold
                    : def.Behavior == "rage" ? Mix(Color.White, new Color(255, 120, 90, 255), 1 - e.Hp / e.MaxHp) : Color.White;
                _stage.Add(body, world, plays, new Look(tint, blow * 0.75f, 0, opacity));
                if (frozen && !boss) _stage.Ball(At(at, body.Height * 0.4f), body.Height * 0.62f * size, Cold, 0.28f);
                if (e.Elite) _stage.Add(_crown, At(at, body.Height * size + 4 + lift), 0, age, Look.Plain);
                if (e.Guardian) _stage.Add(_guardian, At(at, body.Height + 12), 0, age, Look.Plain);
                if (boss) _stage.Lamp(At(at, 30), 130, Danger, 0.6f);
                if (e.Miniboss) { Vector2 bar = Screen(at, body.Height + 5); Bar((int)bar.X - 14, (int)bar.Y, 28, e.Hp / e.MaxHp, Danger); }
                if (e.Poison > 0 && _stepTime > 0 && _particles.Random(0, 1) < 0.08f) _particles.Add(At(at, 8), new Vector3(0, 20, 0), Toxic, 1.8f, 0.6f, -10);
            }
        }
    }

    private static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        byte B(byte x, byte y) => (byte)(x + (y - x) * t);
        return new Color(B(a.R, b.R), B(a.G, b.G), B(a.B, b.B), (byte)255);
    }

    private void DrawStructures(Simulation sim, float time)
    {
        PlayerState p = sim.Player;
        foreach (Structure s in sim.Map.Structures)
        {
            if (!Seen(s.Position, 60)) continue;
            if (s.Used && s.Kind is StructureKind.Cache or StructureKind.Backup or StructureKind.Guardian && s.Used) continue;
            Model3D body = s.Kind switch
            {
                StructureKind.Zip => _zip, StructureKind.Portal => _portal, StructureKind.Cache => _cache, StructureKind.Copier => _copier,
                StructureKind.Contact => _contact, StructureKind.Node => _node, StructureKind.Backup => _backup, StructureKind.Guardian => _guardian,
                StructureKind.Pirate => _towers[4], StructureKind.Quarantine => _towers[5], _ => _towers[(int)s.Kind],
            };
            Color color = StructureColor(s.Kind);
            bool node = s.Kind == StructureKind.Node;
            Color tint = !s.Used ? Color.White : node ? new Color(120, 255, 160, 255) : Ash;
            float offset = s.Position.X * 0.13f, lift = s.Kind == StructureKind.Guardian ? 12 + MathF.Sin(time * 2) * 1.5f : 0;
            _stage.Add(body, At(s.Position, lift), 0, s.Used && !node ? offset : time + offset, new Look(tint));
            float need = node ? sim.Area.ObjectiveSeconds : StructureSystem.ChargeSeconds(sim.World_, s.Kind);
            if (s.Kind == StructureKind.Upload && !s.Used)
            {
                _stage.Ring(At(s.Position, 0.8f), sim.World_.UploadReach, color, 1.4f, time * 0.4f);
                if (s.Charge > 0) _stage.Disc(At(s.Position, 0.5f), sim.World_.UploadReach * MathF.Min(1, s.Charge / need), color, 0.3f);
            }
            if (!s.Used && s.Kind != StructureKind.Cache) _stage.Lamp(At(s.Position, 22), 60, color, 0.55f + 0.1f * MathF.Sin(time * 3 + offset));
            if (_stage.Chasing && Vector2.Distance(s.Position, p.Position) > _content.Graphics.ChaseFogStart) continue; // in the fog
            Vector2 label = Screen(s.Position);
            if (s.Kind == StructureKind.Zip && !s.Used)
                _font.Center(Offers.ZipPrice(sim).ToString(), label.X, label.Y + 5, p.Bits >= Offers.ZipPrice(sim) ? Ui.Gold : Ui.Soft);
            if (s.Charge > 0 && !s.Used && need > 0) Bar((int)label.X - 12, (int)label.Y + 14, 24, s.Charge / need, Ui.Bright);
        }
    }

    private static Color StructureColor(StructureKind kind) => kind switch
    {
        StructureKind.Upload => new Color(64, 210, 200, 255),
        StructureKind.Mining or StructureKind.Zip => Ui.Gold,
        StructureKind.Download or StructureKind.Backup or StructureKind.Copier => Cold,
        StructureKind.Sync => new Color(128, 216, 104, 255),
        StructureKind.Pirate or StructureKind.Node or StructureKind.Guardian => Danger,
        StructureKind.Quarantine => Fire,
        _ => Glitch,
    };

    private void DrawPickups(Simulation sim, float alpha, float time)
    {
        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Pickup> items = chunk.GetSpan<Pickup>();
            for (int i = 0; i < chunk.Count; i++)
            {
                Vector2 at = Vector2.Lerp(previous[i].Value, positions[i].Value, alpha);
                if (!Seen(at, 8)) continue;
                bool small = items[i].Kind is PickupKind.Xp or PickupKind.Bits;
                _stage.Add(_pickups[(int)items[i].Kind], At(at, small ? 0 : 3), 0, time + chunk.Entity(i).Id * 0.31f, Look.Plain, small ? 1 : 1.25f);
                if (!small) _stage.Ring(At(at, 0.8f), 6, Spark, 1, time);
            }
        }
    }

    private void DrawShots(Simulation sim, float alpha, float time)
    {
        foreach (ref Chunk chunk in sim.World.Query(in ProjectileSystem.Projectiles))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Velocity> velocities = chunk.GetSpan<Velocity>();
            Span<Projectile> shots = chunk.GetSpan<Projectile>();
            for (int i = 0; i < chunk.Count; i++)
            {
                Vector2 at = Vector2.Lerp(previous[i].Value, positions[i].Value, alpha), way = velocities[i].Value;
                if (!Seen(at, 10)) continue;
                (Model3D body, Color color, float size) = shots[i].Kind switch
                {
                    ProjectileKind.EnemyShot => (_shotEnemy, Danger, 1f), ProjectileKind.Boomerang => (_boomerang, Ui.Gold, 1.15f),
                    ProjectileKind.Saw => (_saw, Fire, MathF.Max(1, (shots[i].Source?.Range ?? 6) / 6)), ProjectileKind.Bolt => (_bolt, Cold, 1f), _ => (_shot, Ui.Gold, 1f),
                };
                float height = shots[i].Kind == ProjectileKind.Saw ? 4 : 8;
                _stage.Add(body, At(at, height), MathF.Atan2(way.X, way.Y), time + i * 0.03f, Look.Plain, size);
                // A tail that shows speed.
                if (way.LengthSquared() > 1)
                    _stage.Rod(At(at, height), At(at - way * MathF.Min(0.09f, shots[i].Age), height), 1.5f, color, 0.5f);
            }
        }
    }

    private void DrawArena(Simulation sim, float time)
    {
        float radius = sim.World_.ArenaRadius + 8;
        _stage.Ring(At(sim.ArenaCenter, 1), radius, Danger, 2.4f, time * 0.2f);
        const int posts = 26;
        for (int i = 0; i < posts; i++)
        {
            float a = i * MathF.Tau / posts + time * 0.05f, high = 15 + MathF.Sin(time * 3 + i) * 3;
            Vector3 foot = At(sim.ArenaCenter) + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * radius;
            _stage.Cube(foot + new Vector3(0, high / 2, 0), new Vector3(1.6f, high, 1.6f), Danger, 0.55f);
        }
    }

    // ---- Effects -------------------------------------------------------------------------------------------------

    private void DrawEffect(Simulation sim, in Effect effect, float ahead)
    {
        float past = effect.Duration - effect.Life, age = Math.Clamp((past + ahead) / effect.Duration, 0, 1);
        bool fresh = _stepTime > 0 && past <= _stepTime + 0.001f;
        Vector2 way = effect.To - effect.From;
        switch (effect.Kind)
        {
            case EffectKind.Arc:
            {
                float yaw = MathF.Atan2(way.X, way.Y), sweep = Ease(age);
                Vector3 at = At(_looks[Math.Min(effect.Owner, _looks.Length - 1)].Shown, 8);
                _stage.Slash(at, yaw + 0.55f - sweep * 1.1f, effect.Size * (0.8f + 0.2f * sweep), 0.12f, Mix(Spark, Fire, age), 1 - age * age);
                _stage.Slash(at + new Vector3(0, 1.5f, 0), yaw + 0.75f - sweep * 1.3f, effect.Size * (0.62f + 0.2f * sweep), 0.12f, Fire, 0.7f * (1 - age));
                _stage.Lamp(at + At(Vector2.Normalize(way)) * effect.Size * 0.6f, 70, Fire, 1 - age);
                if (fresh)
                    for (int i = 0; i < 7; i++)
                    {
                        float a = yaw + _particles.Random(-1.1f, 1.1f);
                        var dir = new Vector3(MathF.Sin(a), 0, MathF.Cos(a));
                        _particles.Add(at + dir * effect.Size * 0.8f, dir * 40 + new Vector3(0, 30, 0), i % 2 == 0 ? Fire : Spark, 2, 0.45f, 60);
                    }
                break;
            }
            case EffectKind.Bolt:
            {
                // A strike from the sky is recorded as a point exactly 60 above its target.
                bool sky = way.X == 0 && way.Y == 60;
                Vector3 a = sky ? At(effect.To, 130) : At(effect.From, 10), b = At(effect.To, 7), last = a;
                int parts = Math.Clamp((int)(Vector3.Distance(a, b) / 9), 3, 12);
                Vector3 side = Vector3.Normalize(Vector3.Cross(b - a + new Vector3(0.01f, 0, 0), sky ? Vector3.UnitZ : Vector3.UnitY));
                for (int i = 1; i <= parts; i++)
                {
                    float t = (float)i / parts, bend = i == parts ? 0 : MathF.Sin(i * 2.7f + (float)_now * 34) * 3.4f;
                    Vector3 next = Vector3.Lerp(a, b, t) + side * bend + new Vector3(0, MathF.Cos(i * 1.9f + (float)_now * 27) * (sky ? 0 : 2), 0);
                    _stage.Rod(last, next, (sky ? 3 : 1.8f) * (1 - age * 0.7f), Spark);
                    last = next;
                }
                _stage.Lamp(b, 60, Spark, 1 - age);
                if (fresh) _particles.Burst(b, 4, 60, Spark, 1.6f, 0.3f);
                break;
            }
            case EffectKind.Beam:
            {
                Vector3 a = At(effect.From, 9), b = At(effect.To, 9);
                float thick = effect.Size * MathF.Sin(MathF.Min(1, age * 1.2f + 0.2f) * MathF.PI);
                _stage.Rod(a, b, thick * 1.5f, Cold, 0.55f);
                _stage.Rod(a, b, thick * 0.7f, Color.White);
                _stage.Lamp(Vector3.Lerp(a, b, 0.3f), 80, Cold, 1 - age);
                _stage.Lamp(Vector3.Lerp(a, b, 0.75f), 80, Cold, 1 - age);
                break;
            }
            case EffectKind.Blast:
            {
                float open = 1 - (1 - age) * (1 - age);
                _stage.Ball(At(effect.From, 2), effect.Size * (0.3f + 0.7f * open), Mix(Spark, Fire, age), 0.5f * (1 - age), 0.55f);
                _stage.Ring(At(effect.From, 1), effect.Size * (0.4f + 0.6f * open), age < 0.5f ? Spark : Fire, 2.6f, age);
                _stage.Lamp(At(effect.From, 12), effect.Size * 2.4f, Fire, 1.3f * (1 - age));
                if (fresh) _particles.Burst(At(effect.From, 4), (int)Math.Clamp(effect.Size * 0.4f, 6, 22), 50 + effect.Size * 1.6f, Fire, 2.6f);
                break;
            }
            case EffectKind.Spark:
                if (effect.From != effect.To)
                    _stage.Cube(At(Vector2.Lerp(effect.From, effect.To, age), 16 * (1 - age) + 1), new Vector3(1.8f), Color.White, 1 - age * 0.5f, age * 6, age * 4);
                else if (fresh) _particles.Burst(At(effect.From, 6), 6, 60, Glitch);
                break;
            case EffectKind.Warning:
                if (way.Length() < 1)
                {
                    _stage.Disc(At(effect.From, 0.5f), effect.Size * age, Danger, 0.45f);
                    _stage.Ring(At(effect.From, 0.8f), effect.Size, Danger, 1.4f, age * 3);
                }
                else
                {
                    // Marching stripes show where a charge will pass.
                    int marks = Math.Max(3, (int)(way.Length() / 9));
                    float yaw = MathF.Atan2(way.X, way.Y);
                    for (int i = 0; i < marks; i++)
                    {
                        float t = (i + age * 3 % 1) / marks;
                        _stage.Cube(At(effect.From + way * t, 0.6f), new Vector3(effect.Size * 3, 0.5f, 3.6f), Danger, 0.35f + 0.55f * age, yaw);
                    }
                }
                break;
            case EffectKind.Number:
            case EffectKind.Crit:
            {
                if (_profile.HideNumbers) break;
                Span<char> digits = stackalloc char[11];
                effect.Value.TryFormat(digits, out int length);
                Vector2 at = Screen(effect.From, 16 + (1 - (1 - age) * (1 - age)) * 14);
                _font.Center(digits[..length], at.X, at.Y - 5, effect.Kind == EffectKind.Crit ? Ui.Gold : Color.White);
                break;
            }
            case EffectKind.Death:
            {
                bool boss = _content.Enemies[effect.Value].Behavior == "boss";
                Model3D body = effect.Size >= 2 ? _bigTank : _enemies[effect.Value];
                float size = effect.Size == 1 ? sim.Balance.EliteSize : 1, fall = Ease(age);
                Color color = boss ? Fire : Glitch;
                if (fresh) _particles.Burst(At(effect.From, body.Height / 2), boss ? 90 : effect.Size >= 2 ? 40 : 9, boss ? 170 : 75, color, boss ? 3.6f : 2, boss ? 1.6f : 0.55f);
                if (boss && _stepTime > 0) _particles.Burst(At(effect.From, _particles.Random(4, 44)), 2, 90, Spark, 3, 0.8f);
                // Bodies tip over, flatten and break up into pixels.
                Matrix4x4 world = Matrix4x4.CreateScale(size * (1 + fall * 0.35f), size * (1 - fall * 0.7f), size * (1 + fall * 0.35f))
                    * Matrix4x4.CreateRotationX(-fall * 0.9f) * Matrix4x4.CreateRotationY(effect.To.X + (boss ? MathF.Sin(age * 60) * 0.08f : 0))
                    * Matrix4x4.CreateTranslation(At(effect.From, boss ? -fall * 8 : MathF.Sin(fall * MathF.PI) * 5));
                _stage.Add(body, world, [new Play(body.Clip("move"), 0, 1)], new Look(Color.White, boss ? 0.5f + 0.5f * MathF.Sin(age * 50) : 0.9f * (1 - age), 0, 1 - age));
                if (boss) _stage.Lamp(At(effect.From, 24), 190, Fire, 1.6f * (1 - age));
                break;
            }
        }
    }

    private void DrawZone(in Zone zone, float ahead, float time)
    {
        Vector2 place = zone.Position;
        float life = zone.Life - ahead, close = MathF.Min(1, life * 4), radius = zone.Radius;
        switch (zone.Kind)
        {
            case ZoneKind.Glitch or ZoneKind.Trail:
            {
                bool trail = zone.Kind == ZoneKind.Trail;
                Color color = trail ? Toxic : Glitch;
                _stage.Disc(At(place, trail ? 0.45f : 0.6f), radius * close, color, trail ? 0.45f : 0.5f);
                if (!trail) _stage.Ring(At(place, 0.9f), radius * close, color, 1.4f, time);
                int bits = trail ? 2 : 9;
                for (int i = 0; i < bits; i++)
                {
                    float seed = Chance((int)place.X + i * 7, (int)place.Y, i), t = (time * (trail ? 0.9f : 1.4f) + seed * 5) % 1, a = seed * 44 + i, r = radius * close * MathF.Sqrt(Chance(i, (int)place.X, 3));
                    _stage.Cube(At(place, 1 + t * 15) + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * r, new Vector3(2.4f * (1 - t)), color, 1, a, t * 5);
                }
                break;
            }
            case ZoneKind.Vortex or ZoneKind.Singularity:
            {
                Color color = zone.Kind == ZoneKind.Vortex ? Cold : Glitch;
                _stage.Disc(At(place, 0.5f), radius * close, new Color(40, 24, 90, 255), 0.6f);
                _stage.Ring(At(place, 1), radius * close, color, 1.6f, -time * 2);
                _stage.Ball(At(place, 9), radius * 0.14f * close, new Color(26, 14, 60, 255), 1);
                for (int i = 0; i < 26; i++)
                {
                    float t = (i / 26f + time * 0.8f) % 1, r = radius * (1 - t) * close, a = i * 1.9f + time * 3 + t * 5;
                    _stage.Cube(At(place, 1.5f + t * 8) + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * r, new Vector3(1.2f + t * 1.6f, 1.2f, 3.4f), color, 1, -a);
                }
                _stage.Lamp(At(place, 12), radius * 2, color, 0.9f * close);
                break;
            }
            case ZoneKind.Mine:
                _stage.Add(_mine, At(place), 0, time, Look.Plain, 0.9f);
                break;
            case ZoneKind.Rain:
                _stage.Ring(At(place, 0.8f), 5, Cold, 1);
                _stage.Add(_shard, At(place, 5 + MathF.Max(0, life) * 260), 0, 0, new Look(Color.White, 0, 0.4f));
                _stage.Rod(At(place, 10 + life * 260), At(place, 26 + life * 260), 1.4f, Cold, 0.5f);
                break;
            case ZoneKind.Meteor:
            {
                float left = MathF.Max(0, life);
                Vector3 at = At(place, 6 + left * 190) + new Vector3(left * 90, 0, -left * 30);
                _stage.Ring(At(place, 0.8f), radius * 0.6f, Fire, 2, time);
                _stage.Disc(At(place, 0.5f), radius * 0.6f * Math.Clamp(1 - left, 0, 1), Danger, 0.4f);
                if (left < 1.4f)
                {
                    _stage.Add(_meteor, Matrix4x4.CreateScale(1.3f) * Matrix4x4.CreateFromYawPitchRoll(0, -0.2f, -0.42f) * Matrix4x4.CreateTranslation(at), [], Look.Plain);
                    if (_stepTime > 0) _particles.Add(at + new Vector3(0, 6, 0), new Vector3(_particles.Random(-14, 14), 30, _particles.Random(-14, 14)), Fire, 3.4f, 0.5f, 0);
                    _stage.Lamp(at, 90, Fire, 1);
                }
                break;
            }
        }
    }
}
