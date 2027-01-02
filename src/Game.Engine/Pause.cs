using System.Numerics;
using Game.Core.Net;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The pause: the objective, the thing chosen with all that is said about it, and everything carried, each kind on its own.
public sealed partial class GameApp
{
    /// <summary>One thing carried: its icon, the words under it, and what a touch tells about it.</summary>
    private readonly record struct Carried(string Icon, string Count, string Name, string Kind, string Text, Color Border);

    /// <summary>One kind of thing carried. Slots is how many fit in this run, or 0 when there is no limit, and Shut are the places still to be opened.</summary>
    private sealed record CarriedGroup(string Title, Color Color, List<Carried> Things, int Slots = 0, List<Carried>? Shut = null)
    {
        public int Places => Slots + (Shut?.Count ?? 0);
    }

    private const string ShutIcon = "shut_";

    /// <summary>An icon in its frame, and how far the next one is.</summary>
    private const int CellWidth = 22, CellHeight = 20, CellStep = 26, ChosenSize = 24;
    private static readonly Color PauseLine = new(80, 80, 120, 255);
    private readonly GameFont _smallFont = new();
    private readonly Dictionary<string, int> _pausePages = [];

    // ---- Small letters ---------------------------------------------------------------------------------------------

    /// <summary>The small 3x5 pixel font.</summary>
    private void FitSmall() => _smallFont.Fit(_view.Scale, 0.6f);

    private float SmallLine => GameFont.SmallLineHeight;
    private float SmallWidth(string text) => _smallFont.Measure(text);
    private List<string> SmallWrap(string text, float width) => _smallFont.Wrap(text, width);

    /// <summary>Lines of small text one under the other. Returns where the next one goes.</summary>
    private float Small(IEnumerable<string> lines, float x, float y, Color color)
    {
        foreach (string line in lines) { _smallFont.Draw(line, x, y, color); y += SmallLine; }
        return y;
    }

    // ---- The page --------------------------------------------------------------------------------------------------

    private void DrawPause()
    {
        if (_sim is not { } sim) { _scene = Scene.Title; return; }
        DrawWorld(sim, InCoop ? _coop!.Alpha : 1);
        Sheet s = OpenSheet(sim.Held >= 0 ? _content.Text("pauseCoop", AllHere ? Called(sim.Players[sim.Held]) : sim.Players[sim.Held].Name) : _content.Text("pause"));
        bool wide = _view.Wide;
        // Tall: a row over that of the way back to the game. Everything ends at the edges of the sheet (asked for by Igor).
        int foot = wide ? s.Foot : s.Foot - FootHeight - 4, bottom = foot - 5;
        CarriedGroup[] groups = CarriedBy(sim);
        Carried[] all = [.. groups.SelectMany(g => g.Things), .. groups.SelectMany(g => g.Shut ?? [])];
        if (wide)
        {
            // Three columns: what is told, what is carried, and what it gained. Two on a low screen, where the last goes under the first.
            bool three = s.Width >= 440;
            int first = three ? (s.Width - 24) / 3 : Math.Clamp(s.Width * 2 / 5, 100, 160), x = s.Left + first + 12, w = three ? first : s.Right - x;
            float under = DrawObjective(sim, s.Left, s.Top, first);
            under = DrawChosen(all, s.Left, under, first, beside: false);
            Divide(x - 6, s.Top, bottom - s.Top, upright: true);
            DrawKinds(groups, all, x, s.Top, w, bottom);
            if (three)
            {
                Divide(s.Right - first - 6, s.Top, bottom - s.Top, upright: true);
                DrawGained(sim, s.Right - first, s.Top, first, 1, bottom);
            }
            else DrawGained(sim, s.Left, under, first, 1, bottom);
        }
        else
        {
            float under = DrawObjective(sim, s.Left, s.Top, s.Width);
            under = DrawChosen(all, s.Left, under, s.Width, beside: true);
            // What the hero gained goes last, with the room it needs and at least a line.
            List<(string Text, bool Less)> listed = Gained(sim.Player);
            int cols = FittingColumns(listed, s.Width, 2);
            float lines = MathF.Min(MathF.Ceiling(listed.Count / (float)cols), 8) + 1;
            under = DrawKinds(groups, all, s.Left, under, s.Width, bottom - lines * SmallLine - 2);
            DrawGained(sim, s.Left, under, s.Width, cols, bottom);
        }

        // The foot: one grid, lying down in a single row. The two squares are only where the host can do them.
        bool won = sim.Beaten.Count > 0; // the way out with the win only shows once there is one (asked for by Igor)
        bool turns = _platform.CanTurn, fills = _platform.HasFullscreen;
        int square = 30, squares = (turns ? square + 4 : 0) + (fills ? square + 4 : 0), part = wide ? (s.Width - squares - 8) / 3 : won ? (s.Width - 4) / 2 : 52;
        (int X, int Y, int W) quit = (s.Left, s.Foot, part), options = wide ? (s.Left + part + 4, foot, part) : (s.Left, foot, s.Width - squares);
        int at = options.X + options.W + 4, resume = wide ? at + squares : s.Left + part + 4;
        if (PauseButton(options.X, options.Y, options.W, FootHeight, "options", Ui.Border)) { Play("tap"); OpenOptions(overRun: true); }
        if (turns) { TurnButton(at, foot, square); at += square + 4; }
        if (fills) FullscreenButton(at + square, foot, FootHeight, false, square);
        if (_ui.Button(resume, s.Foot, s.Right - resume, FootHeight, _content.Text("resume"), won ? null : Ui.Gold)) { Play("back"); _scene = Scene.Play; _clock.Reset(); }
        if (PauseButton(quit.X, quit.Y, quit.W, FootHeight, won ? "quitWon" : "quitShort", won ? Ui.Gold : Ui.Border)) LeaveRun(sim);
    }

