using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Net;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// Everything flat drawn over the 3D scene: gamepad, bars, clock, messages and pointers.
public sealed partial class GameApp
{
    private SpriteInfo _stickBase = null!, _stickKnob = null!, _button = null!;

    private static void Pixel(Vector2 at, Color color, int size = 1) =>
        Raylib.DrawRectangle((int)at.X - size / 2, (int)at.Y - size / 2, size, size, color);

    /// <summary>A small bar over the world. It lies on the pixels of the screen and not on the larger ones of the panel, so it glides.</summary>
    private void Bar(float x, float y, int width, float fill, Color color)
    {
        if (_stressNoRender) return;
        (x, y) = (MathF.Round(x * _view.Scale) / _view.Scale, MathF.Round(y * _view.Scale) / _view.Scale);
        Raylib.DrawRectangleRec(new Rectangle(x - 1, y - 1, width + 2, 3), Color.Black);
        Raylib.DrawRectangleRec(new Rectangle(x, y, width * Math.Clamp(fill, 0, 1), 1), color);
    }

    private readonly List<(int Id, Enemy Body, string Name)> _bigOnes = [];

    /// <summary>Compact player life and status chips at the top-left. Returns where the block ends.</summary>
    private float DrawPlayerStatus(Simulation sim)
    {
        PlayerState p = sim.Player;
        int x = 2, y = 3, pad = 1;
        int h = (int)SmallLine + 1;
        string value = $"{HealthFormat.Short(p.Hp)} / {HealthFormat.Short(sim.MaxHp)}";
        int tile = Math.Max(5, h - 2);
        int hpW = pad + tile + 2 + (int)MathF.Ceiling(SmallWidth(value)) + 3;
        Ui.Box(x, y, hpW, h, Ui.Panel with { A = 230 }, Ui.Border);
        Raylib.DrawRectangle(x + pad, y + pad, tile, tile, new Color(132, 28, 50, 255));
        Icon("stat_maxHp", x + pad, y + pad, Color.White, size: tile);
        int bx = x + pad + tile + 2, by = y + pad, bw = hpW - (bx - x) - 2, bh = h - 2;
        Raylib.DrawRectangle(bx, by, bw, bh, new Color(24, 30, 48, 235));
        float frac = Math.Clamp(p.Hp / MathF.Max(1, sim.MaxHp), 0, 1);
        Color life = frac <= 0.3f ? Danger : new Color(100, 220, 130, 255);
        Raylib.DrawRectangle(bx, by, (int)MathF.Round(bw * frac), bh, life);
        Raylib.DrawRectangle(bx, by, bw, 1, new Color(255, 255, 255, 60));
        _smallFont.Draw(value, bx + bw - SmallWidth(value) - 1, y + (h - SmallLine) / 2f + 0.5f, Color.White);

        string level = $"{_content.Text("level")}{p.Level}", bits = $"¢{p.Bits}", zip = $"Zip ¢{Offers.ZipPrice(sim)}";
        int cy = y + h + 1, ch = (int)SmallLine, cx = x;
        Chip(level, Ui.Gold, Ui.Gold with { A = 170 });
        Chip(bits, Ui.Token, Ui.Token with { A = 170 });
        Chip(zip, p.Bits >= Offers.ZipPrice(sim) ? Ui.Token : Ui.Short, Ui.Border);
        return cy + ch;

        void Chip(string label, Color color, Color border)
        {
            int cw = (int)MathF.Ceiling(SmallWidth(label)) + 4;
            Ui.Box(cx, cy, cw, ch, Ui.Panel with { A = 215 }, border);
            _smallFont.Draw(label, cx + 2, cy + (ch - SmallLine) / 2f + 0.5f, color);
            cx += cw + 2;
        }
    }

    // ---- Boss and miniboss life: one centered line (two rows of up to 3 on a tall phone) ----------------------------------

    private static string BossName(Simulation sim, Content content, in Enemy body) =>
        content.Enemies[body.Type].Behavior == "captain" ? content.Enemies[body.Type].Name
        : body.Miniboss && sim.Area.MinibossNames.Length > 0 ? sim.Area.MinibossNames[body.Nick % sim.Area.MinibossNames.Length]
        : content.Enemies[body.Type].Name;

