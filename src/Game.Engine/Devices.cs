using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// What changes with the device in use, a finger, a keyboard with a mouse or a controller: the pointer, the help over the controls, the lit place of the menus and the vibration.
public sealed partial class GameApp
{
    private static readonly Color Lit = new(255, 246, 200, 255);
    private readonly Vibrator _vibrator = new();
    /// <summary>For automated checks.</summary>
    public Vibrator Vibrator => _vibrator;
    /// <summary>For automated checks: the place that the controller is on.</summary>
    public Content Content => _content;
    public Rectangle? LitPlace => _ui.Lit;
    /// <summary>For automated checks: every focus border shown this frame.</summary>
    public IReadOnlyList<Rectangle> FocusedPlaces => _focusSeen;
    /// <summary>How many places of this device are taken in the room, for checks.</summary>
    public int SeatsTaken => _coop?.LocalCount ?? 0;
    private readonly List<Rectangle> _focusSeen = [];
    public Device Using => _input.Device;

    private bool _pausePressed;
    private int _pauseBy; // the seat of this device that asked for the last pause
    private Scene _sceneWas;
    private double _sceneSince, _noticeUntil;
    private string _notice = "";

    private bool ByTouch => _input.Device == Device.Touch;
    /// <summary>Something to know, over any screen, for a moment.</summary>
    private void Notify(string text) => (_notice, _noticeUntil) = (text, _now + 3.5);

    /// <summary>After the input is read and before anything is drawn.</summary>
    private void BeginDevices()
    {
        if (_scene != _sceneWas)
        {
            (_sceneWas, _sceneSince) = (_scene, _now);
            if (_scene == Scene.Online) _versionAsked = false;
            if (_scene != Scene.Play) { StopSkip(); _vibrator.Behind(null, 0, 0, 0, 0); }
            if (_scene == Scene.Pause) _vibrator.Stop(_platform);
        }
        _platform.HidePointer(_input.Device == Device.Pad);
        _vibrator.Update(_now, _platform);
        (_input.StickShown, _input.ButtonsShown) = (ByTouch, ByTouch);
        _pausePressed = _input.Pause;
        if (_pausePressed)
        {
            _pauseBy = 0;
            for (int local = 1; InCoop && local < _coop!.LocalCount; local++) if (LocalSeatSource(local) is >= 0 and var id && PadFor(id)?.Pressed(9) == true) _pauseBy = local;
        }
        if (_input.PadLost)
        {
            Notify(_content.Text("padLost"));
            // Friends do not stop because this one lost the controller.
            if (_scene == Scene.Play && !InCoop && !Staged && _sim is { Idle: false }) _scene = Scene.Pause;
        }
        // The browser may tell of the same Esc twice, as the end of the hold on the mouse and as a key.
        if (_pausePressed && _scene == Scene.Pause && _now - _sceneSince > 0.3)
        {
            Play("back");
            (_scene, _pausePressed) = (Scene.Play, false);
            _clock.Reset();
        }
        _focusSeen.Clear();
        // The owner of a screen went away with its controller: nobody else could leave it.
        bool alone = _coop is not { LocalCount: > 1 };
        if (!alone && _writing is { Source: >= 0 } lost && PadFor(lost.Source) is null) _writing = null;
        if (_editLocal >= 0 && LocalSeatSource(_editLocal) is >= 0 and var editor && PadFor(editor) is null) { _editLocal = -1; _buildPage = false; _writing = null; }
        int localCount = InCoop ? _coop!.LocalCount : 1;
        int cardSeat = _scene == Scene.Play && !Staged && _sim is { } shown && localCount <= 1 ? ActiveCardSeat(shown) : -1;
        bool choosing = _writing is not null || _scene != Scene.Play || Staged || (_scene == Scene.Play && _sim is { } choosingSim && Choosing(choosingSim));
        _ui.BackWords = [_content.Text("back"), _content.Text("cancel"), _content.Text("resume")];
        Vector2? tap = TapIn(_view), backTap = null;
        int screen = _writing is null ? (int)_scene : -2;
        MenuPress press = _input.Menu;
        bool swallowed = _input.Pad is { } activePad && _padSwallow.Contains(activePad.State.Id);
        if (swallowed) press = default;
        // Who still chooses on their own card does not walk through the room.
        bool lights = _input.Device == Device.Pad && choosing && !_input.Listening && !(swallowed && _localMode && _scene == Scene.Room && _editLocal < 0);
        void RouteOwner(int source)
        {
            if (alone) return; // everything in the hands is of the same person
            if (source >= 0)
            {
                PadReader? pad = _padSwallow.Contains(source) ? null : PadFor(source);
                press = pad is null ? default : pad.Menu;
                // Anybody may close what is not theirs, so nothing gets stuck.
                press = press with { Back = press.Back || _input.KeyMenu.Back };
                lights = pad is not null && !_input.Listening;
                (tap, backTap) = (null, tap);
            }
            else
            {
                press = _input.KeyMenu;
                lights = _input.Device != Device.Touch && !_input.Listening;
            }
        }
        if (_writing is { } typing)
        {
            screen = -2;
            RouteOwner(typing.Source);
        }
        else if (cardSeat >= 0)
        {
            // Only the owner of this seat answers its panel: its controller, or the keyboard/touch for seat 1.
            screen = (int)_scene * 16 + cardSeat;
            RouteOwner(LocalSeatSource(cardSeat));
        }
        else if (_scene == Scene.Room && _editLocal >= 0 && _coop is { Stage: CoopStage.Lobby } editRoom && _editLocal < editRoom.LocalCount)
        {
            screen = (_buildPage ? 2000 : 1000) + _editLocal;
            RouteOwner(LocalSeatSource(_editLocal));
        }
        _ui.Begin(tap, screen, lights, press, backTap);
        _ui.Pointer = _input.Device != Device.Pad && _input.Hover is { } over ? _view.ToVirtual(over) : null;
    }

