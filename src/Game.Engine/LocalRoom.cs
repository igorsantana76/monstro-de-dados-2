using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// The room of who plays on the same device: one card for each place, with who is in, the controllers already found that may join, and what is free.
public sealed partial class GameApp
{
    private void DrawLocalRoom(CoopSession room)
    {
        bool wide = _view.Wide;
        int width = _view.Width, h = _view.Height, mid = width / 2, buttonY = h - 28, places = Math.Min(CoopSession.MaxPlayers, _platform.MaxLocalSeats);
        Backdrop(60, room.Setup.Map < _content.Maps.Length ? room.Setup.Map : null);
        bool leave = _ui.Button(8, buttonY, 52, 24, _content.Text("back"));
        Heading(_content.Text("localTitle"), mid, wide ? 4 : 12);
        if (leave) { Play("back"); LeaveRoom(); _scene = Scene.Online; return; }

        var found = _input.Pads.Where(p => p.Present).ToList();
        var waiting = found.Where(p => !_localSources.Contains(p.State.Id)).ToList();
        // Below, room for the marks of the controller's buttons.
        int choicesY = wide ? buttonY - 29 : buttonY - 34 - 48;

        // How to join, always in the same place. What the game has to say takes it for a moment.
        string how = _now < _messageUntil ? _message : waiting.Count > 0 || found.Count == 0 ? _content.Text(found.Count == 0 ? "localHow" : found.Count == 1 ? "localHowOne" : "localHowFound", found.Count) + "\n" + _content.Text("localHowKeys") : _content.Text(room.LocalCount >= places ? "localFull" : "localHowMore");
        List<string> lines = [.. how.Split('\n').SelectMany(l => GameFont.Wrap(l, width - 12))];
        int top = wide ? 24 : 34, bottom = choicesY - 6 - 10 * Math.Max(lines.Count, wide ? 2 : 4);
        for (int i = 0; i < lines.Count; i++) _font.Center(lines[i], mid, bottom + 3 + i * 10, _now < _messageUntil ? Ui.Gold : Ui.Bright);

        int columns = wide ? 4 : 2, rows = (places + columns - 1) / columns, cardW = (width - 12 - 4 * (columns - 1)) / columns, cardH = (bottom - top - 4 * (rows - 1)) / rows;
        cardH = Math.Min(cardH, 100);
        for (int i = 0; i < places; i++)
        {
            int x = 6 + i % columns * (cardW + 4), y = top + i / columns * (cardH + 4);
            if (i < room.LocalCount) { if (DrawSeatCard(room, i, x, y, cardW, cardH, found)) return; }
            else if (i - room.LocalCount < waiting.Count) DrawWaitingCard(i, waiting[i - room.LocalCount], found, x, y, cardW, cardH);
            else DrawFreeCard(i, x, y, cardW, cardH);
        }
        DrawLocalChoices(room, choicesY, wide);

        bool can = room.CanStart;
        if (_ui.Button(64, buttonY, width - 72, 24, _content.Text(can ? "play" : room.Members.Count < 2 ? "localWait" : "waitReady"), can ? Ui.Gold : null) && can)
        {
            Play("start");
            room.Start();
            NewSeed(); // another map next time
        }
    }

    /// <summary>Somebody who is in. True when the room changed and the rest of the frame no longer holds.</summary>
    private bool DrawSeatCard(CoopSession room, int local, int x, int y, int w, int h, List<PadReader> found)
    {
        Guest guest = room.Locals[local];
        Color color = PlayerColors[(room.Slot + local) % PlayerColors.Length];
        int kind = Math.Max(0, Array.FindIndex(_content.Monsters, m => m.Id == guest.Monster)), textX = x + 41, room2 = w - 45;
        const int head = 18, button = 16, body = 38;
        // The character is part of the scene, which is below everything written: its corner has no panel.
        Raylib.DrawRectangle(x, y, w, head, Ui.Panel with { A = 235 });
        Raylib.DrawRectangle(x, y, w, head, color with { A = 70 });
        Raylib.DrawRectangle(x, y + head, body, h - head, Ui.Panel with { A = 70 });
        Raylib.DrawRectangle(x + body, y + head, w - body, h - head, Ui.Panel with { A = 235 });
        Raylib.DrawRectangleLinesEx(new Rectangle(x, y, w, h), 2, color);
        int right = x + w - button - 1, nameRoom = w - 8 - (button + 2) * (local == 0 ? 1 : 2);
        Within($"{local + 1} {guest.Name}", x + 5, y + 5, nameRoom, color);
        Show(_monsters[kind][0], new(x + 20, y + h - 6), Math.Min(1f, (h - head - 4) / 46f), guest.Ready ? "walk" : "idle", 0.3f);
        Within(_content.Monsters[kind].Name, textX, y + head + (h < 60 ? 5 : 9), room2, Ui.Bright);
        int source = local < _localSources.Count ? _localSources[local] : -1;
        PadReader? pad = source >= 0 ? PadFor(source) : null;
        bool lost = room.IsLocalAway(local) || source >= 0 && pad is null;
        string device = lost ? _content.Text("stateWaitPad") : pad is not null ? $"{_content.Text("localPad")} {found.IndexOf(pad) + 1}" : _content.Text(_platform.Touch ? "localTouch" : "localKeys");
        int line = y + h - 13;
        Within(device, textX, line, room2, lost ? Ui.Gold : Ui.Soft);
        if (_ui.Button(right, y + 1, button, button, _content.Text("seatEdit"))) { Play("tap"); _editLocal = local; _ui.Relight(); return true; }
        if (local == 0 || !_ui.Button(right - button - 2, y + 1, button, button, _content.Text("net_remove"))) return false;
        Play("back");
        if (room.RemoveLocal(local))
        {
            DropLocalArrays(local);
            StoreLocalSeats(room);
            room.SetLocalSplit(WantsSplit(room));
        }
        return true;

        void Within(string text, int left, int at, int most, Color ink) => _font.CenterWithin(text, left + MathF.Min(most, GameFont.Width(text)) / 2f, at, most, ink);
    }

