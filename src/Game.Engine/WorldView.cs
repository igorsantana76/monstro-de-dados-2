using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// Drawing the run: floor, structures, bodies, effects and the HUD.
public sealed partial class GameApp
{
    private static readonly Color Fire = new(248, 120, 48, 255);
    private static readonly Color Spark = new(255, 240, 150, 255);
    private static readonly Color Cold = new(150, 215, 255, 255);
    private static readonly Color Danger = new(232, 70, 100, 255);
    private static readonly Color Hurt = new(255, 110, 110, 255);
    private static readonly Color Glitch = new(200, 100, 240, 255);

    private SpriteInfo _floor = null!, _cable = null!, _shock = null!, _stickBase = null!, _stickKnob = null!, _boss = null!,
        _portal = null!, _zip = null!, _cache = null!, _orb = null!, _shot = null!, _shotEnemy = null!, _crown = null!, _bigTank = null!,
        _pirate = null!, _quarantine = null!, _copier = null!, _contact = null!,
        _sand = null!, _ice = null!, _fan = null!, _boomerang = null!, _saw = null!, _bolt = null!, _drone = null!, _mine = null!, _button = null!,
        _node = null!, _backup = null!, _guardian = null!;
    private SpriteInfo[][] _monsters = null!;
    private SpriteInfo[] _enemies = null!, _towers = null!, _pickups = null!;
    private int _cameraX, _cameraY;

    private void LoadSprites()
    {
        _floor = _atlas.Get("floor");
        _cable = _atlas.Get("cable");
        _shock = _atlas.Get("shock");
        _stickBase = _atlas.Get("stick_base");
        _stickKnob = _atlas.Get("stick_knob");
        _boss = _atlas.Get("boss");
        _sand = _atlas.Get("sand");
        _ice = _atlas.Get("ice");
        _fan = _atlas.Get("fan");
        _boomerang = _atlas.Get("boomerang");
        _saw = _atlas.Get("saw");
        _bolt = _atlas.Get("orb");
        _drone = _atlas.Get("drone");
        _mine = _atlas.Get("mine");
        _button = _atlas.Get("button");
        _node = _atlas.Get("goal_node");
        _backup = _atlas.Get("goal_backup");
        _guardian = _atlas.Get("goal_guardian");
        _portal = _atlas.Get("portal");
        _zip = _atlas.Get("zip");
        _cache = _atlas.Get("cache");
        _orb = _atlas.Get("orb");
        _shot = _atlas.Get("shot");
        _shotEnemy = _atlas.Get("shot_enemy");
        _crown = _atlas.Get("crown");
        _bigTank = _atlas.Get("e_bigtank");
        _pirate = _atlas.Get("tower_pirate");
        _quarantine = _atlas.Get("tower_quarantine");
        _copier = _atlas.Get("copier");
        _contact = _atlas.Get("contact");
        _monsters = [.. _content.Monsters.Select(m => Enumerable.Range(0, 5).Select(i => _atlas.Get($"{m.Id}_{i}")).ToArray())];
        _enemies = [.. _content.Enemies.Select(e => _atlas.Get(e.Sprite))];
        _towers = [_atlas.Get("tower_upload"), _atlas.Get("tower_mining"), _atlas.Get("tower_download"), _atlas.Get("tower_sync")];
        _pickups = [.. Enum.GetNames<PickupKind>().Select(n => _atlas.Get("p_" + n.ToLowerInvariant()))];
    }

    private SpriteInfo MonsterSprite(Simulation sim)
    {
        PlayerState p = sim.Player;
        // Forms 1-2 are the level 10 branches, 3-4 the level 20 ones.
        int form = p.Stage == 0 ? 0 : p.Stage == 1 ? 1 + p.First : 3 + (p.Second - 2);
        return _monsters[Array.IndexOf(_content.Monsters, sim.Monster)][form];
    }