    /// <summary>Over everything: the place that the controller is on, with the buttons that act on this screen.</summary>
    private void EndDevices()
    {
        bool lit = _ui.End();
        Color color = Raylib.ColorLerp(Ui.Gold, Lit, 0.5f + 0.5f * MathF.Sin((float)_now * 6));
        foreach (Ui.Focus focus in _ui.Focused)
        {
            Rectangle at = focus.At;
            _focusSeen.Add(at);
            Raylib.DrawRectangleLinesEx(new Rectangle(at.X - 2, at.Y - 2, at.Width + 4, at.Height + 4), 2, color);
            Raylib.DrawRectangleRec(at, color with { A = 26 });
            if (!focus.Main) continue;
            // Accepting and going back need no mark, everybody knows them (Igor). Only the shoulder buttons are shown, over what they turn.
            if (focus.Previous is { } previous) Corner(InputMap.Pad + 4, previous.X + previous.Width / 2, previous.Y - 2);
            if (focus.Next is { } next) Corner(InputMap.Pad + 5, next.X + next.Width / 2, next.Y - 2);
        }
        if (_now < _noticeUntil)
        {
            var lines = GameFont.Wrap(_notice, Math.Min(_view.Width - 24, 260));
            int w = lines.Max(l => GameFont.Width(l)) + 14, x = (_view.Width - w) / 2, tall = lines.Count * 11 + 8, over = _sheet.Top - TitleGap - 8 - tall;
            // Above the sheet where there is room, so that it covers nothing.
            int y = _scene != Scene.Play && _view.Wide && over >= 4 ? over / 2 : _view.Height / 3;
            Ui.Box(x, y, w, tall, Ui.Panel with { A = 250 }, Ui.Gold);
            for (int i = 0; i < lines.Count; i++) _font.Center(lines[i], _view.Width / 2f, y + 4 + i * 11, Ui.Gold);
        }

        void Corner(int input, float x, float y)
        {
            float half = GlyphWidth(input, _input.Kind) / 2f + 1;
            DrawGlyph(input, _input.Kind, Math.Clamp(x, half, _view.Width - half), Math.Clamp(y, 8, _view.Height - 8));
        }
    }

