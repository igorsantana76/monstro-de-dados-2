using System.Text;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// Finding a value among all the files, and keeping several sets of changes to compare.
public sealed partial class GameApp
{
    private string _query = "";
    private bool _typing; // on a PC with no page around the game, the search is typed right into its box
    private List<Row>? _found; // the rows on the screen; thrown away when the content or what is open changes
    private int _rowWidth;
    private string? _setsBefore; // what the last loaded set replaced, so it can be undone
    private int _removing = -1;
    private string _setsNote = "";

    private bool Searching => _query != "" || _typing;

    /// <summary>The search in the top left corner, and the name of what is open beside it.</summary>
    private void DrawTuneTop()
    {
        if (_rowWidth != ColumnWidth) _found = null; // the window turned
        int w = _view.Width;
        const int side = 50;
        if (_typing) TypeSearch();
        if (Searching)
        {
            string cursor = _typing && _now % 1 < 0.5 ? "_" : "";
            // The end of a long search is what is being typed.
            int room = (w - 38) / GameFont.Advance - 7;
            string shown = _query.Length > room ? _query[^room..] : _query;
            if (_ui.Button(2, 2, w - 28, 22, $"{shown}{cursor} ({Found().Count})", Ui.Gold)) AskSearch();
            if (_ui.Button(w - 24, 2, 22, 22, "X")) { Play("back"); Search(""); }
            return;
        }
        if (_ui.Button(2, 2, side, 22, _content.Text("search"), Ui.Bright)) AskSearch();
        Ui.Box(side + 4, 2, w - side - 6, 22, Ui.Panel, Ui.Gold);
        string title = _tuneFile is null ? _content.Text("tune") : _tuneGroup is not null ? GroupName(_tuneGroup) : _content.Text("file_" + FileName(_tuneFile));
        _font.Center(GameFont.Clip(title, w - side - 14), side + 4 + (w - side - 6) / 2, 8, Ui.Gold);
    }

    private void AskSearch()
    {
        Play("tap");
        if (_platform.HasText) _platform.Ask(_content.Text("searchHint"), _query, Search);
        else _typing = true;
    }

    private void TypeSearch()
    {
        string text = _query;
        for (int c = Raylib.GetCharPressed(); c != 0; c = Raylib.GetCharPressed()) if (c is >= 32 and < 256) text += (char)c;
        if ((Raylib.IsKeyPressed(KeyboardKey.Backspace) || Raylib.IsKeyPressedRepeat(KeyboardKey.Backspace)) && text != "") text = text[..^1];
        bool end = Raylib.IsKeyPressed(KeyboardKey.Enter);
        if (text != _query) Search(text, trim: false);
        _typing = !end;
    }

    private void Search(string text) => Search(text, trim: true);

    private void Search(string text, bool trim)
    {
        _query = trim ? text.Trim() : text;
        _typing = false;
        _found = null;
        _page = 0;
        _resetAsked = -9;
    }

    /// <summary>Small letters without accents, so that "dano magico" finds "Dano mágico".</summary>
    private static string Plain(string text)
    {
        const string marked = "áàâãäéèêëíìîïóòôõöúùûüçñ", plain = "aaaaaeeeeiiiiooooouuuucn";
        var result = new StringBuilder(text.ToLowerInvariant());
        for (int i = 0; i < marked.Length; i++) result.Replace(marked[i], plain[i]);
        return result.ToString();
    }

