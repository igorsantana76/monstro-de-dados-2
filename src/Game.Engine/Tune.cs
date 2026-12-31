using System.Globalization;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The in-game editor of every value in content/, and the test shortcuts.
public sealed partial class GameApp
{
    private ContentStore _files = null!;
    private string? _tuneFile, _tuneGroup;
    private int _page, _speed = 1;
    private Scene _tuneBack = Scene.Title;
    private List<Setting>? _settings;
    private string _tuneError = "";
    private double _resetAsked = -9; // when a button that throws changes away was touched for the first time
    private double _nextCheck;
    private DateTime _filesStamp;

    private string ContentDirectory => _platform.ContentDirectory ?? "content";

    private void OpenContent()
    {
        string directory = _platform.FilesDirectory is { } root ? Path.Combine(root, "content") : ContentDirectory;
        _files = new ContentStore(file => File.ReadAllText(Path.Combine(directory, file)),
            _platform.ContentDirectory is { } writable ? (file, text) => File.WriteAllText(Path.Combine(writable, file), text) : null);
        if (_platform.DevTools) _files.Import(_platform.Changes?.Load());
        try { _content = _files.Load(); }
        catch (InvalidDataException error) when (_files.ChangeCount > 0)
        {
            // Saved changes that no longer fit the files must not keep the game from opening.
            _files.ResetAll();
            _tuneError = error.Message;
            _content = _files.Load();
        }
        _filesStamp = FilesStamp();
    }

    /// <summary>Puts new content to use, including in the run being played.</summary>
    private void ApplyContent(Content content)
    {
        CancelTrial(); // it plays by the old files, and the run behind it must get the new ones
        _content = content;
        LoadModels();
        // A co-op run keeps the rules it started with, the same on every phone.
        if (!InCoop) _sim?.Reload(content);
        ResetAllReveals();
        _settings = null;
        _found = null;
        _monster = Math.Min(_monster, content.Monsters.Length - 1);
    }

    private DateTime FilesStamp() => _platform.ContentDirectory is { } directory
        ? Core.Content.Files.Max(f => File.GetLastWriteTimeUtc(Path.Combine(directory, f)))
        : default;

    /// <summary>On a PC in development, a saved file shows up in the running game within half a second.</summary>
    private void WatchFiles()
    {
        if (_platform.ContentDirectory is null || _now < _nextCheck) return;
        _nextCheck = _now + 0.5;
        try
        {
            DateTime stamp = FilesStamp();
            if (stamp == _filesStamp) return;
            _filesStamp = stamp;
            ApplyContent(_files.Load());
            _tuneError = "";
            Say(_content.Text("reloaded"));
        }
        catch (Exception error) when (error is InvalidDataException or IOException or KeyNotFoundException or InvalidOperationException)
        {
            _tuneError = error.Message;
            Say(error.Message);
        }
    }

    private void Say(string message)
    {
        _message = message;
        _messageUntil = _now + 4;
    }

    private void Change(string file, string path, string literal)
    {
        try
        {
            ApplyContent(_files.Set(file, path, literal));
            _tuneError = "";
            _platform.Changes?.Save(_files.Export());
        }
        catch (Exception error) when (error is InvalidDataException or IOException or InvalidOperationException or KeyNotFoundException)
        {
            _tuneError = error.Message;
        }
        _filesStamp = FilesStamp();
    }

    private void OpenTune(Scene from)
    {
        _tuneBack = from;
        _scene = Scene.Tune;
        _tuneFile = _tuneGroup = null;
        _page = 0;
        _settings = null;
        _query = "";
        _typing = false;
    }

    private static string FileName(string file) => file[..^".json".Length];

    private List<Setting> Entries() => _settings ??= Settings.Parse(_files.Text(_tuneFile!));

