using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// Which controls and which camera are in use, and the run played with one thumb.
public sealed partial class GameApp
{
    private readonly Thumb _thumb = new();
    private readonly OneHand _help = new();
    private double _askedAt = -9;

    /// <summary>A phone held upright has its own choices and defaults. A computer has one set, whatever the shape of its window.</summary>
    private bool HeldWide => (_heldWide ?? _view.Wide) || !_platform.Touch;
    private bool? _heldWide; // while one half of a split screen is in use, how the whole device is held
    private Hold HoldOf(bool wide) => wide ? _profile.Sideways : _profile.Upright;

    /// <summary>A phone on its side and a computer have one way to play (asked for by Igor): the stick, on the left, with the buttons and the view on the right.</summary>
    private static bool LaidDown(bool wide) => wide;

    /// <summary>One hand: nothing on the glass looks like a button, only the two powers, faint, in the corner.</summary>
    private bool Bare => OneHanded;

    private bool OneHanded => TouchSeat(0) && UsesOneHand(HeldWide) && !SplitActive; // half a screen needs the stick

    /// <summary>Whether this local player uses the glass. With several on the device, the last thing touched says nothing about one of them.</summary>
    private bool TouchSeat(int local) => InCoop && _coop!.LocalCount > 1 ? _platform.Touch && LocalSeatSource(local) < 0 : ByTouch;
    private bool ChaseView => UsesChase(HeldWide);

    private bool UsesOneHand(bool wide) => !LaidDown(wide) && HoldOf(wide).Controls switch
    {
        ControlsChoice.OneHand => true,
        ControlsChoice.Stick => false,
        _ => _content.Controls.TallOneHand != 0,
    };

    private bool UsesChase(bool wide) => HoldOf(wide).Camera switch
    {
        CameraChoice.Behind => true,
        CameraChoice.Above => false,
        _ => !_platform.Touch || (wide ? _content.Controls.WideAbove : _content.Controls.TallAbove) == 0,
    };

    /// <summary>On its side the stick follows the camera until the person chooses: controls.json says what each starts with, "dinâmico" in both (asked for by Igor).</summary>
    private bool FreeStick(bool wide) => !LaidDown(wide) ? !_profile.FixedStick : _profile.WideStick switch
    {
        StickChoice.Fixed => false,
        StickChoice.Free => true,
        _ => (UsesChase(wide) ? _content.Controls.WideFreeBehind : _content.Controls.WideFreeAbove) != 0,
    };

    private void ResetThumb()
    {
        _thumb.Reset(ToScreen(_sim?.Player.Facing ?? Vector2.UnitX));
        _help.Forget();
    }

    /// <summary>The thumb's slides and taps, and the help of the mode, as the input of a gamepad.</summary>
    private InputSnapshot SteerOneHand(InputSnapshot input, Simulation sim)
    {
        if (_input.Gamepad is not { } pad) { _help.Forget(); return input; }
        Controls c = _content.Controls;
        bool roll = input.Roll, ult = input.Ult;
        bool On(Vector2 at, Vector2 button) => Vector2.Distance(at, button) <= pad.ButtonRadius + 4;
        // With cards open, or their draw, a touch is for them and never for the hero.
        bool cards = Choosing(sim);
        bool twice = _input.SlideBegan is { } began && _thumb.Touch(_now, c, cards || _ui.Over(began) || On(began, pad.Roll) || On(began, pad.Ult));
        if (_input.ThumbTap is { } tap && !cards && !_ui.Over(tap))
        {
            if (On(tap, pad.Roll)) roll = true;
            else if (On(tap, pad.Ult)) ult = true;
            else _thumb.Tap(_now);
        }
        roll |= twice;

        _thumb.Steer(_input.Slide, c);
        _thumb.Hold(_input.ThumbDown, _now, c);

        Vector2 move = ToWorld(input.Move != Vector2.Zero ? input.Move : _thumb.Running || twice ? _thumb.Heading : Vector2.Zero);
        PlayerState body = InCoop && _coop!.Ghost is { } ghost ? ghost : sim.Player;
        if (_profile.NoWallRoll) _help.Forget();
        else if (_help.Unstick(sim, body, move, _delta) is { } way)
        {
            // The hero goes on in the direction of the roll.
            (roll, move) = (true, way);
            _thumb.Lead(ToScreen(way), c);
        }
        // Asked now and then, not at every frame: in co-op the answer takes a moment, and a special may find nobody to land on.
        if (!_profile.NoAutoUlt && _now - _askedAt > 0.25 && OneHand.NeedsUlt(sim)) (ult, _askedAt) = (true, _now);
        return new InputSnapshot(move, roll, ult);
    }

    private bool _controlsWide; // which way of holding the page shows

    private void OpenControls() => (_scene, _controlsWide) = (Scene.Controls, HeldWide);

