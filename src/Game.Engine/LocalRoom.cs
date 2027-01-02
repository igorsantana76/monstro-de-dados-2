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
        int choicesY = wide ? s.Bottom - 21 : s.Bottom - 21 - (_content.Coop.SlotChoices.Length > 1 ? 48 : 24);

        // How to join, always in the same place. What the game has to say takes it for a moment.
        string how = _now < _messageUntil ? _message : room.LocalCount < places && (waiting.Count > 0 || found.Count == 0) || Enumerable.Range(0, room.LocalCount).Any(i => Picking(room, i) >= 0) ? _content.Text(waiting.Count == 0 && found.Count > 0 ? "localHowPick" : found.Count == 0 ? "localHow" : found.Count == 1 ? "localHowOne" : "localHowFound", found.Count) + "\n" + _content.Text(room.LocalCount > 1 || Picking(room, 0) >= 0 ? "localHowWeapons" : "localHowKeys") : _content.Text(room.LocalCount > LocalPlaces ? "localTurn" : room.LocalCount < places ? "localHowMore" : _view.Wide ? "localFull" : "localFullTall");
        List<string> lines = [.. how.Split('\n').SelectMany(l => SmallWrap(l, s.Width))];
        // On a very low screen it takes the place of the title, to leave the cards their height.
        bool low = wide && _view.Height < 224;
        // While somebody chooses the parts of a build with a controller, what each one in sight does is told here, in the same room.
        List<string> picks = [.. Enumerable.Range(0, room.LocalCount).Where(i => Picking(room, i) >= 2).SelectMany(i => SmallWrap(PickWords(room, i), s.Width))];
        int kept = lines.Count;
        if (picks.Count > 0) lines = [.. picks.Take(Math.Max(kept, wide ? 2 : 3))];
        int line = (int)SmallLine, top = s.Top, bottom = choicesY - 7 - (low ? 0 : line * Math.Max(kept, wide ? 2 : 3));
        if (low && lines.Count > 2) lines.RemoveRange(2, lines.Count - 2);
        int columns = wide ? 4 : 2, rows = (places + columns - 1) / columns, cardH = (bottom - top - 3 * (rows - 1)) / rows;
        cardH = Math.Min(cardH, 100);
        Span<Rectangle> bodies = stackalloc Rectangle[CoopSession.MaxPlayers];
        for (int i = 0; i < room.LocalCount; i++) 
        {
            (int left, int cardW) = Part(s.Left, s.Width, i % columns, columns, 4);
            bodies[i] = SeatWindow(room, i, left, top + i / columns * (cardH + 3), cardW, cardH);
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
        if (FootGo(_content.Text(can ? "play" : room.LocalCount > LocalPlaces ? "localTurnShort" : room.Members.Count < 2 ? "localWait" : room.Locals.All(g => Builds.Complete(_content, g)) ? "waitReady" : "waitBuild"), can ? Ui.Gold : null) && can)
        {
            Play("start");
            room.Start();
            NewSeed(); // another map next time
        }
    }

    /// <summary>"Jogador 2, Serra: ...", for the weapon or improvement that a controller is on.</summary>
    private string PickWords(CoopSession room, int local)
    {
        int place = Picking(room, local) - 2;
        string id = _padWeapons[_localSources[local]][place];
        (string name, string text) = AboutPick(place < Builds.Needed(_content, room.Locals[local]).Weapons, id);
        return $"{_content.Text("player")} {local + 1}, {name}: {text}";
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

    /// <summary>The rows of words under the character on a narrow card.</summary>
    private const int StackedRows = 2 * CardMargin + WordTall + 2 + OwnRow;

    /// <summary>On a narrow card, as with the screen upright, the character is above and the words below have the whole width: beside it they were too small to read (told by Igor).</summary>
    private static bool Stacked(int w, int h) => w < 90 && h - 1 - CardHead(h) >= StackedRows + 24;

    /// <summary>Where the character of a seat is seen.</summary>
    private Rectangle SeatWindow(CoopSession room, int local, int x, int y, int w, int h)
    {
        int head = CardHead(h);
        return Stacked(w, h) && Picking(room, local) < 2 ? new Rectangle(x + 1, y + head, w - 2, h - 1 - head - StackedRows) : new Rectangle(x, y + head, CardBody(w), h - head);
    }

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
        bool stacked = Stacked(w, h) && Picking(room, local) < 2;
        Rectangle window = SeatWindow(room, local, x, y, w, h);
        if (stacked) Raylib.DrawRectangle(x, (int)(window.Y + window.Height), w, (int)(y + h - window.Y - window.Height), SlotFill with { A = 120 });
        else Raylib.DrawRectangle(x + body, y + head, w - body, h - head, SlotFill with { A = 120 });
        Raylib.DrawRectangleLinesEx(new Rectangle(x, y, w, h), 1, color);
        bool paged = !(local < _localSources.Count && _localSources[local] >= 0) && !ByTouchHere(h - 1 - head);
        int buttons = x + w - 1 - ((paged ? 1 : 0) + (local == 0 ? 0 : 1)) * (button + 2);
        _font.StartAt($"{_content.Text("player")} {local + 1}", x + 1 + CardMargin, y + (1 + head) / 2f, buttons - x - 3 - CardMargin, color);
        bool told = stacked && window.Height >= PadH + 2 && Picking(room, local) < 0 && local < _localSources.Count && _localSources[local] >= 0; // who is ready shares the window with their controller
        ShowHero(kind, stacked ? new(told ? x + 17 : x + w / 2, (int)(window.Y + window.Height) - 5) : new(x + body / 2 + 1, y + h - 6), Math.Min(1f, (window.Height - 4) / 46f), guest.Ready ? "walk" : "idle", 0.3f, worn: Outfit.Read(_content, guest.Monster, guest.Outfit));
        int source = local < _localSources.Count ? _localSources[local] : -1;
        PadReader? pad = source >= 0 ? PadFor(source) : null;
        if (pad is not null) DrawPadLights(pad.State, stacked ? x + w / 2f : x + body / 2f + 0.5f, y + head + 2);
        bool lost = room.IsLocalAway(local) || source >= 0 && pad is null;
        // What is left beside the character and inside the frame; everything in it has the same margin.
        int left = x + body, wide = w - 1 - body, inside = wide - 2 * CardMargin, from = y + head, tall = h - 1 - head;
        if (Picking(room, local) is var step && step >= 2 && pad is not null)
        {
            DrawPickingBuild(pad.State, _padWeapons[pad.State.Id], step - 2, Builds.Needed(_content, guest).Weapons, x + 1, from, w - 2, tall);
            return Buttons();
        }
        if (stacked) return DrawStacked(step) || Buttons();
        if (step >= 0 && pad is not null)
        {
            int picture = tall >= PadH + 45 + 3 * CardMargin ? PadH + CardMargin : 0;
            if (picture > 0) DrawPadLook((int)pad.State.Shape, left + (wide - PadW) / 2, from + CardMargin);
            DrawPicking(pad.State, step == 0 ? _content.Monsters[kind].Name : BuildName(guest.Build), _content.Text(step == 0 || guest.Build == Builds.Custom ? "localPick" : "localReady"), left, from + picture, wide, tall - picture);
            return Buttons();
        }
        if (source < 0 && ByTouchHere(tall)) return DrawOwnChoices() || Buttons();
        // Name, controller and build, in the middle of the room. A short card has no room for the name, and the character is there to be seen.
        bool cells = !lost && guest.Build == Builds.Custom && Chosen().Length > 0 && tall >= WeaponCells(Chosen().Length, inside).Height;
        int foot = cells ? WeaponCells(Chosen().Length, inside).Height : WordTall;
        bool named = tall >= PadH + WordTall + foot + 4 * CardMargin;
        // A very short one has no room for the controller either: what was chosen is what matters.
        int art = tall >= PadH + CardMargin + foot + 2 ? PadH + CardMargin : 0;
        int whole = art + foot + (named ? WordTall + CardMargin : 0), first = from + Math.Max(0, (tall - whole) / 2), art2 = first + (named ? WordTall + CardMargin : 0);
        if (named) Words(_content.Monsters[kind].Name, first, Ui.Bright);
        if (art > 0) DrawPadLook(pad is not null ? (int)pad.State.Shape : source >= 0 ? (int)PadLook.Other : _platform.Touch ? TouchPicture : KeyboardPicture, left + (wide - PadW) / 2, art2, lost ? Color.White with { A = 90 } : null);
        if (cells) DrawWeapons("power_", Chosen(), -1, left + wide / 2f, art2 + art, inside);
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

        string[] Chosen() => Builds.Weapons(_content, guest.Weapons, guest.Monster);

        // Keyboard, mouse or touch: the character between its buttons, and the build, which opens the page with all of them.
        bool DrawOwnChoices()
        {
            int gap = Math.Clamp((tall - 2 * OwnRow) / 3, 1, CardMargin), at = from + Math.Max(0, (tall - 2 * OwnRow - gap) / 2), l = left + 2, r = left + wide - 2 - OwnRow;
            _font.CenterIn(_content.Monsters[kind].Name, l + OwnRow, at, r - l - OwnRow, OwnRow, Ui.Bright, 2);
            return Turned(l, r, at) || OwnBuild(l, at + OwnRow + gap, r + OwnRow - l);
        }

        bool Turned(int l, int r, int at)
        {
            int way = _ui.Button(l, at, OwnRow, OwnRow, "<") ? -1 : _ui.Button(r, at, OwnRow, OwnRow, ">") ? 1 : 0;
            if (way == 0) return false;
            Play("select", way * 2);
            TurnMonster(room, local, way);
            return true;
        }

        bool OwnBuild(int l, int at, int width)
        {
            if (!_ui.Button(l, at, width, OwnRow, SeatBuildName(guest), Builds.Complete(_content, guest) ? null : Ui.Gold)) return false;
            OpenBuild(local);
            return true;
        }

        // Upright: the character above with its buttons at the sides, and below the names with the whole width of the card.
        bool DrawStacked(int step)
        {
            int nameY = (int)(window.Y + window.Height) + CardMargin, rowY = nameY + WordTall + 2, middle = (int)(window.Y + (window.Height - OwnRow) / 2), width = w - 2 * CardMargin;
            void Line(string text, int at, int high, Color ink) => _font.CenterIn(text, x + CardMargin, at, width, high, ink, 0);
            if (step < 0 && source < 0)
            {
                Line(_content.Monsters[kind].Name, nameY, WordTall, Ui.Bright);
                return Turned(x + CardMargin, x + w - CardMargin - OwnRow, middle) || OwnBuild(x + CardMargin, rowY + 1, width);
            }
            if (step >= 0 && pad is not null)
            {
                bool alone = pad.State.Shape is PadLook.JoyConLeft or PadLook.JoyConRight;
                int before = InputMap.Pad + (alone ? 14 : 4), after = InputMap.Pad + (alone ? 15 : 5);
                DrawGlyph(before, pad.State.Kind, x + CardMargin + GlyphWidth(before, pad.State.Kind) / 2f, middle + OwnRow / 2f);
                DrawGlyph(after, pad.State.Kind, x + w - CardMargin - GlyphWidth(after, pad.State.Kind) / 2f, middle + OwnRow / 2f);
                Line(step == 0 ? _content.Monsters[kind].Name : BuildName(guest.Build), nameY, WordTall, Ui.Bright);
                string confirm = _content.Text(step == 0 || guest.Build == Builds.Custom ? "localPick" : "localReady");
                float ink = Math.Min(_font.InkWidth(confirm), width - GlyphTall - CardMargin), first = x + (w - ink - CardMargin - GlyphTall) / 2;
                DrawGlyph(InputMap.Pad + PadState.Accept(pad.State.Kind), pad.State.Kind, first + GlyphTall / 2f, rowY + 1 + OwnRow / 2f);
                _font.StartAt(confirm, first + GlyphTall + CardMargin, rowY + 1 + OwnRow / 2f, ink + 1, Ui.Gold);
                return false;
            }
            if (told) DrawPadLook(pad is not null ? (int)pad.State.Shape : (int)PadLook.Other, x + w - 2 - PadW, (int)(window.Y + Math.Max(0, (window.Height - PadH) / 2)), lost ? Color.White with { A = 90 } : null);
            Line(_content.Monsters[kind].Name, nameY, WordTall, Ui.Bright);
            Line(lost ? _content.Text("stateWaitPad") : _content.Text("localIsReady", BuildName(guest.Build)), rowY + 1, OwnRow, Ui.Gold);
            return false;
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

    /// <summary>What was chosen for a build, side by side or in two rows.</summary>
    /// <param name="group">Of the icons: "power_" or "protocol_".</param>
    private void DrawWeapons(string group, string[] chosen, int now, float middle, int top, int room)
    {
        var (columns, gap, _) = WeaponCells(chosen.Length, room);
        int whole = columns * (SmallCell + gap) - gap, left = (int)MathF.Round(middle - whole / 2f);
        float beat = 0.5f + 0.5f * MathF.Sin((float)_now * 6);
        for (int i = 0; i < chosen.Length; i++)
        {
            int x = left + i % columns * (SmallCell + gap), y = top + i / columns * (SmallCell + gap);
            Ui.Box(x, y, SmallCell, SmallCell, SlotFill, i == now ? Ui.Gold with { A = (byte)(150 + 105 * beat) } : Ui.Border);
            if (chosen[i] != "") Icon(group + chosen[i], x + 1, y + 1, size: SmallCell - 2);
            else _font.CenterIn("?", x, y, SmallCell, SmallCell, Ui.Soft, 1);
        }
    }

    /// <summary>One weapon after the other and then the improvements, on the whole card: the one being chosen is large, between the buttons that change it (asked for by Igor).</summary>
    /// <param name="weapons">How many of <paramref name="all"/>, the first ones, are weapons.</param>
    private void DrawPickingBuild(PadState pad, string[] all, int at, int weapons, int x, int y, int w, int high)
    {
        Raylib.DrawRectangle(x, y, w, high, Ui.Panel with { A = 255 });
        Raylib.DrawRectangle(x, y, w, high, SlotFill with { A = 120 });
        bool weapon = at < weapons, alone = pad.Shape is PadLook.JoyConLeft or PadLook.JoyConRight;
        string group = weapon ? "power_" : "protocol_";
        string[] chosen = weapon ? all[..weapons] : all[weapons..];
        int now = weapon ? at : at - weapons;
        int before = InputMap.Pad + (alone ? 14 : 4), after = InputMap.Pad + (alone ? 15 : 5), accept = InputMap.Pad + PadState.Accept(pad.Kind);
        float sideA = GlyphWidth(before, pad.Kind) / 2f, sideB = GlyphWidth(after, pad.Kind) / 2f, middle = x + w / 2f;
        // From the top: which one it is, the picture between the buttons with the one that confirms, its name, and all of them where there is room.
        int cells = WeaponCells(chosen.Length, w - 2 * CardMargin).Height, words = 2 * WordTall + 4;
        bool under = w < 2 * (sideA + sideB) + SlotSize + GlyphTall + 2 * CardMargin + 6 && high >= words + SmallCell + GlyphTall + 4; // the buttons have a row of their own on a narrow card, if it is tall enough
        int big = high >= words + SlotSize + (under ? GlyphTall + 4 : 0) ? SlotSize : SmallCell;
        if (!under && w < 2 * (sideA + sideB) + big + GlyphTall + 11) big = SmallCell;
        int used = 2 * WordTall + big + (under ? GlyphTall + 2 : 0);
        bool listed = high >= used + cells + 4 * 2 + 2;
        if (listed) used += cells;
        int parts = listed ? 3 : 2, gap = Math.Clamp((high - used) / (parts + 2), 1, CardMargin), top = y + Math.Max(0, (high - used - gap * parts) / 2);
        _font.CenterIn(_content.Text(weapon ? "buildWeaponAt" : "buildImprovementAt", $"{now + 1}/{chosen.Length}"), x + CardMargin, top, w - 2 * CardMargin, WordTall, Ui.Soft, 0);
        top += WordTall + gap;
        // Beside the picture the whole row is in the middle.
        int left = (int)MathF.Round(under ? middle - big / 2f : middle - (2 * (sideA + sideB) + big + GlyphTall + 9) / 2 + 2 * sideA + 3);
        float row = top + big / 2f;
        Ui.Box(left, top, big, big, SlotFill, Ui.Gold);
        int inset = big == SlotSize ? 2 : 1;
        if (chosen[now] != "") Icon(group + chosen[now], left + inset, top + inset, size: big - 2 * inset);
        void Name() => _font.CenterIn(AboutPick(weapon, chosen[now]).Name, x + CardMargin, top, w - 2 * CardMargin, WordTall, Ui.Gold, 0);
        if (under)
        {
            top += big + gap;
            Name();
            top += WordTall + 2;
            row = top + GlyphTall / 2f;
            DrawGlyph(before, pad.Kind, x + CardMargin + sideA, row);
            DrawGlyph(accept, pad.Kind, middle, row);
            DrawGlyph(after, pad.Kind, x + w - CardMargin - sideB, row);
            top += GlyphTall + gap;
        }
        else
        {
            DrawGlyph(before, pad.Kind, left - 3 - sideA, row);
            DrawGlyph(after, pad.Kind, left + big + 3 + sideB, row);
            DrawGlyph(accept, pad.Kind, left + big + 6 + 2 * sideB + GlyphTall / 2f, row);
            top += big + gap;
            Name();
            top += WordTall + gap;
        }
        if (listed) DrawWeapons(group, chosen, now, middle, top, w - 2 * CardMargin);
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

    /// <summary>What each controller is choosing: 0 the character, 1 the build, and from 2 on each weapon and then each improvement of a custom build, one after the other.</summary>
    private readonly Dictionary<int, int> _padSteps = [];
    /// <summary>The weapons and then the improvements that each controller is choosing; an empty one is still to come.</summary>
    private readonly Dictionary<int, string[]> _padWeapons = [];

    /// <summary>Whether the owner of this place is still choosing with its controller, and what, as in <see cref="_padSteps"/>; -1 is nothing.</summary>
    private int Picking(CoopSession room, int local) =>
        !_localMode || room.Stage != CoopStage.Lobby || local >= _localSources.Count || _localSources[local] < 0 || room.Locals[local].Ready ? -1 : _padSteps.GetValueOrDefault(_localSources[local]);

    private void StartWeapons(int id, Guest guest)
    {
        (int weapons, int improvements) = Builds.Needed(_content, guest);
        string[] had = Builds.Weapons(_content, guest.Weapons, guest.Monster), more = Builds.Improvements(_content, guest.Improvements);
        _padWeapons[id] = [.. Enumerable.Range(0, weapons).Select(i => i < had.Length ? had[i] : ""), .. Enumerable.Range(0, improvements).Select(i => i < more.Length ? more[i] : "")];
    }

    /// <summary>The weapon, or the improvement, after this one that is in no other place of the build.</summary>
    private string NextChoice(Guest guest, string[] chosen, int place, int turn)
    {
        string own = _content.Monsters.First(m => m.Id == guest.Monster).Power;
        string[] all = [.. (place < Builds.Needed(_content, guest).Weapons
            ? _content.Powers.Select(p => p.Id).Where(id => id != own && WeaponShut(id) == "")
            : _content.Protocols.Where(p => p.Stat != "random").Select(p => p.Id).Where(id => UpgradeShut(id) == "")).Where(id => !chosen.Where((_, i) => i != place).Contains(id))];
        int at = Array.IndexOf(all, chosen[place]);
        return all[at < 0 ? 0 : (at + turn + all.Length) % all.Length];
    }

    /// <summary>Goes to one of the places of the build. An empty one already shows something, so that confirming it is choosing it.</summary>
    private void PickPlace(CoopSession room, int local, int id, int place)
    {
        _padSteps[id] = place + 2;
        string[] mine = _padWeapons[id];
        if (mine[place] == "") mine[place] = NextChoice(room.Locals[local], mine, place, 1);
        KeepPicks(room, local, mine);
    }

    private void KeepPicks(CoopSession room, int local, string[] mine)
    {
        int weapons = Builds.Needed(_content, room.Locals[local]).Weapons;
        UpdateLocalSeat(room, local, weapons: string.Join(',', mine.Take(weapons).Where(m => m != "")), improvements: string.Join(',', mine.Skip(weapons).Where(m => m != "")));
    }

    /// <summary>The next open character of a seat.</summary>
    private void TurnMonster(CoopSession room, int local, int turn)
    {
        MonsterDef[] open = [.. _content.Monsters.Where(RoomMonsterOpen)];
        int at = Math.Max(0, Array.FindIndex(open, m => m.Id == room.Locals[local].Monster));
        UpdateLocalSeat(room, local, monster: open[(at + turn + open.Length) % open.Length].Id);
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
                _padSteps[id] = 1;
                if (guest.Build == Builds.Custom) { StartWeapons(id, guest); _padSteps[id] = 1 + _padWeapons[id].Length; }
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
                if (step == 1 && custom) StartWeapons(id, guest);
                if (step == 0) _padSteps[id] = 1;
                else if (custom && step - 1 < _padWeapons[id].Length) PickPlace(room, local, id, step - 1);
                else UpdateLocalSeat(room, local, ready: true);
            }
            else if (turn != 0 && step == 0)
            {
                TurnMonster(room, local, turn);
                Play("select", turn * 2);
            }
            else if (turn != 0 && step >= 2)
            {
                string[] mine = _padWeapons[id];
                mine[step - 2] = NextChoice(guest, mine, step - 2, turn);
                KeepPicks(room, local, mine);
                Play("select", turn * 2);
            }
            else if (turn != 0)
            {
                string[] all = RoomBuilds;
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
        // In two lines where the card is narrow.
        if (two)
        {
            List<string> words = SmallWrap(_content.Text("localConnect"), w - 2 * CardMargin);
            for (int i = 0; i < words.Count; i++) _smallFont.Draw(words[i], x + (w - SmallWidth(words[i])) / 2, line + WordTall + CardMargin + i * SmallLine, Ui.Soft);
        }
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
        // How many weapons and improvements is only asked where the rules leave more than one answer.
        bool slots = _content.Coop.SlotChoices.Length > 1;
        int step = wide ? 0 : 24;
        (int x, int each) = Place(0);
        if (slots) { DrawSlotChoice(x, y, each, 21); y += step; }
        (x, each) = Place(1);
        int change = Picker(x, y, _content.Maps[_map].Name);
        if (change != 0)
        {
            do _map = (_map + change + _content.Maps.Length) % _content.Maps.Length;
            while (!RoomMapOpen(_map));
        }
        if (!RoomDifficultyOpen(_map, _difficulty)) _difficulty = 0;
        (x, each) = Place(2);
        y += step;
        string[] names = [.. Enumerable.Range(0, 3).Select(d => RoomDifficultyOpen(_map, d) ? _content.Difficulties[d].Name : "-")];
        var places = PartsFor(x, each, 2, names);
        for (int d = 0; d < 3; d++)
        {
            bool open = RoomDifficultyOpen(_map, d);
            (int at, int wideOne) = places[d];
            if (_ui.Button(at, y, wideOne, 21, names[d], d == _difficulty ? Ui.Gold : null) && open) { PlayChoice(d * 2); _difficulty = d; }
        }
        room.Choose(new RunSetup(_seed, _map, _difficulty, CoopSlots));

        // Lying down the three are in one row, each as wide as what it has inside asks for; the last one ends at the right edge.
        (int X, int Width) Place(int part)
        {
            if (!wide) return (_sheet.Left, _sheet.Width);
            if (!slots) return part == 1 ? (_sheet.Left, _sheet.Width / 2 - 2) : (_sheet.Left + _sheet.Width / 2 + 2, _sheet.Width - _sheet.Width / 2 - 2);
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