    private void DrawTune()
    {
        Backdrop();
        int w = _view.Width, h = _view.Height;
        DrawTuneTop();
        int top = 28;
        if (_tuneError.Length > 0)
        {
            foreach (string line in GameFont.Wrap(_content.Text("badValue") + " " + _tuneError, w - 8).Take(3))
            {
                _font.Draw(line, 4, top, Color.Red);
                top += 10;
            }
        }
        int bottom = h - 30;
        // On a PC in development the values are written into the files, and there git brings them back.
        if (_platform.ContentDirectory is null && !Searching)
        {
            // The sets of changes are beside the button of the defaults, or below it on a phone.
            bool list = _tuneFile is null, side = list && _view.Wide;
            DrawReset(top, side ? w / 2 - 6 : w - 8);
            if (list && _ui.Button(side ? w / 2 + 2 : 4, side ? top : top + 18, side ? w / 2 - 6 : w - 8, 16, _content.Text("sets"), Ui.Bright)) { OpenSets(); return; }
            top += list && !side ? 36 : 19;
        }

        if (Searching && _query != "" && Found().Count == 0)
        {
            var lines = GameFont.Wrap(_content.Text("searchNone"), w - 16);
            Plate(4, top, w - 8, lines.Count * 10 + 8);
            for (int i = 0; i < lines.Count; i++) _font.Draw(lines[i], 8, top + 4 + i * 10, Ui.Soft);
        }
        else if (Searching) DrawValues(Found(), top, bottom);
        else if (_tuneFile is null) DrawFileList(top, bottom);
        else if (_tuneGroup is null && Entries().Any(s => s.Group != "")) DrawGroupList(top, bottom);
        else DrawValues(_found ??= OpenRows(), top, bottom);

        if (_scene != Scene.Tune) return;
        if (_ui.Button(4, h - 26, 52, 22, _content.Text("back")))
        {
            _page = 0;
            _tuneError = "";
            _resetAsked = -9;
            _found = null;
            if (Searching) Search("");
            else if (_tuneGroup is not null) _tuneGroup = null;
            else if (_tuneFile is not null) { _tuneFile = null; _settings = null; }
            else _scene = _tuneBack;
        }
        bool inRun = _sim is { Outcome: Outcome.Running } && _tuneBack == Scene.Tools;
        if (_ui.Button(w - 74, h - 26, 70, 22, _content.Text(inRun ? "resume" : "play"), Ui.Gold))
        {
            Play(inRun ? "back" : "start");
            if (inRun) { _scene = Scene.Play; _clock.Reset(); }
            else StartRun();
        }
    }

