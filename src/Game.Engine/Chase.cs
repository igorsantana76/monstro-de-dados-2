using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// The usual way to see a run: from behind the hero. The other one is from above. It only changes the drawing and what the stick means; the simulation gets world directions either way.
public sealed partial class GameApp
{
    private float _chaseYaw, _chasePitch; // degrees; at 0 it looks the same way as the camera above
    private double _lookedAt = -9;
    private readonly Glide _glide = new();
    private readonly float[] _splitYaw = new float[8];
    private readonly float[] _splitPitch = new float[8];

    private Vector2 ChaseRight => new(MathF.Cos(_chaseYaw * MathF.PI / 180), -MathF.Sin(_chaseYaw * MathF.PI / 180));
    private Vector2 ChaseBack => new(MathF.Sin(_chaseYaw * MathF.PI / 180), MathF.Cos(_chaseYaw * MathF.PI / 180));

    /// <summary>The camera of the person chosen for this way of holding the phone, by the name of its text.</summary>
    private string ViewName(bool wide) => !UsesChase(wide) ? "viewTop" : EyesChosen(wide) ? "viewFirst" : "viewChase";

    /// <summary>From above, behind the hero, through its eyes, and again. The button in the run only goes between the first and the last chosen of the others.</summary>
    private void NextView(bool wide)
    {
        Hold hold = HoldOf(wide);
        (hold.Camera, hold.FirstPerson) = ViewName(wide) switch
        {
            "viewTop" => (CameraChoice.Behind, false),
            "viewChase" when EyesAllowed(wide) => (CameraChoice.Behind, true),
            _ => (CameraChoice.Above, false),
        };
        _input.Clear();
        ResetChase();
        ResetThumb();
        Persist();
        SendSplit();
    }

    /// <summary>The view is through the eyes of the hero. Scenes, tests and a shared or split screen are always seen from outside.</summary>
    private bool FirstPerson => Behind && _view.Wide && EyesChosen(HeldWide) && !Staged && _trial is null && _sim is { Player.Downed: false };

    /// <summary>Still being worked on, so only the test build has it, and only sideways (asked for by Igor). What was saved elsewhere counts as the third person.</summary>
    private bool EyesAllowed(bool wide) => wide && _platform.DevTools;
    private bool EyesChosen(bool wide) => EyesAllowed(wide) && HoldOf(wide).FirstPerson;

    /// <summary>The camera turns with the person, and with it what the stick means.</summary>
    private bool Behind => ChaseView && !SharedScreen && !SplitActive;

    private Vector2 ToWorld(Vector2 way) => Behind ? ChaseRight * way.X + ChaseBack * way.Y : way;
    private Vector2 ToScreen(Vector2 way) => Behind ? new(Vector2.Dot(way, ChaseRight), Vector2.Dot(way, ChaseBack)) : way;

    private float PitchMin => FirstPerson ? _content.Graphics.FirstPitchMin : _content.Graphics.ChasePitchMin;
    private float PitchMax => FirstPerson ? _content.Graphics.FirstPitchMax : _content.Graphics.ChasePitchMax;

    private void SwitchView()
    {
        bool behind = !ChaseView;
        HoldOf(HeldWide).Camera = behind ? CameraChoice.Behind : CameraChoice.Above;
        _input.Clear();
        ResetChase();
        ResetThumb();
        Persist();
        SendSplit();
    }

    /// <summary>Two players on this device in third person use a split screen. Tells the room when the camera chosen changes in the run, wherever it is chosen.</summary>
    private void SendSplit()
    {
        if (InCoop && _coop is { LocalCount: 2 } room && _sim is { Outcome: Outcome.Running } sim) Do(sim, CommandKind.Split, WantsSplit(room) ? 1 : 0);
    }

    /// <summary>For automated checks: the camera behind the hero, turned and tilted by these degrees.</summary>
    public void LookFromBehind(float yaw, float pitch = 20)
    {
        if (!ChaseView) SwitchView();
        (_chaseYaw, _chasePitch) = (yaw, pitch);
    }

    /// <summary>For automated checks: the view through the eyes of the hero.</summary>
    public void LookThroughEyes(float yaw, float pitch)
    {
        LookFromBehind(yaw, pitch);
        HoldOf(HeldWide).FirstPerson = true;
    }

    /// <summary>For pictures: the outlines of the test panel.</summary>
    public void ShowHitboxes() => _showBodies = true;

    /// <summary>For automated checks: the view from above.</summary>
    public void LookFromAbove()
    {
        if (ChaseView) SwitchView();
    }

    private void ResetChase()
    {
        (_chaseYaw, _chasePitch, _lookedAt) = (0, ChaseView && EyesChosen(HeldWide) ? _content.Graphics.FirstPitch : _content.Graphics.ChasePitch, -9);
        for (int i = 0; i < _splitYaw.Length; i++) { _splitYaw[i] = 0; _splitPitch[i] = _content.Graphics.ChasePitch; }
        _glide.Stop();
    }

