using System.Diagnostics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// "Aplicar gráficos sugeridos", and the same by itself the first time the game opens: a busy scene is played inside the game, each choice of graphics is timed on it, and the best that holds the rate is put to use.
public sealed partial class GameApp
{
    private const int WarmSteps = 240, WarmPerFrame = 12;
    private LoadScene? _trial;
    private int _warm;
    private float _owed; // steps of the scene that the next picture must take
    private (int Level, int Percent)[] _rungs = [];
    // What belongs to the run behind the options, to be given back afterwards.
    private (Simulation? Sim, HeroLook[] Looks, Particles Particles, float Yaw, float Pitch, float Shake) _aside;
    private string _trialResult = "";

    /// <summary>For automated checks: seconds of work a frame of the trial is said to take, by level and size of the scene, instead of measuring.</summary>
    public Func<int, int, float>? PretendWork { get; set; }

    /// <summary>The run on the screen, also while the trial has its place.</summary>
    private Simulation? OwnRun => _trial is null ? _sim : _aside.Sim;

    /// <summary>
    /// Every choice, from the best: the size weighs more than the level, so sizes go from the largest, and each takes the levels from the heaviest
    /// (asked for by Igor, decision 84).
    /// </summary>
    /// <param name="most">The largest size that may be chosen by itself.</param>
    public static (int Level, int Percent)[] Rungs(QualityDef[] levels, int most) =>
        [.. SceneScale.Steps.Where(s => s <= most).DefaultIfEmpty(SceneScale.Steps[0]).OrderDescending()
            .SelectMany(s => Enumerable.Range(1, levels.Length).Select(i => (levels.Length - i, s)))];

    private string WithRate(string text, int rate) => _content.Text(text).Replace("{fps}", rate.ToString());

    private void StartTrial()
    {
        Graphics g = _content.Graphics;
        _rungs = Rungs(_content.Quality, _platform.Touch ? g.TrialTopTouch : g.TrialTopDesk);
        _trialResult = "";
        _pilot.Start([.. _rungs.Select(r => r.Percent)], g.TrialFps, g.TrialRoom, g.TrialLate, g.TrialSeconds, g.TrialConfirm);
    }

    private void CancelTrial()
    {
        _pilot.Cancel();
        CloseTrial();
    }

    /// <summary>Between two frames: brings the scene in when a test begins, and takes it away when it ends.</summary>
    private void TurnTrial()
    {
        if (_pilot.Testing || _speedTest.Fight) { if (_trial is null) OpenTrial(); }
        else CloseTrial();
        if (_pilot.Found is not { } found) return;
        (int level, int percent) = _rungs[found];
        _profile.Quality = level + 1;
        _profile.Looks.Clear();
        _profile.Resolution = percent;
        _profile.FitTries = Profile.Fitted;
        SetFps(FramePacer.Default(_platform.Touch));
        int rate = (int)_pilot.Goal;
        _profile.FitReport = $"{_view.Width * _view.Scale}x{_view.Height * _view.Scale}: "
            + string.Join(", ", _pilot.Tests.Select(t => $"{_content.Quality[_rungs[t.Rung].Level].Id} {_rungs[t.Rung].Percent}% {t.Rate} fps{(t.Passed ? "" : " (nao)")}"))
            + $" -> {_content.Quality[level].Id} {percent}%";
        Persist();
        _trialResult = $"{_content.Text("suggestDone")} {_content.Quality[level].Name} {percent}%. "
            + (_pilot.Holds ? WithRate("suggestHolds", rate) : WithRate("suggestLess", Math.Min(_pilot.Rate, rate)));
        _pilot.Cancel();
        if (_scene != Scene.FirstFit) Play("select");
    }

    private void OpenTrial()
    {
        _aside = (_sim, _looks, _particles, _chaseYaw, _chasePitch, _shake);
        _trial = new LoadScene(_content, _content.Monsters[Math.Clamp(_profile.LastMonster, 0, _content.Monsters.Length - 1)], workers: _workers, minSeparationEnemies: MinSeparationEnemies);
        _sim = _trial.Sim;
        _looks = [new HeroLook()];
        _particles = new Particles();
        (_chaseYaw, _chasePitch, _shake, _warm, _owed) = (0, _content.Graphics.ChasePitch, 0, WarmSteps, 0);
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

    /// <summary>The scene and its picture, with as many steps as a run has at the rate under test: at 30 frames per second, two for each.</summary>
    private void DrawTrial(LoadScene trial)
    {
        // The first seconds only bring the crowd and its effects to full strength.
        float due = _pilot.Testing ? 60 / _pilot.Goal : _speedTest.Fps is not null ? Math.Min(_delta * 60, MaxCatchUpSteps) : Math.Clamp(_delta * 60, 1, MaxCatchUpSteps);
        int steps = _warm > 0 ? WarmPerFrame : (int)(_owed += due);
        if (_warm <= 0) _owed -= steps;
        for (int i = 0; i < steps; i++) trial.Step();
        if (_warm <= 0) _speedTest.Played(steps);
        _warm -= steps;
        _stepTime = steps * Simulation.StepSeconds;
        _delta = _stepTime;
        DrawWorld(trial.Sim, 1);
        if (!_pilot.Testing) return;
        (int level, int percent) = _rungs[_pilot.Rung];
        int middle = _view.Width / 2;
        // Behind the pictures of the first opening the same is drawn, so that both tests weigh the same. The first cannot be left (asked for by Igor).
        bool covered = _scene == Scene.FirstFit;
        ScreenProbe? probe = _font.Probe;
        if (covered) _font.Probe = null;
        Heading(_pilot.Confirming ? WithRate("suggestSure", (int)_pilot.Goal) : _content.Text("suggestTest"), middle, 14, Ui.Gold);
        Heading($"{_content.Quality[level].Name} {percent}%", middle, 32);
        if (!covered && _ui.Button(8, _view.Height - 28, 60, 24, _content.Text("cancel"))) { Play("back"); _pilot.Cancel(); }
        _font.Probe = probe;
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
