using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// The builds that put themselves together (decision 146): which one, before the run, and what it took, during it.
public sealed partial class GameApp
{
    private string BuildName(string id) => Builds.Find(_content, id)?.Name ?? _content.Text(id == Builds.Manual ? "buildManual" : "buildCustom");

    /// <summary>The name of a build, told apart when it is the one suggested for the character.</summary>
    private string BuildLabel(string id, string monster) =>
        $"{_content.Text("build")}: {(id == Builds.Custom && _coop is null && Mine is { } mine ? mine.Name : BuildName(id))}{(id == _content.Builds.Suggested.GetValueOrDefault(monster) ? " " + _content.Text("buildSuggested") : "")}";

    private string BuildAbout(string id) => Builds.Find(_content, id)?.Text ?? _content.Text(id == Builds.Manual ? "buildManualText" : "buildCustomText");

    /// <summary>What was saved for a seat of this device; empty follows the character.</summary>
    private string SavedBuild(int local) => local == 0 ? _profile.CoopBuild : local - 1 < _profile.ExtraSeats.Count ? _profile.ExtraSeats[local - 1].Build : "";

    private void SaveBuild(int local, Guest guest)
    {
        CoopSeat? seat = local > 0 && local - 1 < _profile.ExtraSeats.Count ? _profile.ExtraSeats[local - 1] : null;
        if (local == 0) (_profile.CoopWeapons, _profile.CoopImprovements) = (guest.Weapons, guest.Improvements); else if (seat is not null) (seat.Weapons, seat.Improvements) = (guest.Weapons, guest.Improvements);
        // Still the suggested one: it goes on following the character.
        if (guest.Build == Builds.Resolve(_content, SavedBuild(local), guest.Monster)) return;
        if (local == 0) _profile.CoopBuild = guest.Build; else if (seat is not null) seat.Build = guest.Build;
    }

    private string SoloBuild => _profile.SoloBuildOpen(_content, _map) ? Builds.Resolve(_content, _profile.SoloBuild, _content.Monsters[_monster].Id) : Builds.Manual;

    /// <summary>The build of the person that is in use, among those that were kept.</summary>
    private SavedBuild? Mine => _profile.MyBuild >= 0 && _profile.MyBuild < _profile.MyBuilds.Count ? _profile.MyBuilds[_profile.MyBuild] : null;

    /// <summary>Who plays alone, with what the build of this run looks for.</summary>
    private Entrant Alone()
    {
        SavedBuild? mine = SoloBuild == Builds.Custom ? Mine : null;
        return new Entrant(_content.Monsters[_monster], _profile.Rules(_content), "", SoloBuild, mine?.Weapons ?? "", mine?.Improvements ?? "", mine?.Focus ?? "", OutfitOf(_content.Monsters[_monster].Id));
    }

    /// <summary>Alone: the build of the next run, or what is missing for it to open on this map.</summary>
    private void DrawSoloBuild(int x, int y, int w, int h)
    {
        bool open = _profile.SoloBuildOpen(_content, _map);
        string label = open ? BuildLabel(SoloBuild, _content.Monsters[_monster].Id) : _content.Text(w < 130 ? "buildLockedShort" : "buildLocked", _content.Builds.SoloDifficulties);
        if (!_ui.Button(x, y, w, h, label)) return;
        if (!open) { Play("deny"); return; }
        Play("tap");
        (_buildPage, _buildFromRoom) = (true, false);
        _ui.Relight();
    }

    // ---- Weapons and improvements of everybody: only who opened the room chooses ----

    private int CoopSlots => _content.Coop.SlotChoices.Contains(_profile.CoopSlots) ? _profile.CoopSlots : _content.Coop.SlotChoices[^1];
    private string SlotWords(int slots) => _content.Text("coopSlots", slots);

    private void DrawSlotChoice(int x, int y, int w, int h)
    {
        // On a narrow button only the weapons are named; the message that follows says it all.
        string words = SlotWords(CoopSlots);
        if (!_ui.Button(x, y, w, h, GameFont.Width(words) > w * 1.15f ? _content.Text("coopSlotsShort", CoopSlots) : words)) return;
        int[] all = _content.Coop.SlotChoices;
        _profile.CoopSlots = all[(Array.IndexOf(all, CoopSlots) + 1) % all.Length];
        PlayChoice(Array.IndexOf(all, CoopSlots));
        Say(_content.Text("coopSlotsText", CoopSlots));
        Persist();
    }

