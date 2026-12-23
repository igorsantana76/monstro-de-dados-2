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

    /// <summary>On a phone each way of holding it has its own defaults; a choice made in the options holds for both.</summary>
    private bool OneHanded => _profile.Controls switch
    {
        ControlsChoice.OneHand => true,
        ControlsChoice.Stick => false,
        _ => _platform.Touch && (_view.Wide ? _content.Controls.WideOneHand : _content.Controls.TallOneHand) != 0,
    };

    private bool ChaseView => _profile.Camera switch
    {
        CameraChoice.Behind => true,
        CameraChoice.Above => false,
        _ => !_platform.Touch || (_view.Wide ? _content.Controls.WideAbove : _content.Controls.TallAbove) == 0,
    };

    /// <summary>A phone held upright is held by the right hand; on its side the stick is on the left, as in most games.</summary>
    private bool StickRight => _profile.StickSide != 0 ? _profile.StickSide == 2
        : _platform.Touch && (_view.Wide ? _content.Controls.WideStickRight : _content.Controls.TallStickRight) != 0;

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
        if (_input.SlideBegan) _thumb.Touch();
        if (_input.ThumbTap is { } tap && !_ui.Over(tap))
        {
            if (Vector2.Distance(tap, pad.Roll) <= pad.ButtonRadius + 4) roll = true;
            else if (Vector2.Distance(tap, pad.Ult) <= pad.ButtonRadius + 4) ult = true;
            else if (_thumb.Tap(_now, c.DoubleTapSeconds)) roll = true;
        }

        if (ChaseView)
        {
            float turn = _thumb.Turn(_input.Slide, _delta, c, out bool around);
            if (around) _swing += 180;
            float step = Math.Clamp(_swing, -c.SwingSpeed * _delta, c.SwingSpeed * _delta);
            _swing -= step;
            _chaseYaw = (_chaseYaw - turn + step) % 360;
        }
        else _thumb.Steer(_input.Slide, c);

        Vector2 move = input.Move != Vector2.Zero ? ChaseView ? ChaseRight * input.Move.X + ChaseBack * input.Move.Y : input.Move
            : !_thumb.Running ? Vector2.Zero : ChaseView ? Ahead(_chaseYaw + _swing) : _thumb.Heading;
        PlayerState body = InCoop && _coop!.Ghost is { } ghost ? ghost : sim.Player;
        if (_profile.NoWallRoll) _help.Forget();
        else if (_help.Unstick(sim, body, move, _delta) is { } way)
        {
            // The hero goes on in the direction of the roll, and the camera comes round behind.
            (roll, move, _thumb.Heading) = (true, way, way);
            if (ChaseView) _swing = MathF.IEEERemainder(MathF.Atan2(-way.X, -way.Y) * 180 / MathF.PI - _chaseYaw, 360);
        }
        // Asked now and then, not at every frame: in co-op the answer takes a moment, and a special may find nobody to land on.
        if (!_profile.NoAutoUlt && _now - _askedAt > 0.25 && OneHand.NeedsUlt(sim)) (ult, _askedAt) = (true, _now);
        return new InputSnapshot(move, roll, ult);
    }

    private void DrawControls()
    {
        Header("controls");
        int w = _view.Wide ? (_view.Width - 28) / 2 : _view.Width - 24, next = 0;
        bool Option(string label, string value) => Row($"{_content.Text(label)}: {_content.Text(value)}");
        bool Row(string text)
        {
            int i = next++;
            return _view.Wide ? _ui.Button(12 + i % 2 * (w + 4), 42 + i / 2 * 24, w, 22, text) : _ui.Button(12, 44 + i * 26, w, 24, text);
        }
        if (Option("controls", _profile.Controls switch { ControlsChoice.OneHand => "oneHand", ControlsChoice.Stick => "joystick", _ => "automatic" }))
        {
            _profile.Controls = (ControlsChoice)(((int)_profile.Controls + 1) % 3);
            Changed();
        }
        if (Option("view", _profile.Camera switch { CameraChoice.Behind => "viewChase", CameraChoice.Above => "viewTop", _ => "automatic" }))
        {
            _profile.Camera = (CameraChoice)(((int)_profile.Camera + 1) % 3);
            ResetChase();
            Changed();
        }
        if (Option("stick", _profile.FixedStick ? "stickFixed" : "stickFree")) { _profile.FixedStick = !_profile.FixedStick; Changed(); }
        if (Row(_content.Text(StickRight ? "sideRight" : "sideLeft"))) { _profile.StickSide = StickRight ? 1 : 2; Changed(); }
        if (Option("wallRoll", _profile.NoWallRoll ? "off" : "on")) { _profile.NoWallRoll = !_profile.NoWallRoll; PlaySwitch(!_profile.NoWallRoll); Persist(); }
        if (Option("autoUlt", _profile.NoAutoUlt ? "off" : "on")) { _profile.NoAutoUlt = !_profile.NoAutoUlt; PlaySwitch(!_profile.NoAutoUlt); Persist(); }

        // What the choices mean on this device, as it is held now.
        int y = _view.Wide ? 42 + (next + 1) / 2 * 24 + 6 : 44 + next * 26 + 6;
        foreach (string key in OneHanded ? (string[])["hintSlide", "hintTap", "hintTwice"] : ["hintAuto"])
            foreach (string line in GameFont.Wrap(_content.Text(key), _view.Width - 28))
            {
                Heading(line, _view.Width / 2, y, Ui.Bright);
                y += 14;
            }
        if (BackButton()) _scene = Scene.Options;

        void Changed() { Play("tap"); _input.Clear(); ResetThumb(); Persist(); }
    }
}