    // ---- Vibration -----------------------------------------------------------------------------------------------

    private float StrengthOf(VibrationLevel level) => level switch
    {
        VibrationLevel.Normal => _content.Controls.VibrateNormal, VibrationLevel.Low => _content.Controls.VibrateLow, VibrationLevel.VeryLow => _content.Controls.VibrateVeryLow, _ => 0,
    };

    /// <summary>Whatever is in the hands vibrates: the controller, or the phone when it is played by touch.</summary>
    private void Vibrate(string id) { if (InHands is { } it) Vibrate(id, it.Pad, it.Level); }

    /// <summary>The controller, or -1 for the phone, and the strength chosen for it.</summary>
    private (int Pad, VibrationLevel Level)? InHands =>
        _input.Device == Device.Pad && _input.Pad is { } pad ? (pad.State.Id, _profile.PadVibration) : ByTouch && _platform.PhoneVibrates ? (-1, _profile.PhoneVibration) : null;

    private Structure? _charging;
    private float _charged;
    private double _tuneAt = -1;

    /// <summary>What goes on and is felt: a tower being charged, a boss being called and the beat of the music in its fight. After the steps of a frame.</summary>
    private void FeelRun(Simulation sim)
    {
        (VibrationDef? def, float part) = (null, 0);

        // A tower grows while it is charged, stops for an instant and answers. What takes a moment only answers.
        Structure? now = Core.Systems.StructureSystem.ChargedBy(sim, sim.Player);
        if (_charging is { } was && now != was && was.Charge <= 0 && _charged + _stepTime + 0.02f >= Core.Systems.StructureSystem.Needs(sim, was.Kind)) Vibrate("done");
        (_charging, _charged) = (now, now?.Charge ?? 0);
        if (now is not null && Core.Systems.StructureSystem.Needs(sim, now.Kind) is >= 1 and var need) (def, part) = (_content.Vibration("tower"), now.Charge / need);

        bool coming = sim.Entrance is { Waiting: true };
        if (coming)
        {
            Entrance e = sim.Entrance!;
            // It grows with the beats of the heart: stronger at each, and a little less until the next.
            float beat = Beat(MathF.Min(e.Age, e.Last), e.Seconds, out _);
            (def, part) = (_content.Vibration("summon"), Math.Clamp(e.Age / e.Seconds, 0, 1) * (0.7f + 0.3f * beat));
        }
        if (Choosing(sim) || sim.Outcome != Outcome.Running) def = null;
        _vibrator.Behind(def, part, InHands is { } it ? StrengthOf(it.Level) : 0, InHands?.Pad ?? -1, _content.Controls.VibratePhoneMin);

        // The place in the tune comes from the sound itself, so a slow frame never puts them apart.
        double at = _audio.Tune == "music_" + sim.Area.Id ? _audio.Position : -1, before = _tuneAt;
        _tuneAt = at;
        if (_profile.NoBossRhythm || coming || Choosing(sim) || at < 0 || before < 0 || !sim.Bosses.Any(b => sim.World.IsAlive(b))) return;
        Beats beats = _content.Beats[sim.MapIndex];
        double passed = (at - before + beats.Length) % beats.Length;
        if (passed < 0.3 && beats.Fell(before, at)) Vibrate("beat");
    }

    private void Vibrate(string id, int pad, VibrationLevel level) =>
        _vibrator.Play(_content.Vibration(id), StrengthOf(level), _now, _platform, pad, _content.Controls.VibratePhoneMin);

    // ---- Keys and buttons, as pictures ---------------------------------------------------------------------------

