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
        int columns = wide ? 4 : 2, rows = (places + columns - 1) / columns, cardH = (bottom - top - 3 * (rows - 1)) / rows;
        cardH = Math.Min(cardH, 100);
        Span<Rectangle> bodies = stackalloc Rectangle[CoopSession.MaxPlayers];
        for (int i = 0; i < room.LocalCount; i++) 
        {
            (int left, int cardW) = Part(s.Left, s.Width, i % columns, columns, 4);
            bodies[i] = new Rectangle(left, top + i / columns * (cardH + 3) + CardHead(cardH), CardBody(cardW), cardH - CardHead(cardH));
        }
        Backdrop(0, room.Setup.Map < _content.Maps.Length ? room.Setup.Map : null);
        OpenSheet(low ? "" : _content.Text("localTitle"), windows: bodies[..room.LocalCount]);
        if (FootBack()) { Play("back"); LeaveRoom(); _scene = Scene.Online; return; }
        for (int i = 0; i < lines.Count; i++) _smallFont.Draw(lines[i], s.Middle - SmallWidth(lines[i]) / 2, (low ? s.Top - 18 + (2 - lines.Count) * line / 2 : bottom + 2) + i * line, _now < _messageUntil ? Ui.Gold : Ui.Bright);
        Divide(s.Left, choicesY - 3, s.Width);
        for (int i = 0; i < places; i++)
        {
            (int x, int cardW) = Part(s.Left, s.Width, i % columns, columns, 4);
            int y = top + i / columns * (cardH + 3);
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
    private static int CardHead(int height) => height < 60 ? 18 : 20;

    /// <summary>One of some equal parts side by side. The pixels left over go to some of them, so that the last one always ends at the right edge.</summary>
    private static (int X, int Width) Part(int left, int width, int part, int parts, int gap)
    {
        int from = part * (width + gap) / parts, to = (part + 1) * (width + gap) / parts;
        return (left + from, to - gap - from);
    }

    /// <summary>As <see cref="Part"/>, for buttons with words: each is as wide as its word and the same margin, so that a long one is not tight beside a short one with room to spare.</summary>
    private static (int X, int Width)[] PartsFor(int left, int width, int gap, params string[] words)
    {
        var parts = new (int X, int Width)[words.Length];
        int[] ink = [.. words.Select(t => GameFont.Width(t))];
        float margin = (width - gap * (words.Length - 1) - ink.Sum()) / (float)words.Length, at = left;
        for (int i = 0; i < words.Length; i++)
        {
            int from = (int)MathF.Round(at), to = (int)MathF.Round(at + ink[i] + margin);
            parts[i] = margin < 0 ? Part(left, width, i, words.Length, gap) : (from, to - from);
            at += ink[i] + margin + gap;
        }
        return parts;
    }

    private static int CardBody(int width) => width < 90 ? 27 : 38;

    /// <summary>Somebody who is in. True when the room changed and the rest of the frame no longer holds.</summary>
    private bool DrawSeatCard(CoopSession room, int local, int x, int y, int w, int h)
    {
        Guest guest = room.Locals[local];
        Color color = PlayerColors[(room.Slot + local) % PlayerColors.Length];
        int kind = Math.Max(0, Array.FindIndex(_content.Monsters, m => m.Id == guest.Monster)), body = CardBody(w), head = CardHead(h);
        // Inside the frame of one pixel. The buttons keep the same distance from it above, below and at the right.
        int button = 15, edge = (head - 1 - button) / 2, right = x + w - 1 - edge - button, buttonY = y + 1 + edge;
        // The character is part of the scene, which is below everything written: its corner has no panel.
        Raylib.DrawRectangle(x, y, w, head, color with { A = 60 });
        Raylib.DrawRectangle(x + body, y + head, w - body, h - head, SlotFill with { A = 120 });
        Raylib.DrawRectangleLinesEx(new Rectangle(x, y, w, h), 1, color);
        bool paged = !(local < _localSources.Count && _localSources[local] >= 0) && !ByTouchHere(h - 1 - head);
        int buttons = x + w - 1 - ((paged ? 1 : 0) + (local == 0 ? 0 : 1)) * (button + 2);
        _font.StartAt($"{_content.Text("player")} {local + 1}", x + 1 + CardMargin, y + (1 + head) / 2f, buttons - x - 3 - CardMargin, color);
        ShowHero(kind, new(x + body / 2 + 1, y + h - 6), Math.Min(1f, (h - head - 4) / 46f), guest.Ready ? "walk" : "idle", 0.3f, worn: Outfit.Read(_content, guest.Monster, guest.Outfit));
        int source = local < _localSources.Count ? _localSources[local] : -1;
        PadReader? pad = source >= 0 ? PadFor(source) : null;
        if (pad is not null) DrawPadLights(pad.State, x + body / 2f + 0.5f, y + head + 2);
        bool lost = room.IsLocalAway(local) || source >= 0 && pad is null;
        // What is left beside the character and inside the frame; everything in it has the same margin.
        int left = x + body, wide = w - 1 - body, inside = wide - 2 * CardMargin, from = y + head, tall = h - 1 - head;
        if (Picking(room, local) is var step && step >= 2 && pad is not null)
        {
            DrawPickingWeapons(pad.State, guest.Monster, _padWeapons[pad.State.Id], step - 2, x + 1, from, w - 2, tall);
            return Buttons();
        }
        if (step >= 0 && pad is not null)
        {
            int picture = tall >= PadH + 45 + 3 * CardMargin ? PadH + CardMargin : 0;
            if (picture > 0) DrawPadLook((int)pad.State.Shape, left + (wide - PadW) / 2, from + CardMargin);
            DrawPicking(pad.State, step == 0 ? _content.Monsters[kind].Name : BuildName(guest.Build), _content.Text(step == 0 ? "localPick" : "localReady"), left, from + picture, wide, tall - picture);
            return Buttons();
        }
        if (source < 0 && ByTouchHere(tall)) return DrawOwnChoices() || Buttons();
        // Name, controller and build, in the middle of the room. A short card has no room for the name, and the character is there to be seen.
        bool cells = !lost && guest.Build == Builds.Custom && tall >= WeaponCells(CoopPicks(room) + 1, inside).Height;
        int foot = cells ? WeaponCells(CoopPicks(room) + 1, inside).Height : WordTall;
        bool named = tall >= PadH + WordTall + foot + 4 * CardMargin;
        // A very short one has no room for the controller either: what was chosen is what matters.
        int art = tall >= PadH + CardMargin + foot + 2 ? PadH + CardMargin : 0;
        int whole = art + foot + (named ? WordTall + CardMargin : 0), first = from + Math.Max(0, (tall - whole) / 2), art2 = first + (named ? WordTall + CardMargin : 0);
        if (named) Words(_content.Monsters[kind].Name, first, Ui.Bright);
        if (art > 0) DrawPadLook(pad is not null ? (int)pad.State.Shape : source >= 0 ? (int)PadLook.Other : _platform.Touch ? TouchPicture : KeyboardPicture, left + (wide - PadW) / 2, art2, lost ? Color.White with { A = 90 } : null);
        if (cells) DrawWeapons(guest.Monster, Chosen(), -1, left + wide / 2f, art2 + art, inside);
        else Words(lost ? _content.Text("stateWaitPad") : source >= 0 ? _content.Text("localIsReady", BuildName(guest.Build)) : BuildName(guest.Build), art2 + art, lost ? Ui.Gold : Ui.Soft);
        return Buttons();

        bool Buttons()
        {
            // The page of a seat covers those of the others: only where the card has no room to choose in it.
            if (paged && _ui.Button(right, buttonY, button, button, _content.Text("seatEdit"))) { Play("tap"); _editLocal = local; _ui.Relight(); return true; }
            if (local == 0 || !_ui.Button(paged ? right - button - 2 : right, buttonY, button, button, _content.Text("net_remove"))) return false;
            DropSeat(room, local);
            return true;
        }

        string[] Chosen() => [.. Builds.Weapons(_content, guest.Weapons, guest.Monster).Concat(Enumerable.Repeat("", CoopPicks(room))).Take(CoopPicks(room))];

        // Keyboard, mouse or touch: the character, the build and the weapons, each with its own buttons, without leaving the card.
        bool DrawOwnChoices()
        {
            int cellsH = WeaponCells(CoopPicks(room) + 1, inside).Height;
            bool custom = guest.Build == Builds.Custom;
            bool three = custom && tall >= 2 * OwnRow + cellsH + 2;
            bool weaponsAndBuild = custom && !three && tall >= cellsH + OwnRow + 2;
            int used = three ? 2 * OwnRow + cellsH : weaponsAndBuild ? cellsH + OwnRow : 2 * OwnRow;
            int rows = three ? 3 : 2, gap = Math.Clamp((tall - used) / (rows + 1), 1, CardMargin);
            int at = from + Math.Max(0, (tall - used - gap * (rows - 1)) / 2);
            if (weaponsAndBuild)
            {
                if (Weapons(at)) return true;
                at += cellsH + gap;
            }
            else
            {
                if (Row(_content.Monsters[kind].Name) is var step && step != 0)
                {
                    MonsterDef[] open = [.. _content.Monsters.Where(m => _profile.MonsterOpen(_content, m))];
                    UpdateLocalSeat(room, local, monster: open[(Math.Max(0, Array.FindIndex(open, m => m.Id == guest.Monster)) + step + open.Length) % open.Length].Id);
                    return true;
                }
            }
            if (Row(BuildName(guest.Build)) is var turn && turn != 0)
            {
                string[] builds = AutoBuilds;
                UpdateLocalSeat(room, local, build: builds[(Math.Max(0, Array.IndexOf(builds, guest.Build)) + turn + builds.Length) % builds.Length]);
                return true;
            }
            return three && Weapons(at);

            int Row(string label)
            {
                int l = left + 2, r = left + wide - 2 - OwnRow, now = at;
                at += OwnRow + gap;
                _font.CenterIn(label, l + OwnRow, now, r - l - OwnRow, OwnRow, Ui.Bright, 2);
                int way = _ui.Button(l, now, OwnRow, OwnRow, "<") ? -1 : _ui.Button(r, now, OwnRow, OwnRow, ">") ? 1 : 0;
                if (way != 0) Play("select", way * 2);
                return way;
            }

            bool Weapons(int top)
            {
                string[] mine = Chosen();
                if (DrawWeapons(guest.Monster, mine, -1, left + wide / 2f, top, inside, touch: true) is not (>= 0 and var place)) return false;
                mine[place] = NextWeapon(guest.Monster, mine, place, 1);
                UpdateLocalSeat(room, local, weapons: string.Join(',', mine));
                Play("select");
                return true;
            }
        }

        void Words(string text, int at, Color ink) => _font.CenterIn(text, left + CardMargin, at, inside, WordTall, ink, 0);
    }

    private const int OwnRow = 16, SmallCell = 14;

    /// <summary>Whether a card this tall has room for the buttons of who plays with the keyboard, the mouse or the touch.</summary>
    private bool ByTouchHere(int tall) => _localMode && tall >= 2 * OwnRow + 2;

    /// <summary>How the weapons stand in this width: side by side, a little closer when they need it, or in two rows.</summary>
    private static (int Columns, int Gap, int Height) WeaponCells(int count, int room)
    {
        if (count * (SmallCell + 2) - 2 <= room) return (count, 2, SmallCell);
        if (count * (SmallCell + 1) - 1 <= room) return (count, 1, SmallCell);
        return ((count + 1) / 2, 2, 2 * SmallCell + 2);
    }

    /// <summary>The character's own weapon and those that were chosen, side by side as the abilities they are. Returns the one that was touched.</summary>
    private int DrawWeapons(string monster, string[] chosen, int now, float middle, int top, int room, bool touch = false)
    {
        var (columns, gap, _) = WeaponCells(chosen.Length + 1, room);
        int whole = columns * (SmallCell + gap) - gap, left = (int)MathF.Round(middle - whole / 2f), touched = -1;
        for (int i = -1; i < chosen.Length; i++)
        {
            int x = left + (i + 1) % columns * (SmallCell + gap), y = top + (i + 1) / columns * (SmallCell + gap);
            string id = i < 0 ? _content.Monsters.First(m => m.Id == monster).Power : chosen[i];
            float beat = 0.5f + 0.5f * MathF.Sin((float)_now * 6);
            Ui.Box(x, y, SmallCell, SmallCell, SlotFill, i == now && now >= 0 ? Ui.Gold with { A = (byte)(150 + 105 * beat) } : i < 0 ? Dim : Ui.Border);
            if (id != "") Icon("power_" + id, x + 1, y + 1, size: SmallCell - 2);
            else _font.CenterIn("?", x, y, SmallCell, SmallCell, Ui.Soft, 1);
            if (touch && i >= 0 && _ui.Hit(x, y, SmallCell, SmallCell)) touched = i;
        }
        return touched;
    }

    /// <summary>One weapon after the other on the whole card, by their pictures alone: the one being chosen is large, between the buttons that change it (asked for by Igor).</summary>
    private void DrawPickingWeapons(PadState pad, string monster, string[] chosen, int now, int x, int y, int w, int high)
    {
        Raylib.DrawRectangle(x, y, w, high, Ui.Panel with { A = 255 });
        Raylib.DrawRectangle(x, y, w, high, SlotFill with { A = 120 });
        bool alone = pad.Shape is PadLook.JoyConLeft or PadLook.JoyConRight;
        int before = InputMap.Pad + (alone ? 14 : 4), after = InputMap.Pad + (alone ? 15 : 5), accept = InputMap.Pad + PadState.Accept(pad.Kind);
        int sideA = GlyphWidth(before, pad.Kind), sideB = GlyphWidth(after, pad.Kind), cells = (chosen.Length + 1) * (SmallCell + 2) - 2;
        float middle = x + w / 2f;
        if (high < 2 * GlyphTall + 2) { DrawWeapons(monster, chosen, now, middle, y + (high - SmallCell) / 2, w); return; }
        // On a narrow card the buttons have a row of their own, below the picture.
        bool narrow = w < sideA + sideB + SlotSize + 2 * CardMargin + 4 || w < cells + GlyphTall + 3 * CardMargin;
        int big = high >= SlotSize + SmallCell + (narrow ? GlyphTall + 8 : 6) ? SlotSize : SmallCell;
        int used = big + SmallCell + (narrow ? GlyphTall : 0), gap = Math.Clamp((high - used) / (narrow ? 4 : 3), 0, CardMargin), top = y + (high - used - gap * (narrow ? 2 : 1)) / 2;
        int at = (int)MathF.Round(middle - big / 2f), row = narrow ? top + big + gap + GlyphTall / 2 : top + big / 2, last = top + used - SmallCell + gap * (narrow ? 2 : 1);
        Ui.Box(at, top, big, big, SlotFill, Ui.Gold);
        if (chosen[now] != "") Icon("power_" + chosen[now], at + (big == SlotSize ? 2 : 1), top + (big == SlotSize ? 2 : 1), size: big - (big == SlotSize ? 4 : 2));
        else _font.CenterIn("?", at, top, big, big, Ui.Soft, 1);
        DrawGlyph(before, pad.Kind, x + CardMargin + sideA / 2f, row);
        DrawGlyph(after, pad.Kind, x + w - CardMargin - sideB / 2f, row);
        if (narrow) DrawGlyph(accept, pad.Kind, middle, row);
        else DrawGlyph(accept, pad.Kind, x + w - CardMargin - sideB / 2f, last + SmallCell / 2f);
        DrawWeapons(monster, chosen, now, narrow ? middle : x + CardMargin + cells / 2f, last, w);
    }

    /// <summary>Around everything in a card, and the height of a line of words in it.</summary>
    private const int CardMargin = 4, WordTall = 7;

    /// <summary>The four lights that the console turns on in this controller, as they are on it: who is who at a glance (asked for by Igor).</summary>
    private void DrawPadLights(PadState pad, float middle, int y)
    {
        // The controller that is part of the console has no lights on.
        if (!_platform.PadLights || pad.Shape == PadLook.Handheld || pad.Id is < 0 or > 7) return;
        const int side = 3, gap = 2, frame = (LightsTall - side) / 2, wide = 4 * side + 3 * gap + 2 * frame;
        int x = (int)MathF.Round(middle - wide / 2f);
        Raylib.DrawRectangle(x, y, wide, side + 2 * frame, SlotFill);
        for (int i = 0; i < 4; i++) Raylib.DrawRectangle(x + frame + i * (side + gap), y + frame, side, side, (Lights[pad.Id] >> i & 1) != 0 ? new Color(120, 255, 120, 255) : new Color(48, 54, 76, 255));
    }

    private const int LightsTall = 7;

    // Of the players 1 to 8 on the console, the first light being the lowest bit.
    private static readonly int[] Lights = [0b0001, 0b0011, 0b0111, 0b1111, 0b1001, 0b0101, 0b1101, 0b0110];

    private void DropSeat(CoopSession room, int local)
    {
        Play("back");
        if (!room.RemoveLocal(local)) return;
        DropLocalArrays(local);
        StoreLocalSeats(room);
        room.SetLocalSplit(WantsSplit(room));
    }

    // ---- Each one chooses on their own card: the character, then the build, and is ready (asked for by Igor) ----

    /// <summary>What each controller is choosing: 0 the character, 1 the build, and from 2 on each weapon of a custom build, one after the other.</summary>
    private readonly Dictionary<int, int> _padSteps = [];
    /// <summary>The weapons that each controller is choosing; an empty one is left to the build.</summary>
    private readonly Dictionary<int, string[]> _padWeapons = [];

    /// <summary>Whether the owner of this place is still choosing with its controller, and what, as in <see cref="_padSteps"/>; -1 is nothing.</summary>
    private int Picking(CoopSession room, int local) =>
        !_localMode || room.Stage != CoopStage.Lobby || local >= _localSources.Count || _localSources[local] < 0 || room.Locals[local].Ready ? -1 : _padSteps.GetValueOrDefault(_localSources[local]);

    private void StartWeapons(int id, Guest guest, int most)
    {
        string[] had = Builds.Weapons(_content, guest.Weapons, guest.Monster);
        _padWeapons[id] = [.. Enumerable.Range(0, most).Select(i => i < had.Length ? had[i] : "")];
    }

    /// <summary>The weapon after this one that is in no other place of the build. Between the last and the first is none, for the build to decide.</summary>
    private string NextWeapon(string monster, string[] chosen, int place, int turn)
    {
        string own = _content.Monsters.First(m => m.Id == monster).Power;
        string[] all = ["", .. _content.Powers.Select(p => p.Id).Where(id => id != own && _profile.WeaponUnlocked(_content, id) && !chosen.Where((_, i) => i != place).Contains(id))];
        return all[(Math.Max(0, Array.IndexOf(all, chosen[place])) + turn + all.Length) % all.Length];
    }

    private void StartPicking(CoopSession room, int local)
    {
        if (!_localMode) return;
        _padSteps.Remove(_localSources[local]);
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
                // Back to the last thing that was chosen.
                _padSteps[id] = guest.Build == Builds.Custom ? 1 + CoopPicks(room) : 1;
                if (guest.Build == Builds.Custom) StartWeapons(id, guest, CoopPicks(room));
                Play("back");
                UpdateLocalSeat(room, local, ready: false);
                continue;
            }
            _padSwallow.Add(id);
            int turn = pad.Menu.Page != 0 ? pad.Menu.Page : MathF.Sign(pad.Menu.Step.X);
            if (pad.Menu.Back)
            {
                if (step > 0) { _padSteps[id] = step - 1; Play("back"); }
                else if (local > 0) { DropSeat(room, local); return; }
                else { Play("back"); LeaveRoom(); _padSwallow.Add(id); _scene = Scene.Online; return; }
            }
            else if (pad.Menu.Confirm)
            {
                Play(step == 0 ? "select" : "level");
                bool custom = guest.Build == Builds.Custom;
                if (step == 1 && custom) StartWeapons(id, guest, CoopPicks(room));
                if (step == 0 || custom && step <= CoopPicks(room)) _padSteps[id] = step + 1; else UpdateLocalSeat(room, local, ready: true);
            }
            else if (turn != 0 && step == 0)
            {
                MonsterDef[] open = [.. _content.Monsters.Where(m => _profile.MonsterOpen(_content, m))];
                int at = Math.Max(0, Array.FindIndex(open, m => m.Id == guest.Monster));
                UpdateLocalSeat(room, local, monster: open[(at + turn + open.Length) % open.Length].Id);
                Play("select", turn * 2);
            }
            else if (turn != 0 && step >= 2)
            {
                string[] mine = _padWeapons[id];
                mine[step - 2] = NextWeapon(guest.Monster, mine, step - 2, turn);
                UpdateLocalSeat(room, local, weapons: string.Join(',', mine));
                Play("select", turn * 2);
            }
            else if (turn != 0)
            {
                string[] all = AutoBuilds;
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
        int before = InputMap.Pad + (alone ? 14 : 4), after = InputMap.Pad + (alone ? 15 : 5), accept = InputMap.Pad + PadState.Accept(pad.Kind);
        // Three rows with the same space between them, or two on a low card, in the middle of the room.
        bool low = high < 2 * GlyphTall + WordTall + 4;
        int gap = low ? Math.Clamp(high - 2 * GlyphTall - 2, 0, CardMargin) : Math.Clamp((high - 2 * GlyphTall - WordTall - 2 * CardMargin) / 2, 1, 6);
        int whole = low ? 2 * GlyphTall + gap : 2 * GlyphTall + WordTall + 2 * gap, top = y + (high - whole) / 2, under = top + whole - GlyphTall;
        int side = w < GlyphWidth(before, pad.Kind) + GlyphWidth(after, pad.Kind) + 2 * CardMargin + 2 ? 1 : CardMargin, left = x + side, right = x + w - side;
        DrawGlyph(before, pad.Kind, left + GlyphWidth(before, pad.Kind) / 2f, top + GlyphTall / 2f);
        DrawGlyph(after, pad.Kind, right - GlyphWidth(after, pad.Kind) / 2f, top + GlyphTall / 2f);
        DrawGlyph(accept, pad.Kind, left + GlyphTall / 2f, under + GlyphTall / 2f);
        int words = left + GlyphTall + CardMargin - (low ? 1 : 0);
        // No row left for what the button does.
        if (!low) _font.CenterIn(value, left, top + GlyphTall + gap, right - left, WordTall, Ui.Bright, 0);
        _font.StartAt(low ? value : confirm, words, under + GlyphTall / 2f, right - words, low ? Ui.Bright : Ui.Gold);
    }

    /// <summary>A controller that the game already sees and that belongs to nobody yet: which button to press.</summary>
    private void DrawWaitingCard(PadReader pad, int x, int y, int w, int h)
    {
        float beat = 0.5f + 0.5f * MathF.Sin((float)_now * 5);
        Raylib.DrawRectangle(x, y, w, h, SlotFill with { A = 120 });
        Raylib.DrawRectangleLinesEx(new Rectangle(x, y, w, h), 1, Ui.Gold with { A = (byte)(120 + 135 * beat) });
        // The lights are above the picture and count as a part of it.
        int lights = _platform.PadLights && h - 2 >= PadH + 3 * CardMargin + GlyphTall + WordTall + LightsTall ? LightsTall + 2 : 0;
        int one = lights + PadH + CardMargin + GlyphTall, both = one + CardMargin + WordTall;
        bool two = h - 2 >= both + 2;
        int top = y + Math.Max(1, (h - (two ? both : one)) / 2), row = Math.Min(top + lights + PadH + CardMargin, y + h - 1 - GlyphTall);
        DrawPadLook((int)pad.State.Shape, x + (w - PadW) / 2, top + lights);
        DrawPadLights(pad.State, x + w / 2f, lights > 0 ? top : y + 2);
        // A Joy-Con alone has other letters, or none, where the hand finds the button.
        if (pad.State.Shape is PadLook.JoyConLeft or PadLook.JoyConRight) _font.CenterIn(_content.Text("localPressAny"), x, row, w, GlyphTall, Ui.Gold, CardMargin);
        else
        {
            // The word and the button are one thing, in the middle.
            string press = _content.Text("localPress");
            int input = InputMap.Pad + PadState.Accept(pad.State.Kind);
            float ink = _font.InkWidth(press), at = x + (w - ink - CardMargin - GlyphTall) / 2;
            _font.StartAt(press, at, row + GlyphTall / 2f, ink + CardMargin, Ui.Gold);
            DrawGlyph(input, pad.State.Kind, at + ink + CardMargin + GlyphTall / 2f, row + GlyphTall / 2f);
        }
        if (two) _font.CenterIn(_content.Text("localJoin"), x, row + GlyphTall + CardMargin, w, WordTall, Ui.Gold, CardMargin);
    }

    /// <summary>A place for one more: its number, and what to do.</summary>
    private void DrawFreeCard(int place, int x, int y, int w, int h)
    {
        Raylib.DrawRectangle(x, y, w, h, SlotFill with { A = 120 });
        Raylib.DrawRectangleLines(x, y, w, h, Dim);
        int one = PadH + CardMargin + WordTall, both = one + CardMargin + 2 + WordTall;
        // A very short card has room for the number alone.
        bool art = h - 2 >= one + 2, two = h - 2 >= both + 2;
        int top = y + (h - (two ? both : art ? one : WordTall)) / 2, line = art ? top + PadH + CardMargin : top;
        if (art) DrawPadLook((int)PadLook.Other, x + (w - PadW) / 2, top, Color.White with { A = 150 });
        _font.CenterIn($"{_content.Text("player")} {place + 1}", x, line, w, WordTall, Ui.Soft, CardMargin);
        if (two) _font.CenterIn(_content.Text("localConnect"), x, line + WordTall + CardMargin + 2, w, WordTall, Ui.Soft, CardMargin);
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
        int step = wide ? 0 : 24;
        (int x, int each) = Place(0);
        DrawSlotChoice(x, y, each, 21);
        (x, each) = Place(1);
        y += step;
        int change = Picker(x, y, _content.Maps[_map].Name);
        if (change != 0)
        {
            do _map = (_map + change + _content.Maps.Length) % _content.Maps.Length;
            while (!_profile.MapOpen(_content, _map));
        }
        if (!_profile.DifficultyOpen(_content, _map, _difficulty)) _difficulty = 0;
        (x, each) = Place(2);
        y += step;
        string[] names = [.. Enumerable.Range(0, 3).Select(d => _profile.DifficultyOpen(_content, _map, d) ? _content.Difficulties[d].Name : "-")];
        var places = PartsFor(x, each, 2, names);
        for (int d = 0; d < 3; d++)
        {
            bool open = _profile.DifficultyOpen(_content, _map, d);
            (int at, int wideOne) = places[d];
            if (_ui.Button(at, y, wideOne, 21, names[d], d == _difficulty ? Ui.Gold : null) && open) { PlayChoice(d * 2); _difficulty = d; }
        }
        room.Choose(new RunSetup(_seed, _map, _difficulty, CoopSlots));

        // Lying down the three are in one row, each as wide as what it has inside asks for; the last one ends at the right edge.
        (int X, int Width) Place(int part)
        {
            if (!wide) return (_sheet.Left, _sheet.Width);
            int first = _sheet.Width * 25 / 100, second = _sheet.Width * 35 / 100;
            return part switch { 0 => (_sheet.Left, first), 1 => (_sheet.Left + first + 4, second), _ => (_sheet.Left + first + second + 8, _sheet.Width - first - second - 8) };
        }

        int Picker(int left, int at, string label)
        {
            Ui.Box(left + 26, at, each - 52, 21, SlotFill with { A = 120 }, Ui.Border);
            _font.CenterIn(label, left + 26, at, each - 52, 21, Ui.Bright);
            int way = _ui.Button(left, at, 24, 21, "<") ? -1 : _ui.Button(left + each - 24, at, 24, 21, ">") ? 1 : 0;
            if (way != 0) Play("select", way * 2);
            return way;
        }
    }
}