    // ---- The page of one person: which build and which weapons ----

    private bool _buildPage, _buildFromRoom;

    private void OpenBuild(int local)
    {
        Play("tap");
        (_editLocal, _buildPage, _buildFromRoom) = (local, true, true);
        _ui.Relight();
    }

    /// <summary>The build of a seat of the room or, without a room, of who plays alone. </summary>
    private void DrawBuildPage(CoopSession? room, int local)
    {
        if (_draft is { } draft) { if (room is null) DrawBuildEditor(draft); else DrawRoomBuild(room, local, draft); return; }
        bool wide = _view.Wide;
        Guest? guest = room?.Locals[local];
        string monster = guest?.Monster ?? _content.Monsters[_monster].Id, build = guest?.Build ?? SoloBuild;
        Sheet s = room is null ? OpenSheet(_content.Text("build")) : OpenSheet($"{_content.Text("player")} {room.Slot + local + 1}", PlayerColors[(room.Slot + local) % PlayerColors.Length]);
        int w = s.Width, from = s.Left, y = s.Top;
        if (FootBack())
        {
            Play("back");
            CloseBuild();
            return;
        }

        if (room is null)
        {
            // By hand or by itself; what comes below belongs to the second.
            bool manual = build == Builds.Manual;
            (int left, int half) = Part(from, w, 0, 2, 4);
            (int right, int other) = Part(from, w, 1, 2, 4);
            if (_ui.Button(left, y, half, 22, _content.Text("buildManual"), manual ? Ui.Gold : null) && !manual) { PlayChoice(0); Choose(Builds.Manual); CloseBuild(); return; }
            if (_ui.Button(right, y, other, 22, _content.Text("buildAuto"), manual ? null : Ui.Gold) && manual) { PlayChoice(1); Choose(""); return; }
            if (manual && _ui.Tabs(new Rectangle(left, y, half, 22), new Rectangle(right, y, other, 22)) != 0) { PlayChoice(1); Choose(""); return; }
            y += 27;
            if (manual) { Explain(BuildAbout(build), from, y, w, Ui.Bright); return; }
            Divide(from, y - 2.5f, w);
        }
        string[] all = room is null ? AutoBuilds : RoomBuilds;
        int columns = wide ? room is null ? all.Length : all.Length / 2 : 2;
        Rectangle Cell(int i)
        {
            // The last one, of the person, takes what is left of its row.
            (int x, int each) = Part(from, w, i % columns, columns, 3);
            return new Rectangle(x, y + i / columns * 25, i == all.Length - 1 ? from + w - x : each, 22);
        }
        // The shoulders only walk through them; a touch or the button that confirms chooses and goes back to where it was (asked for by Igor).
        if (_ui.Tabs(Cell(0), Cell(all.Length - 1)) is var turn && turn != 0)
        {
            int next = (Math.Max(0, Array.IndexOf(all, build)) + turn + all.Length) % all.Length;
            // In a room the one of the person asks for everything first: the shoulders pass over it.
            if (room is not null && all[next] == Builds.Custom) next = (next + turn + all.Length) % all.Length;
            Take(all[next], false);
            return;
        }
        for (int i = 0; i < all.Length; i++)
        {
            Rectangle at = Cell(i);
            if (_ui.Button((int)at.X, (int)at.Y, (int)at.Width, 22, BuildName(all[i]), all[i] == build ? Ui.Gold : null)) { Take(all[i], true); return; }
        }
        y += (all.Length + columns - 1) / columns * 25;
        if (room is not null)
        {
            // There is room for what each one does.
            y += 2;
            (int Weapons, int Improvements) needed = Builds.Needed(_content, guest!);
            foreach (string id in all)
                y = Explain($"{BuildName(id)}: {(id == Builds.Custom ? _content.Text("buildRoomCustom", needed.Weapons).Replace("{1}", $"{needed.Improvements}") : BuildAbout(id))}{(id == _content.Builds.Suggested.GetValueOrDefault(monster) ? " " + _content.Text("buildSuggested") : "")}", from, y, w, id == build ? Ui.Gold : Ui.Bright, s.Bottom + 2) + 3;
            return;
        }
        y = Explain(BuildAbout(build) + (build == _content.Builds.Suggested.GetValueOrDefault(monster) ? " " + _content.Text("buildSuggested") : ""), from, y, w, Ui.Bright) + 2;
        if (build != Builds.Custom) return;
        Divide(from, y, w);
        DrawMyBuilds(s, y + 4);

        void Choose(string id) { _profile.SoloBuild = id; Persist(); _ui.Relight(); }

        void Take(string id, bool leave)
        {
            PlayChoice(Array.IndexOf(all, id));
            if (room is not null)
            {
                if (id == Builds.Custom) { EditRoomBuild(guest!); return; }
                UpdateLocalSeat(room, local, build: id);
            }
            // There is nothing kept yet: the first one is put together now.
            else if (id == Builds.Custom && _profile.MyBuilds.Count == 0) { EditBuild(-1); return; }
            else
            {
                _profile.SoloBuild = id;
                Persist();
                // Which of those that were kept is still to be said.
                if (id == Builds.Custom) return;
            }
            if (leave) CloseBuild();
        }
    }