    private static readonly string[] XboxNames = ["A", "B", "X", "Y", "LB", "RB", "LT", "RT", "View", "Menu", "L3", "R3"];
    private static readonly string[] PlayStationNames = ["", "", "", "", "L1", "R1", "L2", "R2", "Share", "Opt.", "L3", "R3"];
    // By place: the one below is B and the one on the right is A.
    private static readonly string[] NintendoNames = ["B", "A", "Y", "X", "L", "R", "ZL", "ZR", "-", "+", "L3", "R3"];

    /// <summary>What is written on a key or button; the cross, the sticks and the arrows are drawn.</summary>
    private string NameOf(int input, PadKind kind)
    {
        if (input >= InputMap.Stick) return input < InputMap.Stick + 4 ? "L" : "R";
        if (input >= InputMap.Pad)
        {
            int button = input - InputMap.Pad;
            string[] names = kind switch { PadKind.PlayStation => PlayStationNames, PadKind.Nintendo => NintendoNames, _ => XboxNames };
            return button < names.Length ? names[button] : button is >= 12 and <= 15 ? "" : $"{button}";
        }
        if (input >= InputMap.Mouse) return $"M{input - InputMap.Mouse + 1}";
        return input switch
        {
            32 => _content.Text("keySpaceShort"), 256 => "Esc", 257 or 335 => "Enter", 258 => "Tab", 259 => _content.Text("keyBackspace"), 260 => "Ins", 261 => "Del",
            >= 262 and <= 265 => "", 266 => "PgUp", 267 => "PgDn", 268 => "Home", 269 => "End", 280 => "Caps", >= 290 and <= 314 => $"F{input - 289}",
            >= 320 and <= 329 => $"N{input - 320}", 330 => "N.", 331 => "N/", 332 => "N*", 333 => "N-", 334 => "N+",
            340 or 344 => "Shift", 341 or 345 => "Ctrl", 342 or 346 => "Alt", > 32 and < 127 => ((char)input).ToString(), _ => $"#{input}",
        };
    }

    private static bool RoundButton(int input) => input is >= InputMap.Pad and < InputMap.Pad + 4;
    private static bool Picture(int input) => input is >= 262 and <= 265 or >= InputMap.Mouse and < InputMap.Mouse + 3 or >= InputMap.Pad + 12 and <= InputMap.Pad + 15;

    private int GlyphWidth(int input, PadKind kind) => RoundButton(input) || Picture(input) ? GlyphTall : input >= InputMap.Stick ? 20 : Math.Max(GlyphTall, (int)MathF.Ceiling(_font.InkWidth(NameOf(input, kind))) + 8);

    private const int GlyphTall = 14;