    private string SmallClip(string text, float width)
    {
        if (SmallWidth(text) <= width) return text;
        float cell = GameFont.Advance * _smallTimes;
        int fit = Math.Max(1, (int)MathF.Floor(width / cell) - 2);
        return text[..Math.Min(text.Length, fit)] + "..";
    }

    private void CollectBosses(Simulation sim)
    {
        _bigOnes.Clear();
        foreach (Entity entity in sim.Bosses)
            if (sim.World.IsAlive(entity))
            {
                Enemy body = sim.World.Get<Enemy>(entity);
                _bigOnes.Add((int.MinValue + _bigOnes.Count, body, BossName(sim, _content, body)));
            }
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
                if (enemies[i].Miniboss) _bigOnes.Add((chunk.Entity(i).Id, enemies[i], BossName(sim, _content, enemies[i])));
        }
        // Strongest first, stable while bars are damaged; the order only changes when one falls.
        _bigOnes.Sort(static (a, b) =>
        {
            int byLife = b.Body.MaxHp.CompareTo(a.Body.MaxHp);
            return byLife != 0 ? byLife : a.Id.CompareTo(b.Id);
        });
    }

    private float DrawBossRow(Simulation sim, int start, int count, float top, int side, float gap)
    {
        int w = _view.Width;
        float available = w - side * 2;
        int hudLine = (int)MathF.Ceiling(GameFont.LineHeight * _smallTimes);
        int h = hudLine + 4;
        int maxValue = 0;
        for (int i = 0; i < count; i++)
        {
            Enemy body = _bigOnes[start + i].Body;
            string value = $"{HealthFormat.Short(body.Hp)}/{HealthFormat.Short(body.MaxHp)}";
            maxValue = Math.Max(maxValue, (int)MathF.Ceiling(SmallWidth(value)));
        }
        float maxChip = (available - (count - 1) * gap) / count;
        float cap = _view.Wide ? (count == 1 ? 190 : count == 2 ? 150 : 140) : (count == 1 ? 104 : count == 2 ? 90 : 1000);
        int cw = (int)MathF.Floor(MathF.Min(maxChip, cap));
        int icon = Math.Min(Math.Min(10, h - 4), Math.Max(5, cw - maxValue - 6));
        float total = count * cw + (count - 1) * gap, x = (w - total) / 2f;
        for (int i = 0; i < count; i++)
        {
            (_, Enemy body, string name) = _bigOnes[start + i];
            int px = (int)MathF.Round(x), py = (int)MathF.Round(top), cwx = (int)MathF.Round(cw);
            Ui.Box(px, py, cwx, h, Ui.Panel with { A = 222 }, Ui.Border);
            Icon("body_" + _content.Enemies[body.Type].Sprite, px + 2, py + (h - icon) / 2, Color.White, size: icon);
            float tx = px + 2 + icon + 2, tw = px + cwx - 2 - tx;
            string value = $"{HealthFormat.Short(body.Hp)}/{HealthFormat.Short(body.MaxHp)}";
            float valueW = SmallWidth(value), nameRoom = tw - valueW - 3;
            if (nameRoom >= 22) _smallFont.Draw(SmallClip(name, nameRoom), tx, py + 1, Ui.Soft);
            _smallFont.Draw(value, tx + tw - valueW, py + 1, Ui.Bright);
            int bar = py + h - 3;
            Raylib.DrawRectangle((int)MathF.Round(tx), bar, (int)MathF.Round(tw), 2, new Color(36, 44, 62, 225));
            Raylib.DrawRectangle((int)MathF.Round(tx), bar, (int)MathF.Round(tw * Math.Clamp(body.Hp / MathF.Max(1, body.MaxHp), 0, 1)), 2, Danger);
            x += cw + gap;
        }
        return top + h;
    }

    /// <summary>
    /// The life of the bosses and minibosses, centered at the top: strongest first, up to 3 in one line,
    /// or two rows of up to 3 on a tall window (top row holds the strongest 1-3, bottom row completes 3).
    /// Returns where the next thing may be drawn.
    /// </summary>
    private int DrawBosses(Simulation sim, float top)
    {
        CollectBosses(sim);
        if (_bigOnes.Count == 0) return (int)MathF.Ceiling(top);
        int count = Math.Min(_bigOnes.Count, 6), w = _view.Width;
        int side = _view.Wide && !Bare ? 52 : 1;
        float gap = _view.Wide ? 3 : 2, available = w - side * 2;
        bool twoRows = count > 3 && (!_view.Wide || (available - (count - 1) * gap) / count < 64);
        float bottom = top;
        if (!twoRows) bottom = DrawBossRow(sim, 0, count, top, side, gap);
        else
        {
            int bottomCount = 3, topCount = count - bottomCount;
            bottom = DrawBossRow(sim, 0, topCount, top, side, gap);
            bottom = DrawBossRow(sim, topCount, bottomCount, bottom + 2, side, gap);
        }
        return (int)MathF.Ceiling(bottom);
    }

    private GamepadLayout Layout()
    {
        int w = _view.Width, h = _view.Height;
        int edge = _view.Wide ? 12 : 0; // on its side, the thumbs come from the edges
        // The stick is on the left and the buttons on the right, always (asked for by Igor).
        bool laidDown = LaidDown(HeldWide);
        float margin = _content.Controls.StickMargin;
        var stick = new Vector2(34 + edge + margin, h - 38 - edge / 2 - margin);
        // With one hand the two powers hug the bottom right corner, one over the other (asked for by Igor).
        if (Bare)
        {
            float corner = _content.Controls.OneHandMargin + IconSize / 2;
            var low = new Vector2(w - corner, h - corner);
            return new GamepadLayout(stick, low, low - new Vector2(0, 30), 17, false, laidDown);
        }
        return new GamepadLayout(stick, new(w - 22 - edge, h - 30), new(w - 48 - edge, h - 64), 17, FreeStick(HeldWide), laidDown);
    }

    private void DrawGamepad(Simulation sim)
    {
        if (!ByTouch) { DrawCorner(sim); return; }
        GamepadLayout pad = Layout();
        PlayerState p = sim.Player;
        if (_input.StickActive)
        {
            DrawCentered(_stickBase, 0, _input.StickOrigin);
            DrawCentered(_stickKnob, 0, _input.StickOrigin + _input.StickOffset);
        }
        else if (!pad.Floating && !OneHanded)
        {
            DrawCentered(_stickBase, 0, pad.Stick);
            DrawCentered(_stickKnob, 0, pad.Stick);
        }

        Button(pad.Roll, "roll", "", p.RollCooldown <= 0, p.RollCooldown / sim.Balance.RollCooldown, Ui.Bright);
        bool locked = p.UltRank == 0;
        string label = locked ? $"{_content.Text("level")}{(sim.Balance.UltLevels.Length > 0 ? sim.Balance.UltLevels[0] : 0)}" : "";
        Button(pad.Ult, "ult_" + sim.Ult.Id, label, UltSystem.Ready(sim), locked ? 1 : p.UltCooldown / sim.Ult.Cooldown, Ui.Gold);
        for (int i = 0; i < p.UltRank; i++) Pixel(pad.Ult + new Vector2((i - (p.UltRank - 1) / 2f) * 6, -21), Faint(Ui.Gold), 3);
        if (p.Monster.CoinSeconds > 0)
        {
            // The coin, beside the special: the side in charge and the time to the next toss.
            Vector2 at = pad.Ult + new Vector2(-32, 0);
            Icon(p.Coin == CoinSide.Machine ? "coin_machine" : "coin_human", (int)at.X - IconSize / 2, (int)at.Y - IconSize / 2, Faint(p.Coin == CoinSide.None ? Dim : Color.White));
            Bar((int)at.X - 9, (int)at.Y + 14, 18, p.CoinTime / p.Monster.CoinSeconds, p.Coin == CoinSide.None ? Ui.Soft : p.Coin == CoinSide.Human ? Life : Hot);
        }

        void Button(Vector2 at, string icon, string text, bool ready, float waiting, Color color)
        {
            if (!Bare) DrawCentered(_button, ready && (int)(_now * 3) % 2 == 0 ? 1 : 0, at);
            Icon(icon, (int)at.X - IconSize / 2, (int)at.Y - IconSize / 2, Faint(ready ? Color.White : Dim));
            if (text != "") _font.Center(text, (int)at.X, (int)at.Y - 5, Faint(Color.White));
            if (!ready) Bar((int)at.X - 10, (int)at.Y + 8, 20, 1 - waiting, color);
        }
    }

    /// <summary>With a controller, or keys and a mouse: only a small icon of each power in the corner, with its recharge under it, and dark while it cannot be used.</summary>
    private void DrawCorner(Simulation sim)
    {
        Controls c = _content.Controls;
        PlayerState p = sim.Player;
        int size = c.CornerIconSize, x = _view.Width - 5 - size, y = _view.Height - 9 - size;
        Power("roll", p.RollCooldown <= 0, 1 - p.RollCooldown / sim.Balance.RollCooldown, Ui.Bright);
        Power("ult_" + sim.Ult.Id, UltSystem.Ready(sim), p.UltRank == 0 ? 0 : 1 - p.UltCooldown / sim.Ult.Cooldown, Ui.Gold);
        if (p.Monster.CoinSeconds > 0)
            Power(p.Coin == CoinSide.Machine ? "coin_machine" : "coin_human", p.Coin != CoinSide.None, p.CoinTime / p.Monster.CoinSeconds, p.Coin == CoinSide.None ? Ui.Soft : p.Coin == CoinSide.Human ? Life : Hot);

        void Power(string icon, bool ready, float full, Color color)
        {
            byte Seen(byte alpha) => (byte)(alpha * Math.Clamp(c.CornerIconOpacity, 0, 1));
            Color tint = ready ? Color.White : Dim;
            Icon(icon, x, y, tint with { A = Seen(tint.A) }, size: size);
            Raylib.DrawRectangle(x, y + size + 3, size, 3, Color.Black with { A = Seen(200) });
            Raylib.DrawRectangle(x, y + size + 3, (int)MathF.Round(size * Math.Clamp(full, 0, 1)), 3, color with { A = Seen(255) });
            x -= size + c.CornerIconGap;
        }
    }

    private Color Faint(Color color) => Bare ? color with { A = (byte)(color.A * Math.Clamp(_content.Controls.OneHandOpacity, 0, 1)) } : color;

    private void DrawHud(Simulation sim)
    {
        PlayerState p = sim.Player;
        int w = _view.Width;
        FitSmall();
        // Experience across the top, then the compact life and status block at the top-left.
        Raylib.DrawRectangle(0, 0, w, 3, Color.Black);
        Raylib.DrawRectangle(0, 0, (int)(w * (float)p.Xp / sim.XpNeeded(p.Level)), 2, Ui.Bright);
        float leftBottom = DrawPlayerStatus(sim);

        // Clock at the top center, without the old plate.
        float left = (sim.Formatting ? sim.FormatStart : sim.RunLength + sim.WaitedForBoss) - sim.Time;
        if (sim.Surviving) _font.Center(Clock(sim.Time), w / 2f, 3, Danger);
        else _font.Center(Clock(MathF.Abs(left)), w / 2f, 3, left < 0 ? Danger : left < 60 ? Ui.Gold : Color.White);

        string? status = null;
        Color statusColor = Ui.Gold;
        if (sim.Surviving) { status = $"{_content.Text("survivalLabel")} {SurvivalSystem.Minutes(sim) + 1}"; statusColor = Danger; }
        else if (sim.TravelLeft > 0) { status = $"{_content.Text("travelTo", _content.Maps[sim.MapIndex + 1].Name)} {MathF.Ceiling(sim.TravelLeft)}"; statusColor = Ui.Gold; }
        else if (sim.ObjectiveRequired) { status = $"{_content.Text("objective")} {sim.ObjectiveDone}/{sim.ObjectiveTotal}"; statusColor = sim.ObjectiveMet ? Ui.Gold : Ui.Bright; }

        float headingBottom = leftBottom;
        if (status is not null)
        {
            int sw = (int)MathF.Ceiling(SmallWidth(status)) + 6;
            int sy = (int)MathF.Ceiling(leftBottom) + 1;
            int sx = (w - sw) / 2;
            Ui.Box(sx, sy, sw, (int)SmallLine + 2, Ui.Panel with { A = 205 }, statusColor with { A = 130 });
            _smallFont.Draw(status, sx + 3, sy + 1, statusColor);
            headingBottom = sy + SmallLine + 2;
        }

        // With one hand the clock is the way to the pause; the full screen and the camera are there.
        bool pause = Bare ? _ui.Hit(w / 2 - 32, 2, 64, 28, "II") : _ui.Button(w - 26, 8, 22, 22, "II");
        if (pause || _pausePressed) _scene = Scene.Pause;
        // The gear stops the run and opens the options at once (asked for by Igor), a little see-through.
        if (Gear(Bare ? w - 24 : w - 50, Bare ? 6 : 8, 22, !Bare)) { Play("tap"); OpenOptions(overRun: true); }
        if (!Bare)
        {
            FullscreenButton(w - 4, 33, 18, false);
            if (!sim.AnyDecision && !OneHanded)
            {
                ViewButton(w - 4, 53); // the cards need the room
                if (_input.View) { Play("tap"); SwitchView(); }
            }
        }
        if (_debug && !InCoop && _ui.Button(4, 44, 44, 18, _content.Text("test"), Ui.Gold)) _scene = Scene.Tools;

        float bossTop = MathF.Max(headingBottom, leftBottom) + 2;
        if (!_view.Wide && !Bare) bossTop = MathF.Max(bossTop, 74); // the right-hand buttons run down the side
        if (_debug) bossTop = MathF.Max(bossTop, 64);
        int y = DrawBosses(sim, bossTop);
        if (sim.Coop) y = Math.Max(y, DrawGroup(sim) + 2);
        if (_debug) y = Math.Max(y, 64);
        y = DrawEntranceName(sim, y);
        y = DrawGoal(sim, y);
        y = DrawAchievement(sim, y);
        // A message waits until the cards are gone: they need the room.
        if (_now < _messageUntil && sim.Decision is not null) _messageUntil += _delta;
        else if (_now < _messageUntil) Heading(_message, w / 2, y + 2, Ui.Gold);
        if (sim.Surviving && !sim.BossCalled && sim.Time < 12 && _now >= _messageUntil && !sim.AnyDecision) Heading(_content.Text("survivalHint"), w / 2, y + 2, Ui.Bright);
        if (ByTouch && !_moved && _bigOnes.Count == 0 && sim.Entrance is null && !sim.Idle && sim.Time < 8 && !sim.AnyDecision)
        {
            // Seen from behind on a wide window, the hero stands where the words would be.
            int hints = ChaseView && _view.Wide ? _view.Height * 3 / 10 : _view.Height * 2 / 3 - 23;
            hints = Math.Max(hints, y + 3);
            (string first, string second, string third) = OpeningWords();
            Heading(first, w / 2, hints, Ui.Bright);
            Heading(second, w / 2, hints + 15, Ui.Soft);
            if (third != "") Heading(third, w / 2, hints + 30, Ui.Soft);
        }
        if (Bare && _bigOnes.Count == 0 && sim.Entrance is null && !sim.Idle && sim.Time < 8 && !sim.AnyDecision)
            Heading(_content.Text("hintPause"), w / 2, _view.Height * 2 / 3 + 22, Ui.Soft);
        DrawPointers(sim);
    }

    /// <summary>Marks on the screen edge for the portal, towers and objectives that are out of view.</summary>
    private void DrawPointers(Simulation sim)
    {
        var half = new Vector2(_view.Width / 2f - 7, _view.Height / 2f - (_view.Wide ? 34 : 56));
        var center = new Vector2(_view.Width / 2f, _view.Height / 2f);
        foreach (Structure s in sim.Map.Structures)
        {
            if (s.Used || s.Kind is StructureKind.Cache or StructureKind.Zip or StructureKind.Seller or StructureKind.Copier) continue;
            bool goal = s.Kind is StructureKind.Node or StructureKind.Backup or StructureKind.Guardian;
            if (s.Kind == StructureKind.Portal && (sim.BossCalled || HasTrail)) continue; // the light on the ground leads there
            Color color = s.Kind switch
            {
                StructureKind.Statue => Ui.Gold,
                StructureKind.Mining => Ui.Token,
                StructureKind.Download => Cold,
                StructureKind.Sync => new Color(128, 196, 104, 255),
                StructureKind.Node or StructureKind.Backup or StructureKind.Guardian => Danger,
                StructureKind.Portal => TrailRed,
                _ => Glitch,
            };
            Mark(s.Position, color, goal ? 7 : s.Kind == StructureKind.Portal ? 5 : 3, goal || s.Kind == StructureKind.Portal ? float.MaxValue : 320);
        }
        if (!HasTrail && sim.Entrance is { Waiting: true } entrance) Mark(entrance.At, Danger, 7, float.MaxValue);
        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<Pickup> items = chunk.GetSpan<Pickup>();
            for (int i = 0; i < chunk.Count; i++)
                if (items[i].Kind == PickupKind.Chest) Mark(positions[i].Value, items[i].Value > 0 ? Glitch : Ui.Gold, 7, float.MaxValue);
        }
        foreach (PlayerState friend in sim.Players)
            if (friend.Index != sim.Local) Mark(friend.Position, friend.Downed ? Danger : PlayerColors[friend.Index], friend.Downed ? 7 : 5, float.MaxValue);
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
                if (enemies[i].Guardian) Mark(positions[i].Value, Danger, 7, float.MaxValue);
                else if (enemies[i].Bearer) Mark(positions[i].Value, Ui.Gold, 5, float.MaxValue);
        }

        if (_stage.Chasing) MarkThreats(sim, Mark);

        void Mark(Vector2 world, Color color, int size, float reach)
        {
            Vector2 to = world - sim.Player.Position;
            if (to.Length() > reach) return;
            if (_stage.Chasing)
            {
                if (ChaseSees(world, 0) && MathF.Abs(Screen(world).X - center.X) <= half.X + 7) return;
                to = new Vector2(Vector2.Dot(to, ChaseRight), Vector2.Dot(to, ChaseBack)); // as the camera sees it
            }
            Vector2 seen = Screen(world) - center;
            // The floor leans away from the camera, so the edge test uses the real place on the screen.
            if (!_stage.Chasing && MathF.Abs(seen.X) <= half.X && MathF.Abs(seen.Y) <= half.Y && to.Y < 400) return;
            float over = MathF.Max(MathF.Abs(to.X) / half.X, MathF.Abs(to.Y) / half.Y);
            Vector2 at = center + to / MathF.Max(over, 0.01f);
            Pixel(at, Color.Black, size + 3);
            Pixel(at, color, size == 7 && (int)(_now * 4) % 2 == 0 ? 5 : size);
        }
    }

    /// <summary>A gear to touch, for the options.</summary>
    private bool Gear(int x, int y, int size, bool boxed)
    {
        float opacity = Math.Clamp(_content.Graphics.GearOpacity, 0, 1);
        Color Seen(Color c) => c with { A = (byte)(c.A * opacity) };
        if (boxed) Ui.Box(x, y, size, size, Seen(Ui.Panel), Seen(Ui.Border));
        var middle = new Vector2(x + size / 2f, y + size / 2f);
        Color color = Seen(Ui.Bright);
        Raylib.DrawRing(middle, 2.2f, 5, 0, 360, 24, color);
        for (int i = 0; i < 8; i++) Raylib.DrawRing(middle, 5, 7.2f, i * 45 - 11, i * 45 + 11, 3, color);
        return _ui.Hit(x, y, size, size, "*");
    }

    private void DrawCentered(SpriteInfo sprite, int frame, Vector2 center) =>
        _atlas.Draw(sprite, frame, (int)MathF.Floor(center.X + 0.5f) - sprite.W / 2, (int)MathF.Floor(center.Y + 0.5f) - sprite.H / 2);
}