    /// <summary>Back to the screen that opened the page.</summary>
    private void CloseBuild()
    {
        (_buildPage, _draft) = (false, null);
        if (_buildFromRoom) _editLocal = -1;
        _ui.Relight();
    }

    /// <summary>With friends, taking each card by hand is one more way.</summary>
    private string[] RoomBuilds => [Builds.Manual, .. AutoBuilds];

    private void EditRoomBuild(Guest guest)
    {
        _draft = new SavedBuild { Weapons = guest.Weapons, Improvements = guest.Improvements };
        (_draftPart, _draftSeen, _shutSeen) = (0, "", "");
        _ui.Relight();
    }

    /// <summary>How much of a custom build was chosen, as 7/12.</summary>
    private string BuildCount(Guest guest)
    {
        (int weapons, int improvements) = Builds.Needed(_content, guest);
        return $"{Builds.Weapons(_content, guest.Weapons, guest.Monster).Length + Builds.Improvements(_content, guest.Improvements).Length}/{weapons + improvements}";
    }

    /// <summary>The name of the build of somebody in the room, with how much was chosen while that is not all.</summary>
    private string SeatBuildName(Guest guest) => Builds.Complete(_content, guest) ? BuildName(guest.Build) : $"{BuildName(guest.Build)} {BuildCount(guest)}";