    private void PlayFrame(InputSnapshot input, int steps)
    {
        Simulation sim = _sim!;
        bool paused = sim.Decision is not null;
        _moved |= input.Move != Vector2.Zero;

        // In Idle, tapping a structure sends the monster there.
        if (sim.Idle && !paused && _input.Tap is { } tap && tap.Y > 52)
        {
            Vector2 world = tap + new Vector2(_cameraX, _cameraY);
            if (sim.Map.Structures.FirstOrDefault(s => !s.Used && Vector2.Distance(s.Position, world) < 22) is { } target)
                sim.Autopilot.Order(target);
        }

        float hpBefore = sim.Player.Hp, ultBefore = sim.Player.UltCooldown;
        bool pressed = input.Roll || input.Ult;
        for (int i = 0; i < steps; i++) sim.Step(i == 0 ? input : input with { Roll = false, Ult = false });
        if (pressed && steps == 0 && !paused) sim.Step(input);
        if (sim.Player.Hp < hpBefore - 1 && sim.StepCount - _lastHurtSound is > 20 or < 0)
        {
            _lastHurtSound = (int)sim.StepCount;
            _shake = 0.15f;
            Play("hit");
        }
        if (sim.Player.UltCooldown > ultBefore + 1) _shake = 0.4f;
        foreach (string key in sim.Messages)
        {
            _message = _content.Text(key);
            _messageUntil = _now + 2.2;
            if (key is "bossComing" or "format" or "horde" or "miniboss" or "guardian" or "bossFell") { Play("warn"); _shake = 0.4f; }
            if (key is "objectiveDone" or "ultReady" or "ultUp") Play("level");
        }
        sim.Messages.Clear();
        if (_profile.NoShake) _shake = 0;

        DrawWorld(sim, paused ? 1 : _clock.Alpha);
        _shake = MathF.Max(0, _shake - steps * Simulation.StepSeconds);
        DrawHud(sim);
        if (sim.Outcome != Outcome.Running)
        {
            _earned = _profile.Finish(sim, _content);
            Persist();
            _scene = Scene.Result;
            return;
        }
        if (sim.Decision is { } decision) DrawCards(sim, decision);
        else if (!sim.Idle) DrawGamepad(sim);
    }

    private Vector2 Screen(Vector2 world) => world - new Vector2(_cameraX, _cameraY);