    /// <summary>Per-seat camera look for the two split views; called once a frame after input is read.</summary>
    private void UpdateSplitCameras()
    {
        if (!SplitActive || _coop is not { } room || _sim is not { } sim) return;
        Graphics g = _content.Graphics;
        InputMap keys = _profile.Map(InputReader.KeysMap);
        for (int local = 0; local < room.LocalCount && local < 2; local++)
        {
            int source = LocalSeatSource(local);
            float turn = 0, tilt = 0;
            if (source >= 0)
            {
                PadReader? pad = PadFor(source);
                if (pad is not null)
                {
                    turn = pad.Asked.Look.X * _content.Controls.PadTurn * _delta;
                    tilt = pad.Asked.Look.Y * _content.Controls.PadTurn * _delta;
                }
            }
            else
            {
                turn = _input.KeysLook.X * _content.Controls.PadTurn * _delta;
                tilt = _input.KeysLook.Y * _content.Controls.PadTurn * _delta;
                if (_platform.Touch) { turn += _input.Look.X * g.ChaseTurn; tilt += _input.Look.Y * g.ChaseTurn; }
                else { turn += _input.LookMouse.X * g.ChaseMouse; tilt += _input.LookMouse.Y * g.ChaseMouse * (keys.Invert ? -1 : 1); }
            }
            _splitYaw[local] = (_splitYaw[local] - turn) % 360;
            _splitPitch[local] = Math.Clamp(_splitPitch[local] + tilt, g.ChasePitchMin, g.ChasePitchMax);
            // With nobody turning it, the view follows the direction the hero walks, like the single chase camera.
            if (turn == 0 && tilt == 0 && sim.Players.Length > 0)
            {
                PlayerState p = sim.Players[Math.Min(sim.Players.Length - 1, room.Slot + local)];
                Vector2 way = p.Position - p.Previous;
                if (way.LengthSquared() > 0.01f)
                {
                    way = Vector2.Normalize(way);
                    float rad = _splitYaw[local] * MathF.PI / 180f;
                    Vector2 right = new(MathF.Cos(rad), -MathF.Sin(rad));
                    _splitYaw[local] = (_splitYaw[local] - Vector2.Dot(way, right) * g.ChaseFollow * _delta) % 360;
                }
            }
        }
    }

    /// <summary>World direction of a control movement from one view's camera yaw.</summary>
    private static InputSnapshot RotateByView(InputSnapshot input, float yaw)
    {
        if (input.Move == Vector2.Zero || yaw == 0) return input;
        float rad = yaw * MathF.PI / 180f;
        Vector2 right = new(MathF.Cos(rad), -MathF.Sin(rad)), back = new(MathF.Sin(rad), MathF.Cos(rad));
        return input with { Move = right * input.Move.X + back * input.Move.Y };
    }

    /// <summary>Before the input is read: who may turn the camera, and whether the mouse is held for it.</summary>
    private void PrepareLook()
    {
        _input.OneHand = OneHanded;
        _input.LookMode = !OneHanded && !SharedScreen && (ChaseView || SplitActive) && _scene == Scene.Play && !Staged && _sim is { } lookSim && !lookSim.Player.Choosing && !lookSim.PausedForChoice;
        // The automated checks play by themselves, so they need no pointer.
        _platform.HoldMouse(_input.LookMode && _sim is { Idle: false, Player.Downed: false });
        _input.MouseHeld = _platform.MouseHeld;
    }

    /// <summary>True where a click may start holding the mouse: the run in third person, outside the buttons.</summary>
    public bool TakesMouse(float x, float y) => _platform.WantsMouse && !OverPanel(new Vector2(x, y));

    public void MouseTurn(float x, float y) => _input.Turn(new Vector2(x, y));
    /// <summary>A button of the mouse, by the numbers of raylib, in physical pixels.</summary>
    public void MouseButton(int button, bool down, float x, float y) => _input.Button(button, down, new Vector2(x, y));
    /// <summary>The mouse moved without being held.</summary>
    public void MouseMoved(float x, float y) => _input.Moved(new Vector2(x, y));

    /// <summary>The browser let the mouse go, usually by Esc: the game waits.</summary>
    public void MouseLost()
    {
        if (_scene == Scene.Play && _platform.WantsMouse && !InCoop && !Staged) _scene = Scene.Pause;
    }