    /// <summary>With friends: all the weapons and improvements that a custom build must have, in two parts. Only what is complete can be used.</summary>
    private void DrawRoomBuild(CoopSession room, int local, SavedBuild draft)
    {
        Guest guest = room.Locals[local] with { Build = Builds.Custom, Weapons = draft.Weapons, Improvements = draft.Improvements };
        Sheet s = OpenSheet($"{_content.Text("player")} {room.Slot + local + 1}", PlayerColors[(room.Slot + local) % PlayerColors.Length]);
        int w = s.Width, y = s.Top;
        if (FootBack()) { Play("back"); _draft = null; _ui.Relight(); return; }
        (int weapons, int improvements) = Builds.Needed(_content, guest);
        string[][] chosen = [Builds.Weapons(_content, draft.Weapons, guest.Monster), Builds.Improvements(_content, draft.Improvements)];
        int[] most = [weapons, improvements];
        int missing = Math.Max(0, weapons - chosen[0].Length) + Math.Max(0, improvements - chosen[1].Length);
        if (FootGo(missing == 0 ? _content.Text("buildUse") : _content.Text("buildMissing", missing), missing == 0 ? Ui.Gold : null))
        {
            if (missing > 0) { Play("deny"); if (chosen[_draftPart].Length >= most[_draftPart]) _draftPart = 1 - _draftPart; return; }
            Play("start");
            UpdateLocalSeat(room, local, build: Builds.Custom, weapons: string.Join(',', chosen[0]), improvements: string.Join(',', chosen[1]));
            CloseBuild();
            return;
        }
        string[] names = [$"{_content.Text("buildWeapons")} {chosen[0].Length}/{most[0]}", $"{_content.Text("buildImprovements")} {chosen[1].Length}/{most[1]}"];
        var tabs = PartsFor(s.Left, w, 3, names);
        Rectangle Tab(int i) => new(tabs[i].X, y, tabs[i].Width, 20);
        int turn = _ui.Tabs(Tab(0), Tab(1));
        for (int i = 0; i < 2; i++) if (_ui.Button(tabs[i].X, y, tabs[i].Width, 20, names[i], i == _draftPart ? Ui.Gold : null)) turn = i - _draftPart;
        if (turn != 0) { _draftPart = 1 - _draftPart; _draftSeen = _shutSeen = ""; PlayChoice(_draftPart); return; }
        y += 24;
        string own = _content.Monsters.First(m => m.Id == guest.Monster).Power;
        (string Icon, string Id)[] all = _draftPart == 0
            ? [.. _content.Powers.Where(p => p.Id != own).OrderBy(p => WeaponShut(p.Id) != "").Select(p => ("power_" + p.Id, p.Id))]
            : [.. _content.Protocols.Where(p => p.Stat != "random").OrderBy(p => UpgradeShut(p.Id) != "").Select(p => ("protocol_" + p.Id, p.Id))];
        bool low = s.Bottom - y < 110;
        if (Grid(s, y, s.Bottom - (low ? (int)SmallLine : 11 + 2 * (int)SmallLine) - 2, all, chosen[_draftPart], _draftPart == 0 ? WeaponShut : UpgradeShut) is { } id)
        {
            _draftSeen = id;
            string now = string.Join(',', Toggle(chosen[_draftPart], id, most[_draftPart]));
            if (_draftPart == 0) draft.Weapons = now; else draft.Improvements = now;
        }
        string seen = _shutSeen != "" ? _shutSeen : _draftSeen;
        (string name, string text) = AboutPick(_draftPart == 0, seen);
        if (_shutSeen != "") text = _draftPart == 0 ? WeaponShut(seen) : UpgradeShut(seen);
        if (name == "") text = _content.Text(_draftPart == 0 ? "buildRoomHow0" : "buildRoomHow1", most[_draftPart]).Replace("{1}", $"{CoopSlots}");
        DrawAbout(name, text, s.Left, _gridEnd + 2, w, s.Bottom + 1, low);
    }

    /// <summary>The builds that go by themselves, and the one of the person.</summary>
    private string[] AutoBuilds => [.. _content.Builds.Builds.Select(b => b.Id), Builds.Custom];

    /// <summary>With friends everything is open to everybody (asked for by Igor).</summary>
    private bool AllOpen => _coop is not null && _content.Coop.UnlockAll != 0;
    private bool RoomMonsterOpen(MonsterDef monster) => AllOpen || _profile.MonsterOpen(_content, monster);
    private bool RoomMapOpen(int map) => AllOpen || _profile.MapOpen(_content, map);
    private bool RoomDifficultyOpen(int map, int difficulty) => AllOpen || _profile.DifficultyOpen(_content, map, difficulty);

    /// <summary>One more than what fits takes the place of the first that was chosen.</summary>
    private static string[] Toggle(string[] chosen, string id, int most) =>
        chosen.Contains(id) ? [.. chosen.Where(c => c != id)] : [.. chosen.Take(most).TakeLast(Math.Max(0, most - 1)), id];