    /// <summary>A key or button as the person sees it on the device, around this place: its edges on whole pixels, one pixel of border all around and what it says in its exact middle.</summary>
    private void DrawGlyph(int input, PadKind kind, float cx, float cy)
    {
        int width = GlyphWidth(input, kind);
        float left = MathF.Round(cx - width / 2f), top = MathF.Round(cy - GlyphTall / 2f);
        Vector2 at = new(left + width / 2f, top + GlyphTall / 2f);
        (cx, cy) = (at.X, at.Y);
        Color dark = new(18, 20, 34, 255), edge = new(230, 234, 246, 255);
        if (RoundButton(input))
        {
            int place = input - InputMap.Pad;
            Raylib.DrawCircleV(at, GlyphTall / 2f, edge);
            Raylib.DrawCircleV(at, GlyphTall / 2f - 1, dark);
            if (kind == PadKind.PlayStation) { Shape(place, at); return; }
            Color own = kind == PadKind.Nintendo ? edge : place switch { 0 => new(120, 220, 120, 255), 1 => new(255, 110, 100, 255), 2 => new(110, 180, 255, 255), _ => new(255, 214, 90, 255) };
            _font.CenterIn(NameOf(input, kind), left, top, width, GlyphTall, own, 1);
            return;
        }
        if (input is >= InputMap.Mouse and < InputMap.Mouse + 3)
        {
            // A mouse with one of its buttons lit.
            Raylib.DrawRectangleRounded(new Rectangle(cx - 6, top, 12, GlyphTall), 0.8f, 6, edge);
            Raylib.DrawRectangleRounded(new Rectangle(cx - 5, top + 1, 10, GlyphTall - 2), 0.8f, 6, dark);
            (float x, float w) = (input - InputMap.Mouse) switch { 0 => (cx - 4.5f, 4f), 1 => (cx + 0.5f, 4f), _ => (cx - 1.5f, 3f) };
            Raylib.DrawRectangleRec(new Rectangle(cx - 5, cy - 0.5f, 10, 0.7f), edge);
            Raylib.DrawRectangleRec(new Rectangle(x, top + 2, w, 3.6f), Ui.Gold);
            return;
        }
        Raylib.DrawRectangleRounded(new Rectangle(left, top, width, GlyphTall), 0.4f, 4, edge);
        Raylib.DrawRectangleRounded(new Rectangle(left + 1, top + 1, width - 2, GlyphTall - 2), 0.4f, 4, dark);
        if (input is >= 262 and <= 265) { Arrow(at, input switch { 262 => 3, 263 => 2, 264 => 1, _ => 0 }, 4, edge); return; }
        if (input is >= InputMap.Pad + 12 and <= InputMap.Pad + 15)
        {
            Color rest = new(110, 116, 140, 255);
            Raylib.DrawRectangleRec(new Rectangle(cx - 4.5f, cy - 1.5f, 9, 3), rest);
            Raylib.DrawRectangleRec(new Rectangle(cx - 1.5f, cy - 4.5f, 3, 9), rest);
            Vector2 way = Way(input - InputMap.Pad - 12);
            Raylib.DrawRectangleRec(new Rectangle(cx - 1.5f + way.X * 3, cy - 1.5f + way.Y * 3, 3, 3), Ui.Gold);
            return;
        }
        if (input >= InputMap.Stick)
        {
            _font.CenterIn(NameOf(input, kind), left + 2, top, 9, GlyphTall, edge, 0);
            Arrow(at + new Vector2(4.5f, 0), (input - InputMap.Stick) % 4, 3, Ui.Gold);
            return;
        }
        _font.CenterIn(NameOf(input, kind), left, top, width, GlyphTall, edge, 1);
    }

    private static Vector2 Way(int way) => way switch { 0 => new(0, -1), 1 => new(0, 1), 2 => new(-1, 0), _ => new(1, 0) };

    private static void Arrow(Vector2 at, int way, float size, Color color)
    {
        Vector2 ahead = Way(way), side = new(ahead.Y, -ahead.X);
        Vector2 tip = at + ahead * size * 0.7f, back = at - ahead * size * 0.6f;
        Raylib.DrawTriangle(tip, back + side * size * 0.8f, back - side * size * 0.8f, color);
        Raylib.DrawTriangle(tip, back - side * size * 0.8f, back + side * size * 0.8f, color);
    }

    /// <summary>Cross, circle, square and triangle, in their colours.</summary>
    private static void Shape(int place, Vector2 at)
    {
        switch (place)
        {
            case 0:
                Raylib.DrawLineEx(at + new Vector2(-3, -3), at + new Vector2(3, 3), 1.2f, new(130, 180, 255, 255));
                Raylib.DrawLineEx(at + new Vector2(-3, 3), at + new Vector2(3, -3), 1.2f, new(130, 180, 255, 255));
                break;
            case 1: Raylib.DrawRing(at, 2.6f, 3.8f, 0, 360, 20, new(255, 110, 110, 255)); break;
            case 2: Raylib.DrawRectangleLinesEx(new Rectangle(at.X - 3.2f, at.Y - 3.2f, 6.4f, 6.4f), 1.2f, new(255, 150, 215, 255)); break;
            default:
                Color green = new(110, 230, 180, 255);
                Vector2 top = at + new Vector2(0, -4.2f), left = at + new Vector2(-4, 2.6f), right = at + new Vector2(4, 2.6f);
                Raylib.DrawLineEx(top, left, 1.2f, green);
                Raylib.DrawLineEx(left, right, 1.2f, green);
                Raylib.DrawLineEx(right, top, 1.2f, green);
                break;
        }
    }