    /// <summary>Every value whose place, name, description or text has all the words. Those with a word in the name come first.</summary>
    private List<Row> Found()
    {
        if (_found is { } known) return known;
        string[] words = Plain(_query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var first = new List<Row>();
        var others = new List<Row>();
        _rowWidth = ColumnWidth;
        if (words.Length > 0)
            foreach (string file in Core.Content.Files)
            {
                List<Setting> all = Settings.Parse(_files.Text(file));
                string fileName = _content.Text("file_" + FileName(file));
                var places = new Dictionary<string, string>();
                foreach (Setting s in all)
                {
                    if (!Editable(file, s)) continue;
                    if (!places.TryGetValue(s.Group, out string? where)) places[s.Group] = where = s.Group == "" ? fileName : $"{fileName} > {GroupName(all, s.Group)}";
                    string name = Plain($"{where} {s.Group} {s.Key}"), whole = Plain($"{name} {s.Comment} {(s.Kind == SettingKind.Text ? s.Value : "")}");
                    if (words.All(w => whole.Contains(w, StringComparison.Ordinal)))
                        (words.All(w => name.Contains(w, StringComparison.Ordinal)) ? first : others).Add(Layout(file, where, s));
                }
            }
        first.AddRange(others);
        return _found = first;
    }

    private void OpenSets()
    {
        Play("tap");
        _scene = Scene.Sets;
        _page = 0;
        _removing = -1;
        _setsNote = "";
    }

    private void DrawSets()
    {
        Backdrop();
        int w = _view.Width, h = _view.Height, across = _view.Wide ? 3 : 2, each = (w - 8 - 4 * (across - 1)) / across, next = 0;
        Ui.Box(2, 2, w - 4, 22, Ui.Panel, Ui.Gold);
        _font.Center(_content.Text("sets"), w / 2, 8, Ui.Gold);
        string now = _files.Export();
        int top = 28;
        bool Choice(string id, Color? border = null)
        {
            int i = next++;
            bool hit = _ui.Button(4 + i % across * (each + 4), top + i / across * 21, each, 19, _content.Text(id), border);
            if (hit) Play("tap");
            return hit;
        }
        if (Choice("setKeep", Ui.Gold))
        {
            string name = _content.Text("setNew") + " " + (_profile.TuneSets.Count + 1);
            if (_platform.HasText) _platform.Ask(_content.Text("setName"), name, Keep);
            else Keep(name);
        }
        if (_platform.HasFiles && Choice("jsonFile")) _platform.SaveFile("data-leak-ajustes.json", _files.ExportJson(everything: true));
        if (_platform.HasClipboard)
        {
            if (Choice("jsonCopy")) Copy("jsonHint", true);
            if (Choice("jsonChanges")) Copy("jsonChangesHint", false);
            if (Choice("jsonPaste"))
            {
                if (_platform.HasText) _platform.Ask(_content.Text("jsonPasteHint"), "", LoadJson);
                else LoadJson(Raylib.GetClipboardText_());
            }
        }
        if (_platform.HasFiles && Choice("jsonOpen")) _platform.OpenFile(LoadJson);
        top += (next + across - 1) / across * 21 + 2;
        string note = _setsNote != "" ? _setsNote : $"{_content.Text("setsNow")} {_files.ChangeCount}";
        int undo = _setsBefore is null ? 0 : 60;
        var lines = GameFont.Wrap(note, w - 14 - undo);
        Plate(4, top + 1, w - 8 - undo, lines.Count * 10 + 4);
        foreach (string line in lines) { _font.Draw(line, 7, top + 3, _setsNote != "" ? Ui.Gold : Ui.Soft); top += 10; }
        if (undo > 0 && _ui.Button(w - 60, top - 11, 56, 16, _content.Text("undo"), Ui.Gold))
        {
            string before = _setsBefore!;
            Play("back");
            if (Use(before)) (_setsBefore, _setsNote) = (null, "");
            return;
        }
        top += 8;

        // The first is the game as it came; it cannot be thrown away.
        TuneSet[] sets = [new(_content.Text("setDefault"), ""), .. _profile.TuneSets];
        foreach ((int i, int x, int y) in Paged([.. Enumerable.Range(0, sets.Length)], _ => 20, top, h - 30))
        {
            TuneSet set = sets[i];
            int width = i == 0 ? ColumnWidth : ColumnWidth - 26;
            bool sure = _removing == i;
            string label = sure ? _content.Text("setRemove") : i == 0 ? set.Name : $"{set.Name} ({ContentStore.CountIn(set.Changes)})";
            if (_ui.Button(x, y, width, 20, GameFont.Clip(label, width - 4), sure ? Color.Red : ContentStore.Same(set.Changes, now) ? Ui.Gold : null))
            {
                _removing = -1;
                Play("select");
                if (Use(set.Changes)) (_setsBefore, _setsNote) = (now, $"{_content.Text("setLoaded")} {set.Name}");
                return;
            }
            if (i == 0 || !_ui.Button(x + ColumnWidth - 22, y, 22, 20, "X", sure ? Color.Red : null)) continue;
            Play("back");
            _removing = sure ? -1 : i;
            if (!sure) return;
            _profile.TuneSets.RemoveAt(i - 1);
            Persist();
            return;
        }
        if (!_ui.Button(4, h - 26, 52, 22, _content.Text("back"))) return;
        Play("back");
        _page = 0;
        _scene = Scene.Tune;
    }

    private void Copy(string hint, bool everything)
    {
        string text = _files.ExportJson(everything);
        if (_platform.HasText) _platform.Show(_content.Text(hint), text);
        else { Raylib.SetClipboardText(text); _setsNote = _content.Text("saveCopied"); }
    }

    /// <summary>Keeps the changes in use under a name; the same name again replaces what it had.</summary>
    private void Keep(string typed)
    {
        string name = typed.Replace('\n', ' ').Trim();
        if (name.Length > 16) name = name[..16].Trim();
        if (name == "") return;
        var set = new TuneSet(name, _files.Export());
        int at = _profile.TuneSets.FindIndex(s => s.Name == name);
        if (at >= 0) _profile.TuneSets[at] = set;
        else _profile.TuneSets.Add(set);
        _setsNote = $"{_content.Text("setKept")} {name}";
        _removing = -1;
        Persist();
    }

    private void LoadJson(string text)
    {
        string now = _files.Export();
        if (_files.ReadJson(text) is not { } changes) _setsNote = _content.Text("jsonBad");
        else if (Use(changes)) (_setsBefore, _setsNote) = (now, $"{_content.Text("setLoaded")} JSON");
    }

    /// <summary>Puts a set of changes in place of the ones in use. False leaves everything as it was.</summary>
    private bool Use(string changes)
    {
        if (_files.TryImport(changes) is not { } content) { _setsNote = _content.Text("setsBad"); return false; }
        _platform.Changes?.Save(_files.Export());
        _tuneError = "";
        ApplyContent(content);
        return true;
    }
}