    /// <summary>Everything back to the defaults, or only the section that is open. It asks once more, because there is no way back.</summary>
    private void DrawReset(int y, int width)
    {
        int changes = _tuneFile is null ? _files.ChangeCount : _files.ChangesIn(_tuneFile, _tuneGroup);
        if (changes == 0)
        {
            Plate(4, y, width, 16);
            _font.Center(_content.Text("allDefault"), 4 + width / 2, y + 4, Ui.Soft);
            return;
        }
        bool sure = _now - _resetAsked < 4;
        string label = _content.Text(sure ? "resetSure" : _tuneFile is null ? "resetAll" : "resetSection");
        if (!_ui.Button(4, y, width, 16, sure ? label : $"{label} ({changes})", sure ? Color.Red : Ui.Gold)) return;
        if (!sure) { _resetAsked = _now; return; }
        _resetAsked = -9;
        Play("back");
        try
        {
            if (_tuneFile is null) _files.ResetAll();
            ApplyContent(_tuneFile is null ? _files.Load() : _files.ResetSection(_tuneFile, _tuneGroup));
            _tuneError = "";
        }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException or KeyNotFoundException) { _tuneError = error.Message; }
        _platform.Changes?.Save(_files.Export());
    }

    private string GroupName(string group) => GroupName(Entries(), group);

    private string GroupName(List<Setting> all, string group)
    {
        Setting? name = all.FirstOrDefault(s => s.Path == group + ".name");
        if (name is not null) return Settings.Unquote(name.Value);
        // Attack patterns and ults are addressed by someone else's id.
        return _content.Enemies.FirstOrDefault(e => e.Id == group)?.Name ?? group;
    }

    /// <summary>Lays items of different heights into columns and pages, and returns the ones on the current page.</summary>
    private List<(T Item, int X, int Y)> Paged<T>(IReadOnlyList<T> items, Func<T, int> height, int top, int bottom)
    {
        var pages = new List<List<(T, int, int)>> { new() };
        int y = top, column = 0;
        foreach (T item in items)
        {
            int size = height(item);
            if (y + size > bottom - (Workshop ? 24 : 0) && y > top)
            {
                y = top;
                if (++column == Columns) { pages.Add([]); column = 0; }
            }
            pages[^1].Add((item, ColumnX(column), y));
            y += size + 3;
        }
        _page = Math.Clamp(_page, 0, pages.Count - 1);
        if (!Workshop) _page = FootPages(_page, pages.Count);
        else if (pages.Count > 1)
        {
            int mid = _view.Width / 2, at = bottom - 20;
            if (_ui.Button(4, at, 46, 20, "<<")) _page = (_page + pages.Count - 1) % pages.Count;
            _font.Center($"{_page + 1}/{pages.Count}", mid, at + 5, Ui.Bright);
            if (_ui.Button(_view.Width - 50, at, 46, 20, ">>")) _page = (_page + 1) % pages.Count;
        }
        return pages[_page];
    }

    private void DrawFileList(int top, int bottom)
    {
        int across = _view.Wide ? 4 : 2, each = (_view.Width - 4 * (across + 1)) / across, i = 0;
        // A short phone gets lower rows, to leave room for the buttons below.
        int rows = (Core.Content.Files.Length + across - 1) / across, pitch = Math.Min(22, (bottom - top) / rows);
        foreach (string file in Core.Content.Files)
        {
            int x = 4 + i % across * (each + 4), y = top + i / across * pitch;
            if (_ui.Button(x, y, each, pitch - 1, _content.Text("file_" + FileName(file))))
            {
                Play("tap");
                _resetAsked = -9;
                _tuneFile = file;
                _settings = null;
                _found = null;
                _page = 0;
            }
            i++;
        }
        int below = top + rows * pitch + 2;
        if (_platform.ContentDirectory is null || _view.Wide) return;
        foreach (string line in GameFont.Wrap(_content.Text("writesFiles"), _view.Width - 8))
        {
            _font.Draw(line, 4, below, Ui.Soft);
            below += 10;
        }
    }

    private void DrawGroupList(int top, int bottom)
    {
        var groups = Entries().Select(s => s.Group).Where(g => g != "").Distinct().ToList();
        foreach ((string group, int x, int y) in Paged(groups, _ => 22, top, bottom))
        {
            bool changed = Entries().Any(s => s.Group == group && _files.Changed(_tuneFile!, s.Path));
            if (_ui.Button(x, y, ColumnWidth, 22, GroupName(group), changed ? Ui.Gold : null))
            {
                Play("tap");
                _resetAsked = -9;
                _tuneGroup = group;
                _found = null;
                _page = 0;
                return;
            }
        }
    }

    /// <param name="Where">The file and entry it is in, shown among the results of a search.</param>
    private sealed record Row(string File, string Where, Setting Setting, List<string> Comment, List<string> Text, string[]? Choices, int Height);

    private string[]? Choices(string file, Setting s)
    {
        string key = s.Key[(s.Key.LastIndexOf('.') + 1)..];
        IEnumerable<string>? values = key switch
        {
            "stat" when file == "protocols.json" => [.. Stats.All.ToArray(), "random"],
            "stat" or "passiveStat" => Stats.All.ToArray(),
            "stat2" => [.. new[] { "" }, .. Stats.All.ToArray()],
            "behavior" when file == "powers.json" => Core.Content.Behaviors,
            "behavior" => Core.Content.EnemyBehaviors,
            "power" => _content.Powers.Select(p => p.Id),
            "type" => Core.Content.MissionTypes,
            "miniboss" or "summon" or "boss1" or "boss2" when file != "difficulties.json" => _content.Enemies.Select(e => e.Id),
            _ when s.Key.StartsWith("enemies.", StringComparison.Ordinal) => _content.Enemies.Select(e => e.Id),
            _ when file == "waves.json" && s.Key.StartsWith("horde.", StringComparison.Ordinal) => _content.Enemies.Where(e => !e.IsBig).Select(e => e.Id),
            _ when s.Key.StartsWith("captains", StringComparison.Ordinal) && s.Key.Contains('.') || s.Key.StartsWith("weak.", StringComparison.Ordinal) => _content.Enemies.Where(e => e.Behavior == "captain").Select(e => e.Id),
            "shape" => Core.Content.WaveShapes,
            _ when s.Key.StartsWith("elements.", StringComparison.Ordinal) => Core.Content.ElementNames,
            _ when s.Key.StartsWith("attacks.", StringComparison.Ordinal) => Core.Content.BossAttacks,
            "objective" when file == "maps.json" => Core.Content.Objectives,
            "entrance" => Core.Content.Entrances,
            "kind" => Core.Content.UltKinds,
            "unlock" => _content.Missions.Select(m => m.Id).Prepend(""),
            _ => null,
        };
        return values?.Select(v => v == "" && key == "stat2" ? "null" : Settings.Quote(v)).ToArray();
    }

    private Row Layout(string file, string where, Setting s)
    {
        int width = ColumnWidth - 8;
        string[]? choices = Choices(file, s);
        var comment = GameFont.Wrap(s.Comment.Replace('—', '-'), width);
        // A free text is shown whole above its edit button.
        var text = s.Kind == SettingKind.Text && choices is null ? GameFont.Wrap(Settings.Unquote(s.Value), width) : [];
        return new Row(file, where, s, comment, text, choices, (where == "" ? 17 : 28) + comment.Count * 10 + text.Count * 10 + 24);
    }

    private static bool Editable(string file, Setting s) => s.Key is not ("id" or "sprite") && !(file == "statue.json" && s.Key == "stat");

    /// <summary>The values of the open file, or of the open entry of its list.</summary>
    private List<Row> OpenRows()
    {
        _rowWidth = ColumnWidth;
        return [.. Entries().Where(s => (_tuneGroup is null || s.Group == _tuneGroup) && Editable(_tuneFile!, s)).Select(s => Layout(_tuneFile!, "", s))];
    }

    private void DrawValues(List<Row> rows, int top, int bottom)
    {
        foreach ((Row row, int left, int y) in Paged(rows, r => r.Height, top, bottom))
        {
            Setting s = row.Setting;
            string file = row.File;
            bool changed = _files.Changed(file, s.Path);
            int w = ColumnWidth, right = left + w;
            Ui.Box(left, y, w, row.Height, Ui.Panel, changed ? Ui.Gold : Ui.Border);
            string label = GameFont.Width(s.Key) > w - (changed ? 62 : 8) ? s.Key[(s.Key.LastIndexOf('.') + 1)..] : s.Key;
            _font.Draw(label, left + 4, y + 4, Ui.Bright);
            if (changed && _ui.Button(right - 58, y + 2, 56, 14, _content.Text("undo"), Ui.Gold))
            {
                ApplyContent(_files.Reset(file, s.Path));
                _platform.Changes?.Save(_files.Export());
                return;
            }
            int line = y + 15;
            if (row.Where != "") { _font.Draw(GameFont.Clip(row.Where, w - 8), left + 4, line + 1, Ui.Gold); line += 11; }
            foreach (string t in row.Comment) { _font.Draw(t, left + 4, line, Ui.Soft); line += 10; }
            foreach (string t in row.Text) { _font.Draw(t, left + 4, line, Color.White); line += 10; }
            int at = line + 2;
            if (row.Choices is { } choices)
            {
                int index = Array.IndexOf(choices, s.Value);
                string shown = s.Value == "null" ? "-" : Settings.Unquote(s.Value);
                _font.Center(shown, left + w / 2, at + 5, Color.White);
                if (_ui.Button(left + 4, at, 30, 20, "<")) { Change(file, s.Path, choices[(index + choices.Length - 1) % choices.Length]); return; }
                if (_ui.Button(right - 34, at, 30, 20, ">")) { Change(file, s.Path, choices[(index + 1) % choices.Length]); return; }
            }
            else if (s.Kind == SettingKind.Number)
            {
                double value = double.Parse(s.Value, CultureInfo.InvariantCulture);
                int side = 28;
                if (_ui.Button(left + 3, at, side, 20, "/2")) { Nudge(file, s, value / 2, -1); return; }
                if (_ui.Button(left + 4 + side, at, side, 20, "-")) { Nudge(file, s, value - Step(value), -1); return; }
                if (_ui.Button(right - 4 - 2 * side, at, side, 20, "+")) { Nudge(file, s, value + Step(value), 1); return; }
                if (_ui.Button(right - 3 - side, at, side, 20, "x2")) { Nudge(file, s, value == 0 ? 1 : value * 2, 1); return; }
                int middle = 6 + 2 * side;
                if (_ui.Button(left + middle, at, w - 2 * middle, 20, s.Value) && _platform.HasText)
                    _platform.Ask(s.Key, s.Value, typed =>
                    {
                        if (double.TryParse(typed.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n))
                            Change(file, s.Path, n.ToString("0.#####", CultureInfo.InvariantCulture));
                    });
            }
            else if (_platform.HasText)
            {
                if (_ui.Button(left + 4, at, w - 8, 20, _content.Text("edit")))
                    _platform.Ask(s.Key, Settings.Unquote(s.Value), typed => Change(file, s.Path, Settings.Quote(typed)));
            }
            else _font.Draw(_content.Text("editInFile"), left + 4, at + 5, Ui.Soft);
        }
    }

    private static double Step(double value) => Math.Abs(value) switch
    {
        >= 200 => 10,
        >= 50 => 5,
        >= 10 => 1,
        >= 1 => 0.1,
        >= 0.1 => 0.05,
        >= 0.02 => 0.005,
        > 0 => 0.001,
        _ => 0.05,
    };

    private void Nudge(string file, Setting s, double wanted, int direction)
    {
        Play("select", direction * 2);
        Change(file, s.Path, Math.Round(wanted, 4).ToString("0.####", CultureInfo.InvariantCulture));
        // Whole-number fields refuse fractions: move to the next whole number instead.
        if (_tuneError.Length == 0 || wanted == Math.Floor(wanted)) return;
        double value = double.Parse(s.Value, CultureInfo.InvariantCulture);
        double whole = Math.Round(wanted);
        if (whole == value) whole = value + direction;
        Change(file, s.Path, whole.ToString("0", CultureInfo.InvariantCulture));
    }

    private void DrawTools()
    {
        if (_sim is not { } sim) { _scene = Scene.Title; return; }
        DrawWorld(sim, 1);
        int across = _view.Wide ? 3 : 2, each = (_view.Width - 20 - 4 * (across - 1)) / across, top = Math.Max(30, _view.Height - (_view.Wide ? 172 : 262));
        Ui.Box(4, top - 22, _view.Width - 8, _view.Height - top + 18, Ui.Panel, Ui.Gold);
        _font.Center(_content.Text("tools"), _view.Width / 2, top - 16, Ui.Gold);
        int i = 0;
        bool Tool(string label, bool on = false)
        {
            int x = 10 + i % across * (each + 4), y = top + i / across * 28;
            i++;
            return _ui.Button(x, y, each, 25, label, on ? Ui.Gold : null);
        }
        void Back() { _scene = Scene.Play; _clock.Reset(); }

        if (Tool(_content.Text("cheatLevel"))) { sim.CheatLevelUp(); Back(); }
        if (Tool(_content.Text("cheatBits"))) { sim.CheatBits(100); Back(); }
        if (Tool(_content.Text("cheatBoss"))) { sim.CheatBoss(now: false); Back(); }
        if (Tool(_content.Text("cheatWin"))) { sim.CheatWin(); Back(); }
        if (Tool(_content.Text("cheatTime"))) { sim.CheatSkipTime(60); Back(); }
        if (Tool(_content.Text("cheatKill"))) { sim.CheatKillAll(); Back(); }
        if (Tool(_content.Text("immortal"), sim.Immortal)) sim.Immortal = !sim.Immortal;
        int[] speeds = _content.Tools.Speeds;
        int speedAt = Math.Max(0, Array.IndexOf(speeds, _speed));
        _speed = speeds[speedAt];
        if (Tool($"{_content.Text("speed")} x{_speed}", _speed > 1)) _speed = speeds[(speedAt + 1) % speeds.Length];
        if (Tool(_content.Text("cheatSkip", _content.Tools.SkipMinutes))) { StartSkip(); return; }
        if (Tool(_content.Text("showHitbox"), _showBodies)) _showBodies = !_showBodies;
        if (Tool(_content.Text("tune"), true)) OpenTune(Scene.Tools);
        if (Tool(_content.Text("restart"))) StartRun();
        if (Tool(_content.Text("cheatUlt"))) { sim.CheatUlt(); Back(); }
        if (Tool(_content.Text("cheatGoal"))) { sim.CheatObjective(); Back(); }
        if (Tool(_content.Text("cheatEvent"))) { sim.CheatEvent(); Back(); }
        if (Tool(_content.Text("cheatWave"))) { sim.CheatWave(); Back(); }
        if (Tool(_content.Text("cheatChest"))) { sim.CheatChest(); Back(); }
        if (Tool(_content.Text("resume"), true)) Back();
    }
}
