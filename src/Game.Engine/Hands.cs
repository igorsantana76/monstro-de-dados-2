using System.Numerics;
using Game.Core;

namespace Game.Engine;

// Which controls and which camera are in use, and the run played with one thumb.
public sealed partial class GameApp
{
    private readonly Thumb _thumb = new();
    private readonly OneHand _help = new();
    private double _askedAt = -9;
    private float _swing; // degrees the camera still has to turn to be behind the hero again

    /// <summary>A phone held upright has its own choices and defaults. A computer has one set, whatever the shape of its window.</summary>
    private bool HeldWide => _view.Wide || !_platform.Touch;
    private Hold HoldOf(bool wide) => wide ? _profile.Sideways : _profile.Upright;

    private bool OneHanded => UsesOneHand(HeldWide);
    private bool ChaseView => UsesChase(HeldWide);
    private bool StickRight => HasStickRight(HeldWide);

    private bool UsesOneHand(bool wide) => HoldOf(wide).Controls switch
    {
        ControlsChoice.OneHand => true,
        ControlsChoice.Stick => false,
        _ => _platform.Touch && (wide ? _content.Controls.WideOneHand : _content.Controls.TallOneHand) != 0,
    };

    private bool UsesChase(bool wide) => HoldOf(wide).Camera switch
    {
        CameraChoice.Behind => true,
        CameraChoice.Above => false,
        _ => !_platform.Touch || (wide ? _content.Controls.WideAbove : _content.Controls.TallAbove) == 0,
    };

    private bool HasStickRight(bool wide) => HoldOf(wide).StickSide != 0 ? HoldOf(wide).StickSide == 2
        : _platform.Touch && (wide ? _content.Controls.WideStickRight : _content.Controls.TallStickRight) != 0;

    private void ResetThumb()
    {
        _thumb.Reset(_sim?.Player.Facing ?? Vector2.UnitX);
        _help.Forget();
        _swing = 0;
    }

    private static Vector2 Ahead(float yaw) => new(-MathF.Sin(yaw * MathF.PI / 180), -MathF.Cos(yaw * MathF.PI / 180));

    /// <summary>The thumb's slides and taps, and the help of the mode, as the input of a gamepad.</summary>
    private InputSnapshot SteerOneHand(InputSnapshot input, Simulation sim)
    {
        if (_input.Gamepad is not { } pad) { _help.Forget(); return input; }
        Controls c = _content.Controls;
        bool roll = input.Roll, ult = input.Ult;
        bool On(Vector2 at, Vector2 button) => Vector2.Distance(at, button) <= pad.ButtonRadius + 4;
        // With cards open, or their draw, a touch is for them and never for the hero.
        bool cards = sim.Decision is not null;
        bool twice = _input.SlideBegan is { } began && _thumb.Touch(_now, c, cards || _ui.Over(began) || On(began, pad.Roll) || On(began, pad.Ult));
        if (_input.ThumbTap is { } tap && !cards && !_ui.Over(tap))
        {
            if (On(tap, pad.Roll)) roll = true;
            else if (On(tap, pad.Ult)) ult = true;
            else _thumb.Tap(_now);
        }
        roll |= twice;

        if (ChaseView)
        {
            float turn = _thumb.Turn(_input.Slide, _delta, c, out bool around);
            if (around) _swing += 180;
            float step = Math.Clamp(_swing, -c.SwingSpeed * _delta, c.SwingSpeed * _delta);
            _swing -= step;
            _chaseYaw = (_chaseYaw - turn + step) % 360;
        }
        else _thumb.Steer(_input.Slide, c);
        _thumb.Hold(_input.ThumbDown, _now, c);

        Vector2 move = input.Move != Vector2.Zero ? ChaseView ? ChaseRight * input.Move.X + ChaseBack * input.Move.Y : input.Move
            : !_thumb.Running && !twice ? Vector2.Zero : ChaseView ? Ahead(_chaseYaw + _swing) : _thumb.Heading;
        PlayerState body = InCoop && _coop!.Ghost is { } ghost ? ghost : sim.Player;
        if (_profile.NoWallRoll) _help.Forget();
        else if (_help.Unstick(sim, body, move, _delta) is { } way)
        {
            // The hero goes on in the direction of the roll, and the camera comes round behind.
            (roll, move) = (true, way);
            _thumb.Lead(way, c);
            if (ChaseView) _swing = MathF.IEEERemainder(MathF.Atan2(-way.X, -way.Y) * 180 / MathF.PI - _chaseYaw, 360);
        }
        // Asked now and then, not at every frame: in co-op the answer takes a moment, and a special may find nobody to land on.
        if (!_profile.NoAutoUlt && _now - _askedAt > 0.25 && OneHand.NeedsUlt(sim)) (ult, _askedAt) = (true, _now);
        return new InputSnapshot(move, roll, ult);
    }