    /// <param name="shut">Where each one is opened, or nothing when it is open: the others are shown in the dark under a padlock, and a touch only tells.</param>
    /// <summary>Icons to choose from, as many in each row as fit, in the middle of the sheet. Returns the one that was touched.</summary>
    private string? Grid(Sheet s, int y, int bottom, (string Icon, string Id)[] choices, string[] chosen, Func<string, string>? shut = null)
    {
        int perRow = Math.Min(choices.Length, Math.Max(1, (s.Width + 4) / (SlotSize + 4)));
        // Full rows look better than a last one with a single icon.
        while (perRow > 4 && choices.Length % perRow is > 0 and var last && last < perRow / 2 && (choices.Length + perRow - 2) / (perRow - 1) * (SlotSize + 2) <= bottom - y) perRow--;
        int rows = (choices.Length + perRow - 1) / perRow, cell = Math.Clamp((bottom - y) / rows, SlotSize + 1, SlotSize + 4), left = s.Left + (s.Width - perRow * (SlotSize + 4) + 4) / 2;
        string? touched = null;
        string over = "", lit = "";
        for (int i = 0; i < choices.Length; i++)
        {
            int x = left + i % perRow * (SlotSize + 4), at = y + i / perRow * cell, place = Array.IndexOf(chosen, choices[i].Id);
            var here = new Rectangle(x, at, SlotSize, SlotSize);
            if (_ui.Pointed(here)) over = choices[i].Id;
            if (_ui.IsLit(here)) lit = choices[i].Id;
            if (shut?.Invoke(choices[i].Id) is { Length: > 0 })
            {
                IconSlot(choices[i].Icon, x, at, Dim, Shut);
                Padlock(x + SlotSize / 2f, at + SlotSize - 13);
                if (_ui.Hit(x, at, SlotSize, SlotSize)) { Play("deny"); _shutSeen = choices[i].Id; }
                continue;
            }
            IconSlot(choices[i].Icon, x, at, place >= 0 ? Ui.Gold : Ui.Border);
            // What was chosen has a frame of two pixels and a light behind; what was not is a little darker once there is something chosen.
            if (place >= 0) { Raylib.DrawRectangleLines(x + 1, at + 1, SlotSize - 2, SlotSize - 2, Ui.Gold); Raylib.DrawRectangle(x + 2, at + 2, SlotSize - 4, SlotSize - 4, Ui.Gold with { A = 45 }); }
            else if (chosen.Length > 0) Raylib.DrawRectangle(x + 1, at + 1, SlotSize - 2, SlotSize - 2, Ui.Panel with { A = 110 });
            if (!_ui.Hit(x, at, SlotSize, SlotSize)) continue;
            PlaySwitch(place < 0);
            (touched, _shutSeen) = (choices[i].Id, "");
        }
        _gridEnd = y + rows * cell;
        // Passing over one with the mouse, or with a controller, already tells what it is (asked for by Igor).
        if (touched is null && (over != "" && over != _gridOver ? over : lit != "" && lit != _gridLit ? lit : "") is { Length: > 0 } seen)
            (_draftSeen, _shutSeen) = shut?.Invoke(seen) is { Length: > 0 } ? ("", seen) : (seen, "");
        (_gridOver, _gridLit) = (over, lit);
        return touched;
    }

    private string _gridOver = "", _gridLit = ""; // where the mouse and the controller were in the last frame

    /// <summary>What the one in sight is: its name, and under it what it does. In one line where there is no room for more.</summary>
    private void DrawAbout(string name, string text, float x, float y, float width, float bottom, bool low)
    {
        if (low || name == "") { Explain(name == "" ? text : $"{name}: {text}", x, y, width, name == "" ? Ui.Soft : Ui.Bright, bottom); return; }
        _font.StartAt(name, x, y + 5, width, Ui.Gold);
        Explain(text, x, y + 11, width, Ui.Bright, bottom);
    }

    /// <summary>The name of a weapon or an improvement and what it does.</summary>
    private (string Name, string Text) AboutPick(bool weapon, string id) =>
        weapon ? Array.Find(_content.Powers, p => p.Id == id) is { } power ? (power.Name, power.Text) : ("", "")
        : Array.Find(_content.Protocols, p => p.Id == id) is { } improvement ? (improvement.Name, PerLevel(improvement)) : ("", "");

    private int _gridEnd;
    private string _shutSeen = ""; // the one still shut that was touched last

    private string WeaponShut(string id) => AllOpen || _profile.WeaponUnlocked(_content, id) ? "" : PlaceWords("weapon", id);
    private string UpgradeShut(string id) => AllOpen || _profile.UpgradeUnlocked(_content, id) ? "" : PlaceWords("upgrade", id);

    // ---- Alone: the builds of the person, each with what it looks for and a name ----

    private SavedBuild? _draft;
    private int _draftAt, _draftPart;
    private string _draftSeen = "";