    /// <summary>Ends the run for who plays here, and shows the numbers. Who already beat a map leaves with the win.</summary>
    private void LeaveRun(Simulation sim)
    {
        int earlier = _missionGold, finished = _profile.Finish(sim, _content);
        (_earned, _runGold) = (earlier + finished, Profile.RunGold(sim, _content));
        Persist();
        (_scene, _ending) = (Scene.Result, "");
        _falling = _feasting = _leaving = false;
        _coopDone = true;
        // Who goes away does not leave the others stopped.
        if (InCoop) { _coop!.Do(new Command(CommandKind.Hold, 0)); _coop!.Leave(); }
        // Only for the numbers here: the others go on with theirs.
        if (sim.Beaten.Count == 0) return;
        sim.Outcome = Outcome.Won;
        Play("win");
    }

    /// <summary>A phone upright and one on its side, with an arrow to the one it turns to (asked for by Igor).</summary>
    private void TurnButton(int x, int y, int w)
    {
        if (_ui.Button(x, y, w, FootHeight, "")) { Play("select"); _platform.Turn(!_view.Wide); }
        float mx = x + w / 2f, my = y + FootHeight / 2f;
        Raylib.DrawRectangleLinesEx(new Rectangle(mx - 10, my - 7, 8, 14), 1, _view.Wide ? Ui.Gold : Ui.Soft);
        Raylib.DrawRectangleLinesEx(new Rectangle(mx - 1, my - 1, 12, 8), 1, _view.Wide ? Ui.Soft : Ui.Gold);
        // Over the phone on its side: the arrow falls on the one that comes.
        float tip = _view.Wide ? mx + 1 : mx + 8;
        Raylib.DrawRectangleRec(new Rectangle(mx + 1, my - 7, 7, 1), Ui.Bright);
        if (_view.Wide) Raylib.DrawTriangle(new(tip - 2, my - 6.5f), new(tip + 1, my - 3.5f), new(tip + 1, my - 9.5f), Ui.Bright);
        else Raylib.DrawTriangle(new(tip - 3, my - 6), new(tip, my - 2.5f), new(tip + 3, my - 6), Ui.Bright);
    }

    /// <summary>A button whose words are small when the usual ones would touch its edges.</summary>
    private bool PauseButton(int x, int y, int w, int h, string text, Color border)
    {
        string label = _content.Text(text);
        if (GameFont.Width(label) <= w - 12) return _ui.Button(x, y, w, h, label, border);
        Ui.Box(x, y, w, h, Ui.Panel, border);
        float line = SmallLine;
        _smallFont.Draw(label, x + (w - SmallWidth(label)) / 2, y + (h - line) / 2, Ui.Bright);
        return _ui.Hit(x, y, w, h, label);
    }

    private float DrawObjective(Simulation sim, float x, float y, float width)
    {
        y = Small([_content.Text("objective")], x, y, Ui.Soft);
        y = Small(SmallWrap(GoalText(sim), width), x, y, Ui.Bright);
        Raylib.DrawRectangleRec(new Rectangle(x, y + 1, width, 0.5f), PauseLine);
        return y + 4;
    }

