using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// The builds that put themselves together (decision 146): which one, before the run, and what it took, during it.
public sealed partial class GameApp
{
    private string BuildName(string id) => Builds.Find(_content, id)?.Name ?? _content.Text("buildCustom");

    /// <summary>The name of a build, told apart when it is the one suggested for the character.</summary>
    private string BuildLabel(string id, string monster) =>
        $"{_content.Text("build")}: {BuildName(id)}{(id == _content.Builds.Suggested.GetValueOrDefault(monster) ? " " + _content.Text("buildSuggested") : "")}";

    private string BuildAbout(string id) => Builds.Find(_content, id)?.Text ?? _content.Text("buildCustomText");

    /// <summary>What was saved for a seat of this device; empty follows the character.</summary>
    private string SavedBuild(int local) => local == 0 ? _profile.CoopBuild : local - 1 < _profile.ExtraSeats.Count ? _profile.ExtraSeats[local - 1].Build : "";

    private void SaveBuild(int local, Guest guest)
    {
        CoopSeat? seat = local > 0 && local - 1 < _profile.ExtraSeats.Count ? _profile.ExtraSeats[local - 1] : null;
        if (local == 0) _profile.CoopWeapons = guest.Weapons; else if (seat is not null) seat.Weapons = guest.Weapons;
        // Still the suggested one: it goes on following the character.
        if (guest.Build == Builds.Resolve(_content, SavedBuild(local), guest.Monster)) return;
        if (local == 0) _profile.CoopBuild = guest.Build; else if (seat is not null) seat.Build = guest.Build;
    }

    private string SoloBuild => _profile.SoloBuildOpen(_content, _map) ? Builds.Resolve(_content, _profile.SoloBuild, _content.Monsters[_monster].Id) : Builds.Custom;

    /// <summary>Alone: the build of the next run, or what is missing for it to open on this map.</summary>
    private void DrawSoloBuild(int x, int y, int w, int h)
    {
        bool open = _profile.SoloBuildOpen(_content, _map);
        string label = open ? BuildLabel(SoloBuild, _content.Monsters[_monster].Id) : _content.Text(w < 130 ? "buildLockedShort" : "buildLocked", _content.Builds.SoloDifficulties);
        if (!_ui.Button(x, y, w, h, label)) return;
        if (!open) { Play("deny"); return; }
        Play("tap");
        _buildPage = true;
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

    /// <summary>The build of a seat of the room or, without a room, of who plays alone.</summary>
    private void DrawBuildPage(CoopSession? room, int local)
    {
        bool wide = _view.Wide;
        Guest? guest = room?.Locals[local];
        string monster = guest?.Monster ?? _content.Monsters[_monster].Id, build = guest?.Build ?? SoloBuild;
        string[] weapons = Builds.Weapons(_content, guest?.Weapons ?? _profile.SoloWeapons, monster);
        Sheet s = room is null ? OpenSheet(_content.Text("build")) : OpenSheet($"{_content.Text("player")} {room.Slot + local + 1}", PlayerColors[(room.Slot + local) % PlayerColors.Length]);
        int w = s.Width, from = s.Left;
        if (FootBack())
        {
            Play("back");
            _buildPage = false;
            if (_buildFromRoom) _editLocal = -1;
            _ui.Relight();
            return;
        }

        string[] all = [.. _content.Builds.Builds.Select(b => b.Id), Builds.Custom];
        int columns = wide ? all.Length : 2, y = s.Top, each = (w - 3 * (columns - 1)) / columns;
        if (_ui.Tabs(new Rectangle(from, y, each, 22), new Rectangle(from + w - each, wide ? y : y + (all.Length - 1) / columns * 25, each, 22)) is var turn && turn != 0)
        {
            build = all[(Math.Max(0, Array.IndexOf(all, build)) + turn + all.Length) % all.Length];
            PlayChoice(Array.IndexOf(all, build));
            Save(build, weapons);
        }
        for (int i = 0; i < all.Length; i++)
        {
            // The last one, choosing by hand, takes what is left of its row.
            int column = i % columns, own2 = i == all.Length - 1 ? w - column * (each + 3) : each;
            if (!_ui.Button(from + column * (each + 3), y + i / columns * 25, own2, 22, BuildName(all[i]), all[i] == build ? Ui.Gold : null)) continue;
            PlayChoice(i);
            Save(all[i], weapons);
            build = all[i];
        }
        y += (all.Length + columns - 1) / columns * 25;
        string about = BuildAbout(build) + (build == _content.Builds.Suggested.GetValueOrDefault(monster) ? " " + _content.Text("buildSuggested") : "");
        int most = Builds.MostWeapons(_content);
        if (room is null) most = Math.Min(most, _content.Balance.PowerSlots + _profile.Rules(_content).ExtraPowerSlots - 1);
        else if (room.Setup.Slots > 0) most = Math.Min(most, room.Setup.Slots - 1);
        y = Explain(about, from, y, w, Ui.Bright) + 2;
        if (build == Builds.Custom) return;
        Divide(from, y, w);
        y = Explain(_content.Text("buildWeapons", most), from, y + 3, w) + 2;

        string own = _content.Monsters.First(m => m.Id == monster).Power;
        PowerDef[] choices = [.. _content.Powers.Where(p => p.Id != own)];
        int perRow = wide ? 8 : 4, rows = (choices.Length + perRow - 1) / perRow, cell = Math.Clamp((s.Bottom - y - 2 * (int)SmallLine) / rows, SlotSize + 1, SlotSize + 6), left = s.Middle - (perRow * cell - 6) / 2;
        for (int i = 0; i < choices.Length; i++)
        {
            int x = left + i % perRow * cell, at = y + i / perRow * cell, place = Array.IndexOf(weapons, choices[i].Id);
            bool chosen = place >= 0 && place < most;
            IconSlot("power_" + choices[i].Id, x, at, chosen ? Ui.Gold : Ui.Border);
            if (chosen) Raylib.DrawRectangleLines(x - 1, at - 1, SlotSize + 2, SlotSize + 2, Ui.Gold);
            if (!_ui.Hit(x, at, SlotSize, SlotSize)) continue;
            // One more than what fits takes the place of the first that was chosen.
            string[] now = place >= 0 ? [.. weapons.Where(id => id != choices[i].Id)] : [.. weapons.Take(most).TakeLast(Math.Max(0, most - 1)), choices[i].Id];
            PlaySwitch(place < 0);
            Save(build, now);
            weapons = now;
        }
        y += rows * cell;
        string names = weapons.Length == 0 ? _content.Text("buildWeaponsNone") : string.Join(", ", weapons.Take(most).Select(id => choices.First(p => p.Id == id).Name));
        foreach (string line in SmallWrap(names, w).Take(2)) { _smallFont.Draw(line, s.Middle - SmallWidth(line) / 2, y, Ui.Gold); y += (int)SmallLine; }

        void Save(string id, string[] wanted)
        {
            string text = string.Join(',', wanted);
            if (room is not null) { UpdateLocalSeat(room, local, build: id, weapons: text); return; }
            (_profile.SoloBuild, _profile.SoloWeapons) = (id, text);
            Persist();
        }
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
