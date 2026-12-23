using System.Diagnostics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// "Aplicar gráficos sugeridos": a busy scene is played inside the game, each choice of graphics is timed on it, and the best that holds the rate is put to use.
public sealed partial class GameApp
{
    private const int WarmSteps = 240, WarmPerFrame = 12;
    private LoadScene? _trial;
    private int _warm;
    private (int Level, int Percent)[] _rungs = [];
    // What belongs to the run behind the options, to be given back afterwards.
    private (Simulation? Sim, HeroLook[] Looks, Particles Particles, float Yaw, float Pitch, float Shake) _aside;
    private string _trialResult = "";

    /// <summary>For automated checks: seconds of work a frame of the trial is said to take, by level and size of the scene, instead of measuring.</summary>
    public Func<int, int, float>? PretendWork { get; set; }

    /// <summary>The run on the screen, also while the trial has its place.</summary>
    private Simulation? OwnRun => _trial is null ? _sim : _aside.Sim;

    /// <summary>Every choice from the lightest to the heaviest: each level at its sizes, never going back to a smaller one.</summary>
    public static (int Level, int Percent)[] Rungs(QualityDef[] levels) =>
        [.. levels.SelectMany((q, i) => SceneScale.Steps.Where(s => s >= q.TrialFrom && s <= q.TrialTo).Select(s => (i, s)))];

    private string WithRate(string text, int rate) => _content.Text(text).Replace("{fps}", rate.ToString());

    private void StartTrial()
    {
        Graphics g = _content.Graphics;
        _rungs = Rungs(_content.Quality);
        _trialResult = "";
        _pilot.Start(_rungs.Length, g.TrialFps, g.TrialRoom, g.TrialSeconds, g.TrialConfirm);
    }

    private void CancelTrial()
    {
        _pilot.Cancel();
        CloseTrial();
    }

    /// <summary>Between two frames: brings the scene in when a test begins, and takes it away when it ends.</summary>
    private void TurnTrial()
    {
        if (_pilot.Testing) { if (_trial is null) OpenTrial(); }
        else CloseTrial();
        if (_pilot.Found is not { } found) return;
        (int level, int percent) = _rungs[found];
        _profile.Quality = level + 1;
        _profile.Looks.Clear();
        _profile.Resolution = percent;
        // A limit below the rate that was asked for would undo it. 0 and less are not numbers of frames.
        int rate = (int)_content.Graphics.TrialFps;
        if (_profile.FrameLimit > 0 && _profile.FrameLimit < rate) _profile.FrameLimit = FramePacer.Choices.Where(c => c >= rate).DefaultIfEmpty(0).Min();
        Persist();
        _trialResult = $"{_content.Text("suggestDone")} {_content.Quality[level].Name} {percent}%. "
            + (_pilot.Holds ? WithRate("suggestHolds", rate) : WithRate("suggestLess", Math.Min(_pilot.Rate, rate)));
        _pilot.Cancel();
        Play("select");
    }

    private void OpenTrial()
    {
        _aside = (_sim, _looks, _particles, _chaseYaw, _chasePitch, _shake);
        _trial = new LoadScene(_content, _content.Monsters[Math.Clamp(_profile.LastMonster, 0, _content.Monsters.Length - 1)]);
        _sim = _trial.Sim;
        _looks = [new HeroLook()];
        _particles = new Particles();
        (_chaseYaw, _chasePitch, _shake, _warm) = (0, _content.Graphics.ChasePitch, 0, WarmSteps);
        Array.Clear(_animals);
    }

    private void CloseTrial()
    {
        if (_trial is null) return;
        (_sim, _looks, _particles, _chaseYaw, _chasePitch, _shake) = _aside;
        _aside = default;
        _trial.Dispose();
        _trial = null;
        Array.Clear(_animals);
    }

    /// <summary>One step of the scene and its picture, as in a run at 60 frames per second.</summary>
    private void DrawTrial(LoadScene trial)
    {
        // The first seconds only bring the crowd and its effects to full strength.
        int steps = _warm > 0 ? WarmPerFrame : 1;
        for (int i = 0; i < steps; i++) trial.Step();
        _warm -= steps;
        _stepTime = steps * Simulation.StepSeconds;
        _delta = Simulation.StepSeconds;
        DrawWorld(trial.Sim, 1);
        (int level, int percent) = _rungs[_pilot.Rung];
        int middle = _view.Width / 2;
        Heading(_pilot.Confirming ? WithRate("suggestSure", (int)_content.Graphics.TrialFps) : _content.Text("suggestTest"), middle, 14, Ui.Gold);
        Heading($"{_content.Quality[level].Name} {percent}%", middle, 32);
        if (_ui.Button(8, _view.Height - 28, 60, 24, _content.Text("cancel"))) { Play("back"); _pilot.Cancel(); }
    }

    /// <summary>
    /// Times the frame just drawn, up to the moment the graphics chip is done with it. Then it is drawn again until most of a frame's time has
    /// gone by, so that a phone does not slow its chip down for lack of work and then look too weak.
    /// </summary>
    private void TimeTrial(long started)
    {
        if (_trial is null || _warm > 0 || !_pilot.Testing) return;
        Rlgl.DrawRenderBatchActive();
        WaitForChip();
        float work = (float)Stopwatch.GetElapsedTime(started).TotalSeconds;
        (int level, int percent) = _rungs[_pilot.Rung];
        _pilot.Update(PretendWork?.Invoke(level, percent) ?? work);
        while (PretendWork is null && Stopwatch.GetElapsedTime(started).TotalSeconds < 0.012)
        {
            _stage.Render(_content.Graphics, _quality, _theme);
            PutOnScreen();
            Rlgl.DrawRenderBatchActive();
            WaitForChip();
        }
    }

    /// <summary>Drawing only queues work. Reading a pixel back waits until all of it is done.</summary>
    private static unsafe void WaitForChip() => Raylib.MemFree(Rlgl.ReadScreenPixels(1, 1));
}