    /// <summary>The thing touched last: icon, name, kind, and all that there is to say, in as many lines as it takes. Beside: the words go on next to the icon, and not under it.</summary>
    private float DrawChosen(Carried[] all, float x, float y, float width, bool beside)
    {
        if (all.Length == 0) return y;
        Carried chosen = Chosen(all);
        float next = width - ChosenSize - 5, line = y, words = beside ? next : width;
        Ui.Box((int)x, (int)y, ChosenSize, ChosenSize, SlotFill, chosen.Border);
        if (IsShut(chosen)) Cross(x, y, ChosenSize, ChosenSize, Ui.Soft); else Icon(chosen.Icon, (int)x + 1, (int)y + 1, size: ChosenSize - 2);
        line = Small(SmallWrap(chosen.Name, next), x + ChosenSize + 5, line, Ui.Gold);
        line = Small(SmallWrap(chosen.Kind, next), x + ChosenSize + 5, line, IsShut(chosen) ? Ui.Soft : chosen.Border);
        // The longest text of all keeps its room, so that nothing below moves from one touch to the next.
        float Head(Carried a) => (SmallWrap(a.Name, next).Count + SmallWrap(a.Kind, next).Count) * SmallLine;
        if (beside)
        {
            Small(SmallWrap(chosen.Text, words), x + ChosenSize + 5, line, Ui.Bright);
            y += MathF.Max(ChosenSize + 2, all.Max(a => Head(a) + SmallWrap(a.Text, words).Count * SmallLine));
        }
        else
        {
            float head = MathF.Max(ChosenSize + 2, all.Max(Head));
            Small(SmallWrap(chosen.Text, words), x, y + head, Ui.Bright);
            y += head + all.Max(a => SmallWrap(a.Text, words).Count) * SmallLine;
        }
        Raylib.DrawRectangleRec(new Rectangle(x, y + 1, width, 0.5f), PauseLine);
        return y + 4;
    }

    private static bool IsShut(Carried c) => c.Icon.StartsWith(ShutIcon, StringComparison.Ordinal);

    private Carried Chosen(Carried[] all) => all[Math.Max(0, Array.FindIndex(all, a => a.Icon == _pauseIcon))];

    private List<(string Text, bool Less)> Gained(PlayerState p)
    {
        var gained = new List<(string, bool)>();
        foreach (string stat in Stats.All.ToArray())
        {
            // Luck and difficulty are told whole, whatever they came from: a tome, an item, a trade, the shop. Of the others, only what has no place above.
            float value = stat is "luck" or "difficulty" ? p.Stats[stat] : p.Gained[stat];
            string amount = Offers.Format(stat, value);
            if (value == 0 || amount is "0" or "-0") continue;
            // People also take some of an attribute away.
            bool less = value < 0;
            string told = _content.Text("st_" + stat, amount);
            gained.Add((less ? told.TrimStart('+') : told, less));
        }
        return gained;
    }

    private int FittingColumns(List<(string Text, bool Less)> gained, float width, int max)
    {
        if (max <= 1 || gained.Count == 0) return 1;
        float widest = gained.Max(g => SmallWidth(g.Text));
        return Math.Clamp((int)((width + 6) / (widest + 6)), 1, max);
    }

    /// <summary>What the attributes gained in the run, as a list. A touch on it turns the page when it does not fit.</summary>
    private void DrawGained(Simulation sim, float x, float y, float width, int columns, float bottom)
    {
        List<(string Text, bool Less)> gained = Gained(sim.Player);
        string title = _content.Text("groupStatus");
        _smallFont.Draw(title, x, y, new Color(240, 150, 90, 255));
        if (gained.Count == 0)
        {
            _smallFont.Draw(_content.Text("noneYet"), x + SmallWidth(title) + 6, y, Ui.Soft);
            return;
        }
        columns = FittingColumns(gained, width, columns);
        float list = y + SmallLine, step = (width + 6) / columns;
        int each = Math.Max(1, (int)((bottom - list) / SmallLine)) * columns, pages = (gained.Count + each - 1) / each, page = _pausePages.GetValueOrDefault(title) % pages;
        if (pages > 1)
        {
            string turn = $"{page + 1}/{pages} >";
            _smallFont.Draw(turn, x + width - SmallWidth(turn), y, Ui.Gold);
            if (_ui.Hit((int)x, (int)y, (int)width, (int)(bottom - y))) { Play("tap"); _pausePages[title] = page + 1; }
        }
        for (int i = 0; i < each && page * each + i < gained.Count; i++)
        {
            (string text, bool less) = gained[page * each + i];
            _smallFont.Draw(text, x + i % columns * step, list + i / columns * SmallLine, less ? Lost : Ui.Bright);
        }
    }