    private void DrawWorld(Simulation sim, float alpha)
    {
        PlayerState p = sim.Player;
        Vector2 focus = Vector2.Lerp(p.Previous, p.Position, alpha);
        // The camera is rounded once per frame; everything is drawn relative to that whole pixel.
        _cameraX = (int)MathF.Floor(focus.X + 0.5f) - _view.Width / 2;
        _cameraY = (int)MathF.Floor(focus.Y + 0.5f) - _view.Height / 2;
        if (_shake > 0 && _scene == Scene.Play)
        {
            _cameraX += (int)(_now * 61) % 3 - 1;
            _cameraY += (int)(_now * 47) % 3 - 1;
        }
        int frame = (int)(sim.Time * 6);

        int x0 = (int)MathF.Floor(_cameraX / 16f), y0 = (int)MathF.Floor(_cameraY / 16f);
        for (int ty = y0; ty <= y0 + _view.Height / 16 + 1; ty++)
            for (int tx = x0; tx <= x0 + _view.Width / 16 + 1; tx++)
            {
                int x = tx * 16 - _cameraX, y = ty * 16 - _cameraY;
                switch (sim.Map[tx, ty])
                {
                    case Tile.Cable: _atlas.Draw(_cable, 0, x, y); break;
                    case Tile.Shock: _atlas.Draw(_shock, frame / 2 % 2, x, y); break;
                    case Tile.Sand: _atlas.Draw(_sand, FloorVariant(tx, ty), x, y); break;
                    case Tile.Ice: _atlas.Draw(_ice, 0, x, y); break;
                    case Tile.Fan: _atlas.Draw(_fan, frame % 3, x, y); break;
                    default: _atlas.Draw(_floor, FloorVariant(tx, ty), x, y); break;
                }
            }

        if (sim.ArenaLeft > 0) Ring(Screen(sim.ArenaCenter), sim.World_.ArenaRadius + 8, Danger, 2);
        foreach (Zone zone in sim.Zones) DrawZone(zone, frame);
        foreach (Zone strike in sim.Strikes) Ring(Screen(strike.Position), strike.Radius, Danger, 2);

        foreach (Structure s in sim.Map.Structures)
        {
            Vector2 at = Screen(s.Position);
            if (at.X < -40 || at.Y < -40 || at.X > _view.Width + 40 || at.Y > _view.Height + 40) continue;
            if (s.Kind == StructureKind.Cache) { if (!s.Used) DrawCentered(_cache, 0, at); continue; }
            Color tint = s.Used ? new Color(90, 90, 110, 255) : Color.White;
            if (s.Kind is StructureKind.Backup or StructureKind.Guardian && s.Used) continue;
            if (s.Kind == StructureKind.Node) tint = s.Used ? new Color(120, 255, 160, 255) : Color.White;
            if (s.Kind == StructureKind.Upload && !s.Used) Ring(at, sim.World_.UploadReach, Ui.Border, 1);
            SpriteInfo sprite = s.Kind switch
            {
                StructureKind.Zip => _zip,
                StructureKind.Portal => _portal,
                StructureKind.Pirate => _pirate,
                StructureKind.Quarantine => _quarantine,
                StructureKind.Copier => _copier,
                StructureKind.Contact => _contact,
                StructureKind.Node => _node,
                StructureKind.Backup => _backup,
                StructureKind.Guardian => _guardian,
                _ => _towers[(int)s.Kind],
            };
            int animation = s.Used && s.Kind != StructureKind.Node ? 0 : frame / 2 % sprite.Frames;
            _atlas.Draw(sprite, animation, (int)at.X - sprite.W / 2, (int)at.Y - sprite.H / 2 - (sprite.H > 16 ? 4 : 0), tint);
            if (s.Kind == StructureKind.Zip && !s.Used)
                _font.Center(Offers.ZipPrice(sim).ToString(), (int)at.X, (int)at.Y + 8, p.Bits >= Offers.ZipPrice(sim) ? Ui.Gold : Ui.Soft);
            float need = s.Kind == StructureKind.Node ? sim.Area.ObjectiveSeconds : StructureSystem.ChargeSeconds(sim.World_, s.Kind);
            if (s.Charge > 0 && !s.Used && need > 0) Bar((int)at.X - 12, (int)at.Y + 18, 24, s.Charge / need, Ui.Bright);
        }

        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Pickup> items = chunk.GetSpan<Pickup>();
            for (int i = 0; i < chunk.Count; i++)
                DrawCentered(_pickups[(int)items[i].Kind], frame / 3 % 2, Screen(Vector2.Lerp(previous[i].Value, positions[i].Value, alpha)));
        }

        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Enemy e = ref enemies[i];
                if (e.State == EnemySystem.Rising) continue;
                Vector2 at = Screen(Vector2.Lerp(previous[i].Value, positions[i].Value, alpha));
                if (at.X < -40 || at.Y < -40 || at.X > _view.Width + 40 || at.Y > _view.Height + 40) continue;
                SpriteInfo sprite = e.Miniboss ? _bigTank : _enemies[e.Type];
                Color tint = e.State == EnemySystem.Down ? new Color(90, 90, 110, 255) : e.Poison > 0 ? new Color(160, 255, 120, 255) : e.Flash > 0 ? Hurt : e.Freeze > 0 || sim.FreezeAll > 0 || e.Slow > 0 ? Cold : Color.White;
                _atlas.Draw(sprite, (int)(e.Age * 6) % sprite.Frames, (int)at.X - sprite.W / 2, (int)at.Y - sprite.H / 2, tint, e.FacingLeft);
                if (e.Elite) DrawCentered(_crown, 0, at - new Vector2(0, sprite.H / 2 + 3));
                if (e.Miniboss) Bar((int)at.X - 14, (int)at.Y - 20, 28, e.Hp / e.MaxHp, Danger);
                if (e.Guardian) DrawCentered(_guardian, frame % 2, at - new Vector2(0, 30));
            }
        }

        SpriteInfo monster = MonsterSprite(sim);
        Color color = p.Flash > 0 ? Hurt : p.Invulnerable > 0.6f && frame % 2 == 0 ? Cold : Color.White;
        Vector2 me = Screen(focus);
        _atlas.Draw(monster, (int)(p.WalkTime * 9) % monster.Frames, (int)me.X - monster.W / 2, (int)me.Y - monster.H / 2, color, p.FacingLeft);
        Bar((int)me.X - 10, (int)me.Y + monster.H / 2 + 1, 20, p.Hp / sim.MaxHp, new Color(100, 220, 100, 255));
        if (p.Shield > 0 || p.Proxy > 0) Ring(me, 13, Cold, 1);
        if (p.RollCooldown > 0) Bar((int)me.X - 10, (int)me.Y + monster.H / 2 + 4, 20, 1 - p.RollCooldown / sim.Balance.RollCooldown, Ui.Soft);
        foreach (PowerSlot slot in p.Powers.Where(s => s.Def.Behavior == "drone"))
        {
            int drones = WeaponSystem.Count(sim, slot);
            for (int k = 0; k < drones; k++) DrawCentered(_drone, frame % 2, Screen(WeaponSystem.DronePosition(sim, k, drones)));
        }

        foreach (PowerSlot slot in p.Powers.Where(s => s.Def.Behavior == "orbit"))
        {
            int count = WeaponSystem.Count(sim, slot);
            for (int k = 0; k < count; k++)
            {
                float a = WeaponSystem.OrbitAngle(sim) + k * MathF.Tau / count;
                DrawCentered(_orb, frame % 2, me + new Vector2(MathF.Cos(a), MathF.Sin(a)) * WeaponSystem.OrbitRadius(sim, slot.Def));
            }
        }

        foreach (ref Chunk chunk in sim.World.Query(in ProjectileSystem.Projectiles))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Projectile> shots = chunk.GetSpan<Projectile>();
            for (int i = 0; i < chunk.Count; i++)
                DrawCentered(shots[i].Kind switch
                    {
                        ProjectileKind.EnemyShot => _shotEnemy, ProjectileKind.Boomerang => _boomerang, ProjectileKind.Saw => _saw,
                        ProjectileKind.Bolt => _bolt, _ => _shot,
                    }, frame % 2,
                    Screen(Vector2.Lerp(previous[i].Value, positions[i].Value, alpha)));
        }

        foreach (Effect effect in sim.Effects) DrawEffect(effect, frame);
    }

    private void DrawEffect(in Effect effect, int frame)
    {
        Vector2 from = Screen(effect.From), to = Screen(effect.To);
        float age = 1 - effect.Life / effect.Duration;
        switch (effect.Kind)
        {
            case EffectKind.Arc:
            {
                float aim = MathF.Atan2(to.Y - from.Y, to.X - from.X);
                for (float r = effect.Size * (0.55f + age * 0.3f); r <= effect.Size; r += 4)
                    for (float a = -1.2f; a <= 1.2f; a += 3.5f / r)
                        Pixel(from + new Vector2(MathF.Cos(aim + a), MathF.Sin(aim + a)) * r, r > effect.Size - 5 ? Spark : Fire, 2);
                break;
            }
            case EffectKind.Bolt:
            {
                int parts = Math.Max(1, (int)(Vector2.Distance(from, to) / 3));
                Vector2 side = Vector2.Normalize(new Vector2(from.Y - to.Y, to.X - from.X) + new Vector2(0.001f, 0));
                for (int i = 0; i <= parts; i++)
                    Pixel(Vector2.Lerp(from, to, (float)i / parts) + side * ((i + frame) % 4 < 2 ? 2 : -2), Spark, 2);
                break;
            }
            case EffectKind.Beam:
            {
                int parts = (int)(Vector2.Distance(from, to) / 2);
                for (int i = 4; i <= parts; i++) Pixel(Vector2.Lerp(from, to, (float)i / parts), i % 3 == 0 ? Color.White : Cold, (int)effect.Size);
                break;
            }
            case EffectKind.Blast: Ring(from, effect.Size * (0.4f + 0.6f * age), age < 0.5f ? Spark : Fire, 2); break;
            case EffectKind.Spark:
                if (effect.From != effect.To) Pixel(Vector2.Lerp(from, to, age), Color.White, 2);
                else
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * MathF.Tau / 6 + effect.From.X;
                        Pixel(from + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (2 + age * 9), age < 0.5f ? Spark : Glitch, age < 0.5f ? 2 : 1);
                    }
                break;
            case EffectKind.Warning:
                if (frame % 2 == 0)
                {
                    if (Vector2.Distance(from, to) < 1) Ring(from, effect.Size, Danger, 1);
                    else for (int i = 1; i <= 24; i++) Pixel(Vector2.Lerp(from, to, i / 24f), Danger, 2);
                }
                break;
            case EffectKind.Number:
            case EffectKind.Crit:
                if (_profile.HideNumbers) break;
                Span<char> digits = stackalloc char[11];
                effect.Value.TryFormat(digits, out int length);
                _font.Center(digits[..length], (int)from.X, (int)(from.Y - 10 - age * 8), effect.Kind == EffectKind.Crit ? Ui.Gold : Color.White);
                break;
        }
    }

    private static void Pixel(Vector2 at, Color color, int size = 1) =>
        Raylib.DrawRectangle((int)at.X - size / 2, (int)at.Y - size / 2, size, size, color);

    private static void Ring(Vector2 center, float radius, Color color, int size)
    {
        int points = Math.Max(8, (int)(radius * MathF.Tau / 5));
        for (int i = 0; i < points; i++)
        {
            float a = i * MathF.Tau / points;
            Pixel(center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius, color, size);
        }
    }

    /// <summary>A dithered disc: scattered pixels instead of transparency.</summary>
    private static void Pattern(Vector2 center, float radius, Color color, int frame)
    {
        int r = (int)radius;
        for (int y = -r; y <= r; y += 3)
            for (int x = -r + ((y / 3 + frame) & 1) * 3; x <= r; x += 6)
                if (x * x + y * y <= r * r) Pixel(center + new Vector2(x, y), color, 2);
        Ring(center, radius, color, 1);
    }

    private static void Bar(int x, int y, int width, float fill, Color color)
    {
        Raylib.DrawRectangle(x - 1, y - 1, width + 2, 3, Color.Black);
        Raylib.DrawRectangle(x, y, (int)(width * Math.Clamp(fill, 0, 1)), 1, color);
    }

    private void DrawZone(in Zone zone, int frame)
    {
        Vector2 at = Screen(zone.Position);
        switch (zone.Kind)
        {
            case ZoneKind.Glitch: Pattern(at, zone.Radius, Glitch, frame); break;
            case ZoneKind.Trail: Pattern(at, zone.Radius, new Color(128, 220, 104, 255), frame); break;
            case ZoneKind.Vortex or ZoneKind.Singularity:
                Ring(at, zone.Radius, Cold, 1);
                for (int i = 0; i < 18; i++)
                {
                    float r = zone.Radius * ((i / 18f + 1 - (float)(_now % 1)) % 1), a = i * 1.9f + (float)_now * 3;
                    Pixel(at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r, zone.Kind == ZoneKind.Vortex ? Cold : Glitch, 2);
                }
                break;
            case ZoneKind.Mine: DrawCentered(_mine, frame / 2 % 2, at); break;
            case ZoneKind.Rain:
                Ring(at, 4, Cold, 1);
                Pixel(at - new Vector2(0, zone.Life * 120), Color.White, 3);
                break;
            case ZoneKind.Meteor:
                Ring(at, zone.Radius * 0.6f, Fire, 1);
                Pixel(at - new Vector2(-zone.Life * 60, zone.Life * 140), Spark, 7);
                Pixel(at - new Vector2(-zone.Life * 66, zone.Life * 154), Fire, 5);
                break;
        }
    }

    private GamepadLayout Layout()
    {
        int w = _view.Width, h = _view.Height;
        return new GamepadLayout(new(34, h - 38), new(w - 22, h - 30), new(w - 48, h - 64), 17, _profile.FloatingStick);
    }

    private void DrawGamepad(Simulation sim)
    {
        GamepadLayout pad = Layout();
        PlayerState p = sim.Player;
        if (_input.StickActive)
        {
            DrawCentered(_stickBase, 0, _input.StickOrigin);
            DrawCentered(_stickKnob, 0, _input.StickOrigin + _input.StickOffset);
        }
        else if (!pad.Floating)
        {
            DrawCentered(_stickBase, 0, pad.Stick);
            DrawCentered(_stickKnob, 0, pad.Stick);
        }

        Button(pad.Roll, _content.Text("roll"), p.RollCooldown <= 0, p.RollCooldown / sim.Balance.RollCooldown, Ui.Bright);
        bool locked = p.UltRank == 0;
        string label = locked ? $"{_content.Text("level")}{(sim.Balance.UltLevels.Length > 0 ? sim.Balance.UltLevels[0] : 0)}" : _content.Text("ult");
        Button(pad.Ult, label, UltSystem.Ready(sim), locked ? 1 : p.UltCooldown / sim.Ult.Cooldown, Ui.Gold);
        for (int i = 0; i < p.UltRank; i++) Pixel(pad.Ult + new Vector2((i - (p.UltRank - 1) / 2f) * 6, -21), Ui.Gold, 3);

        void Button(Vector2 at, string text, bool ready, float waiting, Color color)
        {
            DrawCentered(_button, ready && (int)(_now * 3) % 2 == 0 ? 1 : 0, at);
            _font.Center(text, (int)at.X, (int)at.Y - 5, ready ? color : Ui.Soft);
            if (!ready) Bar((int)at.X - 10, (int)at.Y + 8, 20, 1 - waiting, color);
        }
    }

    private void DrawHud(Simulation sim)
    {
        PlayerState p = sim.Player;
        int w = _view.Width;
        // Experience across the top, then clock, level and bits.
        Raylib.DrawRectangle(0, 0, w, 4, Color.Black);
        Raylib.DrawRectangle(0, 1, (int)(w * (float)p.Xp / LevelSystem.XpFor(sim.Balance, p.Level)), 2, Ui.Bright);
        _font.Draw($"{_content.Text("level")}{p.Level}", 4, 8, Ui.Bright);
        _font.Draw($"${p.Bits}", 4, 20, Ui.Gold);
        float left = sim.FormatStart - sim.Time;
        _font.Center(Clock(MathF.Abs(left)), w / 2, 8, left < 0 ? Danger : left < 60 ? Ui.Gold : Color.White);
        if (sim.ObjectiveRequired)
            _font.Center($"{_content.Text("objective")} {sim.ObjectiveDone}/{sim.ObjectiveTotal}", w / 2, 36, sim.ObjectiveMet ? Ui.Gold : Ui.Bright);

        if (_ui.Button(w - 26, 8, 22, 22, "II")) _scene = Scene.Pause;
        if (_debug && _ui.Button(4, 33, 44, 18, _content.Text("test"), Ui.Gold)) _scene = Scene.Tools;
        if (_ui.Button(w - 66, 8, 38, 22, _content.Text(sim.Idle ? "idle" : "manual"), sim.Idle ? Ui.Gold : null))
        {
            sim.Idle = _idle = !sim.Idle;
            sim.Autopilot.Forget();
        }

        int y = 54;
        foreach (Entity entity in sim.Bosses)
        {
            if (!sim.World.IsAlive(entity)) continue;
            ref Enemy boss = ref sim.World.Get<Enemy>(entity);
            _font.Center(_content.Enemies[boss.Type].Name, w / 2, y, Danger);
            Bar(16, y + 13, w - 32, boss.Hp / boss.MaxHp, Danger);
            y += 19;
        }
        if (_now < _messageUntil) _font.Center(_message, w / 2, y + 2, Ui.Gold);
        if (!_moved && !sim.Idle && sim.Time < 8 && sim.Decision is null)
        {
            _font.Center(_content.Text("hint"), w / 2, _view.Height * 2 / 3 - 20, Ui.Bright);
            _font.Center(_content.Text("hint2"), w / 2, _view.Height * 2 / 3 - 8, Ui.Soft);
            _font.Center(_content.Text("hint3"), w / 2, _view.Height * 2 / 3 + 4, Ui.Soft);
        }
        DrawPointers(sim);
    }

    /// <summary>Marks on the screen edge for the portal, towers and objectives that are out of view.</summary>
    private void DrawPointers(Simulation sim)
    {
        var half = new Vector2(_view.Width / 2f - 7, _view.Height / 2f - 56);
        var center = new Vector2(_view.Width / 2f, _view.Height / 2f);
        foreach (Structure s in sim.Map.Structures)
        {
            if (s.Used || s.Kind is StructureKind.Cache or StructureKind.Zip or StructureKind.Contact or StructureKind.Copier) continue;
            bool goal = s.Kind is StructureKind.Node or StructureKind.Backup or StructureKind.Guardian;
            if (s.Kind == StructureKind.Portal && sim.BossCalled) continue;
            Color color = s.Kind switch
            {
                StructureKind.Upload => new Color(64, 192, 184, 255),
                StructureKind.Mining => Ui.Gold,
                StructureKind.Download => Cold,
                StructureKind.Sync => new Color(128, 196, 104, 255),
                StructureKind.Node or StructureKind.Backup or StructureKind.Guardian => Danger,
                _ => Glitch,
            };
            Mark(s.Position, color, goal ? 7 : s.Kind == StructureKind.Portal ? 5 : 3, goal || s.Kind == StructureKind.Portal ? float.MaxValue : 320);
        }
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
                if (enemies[i].Guardian) Mark(positions[i].Value, Danger, 7, float.MaxValue);
        }

        void Mark(Vector2 world, Color color, int size, float reach)
        {
            Vector2 to = world - sim.Player.Position;
            if (to.Length() > reach) return;
            float over = MathF.Max(MathF.Abs(to.X) / half.X, MathF.Abs(to.Y) / half.Y);
            if (over <= 1) return;
            Vector2 at = center + to / over;
            Pixel(at, Color.Black, size + 3);
            Pixel(at, color, size == 7 && (int)(_now * 4) % 2 == 0 ? 5 : size);
        }
    }

    private void DrawCentered(SpriteInfo sprite, int frame, Vector2 center) =>
        _atlas.Draw(sprite, frame, (int)MathF.Floor(center.X + 0.5f) - sprite.W / 2, (int)MathF.Floor(center.Y + 0.5f) - sprite.H / 2);

    private int FloorVariant(int x, int y)
    {
        uint hash = (uint)(x * 73856093 ^ y * 19349663);
        hash = (hash ^ hash >> 13) * 0x5bd1e995;
        uint roll = (hash >> 16) % 14;
        return roll < (uint)_floor.Frames ? (int)roll : 0;
    }
}