    private InputMap MapInUse => _profile.Map(_input.Device == Device.Pad ? _input.Kind.ToString() : InputReader.KeysMap);

    /// <summary>The first words of a run, for a finger; the keys and buttons are in Teclas e botões.</summary>
    private (string First, string Second, string Third) OpeningWords()
    {
        if (OneHanded) return (_content.Text("hintSlide"), _content.Text("hintTap"), _content.Text("hintTwice"));
        return (_content.Text("hint"), _content.Text("hint2"), _content.Text(ChaseView ? "hintLook" : "hint3"));
    }

    // ---- Typing with a controller --------------------------------------------------------------------------------

    private sealed class Typing(string title, string text, Action<string> done, int source = -1)
    {
        public string Title => title;
        public string Text { get; set; } = text;
        public Action<string> Done => done;
        public int Source => source;
        public bool Large { get; set; } = true;
    }

    private Typing? _writing;
    private const int MostTyped = 24;
    private static readonly string[] Letters = ["1234567890", "qwertyuiop", "asdfghjkl-", "zxcvbnm._ "];

    /// <summary>Asks for a text: on a keyboard drawn on the screen for a controller, and in the box of the page for the others.</summary>
    private void AskText(string title, string current, Action<string> done)
    {
        if (_input.Device == Device.Pad || !_platform.HasText)
        {
            int source = _input.Device == Device.Pad && _input.Pad is { } pad ? pad.State.Id : -1;
            _writing = new Typing(title, current, done, source);
            _ui.Relight();
        }
        else _platform.Ask(title, current, done);
    }