    private bool _controlsWide; // which way of holding the page shows

    private void OpenControls() => (_scene, _controlsWide) = (Scene.Controls, HeldWide);

    private void DrawControls()
    {
        Header("controls");
        bool wide = _controlsWide || !_platform.Touch;
        Hold hold = HoldOf(wide);
        int left = 12, full = _view.Width - 24, half = (full - 4) / 2, y = 44, next = 0;
        if (_platform.Touch)
        {
            // Each way of holding the phone has its own choices.
            if (_ui.Button(left, y, half, 22, _content.Text("upright"), wide ? null : Ui.Gold)) { Play("select"); _controlsWide = false; }
            if (_ui.Button(left + half + 4, y, half, 22, _content.Text("sideways"), wide ? Ui.Gold : null)) { Play("select"); _controlsWide = true; }
            y += 28;
        }
        bool Row(string text)
        {
            int i = next++;
            return _view.Wide ? _ui.Button(left + i % 2 * (half + 4), y + i / 2 * 23, half, 21, text) : _ui.Button(left, y + i * 24, full, 22, text);
        }
        bool Option(string label, string value) => Row($"{_content.Text(label)}: {_content.Text(value)}");
        if (Option("controls", UsesOneHand(wide) ? "oneHand" : "joystick")) { hold.Controls = UsesOneHand(wide) ? ControlsChoice.Stick : ControlsChoice.OneHand; Changed(); }
        if (Option("view", UsesChase(wide) ? "viewChase" : "viewTop")) { hold.Camera = UsesChase(wide) ? CameraChoice.Above : CameraChoice.Behind; ResetChase(); Changed(); }
        if (Row(_content.Text(HasStickRight(wide) ? "sideRight" : "sideLeft"))) { hold.StickSide = HasStickRight(wide) ? 1 : 2; Changed(); }
        // The rest is the same both ways.
        if (Option("stick", _profile.FixedStick ? "stickFixed" : "stickFree")) { _profile.FixedStick = !_profile.FixedStick; Changed(); }
        if (Option("wallRoll", _profile.NoWallRoll ? "off" : "on")) { _profile.NoWallRoll = !_profile.NoWallRoll; PlaySwitch(!_profile.NoWallRoll); Persist(); }
        if (Option("autoUlt", _profile.NoAutoUlt ? "off" : "on")) { _profile.NoAutoUlt = !_profile.NoAutoUlt; PlaySwitch(!_profile.NoAutoUlt); Persist(); }
        if (_platform.Touch && Row(_content.Text("setupAgain"))) { Play("tap"); OpenSetup(Scene.Controls); return; }

        y += _view.Wide ? (next + 1) / 2 * 23 + 4 : next * 24 + 6;
        if (UsesOneHand(wide))
            foreach (string key in (string[])["hintSlide", "hintTap", "hintTwice"])
                foreach (string line in GameFont.Wrap(_content.Text(key), _view.Width - 28))
                {
                    if (y > _view.Height - 42) break;
                    Heading(line, _view.Width / 2, y, Ui.Bright);
                    y += 14;
                }
        if (BackButton()) _scene = Scene.Options;

        void Changed() { Play("tap"); _input.Clear(); ResetThumb(); Persist(); }
    }
}