    // ---- Everything carried ----------------------------------------------------------------------------------------

    private CarriedGroup[] CarriedBy(Simulation sim)
    {
        string level = _content.Text("level"), power = _content.Text("kindPower"), protocol = _content.Text("kindProtocol"), module = _content.Text("kindModule");
        PlayerState p = sim.Player;
        return
        [
            new(_content.Text("file_powers"), Ui.Gold,
                [.. p.Powers.Select(s => new Carried("power_" + s.Def.Id, $"{level} {s.Level}", s.Def.Name, $"{power}, {level} {s.Level}", s.Def.Text, Ui.Gold))], sim.PowerSlots, ShutSlots("slot_power", sim.PowerSlots, _content.Balance.PowerSlots)),
            new(_content.Text("file_protocols"), Ui.Bright,
                [.. p.Protocols.Select(o => new Carried("protocol_" + o.Key.Id, $"{level} {o.Value}", o.Key.Name, $"{protocol}, {level} {o.Value}", PerLevel(o.Key), Ui.Bright))], sim.ProtocolSlots, ShutSlots("slot_protocol", sim.ProtocolSlots, _content.Balance.ProtocolSlots)),
            new(_content.Text("file_modules"), new Color(150, 170, 255, 255),
                [.. p.Modules.GroupBy(m => m.Id).Select(g => (Def: g.First(), Count: g.Count())).Select(m => new Carried("module_" + m.Def.Id, $"x{m.Count}", m.Def.Name,
                        $"{module}, {_content.Text("r" + Offers.RarityOf(m.Def))}", m.Def.Text, RarityColors[Offers.RarityOf(m.Def)])),
                    .. _content.Deals.Where(d => p.Deals.Contains(d.Id)).Select(d => new Carried("deal_" + d.Id, "x1", d.Name, _content.Text("file_deals"), d.Text, Ui.Token))]),
        ];
    }

    /// <summary>The places that are still shut, each with what opens it: panels of the comics for the third, the shop for the fourth (asked for by Igor).</summary>
    private List<Carried> ShutSlots(string shopId, int open, int start)
    {
        var shut = new List<Carried>();
        int mine = SlotsOwned(shopId), panels = Comics.SlotPanels(_content, shopId);
        bool third = _profile.HasThird(_content, shopId);
        for (int number = open + 1; number <= start + 2; number++)
        {
            (string under, string text) =
                number <= mine ? (_content.Text("slotNext"), _content.Text("slotLater"))
                : number == start + 1 && !third ? (_content.Text("slotPanels", panels), _content.Text("slotNeeds", panels).Replace("{1}", $"{Math.Max(0, panels - _profile.TotalPanels)}"))
                : (_content.Text("slotShop"), _content.Text("slotSold", _content.Shop.First(i => i.Id == shopId).Costs[0]));
            shut.Add(new Carried($"{ShutIcon}{shopId}_{number}", under, _content.Text(shopId == "slot_power" ? "slotPower" : "slotProtocol", number), _content.Text("locked"), text, Dim));
        }
        return shut;
    }

    /// <summary>Powers and improvements in all their places, and the modules in the room left. Returns where the next thing goes.</summary>
    private float DrawKinds(CarriedGroup[] groups, Carried[] all, float x, float y, float width, float bottom)
    {
        string chosen = all.Length == 0 ? "" : Chosen(all).Icon;
        float title = SmallLine + 1, row = CellHeight + 1 + SmallLine;
        // Taller places where nothing else needs the room.
        int tall = (int)Math.Clamp((bottom - y - title - row - 4) / 2 - title - SmallLine - 4, 20, 28);
        foreach (CarriedGroup group in groups[..2]) { DrawSlots(group, chosen, (int)x, (int)y, (int)width, tall); y += title + tall + SmallLine + 4; }
        CarriedGroup modules = groups[2];
        if (modules.Things.Count == 0) { DrawGroup(modules, chosen, x, y, width, 1); return y + SmallLine + 3; }
        int columns = (int)((width + CellStep - CellWidth) / CellStep), rows = Math.Clamp((int)((bottom - y - title) / row), 1, (modules.Things.Count + columns - 1) / columns);
        DrawGroup(modules, chosen, x, y, width, rows);
        return y + title + rows * row + 2;
    }