    private void DrawControls()
    {
        Sheet s = Header("gameplay");
        bool wide = _controlsWide || !_platform.Touch;
        Hold hold = HoldOf(wide);
        int left = s.Left, full = s.Width, half = (full - 4) / 2, y = s.Top, next = 0;
        if (_platform.Touch)
        {
            // Each way of holding the phone has its own choices.
            if (_ui.Button(left, y, half, 21, _content.Text("upright"), wide ? null : Ui.Gold)) { Play("select"); _controlsWide = false; }
            if (_ui.Button(left + half + 4, y, half, 21, _content.Text("sideways"), wide ? Ui.Gold : null)) { Play("select"); _controlsWide = true; }
            if (_ui.Tabs(new Rectangle(left, y, half, 21), new Rectangle(left + half + 4, y, half, 21)) != 0) { Play("select"); _controlsWide = !_controlsWide; }
            Divide(left, y + 24, full);
            y += 28;
        }
        int wideStep = Math.Min(_platform.Compact ? 20 : 23, (s.Bottom - y) / 6), pitch = Math.Min(24, (s.Bottom - y) / 12); // up to twelve rows over the button that goes back
        bool Row(string text)
        {
            int i = next++;
            return _view.Wide ? _ui.Button(left + i % 2 * (half + 4), y + i / 2 * wideStep, half, wideStep - 2, text) : _ui.Button(left, y + i * pitch, full, pitch - 2, text);
        }
        bool Option(string label, string value) => Row($"{_content.Text(label)}: {_content.Text(value)}");
        // A phone on its side has nothing to choose but the camera.
        bool fixedWay = LaidDown(wide);
        if (!fixedWay && Option("controls", UsesOneHand(wide) ? "oneHand" : "joystick")) { hold.Controls = UsesOneHand(wide) ? ControlsChoice.Stick : ControlsChoice.OneHand; Changed(); }
        if (Option("view", ViewName(wide))) { NextView(wide); Changed(); }
        // On its side the stick is fixed or dynamic, chosen apart from the upright one.
        if (fixedWay && Option("stick", FreeStick(wide) ? "stickFree" : "stickFixed")) { _profile.WideStick = FreeStick(wide) ? StickChoice.Fixed : StickChoice.Free; Changed(); }
        if (!fixedWay)
        {
            if (!UsesOneHand(wide))
            {
                if (Option("stick", _profile.FixedStick ? "stickFixed" : "stickFree")) { _profile.FixedStick = !_profile.FixedStick; Changed(); }
            }
            // The helps of one hand.
            if (UsesOneHand(wide))
            {
                if (Option("wallRoll", _profile.NoWallRoll ? "off" : "on")) { _profile.NoWallRoll = !_profile.NoWallRoll; PlaySwitch(!_profile.NoWallRoll); Persist(); }
                if (Option("autoUlt", _profile.NoAutoUlt ? "off" : "on")) { _profile.NoAutoUlt = !_profile.NoAutoUlt; PlaySwitch(!_profile.NoAutoUlt); Persist(); }
            }
        }
        if (Option("bossBars", hold.BossBarsLow ? "bossBarsLow" : "bossBarsTop")) { hold.BossBarsLow = !hold.BossBarsLow; Changed(); }
        if (_platform.PhoneVibrates && Option("phoneVibration", "vibration" + _profile.PhoneVibration)) { _profile.PhoneVibration = Softer(_profile.PhoneVibration); Vibrate("hit", -1, _profile.PhoneVibration); Changed(); }
        if (Option("padVibration", "vibration" + _profile.PadVibration))
        {
            _profile.PadVibration = Softer(_profile.PadVibration);
            if (_input.Pad is { } pad) Vibrate("hit", pad.State.Id, _profile.PadVibration);
            Changed();
        }
        if (Option(_view.Wide ? "bossRhythm" : "bossRhythmShort", _profile.NoBossRhythm ? "off" : "on")) { _profile.NoBossRhythm = !_profile.NoBossRhythm; PlaySwitch(!_profile.NoBossRhythm); Persist(); }
        // The pets never change the run: who finds them in the way hides them.
        if (Option("myPet", _profile.HideMyPet ? "off" : "on")) { _profile.HideMyPet = !_profile.HideMyPet; PlaySwitch(!_profile.HideMyPet); Persist(); }
        if (Option("otherPets", _profile.HideOtherPets ? "off" : "on")) { _profile.HideOtherPets = !_profile.HideOtherPets; PlaySwitch(!_profile.HideOtherPets); Persist(); }
        if (Row(_content.Text("keys") + " >>")) { Play("tap"); OpenKeys(); return; }
        if (_platform.Touch && !MenuOverRun && Row(_content.Text("setupAgain"))) { Play("tap"); OpenSetup(Scene.Controls); return; }

        y += _view.Wide ? (next + 1) / 2 * wideStep + 3 : next * pitch + 3;
        if (fixedWay || UsesOneHand(wide))
            foreach (string key in fixedWay ? ["sidewaysHint"] : (string[])["hintSlide", "hintTap", "hintTwice", "hintPause"])
                y = Explain(_content.Text(key), left, y, full, bottom: s.Bottom);
        if (BackButton()) _scene = Scene.Options;

        static VibrationLevel Softer(VibrationLevel level) => (VibrationLevel)(((int)level + 1) % Enum.GetValues<VibrationLevel>().Length);
        void Changed() { Play("tap"); _input.Clear(); ResetThumb(); Persist(); SendSplit(); }
    }
}