    private void EditBuild(int at)
    {
        _draft = at < 0 ? new SavedBuild() : _profile.MyBuilds[at].Copy();
        (_draftAt, _draftPart, _draftSeen) = (at, 0, "");
        _ui.Relight();
    }

    /// <summary>The list of those that were kept. One touch puts it in use, the other changes it.</summary>
    private void DrawMyBuilds(Sheet s, int y)
    {
        const int change = 52, tall = 22;
        int most = _content.Builds.Custom.SavedMost, columns = _view.Wide ? 2 : 1;
        y = Section(_content.Text("buildMine"), s.Left, y, s.Width, count: $"{_profile.MyBuilds.Count}/{most}");
        for (int i = 0; i <= _profile.MyBuilds.Count && i < most; i++)
        {
            (int x, int w) = Part(s.Left, s.Width, i % columns, columns, 6);
            int at = y + i / columns * (tall + 3);
            if (at + tall > s.Bottom) return;
            if (i == _profile.MyBuilds.Count)
            {
                if (_ui.Button(x, at, w, tall, _content.Text("buildNew"), Ui.Bright)) { Play("tap"); EditBuild(-1); }
                return;
            }
            SavedBuild kept = _profile.MyBuilds[i];
            bool used = i == _profile.MyBuild;
            Ui.Box(x, at, w - change - 3, tall, Ui.Panel, used ? Ui.Gold : Ui.Border);
            // Its first icons at the right, as many as leave room for the name.
            string[] icons = [.. IconsOf(kept)];
            int room = Math.Min(icons.Length, Math.Max(0, (w - change - 3 - 80) / 15)), right = x + w - change - 3 - 4;
            for (int k = 0; k < room; k++) Icon(icons[k], right - (room - k) * 15 + 1, at + (tall - 14) / 2, size: 14);
            _font.StartAt(GameFont.Clip(kept.Name, (w - change - 3 - 14 - room * 15) * 4 / 3), x + 7, at + tall / 2f, w - change - 3 - 14 - room * 15, used ? Ui.Gold : Ui.Bright);
            if (_ui.Hit(x, at, w - change - 3, tall, kept.Name)) { PlayChoice(i); _profile.MyBuild = i; Persist(); CloseBuild(); return; }
            if (_ui.Button(x + w - change, at, change, tall, _content.Text("buildEdit"))) { Play("tap"); EditBuild(i); return; }
        }
    }

    private static IEnumerable<string> IconsOf(SavedBuild b) =>
        Ids(b.Weapons).Select(id => "power_" + id).Concat(Ids(b.Improvements).Select(id => "protocol_" + id)).Concat(Ids(b.Focus).Select(id => "stat_" + id));