    /// <summary>Every place there can be, from one edge to the other: what is carried, those free, and those shut with a cross.</summary>
    private void DrawSlots(CarriedGroup group, string chosen, int x, int y, int width, int tall)
    {
        int places = Math.Max(1, group.Places);
        string count = _content.Text("slotOf", group.Things.Count).Replace("{1}", $"{places}");
        _smallFont.Draw(group.Title, x, y, group.Color);
        _smallFont.Draw(count, x + width - SmallWidth(count), y, Ui.Soft);
        y += (int)SmallLine + 1;
        int size = Math.Min(24, tall - 2);
        for (int i = 0; i < places; i++)
        {
            (int at, int w) = Part(x, width, i, places, 4);
            Carried? one = i < group.Things.Count ? group.Things[i] : i >= group.Slots ? group.Shut?[i - group.Slots] : null;
            bool shut = one is { } o && IsShut(o), lit = one is { } c && c.Icon == chosen;
            Ui.Box(at, y, w, tall, lit && !shut ? Mix(SlotFill, Ui.Gold, 0.35f) with { A = 255 } : SlotFill with { A = (byte)(shut ? 110 : 235) }, lit && shut ? Ui.Gold : one?.Border ?? Dim);
            if (shut) Cross(at, y, w, tall, lit ? Ui.Gold : Dim);
            else if (one is { } thing) Icon(thing.Icon, at + (w - size) / 2, y + (tall - size) / 2, size: size);
            _smallFont.CenterWithin(one?.Count ?? _content.Text("slotFree"), at + w / 2f, y + tall + 1, w + 2, one is null || shut ? Ui.Soft : Ui.Bright);
            if (one is { } hit && _ui.Hit(at, y, w, tall + 1 + (int)SmallLine)) { Play("tap"); _pauseIcon = hit.Icon; }
        }
    }

    private void DrawGroup(CarriedGroup group, string chosen, float x, float y, float width, int rows)
    {
        _smallFont.Draw(group.Title, x, y, group.Color);
        if (group.Things.Count == 0) { _smallFont.Draw(_content.Text("noneYet"), x + SmallWidth(group.Title) + 6, y, Ui.Soft); return; }
        string count = $"{group.Things.Count}";
        _smallFont.Draw(count, x + width - SmallWidth(count), y, Ui.Soft);
        y += SmallLine + 1;

        // What does not fit goes to further pages, turned by the last cell.
        int columns = Math.Max(1, (int)((width + CellStep - CellWidth) / CellStep)), room = rows * columns;
        bool paged = group.Things.Count > room && room > 1;
        int each = paged ? room - 1 : room, pages = (group.Things.Count + each - 1) / each, page = _pausePages.GetValueOrDefault(group.Title) % pages;
        float row = CellHeight + 1 + SmallLine;
        (int X, int Y) At(int cell) => ((int)x + cell % columns * CellStep, (int)(y + cell / columns * row));
        for (int cell = 0; cell < each && page * each + cell < group.Things.Count; cell++)
        {
            (int ix, int iy) = At(cell);
            int i = page * each + cell;
            Carried one = group.Things[i];
            Ui.Box(ix, iy, CellWidth, CellHeight, one.Icon == chosen ? Ui.Border : SlotFill, one.Border);
            Icon(one.Icon, ix + 2, iy + 1, size: CellHeight - 2);
            _smallFont.Draw(one.Count, ix + (CellWidth - SmallWidth(one.Count)) / 2, iy + CellHeight + 1, Ui.Bright);
            if (_ui.Hit(ix, iy, CellWidth, (int)row)) { Play("tap"); _pauseIcon = one.Icon; }
        }
        if (!paged) return;
        (int lastX, int lastY) = At(room - 1);
        string turn = $"{page + 1}/{pages}";
        Ui.Box(lastX, lastY, CellWidth, CellHeight, SlotFill, Ui.Gold);
        _smallFont.Draw(turn, lastX + (CellWidth - SmallWidth(turn)) / 2, lastY + (CellHeight - SmallLine) / 2, Ui.Gold);
        if (_ui.Hit(lastX, lastY, CellWidth, (int)row)) { Play("tap"); _pausePages[group.Title] = page + 1; }
    }
}
