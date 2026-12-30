using System.Numerics;
using Game.Core;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// The usual way to see a run: from behind the hero. The other one is from above. It only changes the drawing and what the stick means; the simulation gets world directions either way.
public sealed partial class GameApp
{
    private float _chaseYaw, _chasePitch; // degrees; at 0 it looks the same way as the camera above
    private double _lookedAt = -9;
    private readonly Glide _glide = new();

    private Vector2 ChaseRight => new(MathF.Cos(_chaseYaw * MathF.PI / 180), -MathF.Sin(_chaseYaw * MathF.PI / 180));
    private Vector2 ChaseBack => new(MathF.Sin(_chaseYaw * MathF.PI / 180), MathF.Cos(_chaseYaw * MathF.PI / 180));

    private void SwitchView()
    {
        bool behind = !ChaseView;
        // The third person needs the stick, so coming from one hand brings it too.
        if (OneHanded) HoldOf(HeldWide).Controls = ControlsChoice.Stick;
        HoldOf(HeldWide).Camera = behind ? CameraChoice.Behind : CameraChoice.Above;
        _input.Clear();
        ResetChase();
        ResetThumb();
        Persist();
    }

    /// <summary>For automated checks: the camera behind the hero, turned and tilted by these degrees.</summary>
    public void LookFromBehind(float yaw, float pitch = 20)
    {
        if (!ChaseView) SwitchView();
        (_chaseYaw, _chasePitch) = (yaw, pitch);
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
        (_chaseYaw, _chasePitch, _lookedAt) = (0, _content.Graphics.ChasePitch, -9);
        _glide.Stop();
    }

    /// <summary>Before the input is read: who may turn the camera, and whether the mouse is held for it.</summary>
    private void PrepareLook()
    {
        _input.OneHand = OneHanded;
        _input.LookMode = !OneHanded && !SharedScreen && ChaseView && _scene == Scene.Play && !Staged && _sim is { } lookSim && !lookSim.Player.Choosing && !lookSim.PausedForChoice;
        // The automated checks play by themselves, so they need no pointer.
        _platform.HoldMouse(_input.LookMode && _sim is { Idle: false, Player.Downed: false });
        _input.MouseHeld = _platform.MouseHeld;
    }

    /// <summary>True where a click may start holding the mouse: the run in third person, outside the buttons.</summary>
    public bool TakesMouse(float x, float y) => _platform.WantsMouse && !_ui.Over(_view.ToVirtual(new Vector2(x, y)));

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
        if (OneHanded && _scene == Scene.Play && !Staged && _sim is { } run) { _glide.Stop(); return SteerOneHand(input, run); }
        if (_scene != Scene.Play || Staged || SharedScreen || !ChaseView || _sim is not { } sim) { _glide.Stop(); return input; }
        Graphics g = _content.Graphics;
        // A finger holds the view and moves it at once; the mouse and the keys of a PC lead it, and it follows smoothly.
        Vector2 turn = _input.Look * g.ChaseTurn, led = _input.LookMouse * g.ChaseMouse;
        if (!_platform.Touch) (turn, led) = (Vector2.Zero, led + turn);
        InputMap keys = _profile.Map(InputReader.KeysMap);
        if (!ByTouch) led *= new Vector2(1, keys.Invert ? -1 : 1) * (keys.Speed / 100f);
        // Asking for more than the camera can lean must not leave it stuck there on the way back.
        led.Y = Math.Clamp(_glide.Left.Y + led.Y, g.ChasePitchMin - _chasePitch, g.ChasePitchMax - _chasePitch) - _glide.Left.Y;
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
        _chasePitch = Math.Clamp(_chasePitch + turn.Y, g.ChasePitchMin, g.ChasePitchMax);
        return input with { Move = ChaseRight * input.Move.X + ChaseBack * input.Move.Y };
    }

    private void ChaseCamera(Graphics g, Vector2 focus, Vector3 shake) =>
        _stage.Chase(At(focus, g.ChaseHeight) + shake * 0.5f, _view.Wide ? g.ChaseDistance : g.ChaseDistanceTall, _chasePitch, _chaseYaw, _view.Wide ? g.ChaseFov : g.ChaseFovTall, g.ChaseFogEnd);

    /// <summary>Whether something on the floor may be in sight of the camera behind the hero.</summary>
    private bool ChaseSees(Vector2 place, float margin)
    {
        if (Vector2.Distance(place, _looks[_sim!.Local].Shown) > _content.Graphics.ChaseFogEnd + margin) return false;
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