    private static string[] Ids(string text) => text.Split(',', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>From the first weapon and what matters most: "Serra + Crítico". Another with the same name gets a number.</summary>
    private string SuggestName(SavedBuild b, int at)
    {
        string? weapon = Ids(b.Weapons) is [var first, ..] ? Array.Find(_content.Powers, p => p.Id == first)?.Name.Split(' ')[0] : null;
        string? aim = Ids(b.Focus) is [var stat, ..] ? _content.Text("focus_" + stat) : Ids(b.Improvements) is [var id, ..] ? Array.Find(_content.Protocols, p => p.Id == id)?.Name.Split(' ')[0] : null;
        string name = weapon is not null && aim is not null ? $"{weapon} + {aim}" : weapon ?? aim ?? _content.Text("build"), full = name;
        for (int n = 2; _profile.MyBuilds.Where((_, i) => i != at).Any(o => o.Name == full); n++) full = $"{name} {n}";
        return full;
    }

    /// <summary>Weapons, improvements and attributes in three parts, with the name on top. Nothing is kept until it is saved.</summary>
    private void DrawBuildEditor(SavedBuild draft)
    {
        Sheet s = OpenSheet(_content.Text("buildCustom"));
        int w = s.Width, y = s.Top;
        if (!draft.Named) draft.Name = SuggestName(draft, _draftAt);
        if (FootBack()) { Play("back"); _draft = null; _ui.Relight(); return; }
        bool any = draft.Weapons + draft.Improvements + draft.Focus != "", kept = _draftAt >= 0;
        if (FootGo(_content.Text("buildSave"), any ? Ui.Gold : null, whole: !kept))
        {
            if (!any) { Play("deny"); return; }
            Play("start");
            if (kept) _profile.MyBuilds[_draftAt] = draft; else { _profile.MyBuilds.Add(draft); _draftAt = _profile.MyBuilds.Count - 1; }
            (_profile.MyBuild, _profile.SoloBuild, _draft) = (_draftAt, Builds.Custom, null);
            Persist();
            CloseBuild();
            return;
        }
        // In the middle of the foot lying down; standing up there is no middle, so it has a row of its own.
        int bottom = s.Bottom;
        if (kept)
        {
            int x = s.Left + FootBackWidth + 4;
            bool wide = _view.Wide;
            if (!wide) bottom -= 24;
            if (_ui.Button(wide ? x : s.Left, wide ? s.Foot : bottom + 2, wide ? s.Right - FootThird - 4 - x : w, wide ? FootHeight : 20, _content.Text("buildDelete")))
            {
                Play("back");
                _profile.MyBuilds.RemoveAt(_draftAt);
                _profile.MyBuild = Math.Clamp(_profile.MyBuild > _draftAt ? _profile.MyBuild - 1 : _profile.MyBuild, 0, Math.Max(0, _profile.MyBuilds.Count - 1));
                if (_profile.MyBuilds.Count == 0 && _profile.SoloBuild == Builds.Custom) _profile.SoloBuild = "";
                _draft = null;
                Persist();
                _ui.Relight();
                return;
            }
        }
        // A low screen has the name and the parts in one row, for the icons to fit.
        bool low = bottom - y < 130;
        int nameW = low ? w * 2 / 5 : w, tabsX = low ? s.Left + nameW + 4 : s.Left, tabsW = s.Right - tabsX;
        if (_ui.Button(s.Left, y, nameW, 20, low ? draft.Name : $"{_content.Text("buildName")}: {draft.Name}"))
            AskText(_content.Text("buildName"), draft.Name, typed =>
            {
                string name = new string([.. typed.Where(c => c is >= ' ' and < (char)127 or > (char)160 and <= (char)255).Take(24)]).Trim();
                // Empty goes back to the suggestion.
                (draft.Name, draft.Named) = (name, name != "");
            });
        if (!low) y += 24;

        RunRules rules = _profile.Rules(_content);
        string own = _content.Monsters[_monster].Power;
        (string Name, int Most, string Chosen, (string Icon, string Id)[] All)[] parts =
        [
            (_content.Text("buildWeapons"), Math.Min(Builds.MostWeapons(_content), _content.Balance.PowerSlots + rules.ExtraPowerSlots - 1), draft.Weapons, [.. _content.Powers.Where(p => p.Id != own).OrderBy(p => WeaponShut(p.Id)).Select(p => ("power_" + p.Id, p.Id))]),
            (_content.Text("buildImprovements"), _content.Balance.ProtocolSlots + rules.ExtraProtocolSlots, draft.Improvements, [.. _content.Protocols.Where(p => p.Stat != "random").OrderBy(p => UpgradeShut(p.Id)).Select(p => ("protocol_" + p.Id, p.Id))]),
            (_content.Text("buildFocus"), _content.Builds.Custom.FocusMost, draft.Focus, [.. _content.Statues.Select(u => ("stat_" + u.Stat, u.Stat))]),
        ];
        string[] Valid(int i) => [.. Ids(parts[i].Chosen).Where(id => parts[i].All.Any(a => a.Id == id) && (i == 0 ? WeaponShut(id) : i == 1 ? UpgradeShut(id) : "") == "")];
        string Count(int i) => $"{Math.Min(parts[i].Most, Valid(i).Length)}/{parts[i].Most}";
        // How many were chosen goes in the button where all of them have room for it, and else in the text below.
        string[] labels = [.. parts.Select((p, i) => $"{p.Name} {Count(i)}")];
        bool counted = labels.Sum(l => GameFont.Width(l) + 8) + 6 <= tabsW;
        if (!counted) labels = [.. parts.Select(p => p.Name)];
        var tabs = PartsFor(tabsX, tabsW, 3, labels);
        Rectangle Tab(int i) => new(tabs[i].X, y, tabs[i].Width, 20);
        int turn = _ui.Tabs(Tab(0), Tab(parts.Length - 1));
        for (int i = 0; i < parts.Length; i++)
            if (_ui.Button(tabs[i].X, y, tabs[i].Width, 20, labels[i], i == _draftPart ? Ui.Gold : null)) turn = i - _draftPart;
        if (turn != 0)
        {
            _draftPart = (_draftPart + turn + parts.Length) % parts.Length;
            _draftSeen = _shutSeen = "";
            PlayChoice(_draftPart);
            return;
        }
        y += 24;
        var part = parts[_draftPart];
        string[] chosen = [.. Valid(_draftPart).Take(part.Most)];
        // Below, what the last one touched is and does.
        if (Grid(s, y, bottom - (low ? (int)SmallLine : 11 + 2 * (int)SmallLine) - 2, part.All, chosen, _draftPart switch { 0 => WeaponShut, 1 => UpgradeShut, _ => null }) is { } id)
        {
            _draftSeen = id;
            string now = string.Join(',', Toggle(chosen, id, part.Most));
            if (_draftPart == 0) draft.Weapons = now; else if (_draftPart == 1) draft.Improvements = now; else draft.Focus = now;
        }
        string seen = _shutSeen != "" ? _shutSeen : _draftSeen != "" ? _draftSeen : chosen.LastOrDefault() ?? "";
        (string name, string text) = seen == "" ? ("", _content.Text("buildHow" + _draftPart))
            : _draftPart == 2 ? (_content.Text("focus_" + seen), _content.Text("buildFocusOn")) : AboutPick(_draftPart == 0, seen);
        if (_shutSeen != "") text = _draftPart == 0 ? WeaponShut(seen) : UpgradeShut(seen);
        float told = _gridEnd + 2;
        if (!counted)
        {
            string count = Count(_draftPart);
            _smallFont.Draw(count, s.Right - SmallWidth(count), told, Ui.Soft);
            w -= (int)SmallWidth(count) + 4;
        }
        DrawAbout(name, text, s.Left, told, w, bottom, low);
    }

    private readonly float[] _noticeHeard = new float[CoopSession.MaxPlayers];

    /// <summary>What the build of this player took, over the character and going up as it fades: nothing stops and nothing is asked.</summary>
    private void DrawBuildNotices(Simulation sim, PlayerState p, Vector2 at, Color color)
    {
        if (p.Build is null || p.Picks.Count == 0 || _stressNoRender) return;
        if (InCoop ? !_coop!.Owns(p.Index) : p.Index != sim.Local) return;
        BuildRules rules = _content.Builds;
        AutoPick last = p.Picks[^1];
        if (_noticeHeard[p.Index] != last.At)
        {
            _noticeHeard[p.Index] = last.At;
            if (sim.TotalTime - last.At < 0.5f) Play("pick");
        }
        int shown = 0;
        for (int i = p.Picks.Count - 1; i >= 0 && shown < rules.NoticeMost; i--)
        {
            AutoPick pick = p.Picks[i];
            float age = sim.TotalTime - pick.At;
            if (age >= rules.NoticeSeconds) break;
            float left = Math.Clamp((rules.NoticeSeconds - age) / 0.5f, 0, 1), rise = 5 * Math.Clamp(age / 0.25f, 0, 1);
            // Many on one screen are together in the middle: the icon and the level say it without covering the others.
            string words = _content.Text("buildLevel", pick.Level) + (SharedScreen ? "" : " " + pick.Card.Title);
            int width = GameFont.Width(words) + 18;
            float x = Math.Clamp(at.X - width / 2f, 2, Math.Max(2, _view.Width - width - 2)), y = Math.Max(2, at.Y - 14 - rise - shown * 15);
            byte alpha = (byte)(255 * left);
            Raylib.DrawRectangleRec(new Rectangle(x - 1, y - 2, width + 2, 14), Ui.Panel with { A = (byte)(190 * left) });
            Icon(IconOf(sim, pick.Card), (int)x, (int)y - 1, Color.White with { A = alpha }, half: true);
            _font.Draw(words, x + 16, y + 1, (pick.Card.Rarity >= 3 ? Ui.Gold : color) with { A = alpha });
            shown++;
        }
    }
}