    /// <summary>Turns the camera, and the stick's direction from the screen to the world.</summary>
    private InputSnapshot Steer(InputSnapshot input)
    {
        bool one = OneHanded && _scene == Scene.Play && !Staged && _sim is not null;
        if (one) input = SteerOneHand(input, _sim!);
        if (SplitActive) { _glide.Stop(); return input; }
        if (_scene != Scene.Play || Staged || SharedScreen || !ChaseView || _sim is not { } sim) { _glide.Stop(); return input; }
        Graphics g = _content.Graphics;
        // A finger holds the view and moves it at once; the mouse and the keys of a PC lead it, and it follows smoothly.
        Vector2 turn = _input.Look * g.ChaseTurn, led = _input.LookMouse * g.ChaseMouse;
        if (!_platform.Touch) (turn, led) = (Vector2.Zero, led + turn);
        InputMap keys = _profile.Map(InputReader.KeysMap);
        if (!ByTouch) led *= new Vector2(1, keys.Invert ? -1 : 1) * (keys.Speed / 100f);
        // Asking for more than the camera can lean must not leave it stuck there on the way back.
        led.Y = Math.Clamp(_glide.Left.Y + led.Y, PitchMin - _chasePitch, PitchMax - _chasePitch) - _glide.Left.Y;
        _glide.Add(led);
        turn += _glide.Step(_delta, g.ChaseMouseDelay) + _input.LookPad * _content.Controls.PadTurn * _delta;
        if (turn != Vector2.Zero) _lookedAt = _now;
        else if (!_platform.MouseHeld && _now - _lookedAt > g.ChaseFollowDelay && !sim.PausedForChoice)
        {
            // With one thumb only, the camera comes round by itself towards where the hero goes. Walking back does not turn it.
            Vector2 way = sim.Player.Position - sim.Player.Previous;
            if (way.LengthSquared() > 0.01f) turn.X = Vector2.Dot(Vector2.Normalize(way), ChaseRight) * g.ChaseFollow * _delta;
        }
        _chaseYaw = (_chaseYaw - turn.X) % 360;
        _chasePitch = Math.Clamp(_chasePitch + turn.Y, PitchMin, PitchMax);
        return one ? input : input with { Move = ToWorld(input.Move) };
    }

    private void ChaseCamera(Graphics g, Vector2 focus, Vector3 shake, int viewSeat = -1)
    {
        if (SplitActive && _drawingSplitView && _coop is { } room && viewSeat >= 0)
        {
            int local = Math.Clamp(viewSeat - room.Slot, 0, 1);
            _stage.Chase(At(focus, g.ChaseHeight) + shake * 0.5f, (_view.Wide ? g.ChaseDistance : g.ChaseDistanceTall) * g.SplitDistance,
                _splitPitch[local], _splitYaw[local], g.SplitFov, Sight, _content.View.InkEnd);
            return;
        }
        if (FirstPerson) { _stage.Eyes(At(focus, g.FirstHeight) + shake * 0.5f, g.ChaseDistance, _chasePitch, _chaseYaw, EyesLens, Sight, _content.View.InkEnd); return; }
        _stage.Chase(At(focus, g.ChaseHeight) + shake * 0.5f, _view.Wide ? g.ChaseDistance : g.ChaseDistanceTall, _chasePitch, _chaseYaw, ChaseLens, Sight, _content.View.InkEnd);
    }

    /// <summary>Whether something on the floor may be in sight of the camera behind the hero.</summary>
    private bool ChaseSees(Vector2 place, float margin)
    {
        if (Sight.Sight > 0 && Vector2.Distance(place, _looks[_sim!.Local].Shown) > Sight.Sight + margin) return false;
        Vector3 at = At(place);
        float depth = _stage.Depth(at);
        if (depth < -margin) return false;
        // Close to the camera a body is large, and its feet may be below the screen.
        if (depth < 50) return true;
        float room = (margin + 24) * _stage.FocusDepth / depth;
        Vector2 seen = _stage.Project(at);
        return seen.X > -room && seen.X < _view.Width + room && seen.Y < _view.Height + room * 2.4f;
    }

    /// <summary>What stands between the camera and the hero is seen through; what the camera is inside of is not drawn.</summary>
    private float ChaseOpacity(Vector2 center, Vector2 focus)
    {
        if (FirstPerson) return 1; // nothing stands between, and the walls never let the hero in
        Vector2 eye = new(_stage.Eye.X, _stage.Eye.Z), way = focus - eye;
        if (Vector2.Distance(center, eye) < 22) return 0;
        float along = Vector2.Dot(center - eye, way) / MathF.Max(1, way.LengthSquared());
        if (along is < 0 or > 0.97f) return 1;
        return Vector2.Distance(center, eye + way * along) < 15 ? _content.Graphics.TreeFade : 1;
    }

    /// <summary>Enemies close by and out of sight, which the camera above would show.</summary>
    private void MarkThreats(Simulation sim, Action<Vector2, Color, int, float> mark)
    {
        int left = 12;
        foreach (ref Arch.Core.Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            for (int i = 0; i < chunk.Count && left > 0; i++)
            {
                if (Vector2.Distance(positions[i].Value, sim.Player.Position) > _content.Graphics.ChaseWarn) continue;
                left--;
                mark(positions[i].Value, Danger, 3, float.MaxValue);
            }
        }
    }

    /// <summary>A small camera: one tap changes the view during the run.</summary>
    private void ViewButton(int right, int y)
    {
        const int size = 18;
        int x = right - size;
        if (_ui.Button(x, y, size, size, "", ChaseView ? Ui.Gold : null)) { Play("tap"); SwitchView(); }
        Color color = ChaseView ? Ui.Gold : Ui.Bright;
        Raylib.DrawRectangle(x + 4, y + 6, 7, 6, color);
        Raylib.DrawRectangle(x + 12, y + 8, 1, 2, color);
        Raylib.DrawRectangle(x + 13, y + 7, 1, 4, color);
    }
}
