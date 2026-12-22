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
        _pirate = null!, _quarantine = null!, _copier = null!, _contact = null!;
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
        // Taps on the HUD must not also dash.
        bool hud = _input.Tap is { } tap && tap.Y < (_debug ? 70 : 46);
        bool dash = input.Dash || (_input.Tap is not null && !hud && !paused);
        input = input with { Dash = false };
        _moved |= input.Move != Vector2.Zero;

        float hpBefore = sim.Player.Hp;
        for (int i = 0; i < steps; i++) sim.Step(input with { Dash = dash && i == 0 });
        if (dash && steps == 0 && !paused) sim.Step(input with { Dash = true });
        if (sim.Player.Hp < hpBefore - 1 && sim.StepCount - _lastHurtSound is > 20 or < 0)
        {
            _lastHurtSound = (int)sim.StepCount;
            Play("hit");
        }
        foreach (string key in sim.Messages)
        {
            _message = _content.Text(key);
            _messageUntil = _now + 2.2;
            if (key is "bossComing" or "format" or "horde" or "miniboss") Play("warn");
        }
        sim.Messages.Clear();

        DrawWorld(sim, paused ? 1 : _clock.Alpha);
        DrawHud(sim);
        if (sim.Outcome != Outcome.Running)
        {
            _earned = _profile.Finish(sim, _content);
            Persist();
            _scene = Scene.Result;
            return;
        }
        if (sim.Decision is { } decision) DrawCards(sim, decision);
        else if (_input.StickActive && !sim.Idle)
        {
            DrawCentered(_stickBase, 0, _input.StickOrigin);
            DrawCentered(_stickKnob, 0, _input.StickOrigin + _input.StickOffset);
        }
    }

    private Vector2 Screen(Vector2 world) => world - new Vector2(_cameraX, _cameraY);

    private void DrawWorld(Simulation sim, float alpha)
    {
        PlayerState p = sim.Player;
        Vector2 focus = Vector2.Lerp(p.Previous, p.Position, alpha);
        // The camera is rounded once per frame; everything is drawn relative to that whole pixel.
        _cameraX = (int)MathF.Floor(focus.X + 0.5f) - _view.Width / 2;
        _cameraY = (int)MathF.Floor(focus.Y + 0.5f) - _view.Height / 2;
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
                    default: _atlas.Draw(_floor, FloorVariant(tx, ty), x, y); break;
                }
            }

        if (sim.ArenaLeft > 0) Ring(Screen(sim.ArenaCenter), sim.World_.ArenaRadius + 8, Danger, 2);
        foreach (Zone zone in sim.Zones) Pattern(Screen(zone.Position), zone.Radius, Glitch, frame);
        foreach (Zone strike in sim.Strikes) Ring(Screen(strike.Position), strike.Radius, Danger, 2);

        foreach (Structure s in sim.Map.Structures)
        {
            Vector2 at = Screen(s.Position);
            if (at.X < -40 || at.Y < -40 || at.X > _view.Width + 40 || at.Y > _view.Height + 40) continue;
            if (s.Kind == StructureKind.Cache) { if (!s.Used) DrawCentered(_cache, 0, at); continue; }
            Color tint = s.Used ? new Color(90, 90, 110, 255) : Color.White;
            if (s.Kind == StructureKind.Upload && !s.Used) Ring(at, sim.World_.UploadReach, Ui.Border, 1);
            SpriteInfo sprite = s.Kind switch
            {
                StructureKind.Zip => _zip,
                StructureKind.Portal => _portal,
                StructureKind.Pirate => _pirate,
                StructureKind.Quarantine => _quarantine,
                StructureKind.Copier => _copier,
                StructureKind.Contact => _contact,
                _ => _towers[(int)s.Kind],
            };
            int animation = s.Used ? 0 : frame / 2 % sprite.Frames;
            _atlas.Draw(sprite, animation, (int)at.X - sprite.W / 2, (int)at.Y - sprite.H / 2 - (sprite.H > 16 ? 4 : 0), tint);
            if (s.Kind == StructureKind.Zip && !s.Used)
                _font.Center(Offers.ZipPrice(sim).ToString(), (int)at.X, (int)at.Y + 8, p.Bits >= Offers.ZipPrice(sim) ? Ui.Gold : Ui.Soft);
            float need = StructureSystem.ChargeSeconds(sim.World_, s.Kind);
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
                Color tint = e.Flash > 0 ? Hurt : e.Freeze > 0 || sim.FreezeAll > 0 || e.Slow > 0 ? Cold : Color.White;
                _atlas.Draw(sprite, (int)(e.Age * 6) % sprite.Frames, (int)at.X - sprite.W / 2, (int)at.Y - sprite.H / 2, tint, e.FacingLeft);
                if (e.Elite) DrawCentered(_crown, 0, at - new Vector2(0, sprite.H / 2 + 3));
                if (e.Miniboss) Bar((int)at.X - 14, (int)at.Y - 20, 28, e.Hp / e.MaxHp, Danger);
            }
        }

        SpriteInfo monster = MonsterSprite(sim);
        Color color = p.Flash > 0 ? Hurt : p.Invulnerable > 0.6f && frame % 2 == 0 ? Cold : Color.White;
        Vector2 me = Screen(focus);
        _atlas.Draw(monster, (int)(p.WalkTime * 9) % monster.Frames, (int)me.X - monster.W / 2, (int)me.Y - monster.H / 2, color, p.FacingLeft);
        Bar((int)me.X - 10, (int)me.Y + monster.H / 2 + 1, 20, p.Hp / sim.MaxHp, new Color(100, 220, 100, 255));
        if (p.Shield > 0 || p.Proxy > 0) Ring(me, 13, Cold, 1);
        if (p.DashCooldown > 0) Bar((int)me.X - 10, (int)me.Y + monster.H / 2 + 4, 20, 1 - p.DashCooldown / sim.Balance.DashCooldown, Ui.Soft);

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
                DrawCentered(shots[i].Kind == ProjectileKind.EnemyShot ? _shotEnemy : _shot, frame % 2,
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

    private void DrawHud(Simulation sim)
    {
        PlayerState p = sim.Player;
        int w = _view.Width;
        // Experience across the top, then clock, level and bits. The lower third stays free.
        Raylib.DrawRectangle(0, 0, w, 4, Color.Black);
        Raylib.DrawRectangle(0, 1, (int)(w * (float)p.Xp / LevelSystem.XpFor(sim.Balance, p.Level)), 2, Ui.Bright);
        _font.Draw($"{_content.Text("level")}{p.Level}", 4, 8, Ui.Bright);
        _font.Draw($"${p.Bits}", 4, 20, Ui.Gold);
        if (sim.AccessLevel > 1) _font.Center($"{_content.Text("sector")} {sim.Sector + 1}/{sim.AccessLevel}", w / 2, 20, Ui.Soft);
        float left = sim.FormatStart - sim.Time;
        _font.Center(Clock(MathF.Abs(left)), w / 2, 8, left < 0 ? Danger : left < 60 ? Ui.Gold : Color.White);

        if (_ui.Button(w - 26, 8, 22, 22, "II")) _scene = Scene.Pause;
        if (_debug && _ui.Button(4, 46, 44, 20, _content.Text("test"), Ui.Gold)) _scene = Scene.Tools;
        if (_ui.Button(w - 66, 8, 38, 22, _content.Text(sim.Idle ? "idle" : "manual"), sim.Idle ? Ui.Gold : null))
        {
            sim.Idle = _idle = !sim.Idle;
            sim.Autopilot.Forget();
        }

        if (sim.Boss != Entity.Null && sim.World.IsAlive(sim.Boss))
        {
            ref Enemy boss = ref sim.World.Get<Enemy>(sim.Boss);
            _font.Center(_content.Enemies[boss.Type].Name, w / 2, 34, Danger);
            Bar(16, 47, w - 32, boss.Hp / boss.MaxHp, Danger);
        }
        if (_now < _messageUntil) _font.Center(_message, w / 2, 58, Ui.Gold);
        if (!_moved && !sim.Idle && sim.Time < 8 && sim.Decision is null)
        {
            _font.Center(_content.Text("hint"), w / 2, _view.Height * 2 / 3, Ui.Bright);
            _font.Center(_content.Text("hint2"), w / 2, _view.Height * 2 / 3 + 12, Ui.Soft);
            _font.Center(_content.Text("hint3"), w / 2, _view.Height * 2 / 3 + 24, Ui.Soft);
        }
        DrawPointers(sim);
    }

    /// <summary>Marks on the screen edge for the portal and unused towers that are out of view.</summary>
    private void DrawPointers(Simulation sim)
    {
        var half = new Vector2(_view.Width / 2f - 7, _view.Height / 2f - 56);
        foreach (Structure s in sim.Map.Structures)
        {
            if (s.Used || s.Kind is StructureKind.Cache or StructureKind.Zip) continue;
            Vector2 to = s.Position - sim.Player.Position;
            float distance = to.Length();
            if (distance > 320 && s.Kind != StructureKind.Portal) continue;
            if (s.Kind is StructureKind.Contact or StructureKind.Copier) continue;
            float over = MathF.Max(MathF.Abs(to.X) / half.X, MathF.Abs(to.Y) / half.Y);
            if (over <= 1) continue;
            Vector2 at = new Vector2(_view.Width / 2f, _view.Height / 2f) + to / over;
            Color color = s.Kind switch
            {
                StructureKind.Upload => new Color(64, 192, 184, 255),
                StructureKind.Mining => Ui.Gold,
                StructureKind.Download => Cold,
                StructureKind.Sync => new Color(128, 196, 104, 255),
                _ => Glitch,
            };
            Pixel(at, Color.Black, 6);
            Pixel(at, color, s.Kind == StructureKind.Portal ? 5 : 3);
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
