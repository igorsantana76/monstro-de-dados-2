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

    /// <summary>One kind of thing carried. Slots is how many fit in all, or 0 when there is no limit.</summary>
    private sealed record CarriedGroup(string Title, Color Color, List<Carried> Things, int Slots = 0)
    {
        public int Cells => Math.Max(Things.Count, Slots);
        public string Count => Slots > 0 ? $"{Things.Count}/{Slots}" : $"{Things.Count}";
    }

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
        FitSmall();
        bool wide = _view.Wide;
        int y = wide ? 16 : _view.Height < 360 ? 14 : 30; // a short phone needs the room
        Ui.Box(8, y - 8, _view.Width - 16, _view.Height - y - 6, Ui.Panel, Ui.Border);
        _font.Center(sim.Held >= 0 ? _content.Text("pauseCoop", AllHere ? Called(sim.Players[sim.Held]) : sim.Players[sim.Held].Name) : _content.Text("pause"), _view.Width / 2, y - 3, Ui.Gold);

        // Tall: two small buttons over the way back to the game. Wide: a row of three.
        int bottom = _view.Height - (wide ? 20 + FootHeight : 74), third = (_view.Width - 40) / 3, half = (_view.Width - 36) / 2;
        CarriedGroup[] groups = CarriedBy(sim);
        Carried[] all = [.. groups.SelectMany(g => g.Things)];
        float room = _view.Width - 32, top = y + 11;
        if (wide)
        {
            float left = Math.Clamp(room * 0.31f, 100, 150), x = 16 + left + 12;
            float under = DrawObjective(sim, 16, top, left);
            under = DrawChosen(all, 16, under, left);
            DrawGained(sim, 16, under, left, 1, bottom - 3);
            Raylib.DrawRectangleRec(new Rectangle(16 + left + 5.5f, top, 0.5f, bottom - 4 - top), PauseLine);
            DrawKinds(groups, all, x, top, _view.Width - 16 - x, bottom - 3, beside: true);
        }
        else
        {
            float under = DrawObjective(sim, 12, top, room + 8);
            under = DrawChosen(all, 12, under, room + 8);
            // What the hero gained goes last, with the room it needs and at least a line.
            List<(string Text, bool Less)> listed = Gained(sim.Player);
            int cols = FittingColumns(listed, room + 8, 2);
            float last = bottom - (Bare ? 29 : 3), lines = MathF.Min(MathF.Ceiling(listed.Count / (float)cols), 8) + 1;
            under = DrawKinds(groups, all, 12, under, room + 8, last - lines * SmallLine - 2, beside: false);
            DrawGained(sim, 12, under, room + 8, cols, last);
        }
        // With one hand, what the run hides to stay clear of buttons.
        if (Bare) FullscreenButton(_view.Width - 16, bottom - 27, 24, true);

        (int X, int Y, int W) Place(int i) => wide ? (16 + i * (third + 4), bottom, third) : i == 1 ? (16, bottom + 28, _view.Width - 32) : i == 0 ? (16, bottom, half) : (20 + half, bottom, half);
        (int X, int Y, int W) options = Place(0), resume = Place(wide ? 2 : 1), quit = Place(wide ? 1 : 2);
        if (PauseButton(options.X, options.Y, options.W, FootHeight, "options", Ui.Border)) { Play("tap"); OpenOptions(overRun: true); }
        if (_ui.Button(resume.X, resume.Y, resume.W, wide ? FootHeight : 28, _content.Text("resume"), Ui.Gold)) { Play("back"); _scene = Scene.Play; _clock.Reset(); }
        if (PauseButton(quit.X, quit.Y, quit.W, FootHeight, "quit", Ui.Border))
        {
            int earlier = _missionGold, finished = _profile.Finish(sim, _content);
            (_earned, _runGold) = (earlier + finished, Profile.RunGold(sim, _content));
            Persist();
            (_scene, _ending) = (Scene.Result, "");
            _coopDone = true;
            // Who goes away does not leave the others stopped.
            if (InCoop) { _coop!.Do(new Command(CommandKind.Hold, 0)); _coop!.Leave(); }
        }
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

    /// <summary>The thing touched last: icon, name, kind, and all that there is to say, in as many lines as it takes.</summary>
    private float DrawChosen(Carried[] all, float x, float y, float width)
    {
        if (all.Length == 0) return y;
        Carried chosen = Chosen(all);
        float beside = width - ChosenSize - 5, line = y;
        Ui.Box((int)x, (int)y, ChosenSize, ChosenSize, SlotFill, chosen.Border);
        Icon(chosen.Icon, (int)x + 1, (int)y + 1, size: ChosenSize - 2);
        line = Small(SmallWrap(chosen.Name, beside), x + ChosenSize + 5, line, Ui.Gold);
        Small(SmallWrap(chosen.Kind, beside), x + ChosenSize + 5, line, chosen.Border);
        // The longest text of all keeps its room, so that nothing below moves from one touch to the next.
        float head = MathF.Max(ChosenSize + 2, all.Max(a => SmallWrap(a.Name, beside).Count + SmallWrap(a.Kind, beside).Count) * SmallLine);
        Small(SmallWrap(chosen.Text, width), x, y + head, Ui.Bright);
        y += head + all.Max(a => SmallWrap(a.Text, width).Count) * SmallLine;
        Raylib.DrawRectangleRec(new Rectangle(x, y + 1, width, 0.5f), PauseLine);
        return y + 4;
    }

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
                [.. p.Powers.Select(s => new Carried("power_" + s.Def.Id, $"{level} {s.Level}", s.Def.Name, $"{power}, {level} {s.Level}", s.Def.Text, Ui.Gold))], sim.PowerSlots),
            new(_content.Text("file_protocols"), Ui.Bright,
                [.. p.Protocols.Select(o => new Carried("protocol_" + o.Key.Id, $"{level} {o.Value}", o.Key.Name, $"{protocol}, {level} {o.Value}", PerLevel(o.Key), Ui.Bright))], sim.ProtocolSlots),
            new(_content.Text("file_modules"), new Color(150, 170, 255, 255),
                [.. p.Modules.GroupBy(m => m.Id).Select(g => (Def: g.First(), Count: g.Count())).Select(m => new Carried("module_" + m.Def.Id, $"x{m.Count}", m.Def.Name,
                        $"{module}, {_content.Text("r" + Offers.RarityOf(m.Def))}", m.Def.Text, RarityColors[Offers.RarityOf(m.Def)])),
                    .. _content.Deals.Where(d => p.Deals.Contains(d.Id)).Select(d => new Carried("deal_" + d.Id, "x1", d.Name, _content.Text("file_deals"), d.Text, Ui.Token))]),
        ];
    }

    /// <summary>Powers and protocols, beside each other where there is width, and the modules in the room left. Returns where the next thing goes.</summary>
    private float DrawKinds(CarriedGroup[] groups, Carried[] all, float x, float y, float width, float bottom, bool beside)
    {
        string chosen = all.Length == 0 ? "" : Chosen(all).Icon;
        float half = (width - 12) / 2, row = CellHeight + 1 + SmallLine, title = SmallLine + 1;
        float Slots(int n) => n * CellStep - (CellStep - CellWidth);
        if (beside && half >= Slots(Math.Max(groups[0].Cells, groups[1].Cells)))
        {
            DrawGroup(groups[0], chosen, x, y, half, 1);
            DrawGroup(groups[1], chosen, x + half + 12, y, half, 1);
            y += title + row + 2;
        }
        else
            foreach (CarriedGroup group in groups[..2]) { DrawGroup(group, chosen, x, y, width, 1); y += title + row + (_view.Height < 380 ? 1 : 4); }
        if (groups[2].Cells == 0) { DrawGroup(groups[2], chosen, x, y, width, 1); return y + SmallLine + 3; }
        int columns = (int)((width + CellStep - CellWidth) / CellStep), rows = Math.Clamp((int)((bottom - y - title) / row), 1, (groups[2].Cells + columns - 1) / columns);
        DrawGroup(groups[2], chosen, x, y, width, rows);
        return y + title + rows * row + 2;
    }

    private void DrawGroup(CarriedGroup group, string chosen, float x, float y, float width, int rows)
    {
        _smallFont.Draw(group.Title, x, y, group.Color);
        if (group.Cells == 0) { _smallFont.Draw(_content.Text("noneYet"), x + SmallWidth(group.Title) + 6, y, Ui.Soft); return; }
        _smallFont.Draw(group.Count, x + width - SmallWidth(group.Count), y, Ui.Soft);
        y += SmallLine + 1;

        // What does not fit goes to further pages, turned by the last cell.
        int columns = Math.Max(1, (int)((width + CellStep - CellWidth) / CellStep)), room = rows * columns;
        bool paged = group.Cells > room && room > 1;
        int each = paged ? room - 1 : room, pages = (group.Cells + each - 1) / each, page = _pausePages.GetValueOrDefault(group.Title) % pages;
        float row = CellHeight + 1 + SmallLine;
        (int X, int Y) At(int cell) => ((int)x + cell % columns * CellStep, (int)(y + cell / columns * row));
        for (int cell = 0; cell < each && page * each + cell < group.Cells; cell++)
        {
            (int ix, int iy) = At(cell);
            int i = page * each + cell;
            if (i >= group.Things.Count) { Ui.Box(ix, iy, CellWidth, CellHeight, SlotFill, Dim); continue; } // an empty slot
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
