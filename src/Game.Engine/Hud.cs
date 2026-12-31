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

    /// <summary>
    /// A chunky 16-bit life bar: ink frame, dark trough, flat bands of light and shade, a bright leading edge
    /// and segment marks, so it reads as a game gauge and not as a flat line. The extra fill is an extension
    /// (the shield) drawn in its own colour right after the base life.
    /// </summary>
    private void LifeMeter(int x, int y, int w, int h, float fill, Color color, float extra = 0, Color? extraColor = null, float opacity = 1)
    {
        if (_stressNoRender || w < 4 || h < 3) return;
        Color second = extraColor ?? color;
        float baseFrac = Math.Clamp(fill, 0, 1), extraFrac = Math.Clamp(extra, 0, 1);
        if (baseFrac + extraFrac > 1) extraFrac = MathF.Max(0, 1 - baseFrac);
        _ui.Probe?.Bars.Add((new Rectangle(x, y, w, h), color, baseFrac, second, extraFrac));
        Fill(x, y, w, h, new Color(8, 6, 20, 242));
        int ix = x + 1, iy = y + 1, iw = w - 2, ih = h - 2;
        Fill(ix, iy, iw, ih, new Color(25, 27, 50, 224));
        Fill(ix, iy, iw, 1, new Color(10, 10, 28, 190));
        int baseW = (int)MathF.Round(iw * baseFrac), extraW = Math.Min(iw - baseW, (int)MathF.Round(iw * extraFrac));
        Segment(ix, baseW, color);
        Segment(ix + baseW, extraW, second);
        if (iw >= 18)
            GlyphSheet.DrawMarks(ix + GlyphSheet.MarkStep, iy, iw - GlyphSheet.MarkStep, ih, Seen(new Color(8, 6, 20, baseW + extraW > 0 ? 126 : 70)));
        int full = baseW + extraW;
        if (full > 0)
            Fill(ix + full - 1, iy, 1, ih, full < iw ? new Color(255, 242, 204, 235) : Mix(full > baseW ? second : color, Color.White, 0.5f));

        void Segment(int sx, int sw, Color c)
        {
            if (sw <= 0) return;
            Color light = Mix(c, Color.White, 0.42f), shade = Mix(c, new Color(56, 20, 88, 255), 0.5f);
            Fill(sx, iy, sw, ih, c);
            Fill(sx, iy, sw, 1, light);
            Fill(sx, iy + ih - 1, sw, 1, shade);
            if (ih >= 5) Fill(sx, iy + ih - 2, sw, 1, shade);
        }

        Color Seen(Color c) => c with { A = (byte)(c.A * opacity) };
        void Fill(int fx, int fy, int fw, int fh, Color c) => Raylib.DrawRectangle(fx, fy, fw, fh, Seen(c));
    }

    /// <summary>Compact player life, level and money in one pixel-aligned line at the top-left. Returns where the block ends.</summary>
    private float DrawPlayerStatus(Simulation sim)
    {
        PlayerState p = sim.Player;
        int x = 2, y = 3, pad = 1, h = 11;
        string value = HealthFormat.Short(p.Hp);
        int tile = h - 2;
        // Reserve the width of a six-character number so the bar never changes size as life goes up and down.
        int textW = Math.Max(PixelFont.Width(value), Math.Max(PixelFont.Width(HealthFormat.Short(sim.MaxHp)), PixelFont.Width("000,0k")));
        int barW = Math.Max(textW + 4, 36);
        int hpW = pad + tile + 2 + barW + 2;
        Ui.Box(x, y, hpW, h, Ui.Panel with { A = 175 }, Ui.Border);
        Raylib.DrawRectangle(x + pad, y + pad, tile, tile, new Color(132, 28, 50, 255));
        Icon("stat_maxHp", x + pad, y + pad, Color.White, size: tile);
        int bx = x + pad + tile + 2, by = y + pad, bh = h - 2;
        float shieldMax = MathF.Max(0, sim.Stats["shield"]), total = MathF.Max(1, sim.MaxHp + shieldMax);
        float lifeFrac = p.Hp / total, shieldFrac = Math.Clamp(p.Shield, 0, shieldMax) / total;
        Color life = p.Hp / MathF.Max(1, sim.MaxHp) <= 0.3f ? Danger : new Color(100, 220, 130, 255);
        LifeMeter(bx, by, barW, bh, lifeFrac, life, shieldFrac, Cold);
        PixelFont.DrawBefore(value, bx + barW - 2, by + 2, barW - 3, _view.Scale, Color.White, _ui.Probe);

        int cx = x + hpW + 2;
        if (sim.Coop) Chip($"{p.Index + 1}", PlayerColorsColor(p.Index), PlayerColorsColor(p.Index) with { A = 170 });
        Chip($"{_content.Text("level")}{p.TotalLevel}", Ui.Gold, Ui.Gold with { A = 170 });
        Chip($"¢{p.Bits}", Ui.Token, Ui.Token with { A = 170 });
        return y + h;

        void Chip(string label, Color color, Color border)
        {
            int cw = (int)MathF.Ceiling(SmallWidth(label)) + 4;
            Ui.Box(cx, y, cw, h, Ui.Panel with { A = 165 }, border);
            _smallFont.Draw(label, cx + 2, y + 1, color);
            cx += cw + 2;
        }
    }

    private static Color PlayerColorsColor(int index) => index switch
    {
        0 => new(255, 216, 80, 255), 1 => new(110, 210, 255, 255), 2 => new(150, 235, 120, 255), 3 => new(255, 140, 190, 255),
        4 => new(190, 140, 255, 255), 5 => new(255, 160, 70, 255), 6 => new(90, 230, 210, 255), _ => new(240, 236, 205, 255),
    };

    // ---- Life of the bosses, minibosses and guardians: a main bar and small ones under it ------------------------------

    private static string BossName(Simulation sim, Content content, in Enemy body) =>
        content.Enemies[body.Type].Behavior == "captain" ? content.Enemies[body.Type].Name
        : body.Miniboss && sim.Area.MinibossNames.Length > 0 ? sim.Area.MinibossNames[body.Nick % sim.Area.MinibossNames.Length]
        : content.Enemies[body.Type].Name;

    private string SmallClip(string text, float width) => _smallFont.ClipFitted(text, width);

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
                if (enemies[i].Miniboss || enemies[i].Guardian) _bigOnes.Add((chunk.Entity(i).Id, enemies[i], BossName(sim, _content, enemies[i])));
        }
        // Strongest first, stable while bars are damaged; the order only changes when one falls.
        _bigOnes.Sort(static (a, b) =>
        {
            int byLife = b.Body.MaxHp.CompareTo(a.Body.MaxHp);
            return byLife != 0 ? byLife : a.Id.CompareTo(b.Id);
        });
    }

    private const int MostBossBars = 4, BossFace = 12;
    private Rectangle _bossBars; // where they are now, so that the marks on the edge of the screen go around them

    /// <summary>
    /// The life of who matters (style chosen by Igor): the strongest has a bar with its name and percentage, and up to three
    /// others have a face and a small bar under it. At the top, or at the bottom if the player prefers, out of the way of the
    /// thumbs. Returns where the next thing at the top may be drawn.
    /// </summary>
    private int DrawBosses(Simulation sim, float top)
    {
        CollectBosses(sim);
        _bossBars = default;
        int count = Math.Min(_bigOnes.Count, MostBossBars), next = (int)MathF.Ceiling(top);
        if (count == 0) return next;
        Graphics g = _content.Graphics;
        bool low = HoldOf(HeldWide).BossBarsLow, wide = _view.Wide;
        // Cards need the bottom of the screen; the game waits meanwhile.
        if (low && (_ui.Covered || Choosing(sim))) return next;
        int main = Math.Max(BossFace, g.BossBarHeight + 2), h = main + (count > 1 ? BossFace + 1 : 0);
        (int from, int to, int y) = low ? LowBossRoom(h) : (wide && !Bare ? 54 : 2, _view.Width - (wide && !Bare ? 54 : 2), next);
        int w = Math.Min(to - from, (int)MathF.Round(_view.Width * (wide ? g.BossBarWide : g.BossBarTall)));
        // In the middle of the screen, unless something of the player is there.
        int x = Math.Clamp((_view.Width - w) / 2, from, Math.Max(from, to - w));
        float seen = Math.Clamp(g.BossBarOpacity, 0, 1);
        Color white = Color.White with { A = (byte)(255 * seen) };
        _bossBars = new Rectangle(x, y, w, h);
        _ui.Probe?.Boxes.Add(_bossBars);

        (_, Enemy first, string name) = _bigOnes[0];
        Face(first, x, y + (main - BossFace) / 2);
        int barX = x + BossFace + 1, barW = w - BossFace - 1, barY = y + (main - g.BossBarHeight) / 2;
        LifeMeter(barX, barY, barW, g.BossBarHeight, Left(first), Danger, opacity: seen);
        string left = $"{Math.Clamp((int)MathF.Ceiling(Left(first) * 100), 0, 100)}%";
        int room = PixelFont.Width("100%");
        PixelFont.DrawBefore(left, barX + barW - 3, barY + (g.BossBarHeight - PixelFont.Height) / 2, room, _view.Scale, white, _ui.Probe);
        _smallFont.Draw(SmallClip(name, barW - room - 9), barX + 3, barY + (g.BossBarHeight - GameFont.SmallPixelHeight) / 2 - 2, white);

        if (count > 1)
        {
            const int gap = 3;
            int each = wide ? Math.Min(g.BossMiniWide, (w - gap * (count - 2)) / (count - 1)) : (w - gap * (MostBossBars - 2)) / (MostBossBars - 1);
            int miniX = x + (w - each * (count - 1) - gap * (count - 2)) / 2, miniY = y + main + 1;
            for (int i = 1; i < count; i++, miniX += each + gap)
            {
                Face(_bigOnes[i].Body, miniX, miniY);
                LifeMeter(miniX + BossFace + 1, miniY + (BossFace - g.BossMiniHeight) / 2, each - BossFace - 1, g.BossMiniHeight, Left(_bigOnes[i].Body), Danger, opacity: seen);
            }
        }
        return low ? next : y + h + 1;

        static float Left(in Enemy body) => body.Hp / MathF.Max(1, body.MaxHp);
        void Face(in Enemy body, int fx, int fy) => IconRect("body_" + _content.Enemies[body.Type].Sprite, fx, fy, BossFace, BossFace, white);
    }

    /// <summary>The room for the boss bars at the bottom: between the stick and the buttons on a phone on its side, above the thumbs on an upright one, and against the edge without touch, with the small icons of the powers left alone.</summary>
    private (int From, int To, int Y) LowBossRoom(int h)
    {
        Graphics g = _content.Graphics;
        int w = _view.Width, y = _view.Height - g.BossBarLow - h;
        if (TouchSeat(Math.Max(0, _splitViewLocal)))
        {
            if (!_view.Wide) return (2, w - 2, _view.Height - Math.Max(g.BossBarLow, g.BossBarThumbs) - h);
            GamepadLayout pad = Layout();
            // The coin of who has one is beside the special.
            float buttons = MathF.Min(pad.Roll.X - pad.ButtonRadius, pad.Ult.X - (_sim!.Player.Monster.CoinSeconds > 0 ? 46 : pad.ButtonRadius));
            return ((int)pad.Stick.X + _stickBase.W / 2 + 3, (int)buttons - 5, y);
        }
        Controls c = _content.Controls;
        int corner = 3 * (c.CornerIconSize + c.CornerIconGap) + 8;
        return _view.Wide ? (corner, w - corner, y) : (2, w - 2, Math.Min(y, _view.Height - 14 - c.CornerIconSize - h));
    }

    private GamepadLayout Layout()
    {
        // The cards of the others on this device push the controls aside.
        (int cardsLeft, int cardsRight, int cardsBelow) = PanelRoom();
        int w = _view.Width - cardsRight, h = _view.Height - cardsBelow;
        int edge = _view.Wide ? 12 : 0; // on its side, the thumbs come from the edges
        // The stick is on the left and the buttons on the right, always (asked for by Igor).
        bool laidDown = LaidDown(HeldWide);
        float margin = _content.Controls.StickMargin;
        var stick = new Vector2(cardsLeft + 34 + edge + margin, h - 38 - edge / 2 - margin);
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
        if (!TouchSeat(Math.Max(0, _splitViewLocal)))
        {
            if (PanelRoom() == default) DrawCorner(sim);
            return;
        }
        GamepadLayout pad = Layout();
        PlayerState p = sim.Player;
        if (_input.StickActive)
        {
            // The dynamic one stays under the finger, also past its edge: only the picture goes along (asked for by Igor).
            Vector2 middle = pad.Floating && _input.StickFinger is { } finger ? finger - _input.StickOffset : _input.StickOrigin;
            DrawCentered(_stickBase, 0, middle);
            DrawCentered(_stickKnob, 0, middle + _input.StickOffset);
        }
        else if (OneHanded && Behind && _thumb.Running && _input.ThumbAt is { } thumb)
        {
            // One hand behind the hero has the same stick wherever the thumb is (asked for by Igor).
            Vector2 lean = _thumb.Lean(_content.Controls) * InputReader.StickRadius;
            DrawCentered(_stickBase, 0, thumb - lean);
            DrawCentered(_stickKnob, 0, thumb);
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

        // Clock at the top right, next to the gear button, in the pixel font.
        float left = (sim.Formatting ? sim.FormatStart : sim.RunLength + sim.WaitedForBoss) - sim.Time;
        string clock = Clock(sim.Surviving ? sim.Time : MathF.Abs(left));
        Color clockColor = sim.Surviving ? Danger : left < 0 ? Danger : left < 60 ? Ui.Gold : Color.White;
        int gearX = Bare ? w - 24 : w - 50, gearY = Bare ? 6 : 8;
        int clockX = gearX - 4 - PixelFont.Width(clock), clockY = gearY + 11 - PixelFont.Height / 2;
        PixelFont.Draw(clock, clockX, clockY, _view.Scale, clockColor, _ui.Probe);
        float clockBottom = clockY + PixelFont.Height;

        string? status = null;
        Color statusColor = Ui.Gold;
        if (sim.TravelLeft > 0) { status = $"{_content.Text("travelTo", _content.Maps[sim.MapIndex + 1].Name)} {MathF.Ceiling(sim.TravelLeft)}"; statusColor = Ui.Gold; }
        else if (sim.ObjectiveRequired) { status = $"{_content.Text("objective")} {sim.ObjectiveDone}/{sim.ObjectiveTotal}"; statusColor = sim.ObjectiveMet ? Ui.Gold : Ui.Bright; }

        float headingBottom = leftBottom;
        if (status is not null)
        {
            int sw = (int)MathF.Ceiling(SmallWidth(status)) + 6;
            int sy = (int)MathF.Ceiling(MathF.Max(leftBottom, clockBottom)) + 2;
            int sx = (w - sw) / 2;
            Ui.Box(sx, sy, sw, (int)SmallLine + 2, Ui.Panel with { A = 150 }, statusColor with { A = 150 });
            _smallFont.Draw(status, sx + 3, sy + 1, statusColor);
            headingBottom = sy + SmallLine + 2;
        }

        // With one hand the clock is the way to the pause; the full screen and the camera are there.
        bool pause = Bare ? _ui.Hit(w / 2 - 32, 2, 64, 28, "II") : _ui.Button(w - 26, 8, 22, 22, "II");
        if (pause || _pausePressed) _scene = Scene.Pause;
        // The gear stops the run and opens the options at once (asked for by Igor), a little see-through.
        if (Gear(gearX, gearY, 22, !Bare)) { Play("tap"); OpenOptions(overRun: true); }
        if (!Bare)
        {
            FullscreenButton(w - 4, 33, 18, false);
            if (!SharedScreen && !OneHanded && !(sim.WorldPaused || sim.Player.Choosing))
            {
                ViewButton(w - 4, 53); // the cards need the room
                if (_input.View && FirstView) { Play("tap"); SwitchView(); }
            }
        }
        if (_debug && !InCoop && _ui.Button(4, 44, 44, 18, _content.Text("test"), Ui.Gold)) _scene = Scene.Tools;

        float bossTop = MathF.Max(MathF.Max(headingBottom, leftBottom), clockBottom) + 2;
        if (!_view.Wide) bossTop = MathF.Max(bossTop, Bare ? 30 : 74); // the right-hand buttons run down the side
        if (_debug) bossTop = MathF.Max(bossTop, 64);
        int y = DrawBosses(sim, bossTop);
        if (sim.Coop) y = Math.Max(y, DrawGroup(sim) + 2);
        if (_debug) y = Math.Max(y, 64);
        y = DrawEntranceName(sim, y);
        y = DrawGoal(sim, y);
        y = DrawAchievement(sim, y);
        // A message waits until the cards are gone: they need the room.
        if (_now < _messageUntil && sim.Decision is not null) _messageUntil += FirstView ? _delta : 0;
        else if (_now < _messageUntil) Heading(_message, w / 2, y + 2, Ui.Gold);
        if (sim.Surviving && !sim.BossCalled && sim.Time < 12 && _now >= _messageUntil && !(sim.WorldPaused || sim.Player.Choosing)) Heading(_content.Text("survivalHint"), w / 2, y + 2, Ui.Bright);
        if (ByTouch && !_moved && _bigOnes.Count == 0 && sim.Entrance is null && !sim.Idle && sim.Time < 8 && !(sim.WorldPaused || sim.Player.Choosing))
        {
            // Seen from behind on a wide window, the hero stands where the words would be.
            int hints = ChaseView && _view.Wide ? _view.Height * 3 / 10 : _view.Height * 2 / 3 - 23;
            hints = Math.Max(hints, y + 3);
            (string first, string second, string third) = OpeningWords();
            Heading(first, w / 2, hints, Ui.Bright);
            Heading(second, w / 2, hints + 15, Ui.Soft);
            if (third != "") Heading(third, w / 2, hints + 30, Ui.Soft);
        }
        if (Bare && _bigOnes.Count == 0 && sim.Entrance is null && !sim.Idle && sim.Time < 8 && !(sim.WorldPaused || sim.Player.Choosing))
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
            float free = size / 2f + 3;
            if (_bossBars.Width > 0 && at.X > _bossBars.X - free && at.X < _bossBars.X + _bossBars.Width + free && at.Y > _bossBars.Y - free && at.Y < _bossBars.Y + _bossBars.Height + free)
                at.Y = _bossBars.Y < center.Y ? _bossBars.Y + _bossBars.Height + free : _bossBars.Y - free;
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