    private void DrawTyping(Typing typing)
    {
        Backdrop();
        int w = Math.Min(_view.Width - 10, 290), each = w / 10, x = (_view.Width - each * 10) / 2, tall = _view.Wide ? 20 : 24, y = _view.Wide ? 8 : 40;
        foreach (string line in GameFont.Wrap(typing.Title, _view.Width - 20).Take(2)) { Heading(line, _view.Width / 2, y); y += 14; }
        Ui.Box(x, y, each * 10, 20, Ui.Panel, Ui.Gold);
        _font.Center(typing.Text + ((int)(_now * 2) % 2 == 0 ? "_" : " "), _view.Width / 2, y + 5, Ui.Bright);
        y += 26;
        string? add = null;
        foreach (string row in Letters)
        {
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i] == ' ') continue; // the space has a button of its own
                string letter = typing.Large ? row[i].ToString().ToUpperInvariant() : row[i].ToString();
                if (_ui.Button(x + i * each, y, each - 2, tall - 2, letter)) add = letter;
            }
            y += tall;
        }
        int third = each * 10 / 3;
        if (_ui.Button(x, y, third - 2, tall - 2, typing.Large ? "ABC > abc" : "abc > ABC")) typing.Large = !typing.Large;
        if (_ui.Button(x + third, y, third - 2, tall - 2, _content.Text("keySpace"))) add = " ";
        bool erase = _ui.Button(x + third * 2, y, third - 2, tall - 2, _content.Text("keyBackspace"));
        // What fingers expect of a controller: the button on the left erases (only the owner of this typing).
        PadReader? owner = typing.Source >= 0 ? PadFor(typing.Source) : null;
        if (owner is not null)
        {
            erase |= owner.Pressed(2);
            DrawGlyph(InputMap.Pad + 2, owner.State.Kind, x + third * 3 - 6, y + 1);
        }
        if (erase && typing.Text != "") typing.Text = typing.Text[..^1];
        if (add is not null && typing.Text.Length < MostTyped) { typing.Text += add; Play("tap"); }
        int bottom = _view.Height - 28;
        if (_ui.Button(8, bottom, 60, 24, _content.Text("cancel"))) { Play("back"); _writing = null; return; }
        bool confirmPause = typing.Source >= 0 ? owner is not null && owner.Pressed(9) : _pausePressed;
        if (!_ui.Button(_view.Width - 88, bottom, 80, 24, _content.Text("typed"), Ui.Bright) && !confirmPause) return;
        Play("tap");
        _writing = null;
        typing.Done(typing.Text);
    }

    // ---- Choosing the keys and buttons ---------------------------------------------------------------------------

    private bool _keysOfPad;
    private PadKind _keysKind;
    private int _keysPage;
    private (Act Act, int Slot)? _choosing;
    private double _choosingSince;

    private void OpenKeys()
    {
        (_scene, _keysOfPad, _keysKind, _keysPage, _choosing) = (Scene.Keys, _input.Device == Device.Pad, _input.Kind, 0, null);
    }

    private void DrawKeys()
    {
        Backdrop(0);
        Sheet s = OpenSheet(_content.Text("keys"));
        bool wide = _view.Wide;
        int full = s.Width, half = (full - 6) / 2, y = s.Top, right = s.Right - half;
        InputMap map = _profile.Map(_keysOfPad ? _keysKind.ToString() : InputReader.KeysMap);
        TakeChosen(map);
        bool open = _choosing is null;
        if (_ui.Button(s.Left, y, half, 18, _content.Text("keysKeyboard"), _keysOfPad ? null : Ui.Gold) && open) { Play("select"); (_keysOfPad, _keysPage) = (false, 0); }
        if (_ui.Button(right, y, half, 18, _content.Text("kind" + _keysKind), _keysOfPad ? Ui.Gold : null) && open)
        {
            // Touched again, it goes on to the next kind of controller.
            Play("select");
            if (_keysOfPad) _keysKind = (PadKind)(((int)_keysKind + 1) % Enum.GetValues<PadKind>().Length);
            (_keysOfPad, _keysPage) = (true, 0);
        }
        if (_ui.Tabs(new Rectangle(s.Left, y, half, 18), new Rectangle(right, y, half, 18)) != 0 && open) { Play("select"); (_keysOfPad, _keysPage) = (!_keysOfPad, 0); }
        Divide(s.Left, y + 20, full);
        y += 23;

        // Every action, then what belongs to the whole device.
        const int row = 20;
        int extra = _keysOfPad ? 4 : 3, count = InputMap.Actions + extra, columns = wide ? 2 : 1, each = wide ? half : full;
        int rows = Math.Max(1, (s.Bottom + 2 - y) / row), page = rows * columns, pages = (count + page - 1) / page;
        _keysPage = Math.Clamp(_keysPage, 0, pages - 1);
        for (int i = _keysPage * page; i < Math.Min(count, (_keysPage + 1) * page); i++)
        {
            int cell = i - _keysPage * page, x = s.Left + cell / rows * (each + 6), top = y + cell % rows * row;
            if (i < InputMap.Actions) DrawAction(map, (Act)i, x, top, each, open);
            else if (Extra(i - InputMap.Actions, x, top, each) && open) { }
        }

        if (FootBack() && open) { Play("back"); Persist(); _scene = Scene.Controls; }
        int turned = FootPages(_keysPage, pages);
        if (open) _keysPage = turned;
        if (_choosing is { } choosing) DrawChoosing(choosing.Act);

        bool Extra(int which, int x, int top, int w)
        {
            string label = which switch
            {
                0 => $"{_content.Text("cameraSpeed")}: {map.Speed}%",
                1 => $"{_content.Text("cameraInvert")}: {_content.Text(map.Invert ? "on" : "off")}",
                2 when _keysOfPad => $"{_content.Text("deadZone")}: {(map.DeadZone == 0 ? (int)MathF.Round(_content.Controls.PadDeadZone * 100) : map.DeadZone)}%",
                _ => _content.Text("keysReset"),
            };
            if (!_ui.Button(x, top, w, row - 2, label, which == extra - 1 ? Ui.Bright : null) || !open) return false;
            Play("tap");
            if (which == 0) map.Speed = Next([50, 75, 100, 125, 150, 200], map.Speed);
            else if (which == 1) map.Invert = !map.Invert;
            else if (which == 2 && _keysOfPad) map.DeadZone = Next([10, 15, 20, 30, 40], map.DeadZone == 0 ? (int)MathF.Round(_content.Controls.PadDeadZone * 100) : map.DeadZone);
            else
            {
                _profile.Maps.Remove(_keysOfPad ? _keysKind.ToString() : InputReader.KeysMap);
                Notify(_content.Text("keysResetDone"));
            }
            Persist();
            return true;
        }
        static int Next(int[] from, int now) => from.FirstOrDefault(v => v > now, from[0]);
    }

    private void DrawAction(InputMap map, Act act, int x, int y, int width, bool open)
    {
        int slot = Math.Min(40, (width - 62) / InputMap.Slots), first = x + width - slot * InputMap.Slots;
        Divide(x, y + 18.5f, width);
        _font.Draw(_content.Text("act" + act), x + 1, y + 4, Ui.Bright);
        int[] inputs = map.Of(act, _keysOfPad);
        for (int i = 0; i < InputMap.Slots; i++)
        {
            int at = first + i * slot;
            Ui.Box(at, y, slot - 2, 20, Ui.Panel, _choosing == (act, i) ? Ui.Gold : Ui.Border);
            if (i < inputs.Length) DrawGlyph(inputs[i], _keysKind, at + (slot - 2) / 2f, y + 10);
            else _font.CenterIn("+", at, y, slot - 2, 20, Ui.Soft);
            if (!_ui.Hit(at, y, slot - 2, 20, $"{act}{i}") || !open) continue;
            Play("tap");
            (_choosing, _choosingSince) = ((act, i), _now);
            _input.Listen(_platform);
        }
    }

    /// <summary>What was pressed takes the place that waits for it. Esc and Start give up: they always pause.</summary>
    private void TakeChosen(InputMap map)
    {
        if (_choosing is not { } choosing) return;
        // A finger has no key to give, so it gives up too.
        if (_now - _choosingSince > 0.25 && ByTouch && _input.Tap is not null || _now - _choosingSince > 8) { Stop(); return; }
        int input = _input.TakeFresh();
        if (input == 0) return;
        if (input is (int)KeyboardKey.Escape or InputMap.Pad + 9) { Stop(); return; }
        if (input >= InputMap.Pad != _keysOfPad) { _input.Listen(_platform); return; } // of the other device
        Act? other = map.Set(choosing.Act, choosing.Slot, input, _keysOfPad);
        if (other is { } changed) Notify(_content.Text("keysSwapped", _content.Text("act" + changed)));
        Play("select");
        Persist();
        Stop();

        void Stop() => (_choosing, _input.Listening) = (null, false);
    }

    private void DrawChoosing(Act act)
    {
        int w = Math.Min(_view.Width - 20, 270);
        var lines = GameFont.Wrap(_content.Text(_keysOfPad ? "keysPressPad" : "keysPress", _content.Text("act" + act)), w - 12);
        lines.AddRange(GameFont.Wrap(_content.Text("keysPressHelp"), w - 12));
        int h = lines.Count * 12 + 12, x = (_view.Width - w) / 2, y = (_view.Height - h) / 2;
        Raylib.DrawRectangle(0, 0, _view.Width, _view.Height, Color.Black with { A = 140 });
        Ui.Box(x, y, w, h, Ui.Panel with { A = 252 }, Ui.Gold);
        for (int i = 0; i < lines.Count; i++) _font.Center(lines[i], _view.Width / 2f, y + 6.5f + i * 12, i == 0 ? Ui.Gold : Ui.Bright);
    }
}
