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
    private static readonly Color Danger = new(232, 70, 100, 255), Pale = new(255, 240, 226, 255);
    private static readonly Color Glitch = new(200, 100, 240, 255);
    private static readonly Color Toxic = new(128, 220, 104, 255);
    private static readonly Color Ash = new(90, 90, 110, 255), Dust = new(214, 196, 160, 255);
    private static readonly Color Blood = new(232, 40, 44, 255), Hot = new(255, 110, 70, 255), Life = new(120, 230, 120, 255);
    // Fire, thunder, ice, leaf, rose and ember: the light each monster carries.
    private static readonly Color[] Auras = [new(255, 140, 60, 255), new(255, 220, 90, 255), new(130, 200, 255, 255), new(130, 230, 110, 255), new(255, 120, 160, 255), new(255, 84, 60, 255)];

    private Model3D[][] _monsters = null!;
    private Model3D[] _enemies = null!, _towers = null!, _statues = null!, _portals = null!, _pickups = null!;
    private WorldModels[] _worlds = null!;
    private Model3D _shock = null!, _sand = null!, _ice = null!, _fan = null!, _fanBlades = null!, _zip = null!, _cache = null!,
        _orb = null!, _shot = null!, _shotEnemy = null!, _crown = null!, _bigTank = null!, _copier = null!, _seller = null!, _boomerang = null!,
        _saw = null!, _bolt = null!, _drone = null!, _mine = null!, _node = null!, _backup = null!, _guardian = null!, _coin = null!, _chest = null!, _bossChest = null!, _meteor = null!, _shard = null!;
    private Particles _particles = new();
    /// <summary>What the drawing remembers about each hero from one frame to the next.</summary>
    private sealed class HeroLook
    {
        public float Walking, SmoothHp = 1, WalkShown;
        public int Form, WalkTick;
        public double FormAt = -9;
        public Vector2 Shown, Dust, Drift, BarAt;
        public bool Ghost, Placed;
    }

    private HeroLook[] _looks = [];
    private Vector3 _shaken;       // how far the camera shook in this frame
    private float _stepTime;       // simulated seconds since the last frame
    /// <summary>Minibosses already heard starting to rise, so the tremor and the roar play once for each.</summary>
    private readonly HashSet<int> _riseSeen = [], _roseSeen = [];

    private Bones _bones = null!;

    private void LoadModels()
    {
        ModelLibrary m = _stage.Models;
        _stickBase = _atlas.Get("stick_base");
        _stickKnob = _atlas.Get("stick_knob");
        _button = _atlas.Get("button");
        (_shock, _sand, _ice, _fan, _fanBlades) = (m.Get("tile_shock"), m.Get("tile_sand"), m.Get("tile_ice"), m.Get("tile_fan"), m.Get("fan_blades"));
        (_zip, _cache, _copier, _seller) = (m.Get("zip"), m.Get("cache"), m.Get("copier"), m.Get("seller"));
        (_node, _backup, _guardian, _crown, _bigTank) = (m.Get("goal_node"), m.Get("goal_backup"), m.Get("goal_guardian"), m.Get("crown"), m.Get("e_bigtank"));
        (_coin, _chest, _bossChest) = (m.Get("coin"), m.Get("p_chest"), m.Get("chest_boss"));
        _bones = new Bones(m);
        (_shot, _shotEnemy, _boomerang, _saw, _bolt) = (m.Get("shot"), m.Get("shot_enemy"), m.Get("boomerang"), m.Get("saw"), m.Get("bolt"));
        (_orb, _drone, _mine, _meteor, _shard) = (m.Get("orb"), m.Get("drone"), m.Get("mine"), m.Get("meteor"), m.Get("shard"));
        _monsters = [.. _content.Monsters.Select(x => Enumerable.Range(0, 5).Select(i => m.Get($"{x.Id}_{i}")).ToArray())];
        _enemies = [.. _content.Enemies.Select(e => m.Get(e.Sprite))];
        _portals = [.. _content.Maps.Select(map => m.Get("portal_" + map.Id))];
        _statues = [.. _content.Maps.Select(map => m.Get("statue_" + map.Id))];
        _towers = [.. new[] { "mining", "download", "sync", "pirate", "quarantine" }.Select(t => m.Get("tower_" + t))];
        _pickups = [.. Enum.GetNames<PickupKind>().Select(n => m.Get("p_" + n.ToLowerInvariant()))];
        _worlds = [.. _content.Maps.Select(w => new WorldModels(Set("floor", w.Id, 6), Set("wall", w.Id, 7), Set("prop", w.Id, 4), Set("tuft", w.Id, 2), Set("far", w.Id, 3),
            m.Get("base_" + w.Id), m.Get("edge_" + w.Id), m.Get("critter_" + w.Id), m.Get("flyer_" + w.Id), m.Get("scrap_" + w.Id)))];
        _people = _content.Npcs.ToDictionary(n => n.Id, n => m.Get(n.Model));

        Model3D[] Set(string kind, string world, int count) => [.. Enumerable.Range(0, count).Select(i => m.Get($"{kind}_{world}_{i}"))];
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
        // Only a frame that is played feels what goes on.
        _vibrator.Behind(null, 0, 0, 0, 0);
        if (_falling) { DrawFall(sim); return; }
        if (_leaving) { DrawFeast(sim); return; }
        if (AutoChoose) while (sim.Decision is not null) sim.Choose(0);
        bool paused = sim.AnyDecision;
        _moved |= input.Move != Vector2.Zero;

        if (!InCoop)
        {
            NoteBefore();
            bool pressed = input.Roll || input.Ult;
            for (int i = 0; i < steps; i++)
            {
                sim.Step(i == 0 ? input : input with { Roll = false, Ult = false });
                if (AutoChoose) while (sim.Decision is not null) sim.Choose(0);
            }
            if (pressed && steps == 0 && !paused)
            {
                sim.Step(input);
                if (AutoChoose) while (sim.Decision is not null) sim.Choose(0);
            }
        }
        _stepTime = (sim.StepCount - _before.Step) * Simulation.StepSeconds;
        if (sim.Player.Hp < _before.Hp - 1 && sim.StepCount - _lastHurtSound is > 20 or < 0)
        {
            _lastHurtSound = (int)sim.StepCount;
            _shake = 0.15f;
            Play("hurt");
            _particles.Burst(At(sim.Player.Position, 9), 10, 60, Danger, 1.8f);
        }
        if (sim.Player.UltCooldown > _before.Ult + 1) _shake = 0.4f;
        ListenToRun(sim);
        ListenToEntrance(sim);
        FeelRun(sim);
        WatchJourney(sim);
        foreach (string key in sim.Messages)
        {
            if (key == "survival") { _riseSeen.Clear(); _roseSeen.Clear(); }
            _message = key == "event" ? sim.Event?.Name ?? "" : _content.Text(key);
            _messageUntil = _now + 2.2;
            if (key is "bossComing" or "format" or "challenge" or "siegeSoon" or "bossFell" or "survival" or "survivalUp") _shake = 0.4f;
            PlayMessage(sim, key);
            if (key == "siege") BreakWalls(sim);
        }
        sim.Messages.Clear();
        if (_profile.NoShake) _shake = 0;
        if (sim.Cheering) { DrawFeast(sim); return; }
        _feasting = false;

        DrawWorld(sim, paused ? 1 : InCoop ? _coop!.Alpha : _clock.Alpha);
        _shake = MathF.Max(0, _shake - steps * Simulation.StepSeconds);
        DrawEntrancePanel(sim);
        DrawJourneyPanel(sim);
        if (!NoHud)
        {
            _ui.Aside = true;
            DrawHud(sim);
            _ui.Aside = false;
        }
        if (InCoop) DrawWaiting(sim);
        else if (sim.Outcome != Outcome.Running)
        {
            FinishRun(sim);
            return;
        }
        if (!NoHud && Choosing(sim)) DrawCards(sim, sim.Decision!);
        else if (!NoHud && !sim.Idle && !sim.AnyDecision && !sim.Player.Downed) DrawGamepad(sim);
    }

    /// <summary>The inner walls fall at the end of the clock: a tremor, and pieces flying where the near ones stood.</summary>
    private void BreakWalls(Simulation sim)
    {
        _shake = 0.9f;
        Vector2 eye = sim.Player.Position;
        foreach (Vector2 wall in sim.Map.Rubble)
        {
            float far = Vector2.Distance(wall, eye);
            if (far < 260) _particles.Burst(At(wall, 9), far < 130 ? 6 : 3, 80, Ash, 4, 1.1f);
        }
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
        ThemeDef day = _content.Themes.First(t => t.Id == sim.Area.Id);
        Ui.Dress(day);
        _theme = Dusk(day, sim);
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
        _shaken = ChaseView ? shake * 0.5f : shake;
        if (_falling) FallCamera(g, sim, focus);
        else if (_feasting) FeastCamera(g, sim, focus);
        else if (ChaseView) ChaseCamera(g, focus, shake);
        else _stage.Camera(At(focus, 6) + shake, SeenWidth(g), g.CameraPitch, 0, g.CameraFov);
        _stage.Time = time;
        DrawEvent(sim, focus, ahead, time);
        EntranceMood(sim, ahead);
        SurvivalMood(sim, ahead);
        _particles.Limit(_quality.Particles);
        if ((_scene == Scene.Play || _trial is not null) && (!sim.AnyDecision || Staged)) _particles.Advance(_falling ? _delta * 0.4f : _delta);

        foreach (PlayerState p in sim.Players)
        {
            // The rules below ask the simulation about "the player": lend it each one in turn.
            sim.Use(p.Index);
            DrawPlayer(sim, _looks[p.Index].Shown, alpha, ahead);
        }
        sim.Use(sim.Local);
        // The feast shows only what goes with the boss.
        if (!_falling && (!_feasting || _feastAge < BossPart * 0.9f)) foreach (Effect effect in sim.Effects) DrawEffect(sim, effect, ahead);
        foreach (Zone zone in sim.Zones) DrawZone(zone, ahead, time);
        foreach (Area area in sim.Areas) DrawArea(sim, area, sim.FreezeAll > 0 ? 0 : ahead);
        foreach (Zone strike in sim.Strikes)
        {
            if (strike.Weather) { DrawWeatherStrike(sim, strike, ahead, time); continue; }
            float left = Math.Clamp((strike.Life - ahead) / sim.Combat.BossStrikeDelay, 0, 1);
            _stage.Disc(At(strike.Position, 0.5f), strike.Radius * (1 - left), Danger, 0.45f);
            _stage.Ring(At(strike.Position, 0.8f), strike.Radius, Danger, 2, time);
            _stage.Add(_shard, Matrix4x4.CreateScale(1.8f) * Matrix4x4.CreateTranslation(At(strike.Position, 6 + left * left * 130)), [], new Look(Danger, 0, 0.6f));
        }
        if (sim.ArenaLeft > 0) DrawArena(sim, time);
        DrawStructures(sim, time);
        DrawTrail(sim, time);
        DrawTravel(sim, time);
        DrawPickups(sim, alpha, time);
        DrawEnemies(sim, alpha, ahead);
        if (_showBodies) DrawBodies(sim, alpha);
        DrawEntrance(sim, ahead);
        DrawShots(sim, alpha, time);
        DrawTiles(sim, focus, time);
        DrawAir(_worlds[sim.MapIndex], focus, time);
        DrawLife(sim, focus, time);
        if (_stage.Chasing) DrawHorizon(_worlds[sim.MapIndex]);
        _particles.Draw(_stage);
        Probe?.Text.Clear(); // names and numbers of the world are not part of the panel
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
        if (local && _falling) { DrawFalling(p, body, focus, aura); return; }
        if (_feasting && !p.Downed) { DrawFeasting(p, body, focus, aura); return; }
        if (sim.Coop)
        {
            Vector2 tag = Screen(focus, body.Height + 5);
            if (!local && !_stressNoRender) _font.Center(p.Name, tag.X, tag.Y - 8, PlayerColors[p.Index]);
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
        bool leaping = motion.LeapTime > 0;
        if (leaping) ult = 1;
        // The pose is a clip that loops, held for a moment.
        float pose = p.PoseAge < 1.2f ? MathF.Min(1, MathF.Min((p.PoseAge + then) / 0.08f, (1.2f - p.PoseAge) / 0.2f)) * (1 - roll) * (1 - ult) : 0;
        attack *= 1 - pose;
        float rest = (1 - roll) * (1 - ult) * (1 - attack) * (1 - pose);
        float walkTime = (moving ? MathF.Max(0, motion.WalkTime + then) : held) * g.WalkRate;
        Span<Play> plays =
        [
            new(body.Clip("idle"), held, rest * (1 - look.WalkShown)), new(body.Clip("walk"), walkTime, rest * look.WalkShown),
            new(body.Clip("attack"), p.AttackAge + then, (1 - roll) * (1 - ult) * attack), new(body.Clip("ult"), p.UltAge + then, (1 - roll) * ult),
            new(body.Clip("roll"), rolled, roll), new(body.Clip("flex", "win"), p.PoseAge + then, pose), new(body.Clips.GetValueOrDefault("always"), held, 1, true),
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
        world *= Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(At(focus, _afloat * (3 + 1.5f * MathF.Sin(clock * 1.9f))));

        // Hits blink smoothly; safety after a roll shimmers.
        float flash = MathF.Max(MathF.Max(0, p.Flash - ahead) / 0.15f * 0.8f, 1 - evolving);
        Color tint = p.Flash > 0 ? new Color(255, 150, 150, 255) : p.UltTime <= 0 && p.Invulnerable > 0.6f ? Cold : Color.White;
        _stage.Add(body, world, plays, new Look(tint, flash));

        bool casting = p.UltTime > 0;
        _stage.Lamp(At(focus, 16), casting ? 150 : 74, aura, casting ? 1.1f : p.AttackAge < 0.2f ? 0.8f : 0.45f);
        if (casting)
        {
            if (!leaping) _stage.Ring(At(focus, 1), 16 + MathF.Sin((float)_now * 9) * 2, aura, 1.6f, (float)_now * 3);
            if (sim.Ult.Kind is "blizzard" or "storm") _stage.Ring(At(focus, 1), sim.Ult.Radius * sim.Stats.Area, aura, 1.6f, (float)_now, 0.6f);
        }

        // The bars stand still under the hero: the camera's shake is taken out, and what is left of rounding does not move them.
        Vector2 at = _stage.Project(At(focus) + _shaken);
        if (Vector2.Distance(at, look.BarAt) * _view.Scale > 0.75f) look.BarAt = at;
        at = look.BarAt;
        bool bars = !(local && sim.Decision is { Chest: true }); // the chest stands in front of the hero
        look.SmoothHp += (p.Hp / sim.MaxHp - look.SmoothHp) * (1 - MathF.Exp(-_delta * 14));
        if (bars) Bar(at.X - 10, at.Y + 9, 20, look.SmoothHp, new Color(100, 220, 100, 255));
        if (bars && motion.RollCooldown > 0) Bar(at.X - 10, at.Y + 12, 20, 1 - (motion.RollCooldown - ahead) / sim.Balance.RollCooldown, Ui.Soft);
        if (p.Shield > 0 || p.Proxy > 0)
        {
            _stage.Ball(At(focus, body.Height * 0.42f), body.Height * 0.72f, Cold, 0.16f + 0.05f * MathF.Sin((float)_now * 4));
            _stage.Ring(At(focus, 1), body.Height * 0.72f, Cold, 1.2f, (float)_now);
        }

        if (bars && p.Monster.PoseSeconds > 0)
        {
            float wait = MathF.Max(sim.Combat.PoseMinSeconds, p.Monster.PoseSeconds - sim.Combat.PosePerLevel * (p.Level - 1));
            Bar(at.X - 10, at.Y + 6, 20, 1 - p.PoseCooldown / wait, p.PoseCooldown > 0 ? Ui.Soft : Ui.Gold);
        }
        if (p.Coin != CoinSide.None) DrawSide(p, focus, yaw, ahead);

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
            if (local && slot.Def.Behavior == "cleave")
            {
                // Where the blade cuts and where only the handle hits.
                float reach = slot.Range * sim.Stats.Area;
                _stage.Ring(At(focus, 0.7f), reach, Blood, 1, t * 0.2f, 0.4f);
                _stage.Ring(At(focus, 0.7f), reach * sim.Combat.CleaveHandle, Ash, 0.8f, -t * 0.2f, 0.3f);
            }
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
                    _stage.Add(_orb, At(focus, 8) + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * WeaponSystem.OrbitRadius(sim, slot), a, t + k * 0.1f, Look.Plain);
                }
        }
    }

    /// <summary>The coin spins over his head when it is tossed; then the side it chose glows and smokes.</summary>
    private void DrawSide(PlayerState p, Vector2 focus, float yaw, float ahead)
    {
        const float toss = 0.9f;
        bool human = p.Coin == CoinSide.Human;
        Color color = human ? Life : Hot;
        float age = p.Monster.CoinSeconds - p.CoinTime + ahead;
        if (age < toss + 0.5f)
        {
            float up = Math.Clamp(age / toss, 0, 1), turn = up * MathF.PI * 5 + (human ? 0 : MathF.PI), size = 1 - Math.Clamp((age - toss - 0.3f) / 0.2f, 0, 1);
            _stage.Add(_coin, Matrix4x4.CreateRotationX(turn) * Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(At(focus, 40 + MathF.Sin(up * MathF.PI) * 10)), [], new Look(Color.White, 0, 0.35f));
            if (age < toss) return;
        }
        // The man is the body's left, the machine its right.
        Vector2 side = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)) * (human ? -1 : 1);
        _stage.Lamp(At(focus + side * 10, 16), 42, color, 1.1f);
        if (_stepTime > 0 && _particles.Random(0, 1) < 0.35f)
            _particles.Add(At(focus + side * _particles.Random(4, 11), _particles.Random(6, 22)), new Vector3(0, human ? 16 : 32, 0), color, human ? 1.8f : 1.4f, 0.6f, 0);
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
        if (def.IsBig)
        {
            foreach (BossDef boss in _content.Bosses)
                if (boss.Id == def.Id)
                    return boss.Attacks[state % boss.Attacks.Length] switch { "charge" => "charge", "strikes" or "summon" or "slam" or "halo" or "square" or "plus" => "slam", _ => "cast" };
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

    /// <summary>Each map's pawn is the same skeleton in another colour.</summary>
    private static Color PawnColor(MapDef map) => map.PawnColor is [var r, var g, var b] ? new Color(r, g, b, 255) : Color.White;

    /// <summary>For testing: outlines on the floor what the rules can hit and what hurts to touch.</summary>
    private bool _showBodies;

    private void DrawBodies(Simulation sim, float alpha)
    {
        const float high = 2, thick = 1.2f;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                Enemy e = enemies[i];
                Vector2 at = Vector2.Lerp(previous[i].Value, positions[i].Value, alpha);
                if (e.State is EnemySystem.Rising or EnemySystem.Down || !Seen(at, 90)) continue;
                e.Yaw = Angles.Lerp(e.PreviousYaw, e.Yaw, alpha);
                Body body = GridSystem.BodyOf(sim, e, at);
                if (!body.Boxed) { _stage.Ring(At(at, high), body.Radius, HitLine, thick); continue; }
                foreach (Box box in sim.Content.BossOf(sim.Content.Enemies[e.Type])!.Body)
                    for (int k = 0; k < 4; k++) _stage.Rod(At(body.Out(box.Corner(k)), high), At(body.Out(box.Corner((k + 1) % 4)), high), thick, HitLine);
            }
        }
        foreach (PlayerState p in sim.Players) _stage.Ring(At(Vector2.Lerp(p.Previous, p.Position, alpha), high), sim.Balance.PlayerRadius, Cold, thick);
    }

    private static readonly Color HitLine = new(90, 255, 130, 255);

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
                bool boss = def.Behavior == "boss", captain = def.Behavior == "captain", big = boss || captain;
                if (!Seen(at, big ? 90 : 26)) continue;
                bool skeleton = e.Frame.Size > 0 || !e.Miniboss && _enemies[e.Type] == _bones.Body;
                Model3D body = skeleton ? _bones.Body : e.Miniboss && !captain ? _bigTank : _enemies[e.Type];
                float age = e.Age + ahead, stride = (e.Stride + (e.Still ? 0 : ahead)) * g.EnemyRate, offset = chunk.Entity(i).Id * 0.37f;
                // Each one changes pose at its own moment, so a crowd does not tick together.
                float clock = sim.Time + ahead + offset, held = AnimationClock.Hold(clock, AnimationStep), then = ahead - (clock - held);
                int tick = AnimationClock.Tick(clock, AnimationStep);
                if (tick != e.PoseTick || AnimationStep <= 0) (e.PoseTick, e.PoseStride) = (tick, stride);
                stride = e.PoseStride;
                float mix = Ease(Math.Clamp((e.StateAge + then) / g.BlendSeconds, 0, 1));
                // Bosses walk between attacks: the attack shows while its timer runs.
                float calm = big ? 0.25f : 0;
                string action = e.Calm > 0 ? "cast" : ActionOf(def, e.ShownState);
                Span<Play> plays =
                [
                    new(body.Clip(ActionOf(def, e.FormerState)), stride + offset, (1 - mix) * (1 - calm)), new(body.Clip(action, "move"), e.State is 0 && !big ? stride + offset : MathF.Max(0, e.StateAge + then), mix * (1 - calm)),
                    new(big ? body.Clip("move") : null, stride, calm), new(body.Clips.GetValueOrDefault("always"), held, 1, true),
                ];

                float size = (captain ? e.Scale > 0 ? e.Scale : 1 : SizeOf(sim, boss, e.Miniboss, e.Elite)) * Skeletons.Scale(_content.Skeletons, e.Frame), tall = skeleton ? _bones.Height(e.Frame) : body.Height, opacity = Math.Clamp(age / g.SpawnFade, 0, 1), lift = 0;
                if (e.State == EnemySystem.Rising)
                {
                    float rise = e.Miniboss ? sim.Content.Survival.MinibossRiseSeconds : sim.Combat.PopupWarning;
                    float up = Math.Clamp(age / MathF.Max(0.01f, rise), 0, 1);
                    lift = (Ease(up) - 1) * tall * size;
                    opacity = 1;
                    if (e.Miniboss)
                    {
                        // A miniboss of the survival: dust at its feet, a burst and a tremor when it starts.
                        int id = chunk.Entity(i).Id;
                        if (_riseSeen.Add(id))
                        {
                            _shake = MathF.Max(_shake, 0.6f);
                            Play("roar");
                            _particles.Burst(At(at, 2), 32, 100, Dust, 4f, 0.9f);
                        }
                        if (_stepTime > 0 && up < 1)
                        {
                            float a = _particles.Random(0, MathF.Tau), around = e.Radius * _particles.Random(0.3f, 1);
                            _particles.Add(At(at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * around, 1),
                                new Vector3(_particles.Random(-24, 24), _particles.Random(26, 68), _particles.Random(-24, 24)), Dust, _particles.Random(1.6f, 3.2f), 0.6f, 140);
                        }
                    }
                }
                if (e.State == 0 && e.FormerState == EnemySystem.Rising && e.Miniboss && _roseSeen.Add(chunk.Entity(i).Id))
                {
                    _shake = MathF.Max(_shake, 0.65f);
                    _particles.Burst(At(at, 2), 30, 110, Dust, 4.2f, 0.8f);
                }
                if (!big) lift += _afloat * (5 + 2.5f * MathF.Sin((sim.Time + ahead) * 1.7f + offset));
                // A blow squashes the body, which springs back.
                if (Staged) opacity *= FallOpacity(at, tall * size * 0.4f);
                float blow = Math.Clamp((e.Flash - ahead) / 0.08f, 0, 1), squash = blow * g.HitSquash;
                Matrix4x4 world = Matrix4x4.CreateScale(size * (1 + squash * 0.7f), size * (1 - squash), size * (1 + squash * 0.7f))
                    * Matrix4x4.CreateRotationY(Angles.Lerp(e.PreviousYaw, e.Yaw, alpha)) * Matrix4x4.CreateTranslation(At(at, lift));
                bool frozen = e.Freeze > 0 || sim.FreezeAll > 0;
                Color tint = e.State == EnemySystem.Down ? Ash : e.Poison > 0 ? new Color(160, 255, 120, 255) : frozen || e.Slow > 0 ? Cold
                    : def.Behavior == "rage" ? Mix(Color.White, new Color(255, 120, 90, 255), 1 - e.Hp / e.MaxHp) : skeleton ? PawnColor(sim.Area) : Color.White;
                var look = new Look(tint, blow * 0.75f, 0, opacity);
                if (skeleton) _bones.Draw(_stage, e.Frame, world, stride + offset, look);
                else _stage.Add(body, world, plays, look);
                if (frozen && !big) _stage.Ball(At(at, tall * size * 0.4f), tall * 0.62f * size, Cold, 0.28f);
                if (e.Elite) _stage.Add(_crown, At(at, tall * size + 4 + lift), 0, age, Look.Plain);
                if (e.Guardian) _stage.Add(_guardian, At(at, tall + 12), 0, age, Look.Plain);
                if (boss) _stage.Lamp(At(at, 30), 130, Danger, 0.6f);
                float top = tall * size + 3 + lift + (e.Elite ? 8 : 0);
                for (int k = 0; k < e.Cuts; k++)
                    _stage.Cube(At(at, top) + _stage.Right * ((k - (e.Cuts - 1) / 2f) * 2.8f), new Vector3(1.3f, 3, 1.3f), Blood, 1, 0, 0.4f);
                if (e.Cuts > 0 && _stepTime > 0 && _particles.Random(0, 1) < 0.02f * e.Cuts) _particles.Add(At(at, 8), new Vector3(0, 12, 0), Blood, 1.6f, 0.5f, 60);
                if (e.Stun > 0)
                    for (int k = 0; k < 3; k++)
                    {
                        float a = age * 5 + k * MathF.Tau / 3;
                        _stage.Cube(At(at, top + 1) + new Vector3(MathF.Cos(a) * 5, 0, MathF.Sin(a) * 5), new Vector3(1.8f), Ui.Gold, 1, a, a);
                    }
                if (e.Poison > 0 && _stepTime > 0 && _particles.Random(0, 1) < 0.08f) _particles.Add(At(at, 8), new Vector3(0, 20, 0), Toxic, 1.8f, 0.6f, -10);
            }
        }
    }

    /// <summary>Common enemies are small, the elite medium and the bosses as big as their models. The minotaur of the nano bosses was drawn for a body of 1.5.</summary>
    private static float SizeOf(Simulation sim, bool boss, bool nano, bool elite) => boss ? 1 : nano ? sim.Balance.MinibossSize / 1.5f : elite ? sim.Balance.EliteSize : sim.Balance.CommonSize;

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
            // The boss breaks the portal it comes out of.
            if (s.Kind == StructureKind.Portal && sim.Entrance is { Landed: > 0 } entrance && Vector2.Distance(s.Position, entrance.At) < 40) continue;
            if (s.Kind is StructureKind.Npc or StructureKind.Seller) { DrawPerson(sim, s, time); continue; }
            if (s.Used && s.Kind is StructureKind.Cache or StructureKind.Backup or StructureKind.Guardian && s.Used) continue;
            Model3D body = s.Kind switch
            {
                StructureKind.Zip => _zip, StructureKind.Portal => _portals[sim.MapIndex], StructureKind.Cache => _cache, StructureKind.Copier => _copier,
                StructureKind.Statue => _statues[sim.MapIndex], StructureKind.Node => _node, StructureKind.Backup => _backup, StructureKind.Guardian => _guardian,
                StructureKind.Mining => _towers[0], StructureKind.Download => _towers[1], StructureKind.Sync => _towers[2], StructureKind.Pirate => _towers[3], _ => _towers[4],
            };
            Color color = StructureColor(s.Kind);
            bool node = s.Kind == StructureKind.Node;
            Color tint = !s.Used ? Color.White : node ? new Color(120, 255, 160, 255) : Ash;
            float offset = s.Position.X * 0.13f, lift = s.Kind == StructureKind.Guardian ? 12 + MathF.Sin(time * 2) * 1.5f : 0;
            if (s.Kind is not (StructureKind.Portal or StructureKind.Cache or StructureKind.Zip or StructureKind.Backup or StructureKind.Guardian))
                Flat(_worlds[sim.MapIndex].Base, s.Position, 0, new Look(Color.White, 0, 0, 1, Surface.Plain));
            if (s.Kind == StructureKind.Portal) DrawPortalGround(s, time);
            _stage.Add(body, At(s.Position, lift), 0, s.Used && !node ? offset : time + offset, new Look(tint, 0, 0, Staged ? FallOpacity(s.Position, 12) : 1), s.Kind == StructureKind.Portal ? _content.Graphics.PortalSize : 1);
            float need = node ? sim.Area.ObjectiveSeconds : StructureSystem.ChargeSeconds(sim.World_, s.Kind);
            if (StructureSystem.IsTower(s.Kind) && !s.Used)
            {
                _stage.Ring(At(s.Position, 0.8f), sim.World_.TowerArea, color, 1.4f, time * 0.4f);
                if (s.Charge > 0) _stage.Disc(At(s.Position, 0.5f), sim.World_.TowerArea * MathF.Min(1, s.Charge / need), color, 0.3f);
            }
            if (!s.Used && s.Kind != StructureKind.Cache) _stage.Lamp(At(s.Position, 22), 60, color, 0.55f + 0.1f * MathF.Sin(time * 3 + offset));
            if (_stage.Chasing && Vector2.Distance(s.Position, p.Position) > _content.Graphics.ChaseFogStart) continue; // in the fog
            Vector2 label = Screen(s.Position);
            if (s.Kind == StructureKind.Zip && !s.Used && !_stressNoRender)
                _font.Center(p.FreeZips > 0 ? _content.Text("freeZip") : $"¢{Offers.ZipPrice(sim)}", label.X, label.Y + 5, p.FreeZips > 0 || p.Bits >= Offers.ZipPrice(sim) ? Ui.Token : Ui.Short);
            if (s.Charge > 0 && !s.Used && need > 0) Bar(label.X - 12, label.Y + 14, 24, s.Charge / need, Ui.Bright);
        }
    }

    private static Color StructureColor(StructureKind kind) => kind switch
    {
        StructureKind.Statue => Ui.Gold,
        StructureKind.Mining or StructureKind.Zip => Ui.Token,
        StructureKind.Download or StructureKind.Backup or StructureKind.Copier => Cold,
        StructureKind.Sync => new Color(128, 216, 104, 255),
        StructureKind.Pirate or StructureKind.Node or StructureKind.Guardian => Danger,
        StructureKind.Quarantine => Fire,
        StructureKind.Portal => TrailRed,
        StructureKind.Npc => new Color(150, 240, 150, 255),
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
                if (items[i].Kind == PickupKind.Chest)
                {
                    // A column of light tells from afar where it is.
                    bool great = items[i].Value > 0;
                    Color light = great ? Glitch : Ui.Gold;
                    _stage.Add(great ? _bossChest : _chest, At(at), 0, time, Look.Plain);
                    _stage.Ring(At(at, 0.8f), sim.Drops.ChestReach, light, 1.4f, time * 0.6f);
                    _stage.Rod(At(at, 10), At(at, 130), 5 + MathF.Sin(time * 4), light, 0.35f);
                    _stage.Lamp(At(at, 16), 70, light, 0.8f);
                    continue;
                }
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
                    ProjectileKind.EnemyShot => (_shotEnemy, Danger, 1f), ProjectileKind.Boomerang => (_boomerang, Ui.Gold, 0.19f * shots[i].Size),
                    ProjectileKind.Saw => (_saw, Fire, MathF.Max(1, shots[i].Size / 8)), ProjectileKind.Bolt => (_bolt, Cold, 1f), _ => (_shot, Ui.Gold, 1f),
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
            case EffectKind.Cleave:
            {
                // A turn and a bit of red crescents, one behind the other.
                Vector2 hero = _looks[Math.Min(effect.Owner, _looks.Length - 1)].Shown;
                float turn = age * 1.35f, yaw = 0.9f + turn * MathF.Tau * 0.95f, fade = Math.Clamp((1.35f - turn) / 0.5f, 0, 1);
                for (int i = 0; i < 5; i++) _stage.Slash(At(hero, 13 - i * 0.2f), yaw - i * 0.5f, effect.Size * (1 - i * 0.015f), 0.04f, i == 0 ? Hot : Blood, fade * (0.95f - i * 0.18f));
                _stage.Lamp(At(hero, 14), 110, Blood, fade);
                break;
            }
            case EffectKind.Pose:
            case EffectKind.Chop:
            {
                bool chop = effect.Kind == EffectKind.Chop;
                float open = 1 - (1 - age) * (1 - age), reach = effect.Size * (0.3f + 0.7f * open);
                Color color = chop ? Hot : Ui.Gold;
                _stage.Ring(At(effect.From, 1), reach, color, 3, age, 1 - age * 0.6f);
                _stage.Ball(At(effect.From, 2), reach, color, (chop ? 0.4f : 0.16f) * (1 - age), 0.5f);
                _stage.Lamp(At(effect.From, 14), effect.Size * 3, color, 1.4f * (1 - age));
                if (chop) _stage.Rod(At(effect.From), At(effect.From, 190), 7 * (1 - age), Blood, 0.8f * (1 - age));
                if (!fresh) break;
                if (effect.Owner == sim.Local) _shake = MathF.Max(_shake, chop ? 0.3f : 0.2f);
                _particles.Burst(At(effect.From, chop ? 6 : 16), 22, 110, chop ? Blood : Ui.Gold, 2.2f, 0.6f);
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
                if (!_stressNoRender) _font.Center(digits[..length], at.X, at.Y - 5, effect.Kind == EffectKind.Crit ? Ui.Gold : Color.White);
                break;
            }
            case EffectKind.Death:
            {
                bool boss = _content.Enemies[effect.Value].Behavior == "boss", captain = _content.Enemies[effect.Value].Behavior == "captain";
                bool skeleton = effect.Frame.Size > 0 || effect.Size < 2 && _enemies[effect.Value] == _bones.Body;
                Model3D body = skeleton ? _bones.Body : effect.Size >= 2 && !captain ? _bigTank : _enemies[effect.Value];
                float size = (captain ? effect.To.Y > 0 ? effect.To.Y : 1 : SizeOf(sim, boss, effect.Size >= 2, effect.Size == 1)) * Skeletons.Scale(_content.Skeletons, effect.Frame), fall = Ease(age);
                Color color = boss ? Fire : Glitch;
                if (fresh) _particles.Burst(At(effect.From, body.Height * size / 2), boss ? 90 : effect.Size >= 2 ? 40 : 9, boss ? 170 : 75, color, boss ? 3.6f : 2, boss ? 1.6f : 0.55f);
                if (boss && _stepTime > 0) _particles.Burst(At(effect.From, _particles.Random(4, 44)), 2, 90, Spark, 3, 0.8f);
                // Bodies tip over, flatten and break up into pixels.
                Matrix4x4 world = Matrix4x4.CreateScale(size * (1 + fall * 0.35f), size * (1 - fall * 0.7f), size * (1 + fall * 0.35f))
                    * Matrix4x4.CreateRotationX(-fall * 0.9f) * Matrix4x4.CreateRotationY(effect.To.X + (boss ? MathF.Sin(age * 60) * 0.08f : 0))
                    * Matrix4x4.CreateTranslation(At(effect.From, boss ? -fall * 8 : MathF.Sin(fall * MathF.PI) * 5));
                var look = new Look(Color.White, boss ? 0.5f + 0.5f * MathF.Sin(age * 50) : 0.9f * (1 - age), 0, 1 - age);
                if (skeleton) _bones.Draw(_stage, effect.Frame, world, 0, look);
                else _stage.Add(body, world, [new Play(body.Clip("move"), 0, 1)], look);
                if (boss) _stage.Lamp(At(effect.From, 24), 190, Fire, 1.6f * (1 - age));
                break;
            }
        }
    }

    /// <summary>Ground a boss is about to strike: the edge shows where it hurts and the stronger colour fills it as the blow comes.</summary>
    private void DrawArea(Simulation sim, in Area area, float ahead)
    {
        float done = area.Struck ? 1 : Math.Clamp(1 - (area.Life - ahead) / area.Warning, 0, 1), left = area.Struck ? Math.Clamp((area.Life - ahead) / Game.Core.Systems.AreaSystem.ShownSeconds, 0, 1) : 1;
        Color own = area.Element switch { Element.Fire => Fire, Element.Water => Cold, Element.Earth => Stone, Element.Air => Life, _ => Danger };
        Color color = area.Struck ? Mix(area.Element == Element.None ? Fire : own, Color.White, left * 0.6f) : Danger;
        if (area.Element != Element.None) Rise(area, own, left);
        float faint = area.Struck ? 0 : 0.28f, strong = area.Struck ? 0.85f * left : 0.6f, edge = area.Struck ? left : 1;
        Vector3 low = At(area.Position, 0.45f), high = At(area.Position, 0.6f), rim = At(area.Position, 0.9f);
        // A light line inside a thick one is seen on the floor of every map.
        Vector3 above = new(0, 0.5f, 0);
        void Line(Vector3 from, Vector3 to) { _stage.Rod(from, to, 2.6f, color, edge); _stage.Rod(from + above * 2, to + above * 2, 1, Pale, edge); }
        void Round(float radius) { _stage.Ring(rim, radius, color, 2.6f, 0, edge); _stage.Ring(rim + above, radius, Pale, 1, 0, edge); }
        Vector3 Way(float yaw) => new(MathF.Sin(yaw), 0, MathF.Cos(yaw));
        switch (area.Kind)
        {
            case AreaKind.Cone:
            {
                _stage.Cone(low, area.Yaw, area.Reach, area.Half, color, faint);
                _stage.Cone(high, area.Yaw, area.Reach * done, area.Half, color, strong);
                foreach (int side in (ReadOnlySpan<int>)[-1, 1]) Line(rim, rim + Way(area.Yaw + side * area.Half) * area.Reach);
                int dashes = Math.Max(2, (int)(area.Reach * area.Half * 2 / 7));
                for (int i = 0; i < dashes; i++)
                {
                    float a = area.Yaw - area.Half + area.Half * 2 * (i + 0.5f) / dashes;
                    float wide = area.Reach * area.Half * 2 / dashes * 0.7f;
                    _stage.Cube(rim + Way(a) * area.Reach, new Vector3(wide, 1, 2.6f), color, edge, a);
                    _stage.Cube(rim + above + Way(a) * area.Reach, new Vector3(wide, 1, 1), Pale, edge, a);
                }
                break;
            }
            case AreaKind.Halo:
                _stage.Band(low, area.Inner, area.Reach, color, faint);
                _stage.Band(high, area.Inner, area.Inner + (area.Reach - area.Inner) * done, color, strong);
                Round(area.Inner);
                Round(area.Reach);
                break;
            case AreaKind.Square:
            {
                Vector3 way = Way(area.Yaw) * area.Reach, side = Way(area.Yaw + MathF.PI / 2) * area.Reach;
                _stage.Cube(low, new Vector3(area.Reach * 2, 0.3f, area.Reach * 2), color, faint, area.Yaw);
                _stage.Cube(high, new Vector3(area.Reach * 2 * done, 0.3f, area.Reach * 2 * done), color, strong, area.Yaw);
                Line(rim + way + side, rim + way - side); Line(rim + way - side, rim - way - side);
                Line(rim - way - side, rim - way + side); Line(rim - way + side, rim + way + side);
                break;
            }
            case AreaKind.Plus:
                for (int i = 0; i < 4; i++)
                {
                    float turn = area.Yaw + i * MathF.PI / 2, from = i % 2 == 0 ? 0 : area.Half, length = area.Reach - from;
                    Vector3 way = Way(turn), side = Way(turn + MathF.PI / 2) * area.Half;
                    _stage.Cube(low + way * (from + length / 2), new Vector3(area.Half * 2, 0.3f, length), color, faint, turn);
                    _stage.Cube(high + way * (from + length * done / 2), new Vector3(area.Half * 2, 0.3f, length * done), color, strong, turn);
                    Line(rim + side + way * area.Half, rim + side + way * area.Reach);
                    Line(rim - side + way * area.Half, rim - side + way * area.Reach);
                    Line(rim + side + way * area.Reach, rim - side + way * area.Reach);
                }
                break;
            case AreaKind.Lane or AreaKind.Spear:
            {
                Vector3 way = Way(area.Yaw), side = Way(area.Yaw + MathF.PI / 2) * area.Half;
                _stage.Cube(low + way * area.Reach / 2, new Vector3(area.Half * 2, 0.3f, area.Reach), color, faint, area.Yaw);
                _stage.Cube(high + way * area.Reach * done / 2, new Vector3(area.Half * 2, 0.3f, area.Reach * done), color, strong, area.Yaw);
                Line(rim + side, rim + side + way * area.Reach);
                Line(rim - side, rim - side + way * area.Reach);
                if (area.Kind == AreaKind.Spear && area.Struck)
                {
                    // The javelin crosses the lane while the blow shows.
                    Vector3 point = way * area.Reach * (1 - left * 0.8f) + new Vector3(0, 4 + 14 * left, 0) + At(area.Position);
                    _stage.Rod(point - way * 46, point, 3, Stone);
                    _stage.Rod(point - way * 4, point + way * 8, 5, Fire);
                    _stage.Lamp(point, 60, Fire, 1);
                }
                break;
            }
            default:
                _stage.Disc(low, area.Reach, color, faint);
                _stage.Disc(high, area.Reach * done, color, strong);
                Round(area.Reach);
                break;
        }
    }

    /// <summary>Bits of the element come up from the marked ground, and burst when it strikes.</summary>
    private void Rise(in Area area, Color color, float left)
    {
        if (_stepTime <= 0) return;
        for (int i = area.Struck ? 5 : 1; i > 0; i--)
        {
            float a = _particles.Random(0, MathF.Tau), far = area.Reach * MathF.Sqrt(_particles.Random(0, 1)) * 1.3f;
            Vector2 at = area.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * far;
            if (area.Covers(at)) _particles.Add(At(at, 1), new Vector3(0, area.Struck ? 70 : 24, 0), color, area.Struck ? 3 : 1.8f, area.Struck ? 0.5f : 0.7f, area.Struck ? 90 : 0);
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
                    _stage.Add(_meteor, Matrix4x4.CreateScale(1.3f) * Matrix4x4.CreateFromYawPitchRoll(0, -0.2f, -0.42f) * Matrix4x4.CreateTranslation(at), [], Look.Plain with { Opacity = Staged ? FallOpacity(new Vector2(at.X, at.Z), 14) : 1 });
                    if (_stepTime > 0) _particles.Add(at + new Vector3(0, 6, 0), new Vector3(_particles.Random(-14, 14), 30, _particles.Random(-14, 14)), Fire, 3.4f, 0.5f, 0);
                    _stage.Lamp(at, 90, Fire, 1);
                }
                break;
            }
        }
    }
}
