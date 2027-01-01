using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// Taking options, progress and Ajustes out of the game and back, all together.
public sealed partial class GameApp
{
    private Backup? _incoming;
    private string? _replaced; // what the last import replaced, so it can be undone
    private string _saveNote = "";

    /// <summary>Puts the profile to use: at the start and after an import.</summary>
    private void UseProfile()
    {
        _profile.KeepOpened(_content);
        GlyphSheet.Choose(_profile.Font);
        _profile.AllMapsOpen = _platform.AllMapsOpen;
        _debug = _platform.DevTools && _profile.TestTools;
        _monster = Math.Clamp(_profile.LastMonster, 0, _content.Monsters.Length - 1);
        _map = Math.Clamp(_profile.LastMap, 0, _content.Maps.Length - 1);
        _difficulty = Math.Clamp(_profile.LastDifficulty, 0, _content.Difficulties.Length - 1);
        if (!_profile.MonsterOpen(_content, _content.Monsters[_monster]))
            _monster = Math.Max(0, Array.FindIndex(_content.Monsters, m => _profile.MonsterOpen(_content, m)));
        if (!_profile.DifficultyOpen(_content, _map, _difficulty)) (_map, _difficulty) = (0, 0);
    }

    private void OpenSave()
    {
        _scene = Scene.Save;
        _incoming = null;
        _saveNote = "";
    }

    private void DrawSave()
    {
        Sheet s = Header("save");
        bool wide = _view.Wide;
        int w = s.Width, y = s.Top, half = (w - 4) / 2;
        void Lines(string text, Color color) => y = Explain(text, s.Left, y, w, color) + 4;
        // One under the other, or two side by side in a wide window.
        int next = 0;
        bool Choice(string label, Color? border = null)
        {
            int i = next++;
            bool hit = wide ? _ui.Button(s.Left + i % 2 * (half + 4), y + i / 2 * 26, half, 23, label, border) : _ui.Button(s.Left, y + i * 27, w, 24, label, border);
            if (hit) Play("tap");
            return hit;
        }

        if (_incoming is { } found)
        {
            Profile p = found.Save!;
            Lines($"{_content.Text("saveFound")} {_content.Text("gold")} ${p.Gold}, {_content.Text("saveWins")} {p.Cleared.Count}, {_content.Text("missions")} {p.Missions.Count}.", Ui.Bright);
            Lines(_content.Text("saveReplaces"), Ui.Soft);
            if (Choice(_content.Text("saveLoad"), Ui.Gold)) { _saveNote = _content.Text(Restore(found) ? "saveDone" : "saveBad"); _incoming = null; }
            else if (Choice(_content.Text("cancel"))) _incoming = null;
        }
        else
        {
            Lines(_content.Text("saveHelp"), Ui.Soft);
            if (_saveNote != "") Lines(_saveNote, Ui.Gold);
            if (_platform.HasFiles)
            {
                if (Choice(_content.Text("saveFile"))) _platform.SaveFile("data-leak.json", Everything());
                if (Choice(_content.Text("saveOpen"))) _platform.OpenFile(Examine);
            }
            if (_platform.HasClipboard)
            {
                if (Choice(_content.Text("saveCopy")))
                {
                    if (_platform.HasText) _platform.Show(_content.Text("saveCopyHint"), Everything());
                    else { Raylib.SetClipboardText(Everything()); _saveNote = _content.Text("saveCopied"); }
                }
                if (Choice(_content.Text("savePaste")))
                {
                    if (_platform.HasText) _platform.Ask(_content.Text("savePasteHint"), "", Examine);
                    else Examine(Raylib.GetClipboardText_());
                }
            }
            if (_replaced is { } before && Choice(_content.Text("saveUndo")) && Backup.Read(before) is { } old && Restore(old))
                (_replaced, _saveNote) = (null, _content.Text("saveUndone"));
        }
        if (!FootBack()) return;
        Play("back");
        _scene = Scene.Options;
    }

    private string Everything() => Backup.Write(_profile, _platform.Changes is null ? "" : _files.Export());

    /// <summary>Text from outside: shown to the person before it replaces anything.</summary>
    private void Examine(string text)
    {
        _incoming = Backup.Read(text);
        _saveNote = _incoming is null ? _content.Text("saveBad") : "";
    }

    /// <summary>All or nothing: false leaves the game as it was.</summary>
    private bool Restore(Backup backup)
    {
        string before = Everything();
        // On a PC with its own content folder, Ajustes writes to the files; those are not touched.
        if (_platform.DevTools && _platform.Changes is { } kept && backup.Changes != _files.Export())
        {
            if (_files.TryImport(backup.Changes) is not { } content) return false;
            kept.Save(_files.Export());
            ApplyContent(content);
        }
        // Two devices with one number would be the same person in a co-op room.
        ulong device = _profile.DeviceId;
        _profile = backup.Save!;
        _profile.DeviceId = device;
        _replaced = before;
        UseProfile();
        Persist();
        return true;
    }
}
