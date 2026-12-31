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
        Sheet s = Measure();
        int places = Math.Max(LocalPlaces, room.LocalCount);

        var found = _input.Pads.Where(p => p.Present).ToList();
        var waiting = found.Where(p => !_localSources.Contains(p.State.Id)).ToList();
        // Below, room for the marks of the controller's buttons.
        int choicesY = wide ? s.Bottom - 21 : s.Bottom - 21 - 48;

        // How to join, always in the same place. What the game has to say takes it for a moment.
        string how = _now < _messageUntil ? _message : room.LocalCount < places && (waiting.Count > 0 || found.Count == 0) || Enumerable.Range(0, room.LocalCount).Any(i => Picking(room, i) >= 0) ? _content.Text(waiting.Count == 0 && found.Count > 0 ? "localHowPick" : found.Count == 0 ? "localHow" : found.Count == 1 ? "localHowOne" : "localHowFound", found.Count) + "\n" + _content.Text(room.LocalCount > 1 || Picking(room, 0) >= 0 ? "localHowWeapons" : "localHowKeys") : _content.Text(room.LocalCount > LocalPlaces ? "localTurn" : room.LocalCount < places ? "localHowMore" : _view.Wide ? "localFull" : "localFullTall");
        List<string> lines = [.. how.Split('\n').SelectMany(l => SmallWrap(l, s.Width))];
        // On a very low screen it takes the place of the title, to leave the cards their height.
        bool low = wide && _view.Height < 224;
        int line = (int)SmallLine, top = s.Top, bottom = choicesY - 7 - (low ? 0 : line * Math.Max(lines.Count, wide ? 2 : 3));
        if (low && lines.Count > 2) lines.RemoveRange(2, lines.Count - 2);
        int columns = wide ? 4 : 2, rows = (places + columns - 1) / columns, cardW = (s.Width - 4 * (columns - 1)) / columns, cardH = (bottom - top - 3 * (rows - 1)) / rows;
        cardH = Math.Min(cardH, 100);
        Span<Rectangle> bodies = stackalloc Rectangle[CoopSession.MaxPlayers];
        for (int i = 0; i < room.LocalCount; i++) bodies[i] = new Rectangle(s.Left + i % columns * (cardW + 4), top + i / columns * (cardH + 3) + CardHead, CardBody(cardW), cardH - CardHead);
        Backdrop(0, room.Setup.Map < _content.Maps.Length ? room.Setup.Map : null);
        OpenSheet(low ? "" : _content.Text("localTitle"), windows: bodies[..room.LocalCount]);
        if (FootBack()) { Play("back"); LeaveRoom(); _scene = Scene.Online; return; }
        for (int i = 0; i < lines.Count; i++) _smallFont.Draw(lines[i], s.Middle - SmallWidth(lines[i]) / 2, (low ? s.Top - 18 + (2 - lines.Count) * line / 2 : bottom + 2) + i * line, _now < _messageUntil ? Ui.Gold : Ui.Bright);
        Divide(s.Left, choicesY - 3, s.Width);
        for (int i = 0; i < places; i++)
        {
            int x = s.Left + i % columns * (cardW + 4), y = top + i / columns * (cardH + 3);
            if (i < room.LocalCount) { if (DrawSeatCard(room, i, x, y, cardW, cardH)) return; }
            else if (i - room.LocalCount < waiting.Count) DrawWaitingCard(waiting[i - room.LocalCount], x, y, cardW, cardH);
            else DrawFreeCard(i, x, y, cardW, cardH);
        }
        DrawLocalChoices(room, choicesY, wide);

        bool can = room.CanStart && room.LocalCount <= LocalPlaces;
        if (FootGo(_content.Text(can ? "play" : room.LocalCount > LocalPlaces ? "localTurnShort" : room.Members.Count < 2 ? "localWait" : "waitReady"), can ? Ui.Gold : null) && can)
        {
            Play("start");
            room.Start();
            NewSeed(); // another map next time
        }
    }

    /// <summary>The strip with the number, and the window where the character stands.</summary>
    private const int CardHead = 18;
    private static int CardBody(int width) => width < 74 ? 27 : width < 90 ? 32 : 38;

    /// <summary>Somebody who is in. True when the room changed and the rest of the frame no longer holds.</summary>
    private bool DrawSeatCard(CoopSession room, int local, int x, int y, int w, int h)
    {
        Guest guest = room.Locals[local];
        Color color = PlayerColors[(room.Slot + local) % PlayerColors.Length];
        int kind = Math.Max(0, Array.FindIndex(_content.Monsters, m => m.Id == guest.Monster)), body = CardBody(w), textX = x + body + 3, room2 = w - body - 6;
        const int head = CardHead, button = 16;
        // The character is part of the scene, which is below everything written: its corner has no panel.
        Raylib.DrawRectangle(x, y, w, head, color with { A = 60 });
        Raylib.DrawRectangle(x + body, y + head, w - body, h - head, SlotFill with { A = 120 });
        Raylib.DrawRectangleLinesEx(new Rectangle(x, y, w, h), 1, color);
        int right = x + w - button - 1, nameRoom = w - 8 - (button + 2) * 2;
        Within($"{_content.Text("player")} {local + 1}", x + 5, y + 5, nameRoom, color);
        Show(_monsters[kind][0], new(x + body / 2 + 1, y + h - 6), Math.Min(1f, (h - head - 4) / 46f), guest.Ready ? "walk" : "idle", 0.3f);
        int source = local < _localSources.Count ? _localSources[local] : -1;
        PadReader? pad = source >= 0 ? PadFor(source) : null;
        bool lost = room.IsLocalAway(local) || source >= 0 && pad is null;
        // Name, controller and build, in the middle of what is left below the head. A short card has no room for the name, and the character is there to be seen.
        bool tall = h >= head + PadH + 24;
        if (Picking(room, local) is var step && step >= 0 && pad is not null)
        {
            int space = h - head - 3, art = space >= PadH + 44 ? PadH + 2 : 0;
            if (art > 0) DrawPadLook((int)pad.State.Shape, x + body + (w - body - PadW) / 2, y + head + 1);
            DrawPicking(pad.State, step == 0 ? _content.Monsters[kind].Name : BuildName(guest.Build), _content.Text(step == 0 ? "localPick" : "localReady"), x + body + 2, y + head + art, w - body - 5, space - art);
            return Buttons();
        }
        int first = tall ? y + head + (h - head - PadH - 22) / 2 : y + head - 11;
        if (tall) Within(_content.Monsters[kind].Name, textX, first, room2, Ui.Bright);
        DrawPadLook(pad is not null ? (int)pad.State.Shape : source >= 0 ? (int)PadLook.Other : _platform.Touch ? TouchPicture : KeyboardPicture, x + body + (w - body - PadW) / 2, first + 10, lost ? Color.White with { A = 90 } : null);
        Within(lost ? _content.Text("stateWaitPad") : source >= 0 ? _content.Text("localIsReady", BuildName(guest.Build)) : BuildName(guest.Build), textX, tall ? first + PadH + 13 : y + h - 10, room2, lost ? Ui.Gold : Ui.Soft);
        return Buttons();

        bool Buttons()
        {
            if (_ui.Button(right, y + 1, button, button, _content.Text("seatEdit"))) { Play("tap"); _editLocal = local; _ui.Relight(); return true; }
            if (local == 0 || !_ui.Button(right - button - 2, y + 1, button, button, _content.Text("net_remove"))) return false;
            DropSeat(room, local);
            return true;
        }

        void Within(string text, int left, int at, int most, Color ink) => _font.CenterWithin(text, left + MathF.Min(most, GameFont.Width(text)) / 2f, at, most, ink);
    }

    private void DropSeat(CoopSession room, int local)
    {
        Play("back");
        if (!room.RemoveLocal(local)) return;
        DropLocalArrays(local);
        StoreLocalSeats(room);
        room.SetLocalSplit(WantsSplit(room));
    }

    // ---- Each one chooses on their own card: the character, then the build, and is ready (asked for by Igor) ----

    /// <summary>The controllers that already chose the character and are choosing the build.</summary>
    private readonly HashSet<int> _padBuilds = [];

    /// <summary>Whether the owner of this place is still choosing with its controller, and what: 0 the character, 1 the build, -1 nothing.</summary>
    private int Picking(CoopSession room, int local) =>
        !_localMode || room.Stage != CoopStage.Lobby || local >= _localSources.Count || _localSources[local] < 0 || room.Locals[local].Ready ? -1 : _padBuilds.Contains(_localSources[local]) ? 1 : 0;

    private void StartPicking(CoopSession room, int local)
    {
        if (!_localMode) return;
        _padBuilds.Remove(_localSources[local]);
        UpdateLocalSeat(room, local, ready: false);
    }

    /// <summary>Every controller on its own card, all at the same time. Only who is ready walks through the buttons of the room.</summary>
    private void PickSeats(CoopSession room)
    {
        if (!_localMode || _editLocal >= 0 || _writing is not null) return;
        // Who has no place yet, or came to a full room, does nothing here besides coming in.
        foreach (PadReader other in _input.Pads) if (other.Present && !_localSources.Contains(other.State.Id)) _padSwallow.Add(other.State.Id);
        for (int local = 0; local < room.LocalCount && local < _localSources.Count; local++)
        {
            int id = _localSources[local], step = Picking(room, local);
            if (id < 0 || _padSwallow.Contains(id) || PadFor(id) is not { } pad) continue;
            Guest guest = room.Locals[local];
            if (step < 0)
            {
                if (!pad.Menu.Back) continue;
                _padSwallow.Add(id);
                _padBuilds.Add(id);
                Play("back");
                UpdateLocalSeat(room, local, ready: false);
                continue;
            }
            _padSwallow.Add(id);
            int turn = pad.Menu.Page != 0 ? pad.Menu.Page : MathF.Sign(pad.Menu.Step.X);
            if (pad.Menu.Back)
            {
                if (step == 1) { _padBuilds.Remove(id); Play("back"); }
                else if (local > 0) { DropSeat(room, local); return; }
                else { Play("back"); LeaveRoom(); _padSwallow.Add(id); _scene = Scene.Online; return; }
            }
            else if (pad.Menu.Confirm)
            {
                Play(step == 0 ? "select" : "level");
                if (step == 0) _padBuilds.Add(id); else UpdateLocalSeat(room, local, ready: true);
            }
            else if (step == 1 && pad.Pressed(3)) { OpenBuild(local); return; }
            else if (turn != 0 && step == 0)
            {
                MonsterDef[] open = [.. _content.Monsters.Where(m => _profile.MonsterOpen(_content, m))];
                int at = Math.Max(0, Array.FindIndex(open, m => m.Id == guest.Monster));
                UpdateLocalSeat(room, local, monster: open[(at + turn + open.Length) % open.Length].Id);
                Play("select", turn * 2);
            }
            else if (turn != 0)
            {
                string[] all = [.. _content.Builds.Builds.Select(b => b.Id), Builds.Custom];
                UpdateLocalSeat(room, local, build: all[(Math.Max(0, Array.IndexOf(all, guest.Build)) + turn + all.Length) % all.Length]);
                Play("select", turn * 2);
            }
        }
    }

    /// <summary>What the owner of a place is choosing, between the buttons that change it, and the one that confirms.</summary>
    private void DrawPicking(PadState pad, string value, string confirm, int x, int y, int w, int high)
    {
        // A Joy-Con alone has its two shoulders on the rail: its stick is clearer.
        bool alone = pad.Shape is PadLook.JoyConLeft or PadLook.JoyConRight;
        int before = InputMap.Pad + (alone ? 14 : 4), after = InputMap.Pad + (alone ? 15 : 5), accept = InputMap.Pad + PadState.Accept(pad.Kind), mid = x + w / 2, pitch = Math.Min(16, high / 3);
        int sideA = GlyphWidth(before, pad.Kind), sideB = GlyphWidth(after, pad.Kind), top = y + (high - 3 * pitch) / 2 + pitch / 2, under = top + 2 * pitch;
        // On a low card the buttons go to its edges, to leave the words alone.
        if (pitch < 14) (top, under) = (y + 6, y + high - 6);
        DrawGlyph(before, pad.Kind, x + sideA / 2f, top);
        DrawGlyph(after, pad.Kind, x + w - sideB / 2f, top);
        DrawGlyph(accept, pad.Kind, x + 7, under);
        if (high < 34) { _font.CenterWithin(value, x + 15 + (w - 15) / 2f, under - 4, w - 16, Ui.Bright); return; } // no row left for what the button does
        _font.CenterWithin(value, mid, (top + under) / 2 - 5, w, Ui.Bright);
        _font.CenterWithin(confirm, x + 15 + (w - 15) / 2f, under - 4, w - 16, Ui.Gold);
    }

    /// <summary>A controller that the game already sees and that belongs to nobody yet: which button to press.</summary>
    private void DrawWaitingCard(PadReader pad, int x, int y, int w, int h)
    {
        float beat = 0.5f + 0.5f * MathF.Sin((float)_now * 5);
        Raylib.DrawRectangle(x, y, w, h, SlotFill with { A = 120 });
        Raylib.DrawRectangleLinesEx(new Rectangle(x, y, w, h), 1, Ui.Gold with { A = (byte)(120 + 135 * beat) });
        int mid = x + w / 2, words = h >= PadH + 26 ? 2 : 1, top = y + Math.Max(1, (h - PadH - 13 * words) / 2), line = top + PadH + 2;
        DrawPadLook((int)pad.State.Shape, x + (w - PadW) / 2, top);
        // A Joy-Con alone has other letters, or none, where the hand finds the button.
        if (pad.State.Shape is PadLook.JoyConLeft or PadLook.JoyConRight) _font.CenterWithin(_content.Text("localPressAny"), mid, line, w - 8, Ui.Gold);
        else
        {
            string press = _content.Text("localPress");
            int input = InputMap.Pad + PadState.Accept(pad.State.Kind), glyph = GlyphWidth(input, pad.State.Kind), all = GameFont.Width(press) + 6 + glyph, at = mid - all / 2;
            _font.Draw(press, at, line, Ui.Gold);
            DrawGlyph(input, pad.State.Kind, at + all - glyph / 2f, line + 4);
        }
        if (words == 2) _font.CenterWithin(_content.Text("localJoin"), mid, line + 13, w - 8, Ui.Gold);
    }

    private void DrawFreeCard(int place, int x, int y, int w, int h)
    {
        Raylib.DrawRectangle(x, y, w, h, SlotFill with { A = 120 });
        Raylib.DrawRectangleLines(x, y, w, h, Dim);
        int mid = x + w / 2, words = h >= PadH + 26 ? 2 : 1, top = y + Math.Max(1, (h - PadH - 13 * words) / 2), line = top + PadH + 2;
        // A very short card has room for the number alone.
        if (h < PadH + 14) line = y + (h - 10) / 2;
        else DrawPadLook((int)PadLook.Other, x + (w - PadW) / 2, top, Color.White with { A = 150 });
        _font.CenterWithin($"{_content.Text("player")} {place + 1}", mid, line, w - 8, Ui.Soft);
        if (words == 2) _font.CenterWithin(_content.Text("localConnect"), mid, line + 13, w - 8, Ui.Soft);
    }

    // In the order of PadLook, whose first one is never drawn, and then who has no controller.
    private static readonly string[] PadPictures = ["pad_other", "pad_xbox", "pad_dualshock", "pad_dualsense", "pad_pro", "pad_joycons", "pad_joycon_left", "pad_joycon_right", "pad_handheld", "pad_other", "pad_keyboard", "pad_touch"];
    private const int KeyboardPicture = 10, TouchPicture = 11, PadW = 42, PadH = 30;
    private SpriteInfo[] _padLooks = [];

    /// <summary>The picture of a controller, one pixel of it to one of the screen, with its corner on a whole pixel.</summary>
    private void DrawPadLook(int look, int x, int y, Color? tint = null) => _atlas.Draw(_padLooks[look], 0, x, y, tint ?? Color.White);

    /// <summary>How many play on this device: a screen standing up has room for half of them.</summary>
    private int LocalPlaces => Math.Min(_view.Wide ? CoopSession.MaxPlayers : 4, _platform.MaxLocalSeats);

    /// <summary>How many weapons and improvements for everybody, the map and the difficulty: in one line, or in three.</summary>
    private void DrawLocalChoices(CoopSession room, int y, bool wide)
    {
        int full = _sheet.Width, each = wide ? (full - 8) / 3 : full, x = _sheet.Left, step = wide ? 0 : 24;
        DrawSlotChoice(x, y, each, 21);
        if (wide) x += each + 4;
        y += step;
        int change = Picker(x, y, _content.Maps[_map].Name);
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
        room.Choose(new RunSetup(_seed, _map, _difficulty, CoopSlots));

        int Picker(int left, int at, string label)
        {
            Ui.Box(left + 26, at, each - 52, 21, SlotFill with { A = 120 }, Ui.Border);
            _font.CenterWithin(label, left + each / 2, at + 6, each - 58, Ui.Bright);
            int way = _ui.Button(left, at, 24, 21, "<") ? -1 : _ui.Button(left + each - 24, at, 24, 21, ">") ? 1 : 0;
            if (way != 0) Play("select", way * 2);
            return way;
        }
    }
}
