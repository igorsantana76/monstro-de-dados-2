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

    private readonly List<(int Id, Enemy Body)> _bigOnes = [];

    /// <summary>
    /// The life of the bosses and minibosses, always at the top: the bosses first, then the others in the order they came.
    /// Two side by side on a wide window. Returns where the next thing may be drawn.
    /// </summary>
    private int DrawBosses(Simulation sim, int y)
    {
        _bigOnes.Clear();
        int captains = 0;
        foreach (Entity entity in sim.Bosses)
            if (sim.World.IsAlive(entity)) _bigOnes.Add((int.MinValue + _bigOnes.Count, sim.World.Get<Enemy>(entity)));
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                if (!enemies[i].Miniboss) continue;
                _bigOnes.Add((chunk.Entity(i).Id, enemies[i]));
                if (_content.Enemies[enemies[i].Type].Behavior == "captain") captains++;
            }
        }
        // Many together share one bar: five of them would cover the fight.
        string shared = "";
        if (captains > 2)
        {
            float life = 0;
            Enemy first = default;
            for (int i = _bigOnes.Count - 1; i >= 0; i--)
                if (_content.Enemies[_bigOnes[i].Body.Type].Behavior == "captain") { life += MathF.Max(0, _bigOnes[i].Body.Hp); first = _bigOnes[i].Body; _bigOnes.RemoveAt(i); }
            (first.Hp, first.MaxHp) = (life, MathF.Max(life, sim.Waves.CaptainHp));
            _bigOnes.Add((int.MinValue + 8, first));
            shared = _content.Text("captains", captains);
        }
        _bigOnes.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        // Below the level and the bits, and below the frame rate where it is at the top.
        if (_bigOnes.Count > 0) y = Math.Max(y, _profile.FpsCorner switch { 1 => 37, 2 => 62, _ => 33 });
        const int row = 30, gap = 8;
        // The cards need the room below.
        int columns = _view.Wide ? 2 : 1, count = Math.Min(_bigOnes.Count, sim.AnyDecision ? 2 : 4);
        int width = _view.Wide ? Math.Min(150, (_view.Width - 62 - gap) / 2) : _view.Width - 54;
        int bottom = y;
        for (int i = 0; i < count; i++)
        {
            Enemy body = _bigOnes[i].Body;
            int inRow = Math.Min(columns, count - i / columns * columns);
            int x = (_view.Width - inRow * width - (inRow - 1) * gap) / 2 + i % columns * (width + gap), top = y + i / columns * row;
            // On a wide window the hero stands in the middle, right below the first two: the others go to the sides, below the buttons.
            if (columns == 2 && i >= 2)
            {
                x = i == 2 ? 4 : _view.Width - 4 - width;
                top = Math.Max(top, 73);
            }
            bottom = top + row;
            string name = _content.Enemies[body.Type].Behavior == "captain" ? shared != "" ? shared : _content.Enemies[body.Type].Name
                : body.Miniboss && sim.Area.MinibossNames.Length > 0 ? sim.Area.MinibossNames[body.Nick % sim.Area.MinibossNames.Length] : _content.Enemies[body.Type].Name;
            int from = x + SlotSize + 2, length = width - SlotSize - 3;
            IconSlot("body_" + _content.Enemies[body.Type].Sprite, x, top, Danger);
            Heading(name, from + length / 2, top + 4, Danger);
            Raylib.DrawRectangle(from - 1, top + 18, length + 2, 7, Color.Black);
            Raylib.DrawRectangle(from, top + 19, length, 5, Ui.Panel);
            Raylib.DrawRectangleRec(new Rectangle(from, top + 19, length * Math.Clamp(body.Hp / body.MaxHp, 0, 1), 5), Danger);
        }
        return bottom;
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
        // Experience across the top, then clock, level and bits.
        Raylib.DrawRectangle(0, 0, w, 4, Color.Black);
        Raylib.DrawRectangle(0, 1, (int)(w * (float)p.Xp / sim.XpNeeded(p.Level)), 2, Ui.Bright);
        // Plates under the numbers: the worlds are light.
        // The Fichas of the run, and under them what the next Zip asks.
        string fichas = $"¢{p.Bits}", zip = $"Zip ¢{Offers.ZipPrice(sim)}";
        Plate(2, 6, Math.Max(Math.Max(GameFont.Width($"{_content.Text("level")}{p.Level}"), GameFont.Width(fichas)), GameFont.Width(zip)) + 5, 36);
        _font.Draw($"{_content.Text("level")}{p.Level}", 4, 8, Ui.Bright);
        _font.Draw(fichas, 4, 20, Ui.Token);
        _font.Draw(zip, 4, 31, p.Bits >= Offers.ZipPrice(sim) ? Ui.Token : Ui.Short);
        float left = (sim.Formatting ? sim.FormatStart : sim.RunLength + sim.WaitedForBoss) - sim.Time;
        if (sim.Surviving) Heading(Clock(sim.Time), w / 2, 8, Danger);
        else Heading(Clock(MathF.Abs(left)), w / 2, 8, left < 0 ? Danger : left < 60 ? Ui.Gold : Color.White);
        bool under = sim.Surviving || sim.TravelLeft > 0 || sim.ObjectiveRequired;
        // On a narrow screen the words in the middle go below the plate of level and Fichas.
        bool narrow = w < 260;
        int top = narrow ? 45 : 36;
        if (sim.Surviving) Heading($"{_content.Text("survivalLabel")} {SurvivalSystem.Minutes(sim) + 1}", w / 2, top, Danger);
        else if (sim.TravelLeft > 0) Heading($"{_content.Text("travelTo", _content.Maps[sim.MapIndex + 1].Name)} {MathF.Ceiling(sim.TravelLeft)}", w / 2, top, Ui.Gold);
        else if (sim.ObjectiveRequired)
            Heading($"{_content.Text("objective")} {sim.ObjectiveDone}/{sim.ObjectiveTotal}", w / 2, top, sim.ObjectiveMet ? Ui.Gold : Ui.Bright);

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

        // Right under the clock, where nothing else has the place.
        int y = _debug ? 65 : under ? top + 15 : narrow ? 44 : 25;
        if (sim.Coop) y = Math.Max(y, DrawGroup(sim) + 2);
        y = DrawBosses(sim, y);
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