    /// <summary>A controller that the game already sees and that belongs to nobody yet: which button to press.</summary>
    private void DrawWaitingCard(int place, PadReader pad, List<PadReader> found, int x, int y, int w, int h)
    {
        float beat = 0.5f + 0.5f * MathF.Sin((float)_now * 5);
        Raylib.DrawRectangle(x, y, w, h, Ui.Panel with { A = 215 });
        Raylib.DrawRectangleLinesEx(new Rectangle(x, y, w, h), 2, Ui.Gold with { A = (byte)(120 + 135 * beat) });
        int mid = x + w / 2, middle = y + h / 2;
        DrawPadIcon(x + 16, middle - 17, Ui.Gold, 1.2f);
        _font.CenterWithin($"{_content.Text("localPad")} {found.IndexOf(pad) + 1}", x + 28 + (w - 32) / 2f, middle - 21, w - 34, Ui.Bright);
        string press = _content.Text("localPress"), join = _content.Text("localJoin");
        int input = InputMap.Pad + PadState.Accept(pad.State.Kind), glyph = GlyphWidth(input, pad.State.Kind), all = GameFont.Width(press) + 6 + glyph;
        int at = mid - all / 2, line = middle - 5;
        _font.Draw(press, at, line, Ui.Gold);
        DrawGlyph(input, pad.State.Kind, at + all - glyph / 2f, line + 4);
        _font.CenterWithin(join, mid, line + 14, w - 8, Ui.Gold);
    }

    private void DrawFreeCard(int place, int x, int y, int w, int h)
    {
        Raylib.DrawRectangle(x, y, w, h, Ui.Panel with { A = 185 });
        Raylib.DrawRectangleLines(x, y, w, h, Ui.Border with { A = 150 });
        int mid = x + w / 2, middle = y + h / 2;
        DrawPadIcon(mid, middle - 16, new Color((byte)70, (byte)76, (byte)112, (byte)255), 1.5f);
        _font.CenterWithin($"{_content.Text("player")} {place + 1}", mid, middle - 4, w - 8, Ui.Soft);
        _font.CenterWithin(_content.Text("localConnect"), mid, middle + 9, w - 8, Ui.Soft);
    }

    /// <summary>A small controller, seen from the front.</summary>
    private static void DrawPadIcon(float cx, float cy, Color color, float size = 1)
    {
        float r = 4 * size, half = 4.5f * size;
        Raylib.DrawCircleV(new(cx - half, cy), r, color);
        Raylib.DrawCircleV(new(cx + half, cy), r, color);
        Raylib.DrawRectangleRec(new Rectangle(cx - half, cy - r, half * 2, r * 1.6f), color);
        Color hole = new((byte)20, (byte)22, (byte)48, color.A);
        Raylib.DrawRectangleRec(new Rectangle(cx - half - 2 * size, cy - 0.6f * size, 4 * size, 1.2f * size), hole);
        Raylib.DrawRectangleRec(new Rectangle(cx - half - 0.6f * size, cy - 2 * size, 1.2f * size, 4 * size), hole);
        Raylib.DrawCircleV(new(cx + half - 1.3f * size, cy + 0.8f * size), 0.9f * size, hole);
        Raylib.DrawCircleV(new(cx + half + 1.3f * size, cy - 0.8f * size), 0.9f * size, hole);
    }

    /// <summary>The character of player 1, the map and the difficulty: in one line, or in three.</summary>
    private void DrawLocalChoices(CoopSession room, int y, bool wide)
    {
        int full = _view.Width - 12, each = wide ? (full - 8) / 3 : full, x = 6, step = wide ? 0 : 24;
        _monster = Math.Clamp(_monster, 0, _content.Monsters.Length - 1);
        int change = Picker(x, y, _content.Monsters[_monster].Name);
        if (change != 0)
        {
            do _monster = (_monster + change + _content.Monsters.Length) % _content.Monsters.Length;
            while (!_profile.MonsterOpen(_content, _content.Monsters[_monster]));
            UpdateLocalSeat(room, 0, monster: _content.Monsters[_monster].Id);
        }
        if (wide) x += each + 4;
        y += step;
        change = Picker(x, y, _content.Maps[_map].Name);
        if (change != 0)
        {
            do _map = (_map + change + _content.Maps.Length) % _content.Maps.Length;
            while (!_profile.MapOpen(_content, _map));
        }
        if (!_profile.DifficultyOpen(_content, _map, _difficulty)) _difficulty = 0;
        if (wide) x += each + 4;
        y += step;
        int third = (each - 4) / 3;
        for (int d = 0; d < 3; d++)
        {
            bool open = _profile.DifficultyOpen(_content, _map, d);
            if (_ui.Button(x + d * (third + 2), y, third, 21, open ? _content.Difficulties[d].Name : "-", d == _difficulty ? Ui.Gold : null) && open) { PlayChoice(d * 2); _difficulty = d; }
        }
        room.Choose(new RunSetup(_seed, _map, _difficulty));

        int Picker(int left, int at, string label)
        {
            Ui.Box(left + 26, at, each - 52, 21, Ui.Panel, Ui.Border);
            _font.CenterWithin(label, left + each / 2, at + 6, each - 58, Ui.Bright);
            int way = _ui.Button(left, at, 24, 21, "<") ? -1 : _ui.Button(left + each - 24, at, 24, 21, ">") ? 1 : 0;
            if (way != 0) Play("select", way * 2);
            return way;
        }
    }
}
