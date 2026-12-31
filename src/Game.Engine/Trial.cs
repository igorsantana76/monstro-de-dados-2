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
    private int _trialSight; // the distance under test, counted from 0

    // The search goes in two parts: the size and the level, more than once if it ends at the least, and then how far the third person sees.
    private int _trialTime;
    private (int Rung, bool Holds, int Rate)? _trialFound; // the best so far
    private bool _tryingSight;
    private readonly List<string> _trialNotes = [];

    /// <summary>For automated checks: seconds of work a frame of the trial is said to take, by level, size of the scene and distance (from 0), instead of measuring.</summary>
    public Func<int, int, int, float>? PretendWork { get; set; }

    /// <summary>The run on the screen, also while the trial has its place.</summary>
    private Simulation? OwnRun => _trial is null ? _sim : _aside.Sim;

    /// <summary>
    /// Every choice, from the best: the size weighs more than the level, so sizes go from the largest, and each takes the levels from the heaviest
    /// (asked for by Igor, decision 84).
    /// </summary>
    /// <param name="touch">A phone or a tablet, which have limits of their own.</param>
    public static (int Level, int Percent)[] Rungs(QualityDef[] levels, Graphics g, bool touch)
    {
        int best = touch ? Math.Min(g.TrialLevelTouch, levels.Length) : levels.Length, most = touch ? g.TrialTopTouch : g.TrialTopDesk;
        return [.. SceneScale.Steps.Where(s => s >= g.TrialLow && s <= most).DefaultIfEmpty(SceneScale.Nearest(g.TrialLow)).OrderDescending()
            .SelectMany(s => Enumerable.Range(1, best).Select(i => (best - i, s)))];
    }

    /// <summary>The level and the size under test.</summary>
    private (int Level, int Percent) TrialRung => _rungs[_tryingSight ? _trialFound!.Value.Rung : _pilot.Rung];

    private string WithRate(string text, int rate) => _content.Text(text).Replace("{fps}", rate.ToString());

    private void StartTrial()
    {
        _rungs = Rungs(_content.Quality, _content.Graphics, _platform.Touch);
        (_trialResult, _trialTime, _trialFound, _tryingSight, _trialSight) = ("", 1, null, false, 0);
        _trialNotes.Clear();
        SearchTrial([.. _rungs.Select(r => r.Percent)]);
    }

    private void SearchTrial(int[] sizes)
    {
        Graphics g = _content.Graphics;
        _fitBegan = _now;
        _pilot.Start(sizes, g.TrialFps, g.TrialRoom, g.TrialLate, g.TrialSeconds, g.TrialConfirm);
    }

    private void CancelTrial()
    {
        _pilot.Cancel();
        (_tryingSight, _trialSight) = (false, 0);
        CloseTrial();
    }

    /// <summary>Between two frames: brings the scene in when a test begins, and takes it away when it ends.</summary>
    private void TurnTrial()
    {
        if (_pilot.Testing || _speedTest.Fight) { if (_trial is null) OpenTrial(); }
        else CloseTrial();
        if (_tryingSight && _pilot.Testing) _trialSight = _content.Graphics.TrialSight - 1 - _pilot.Rung;
        if (_pilot.Found is not { } found) return;
        Graphics g = _content.Graphics;
        int sight = 0;
        if (_tryingSight)
        {
            if (_pilot.Holds) sight = g.TrialSight - 1 - found;
            _trialNotes.AddRange(_pilot.Tests.Select(t => $"distancia {_content.View.Levels[g.TrialSight - 1 - t.Rung].Id} {t.Rate} fps{(t.Passed ? "" : " (nao)")}"));
        }
        else
        {
            _trialNotes.AddRange(_pilot.Tests.Select(t => $"{_content.Quality[_rungs[t.Rung].Level].Id} {_rungs[t.Rung].Percent}% {t.Rate} fps{(t.Passed ? "" : " (nao)")}"));
            if (_trialFound is not { } before || found < before.Rung || found == before.Rung && _pilot.Holds && !before.Holds) _trialFound = (found, _pilot.Holds, _pilot.Rate);
            // One bad moment of the device can throw the graphics to the least of all: then it is tried again (asked for by Igor).
            if (found == _rungs.Length - 1 && _trialTime < g.TrialTimes)
            {
                _trialTime++;
                _trialNotes.Add("de novo");
                SearchTrial([.. _rungs.Select(r => r.Percent)]);
                OpenTrial(); // in the same picture, so the options never flash by
                return;
            }
            // How far one sees only exists in third person. It never takes anything from the size and the level.
            if (ChaseView && g.TrialSight > 1 && _trialFound.Value.Holds)
            {
                _tryingSight = true;
                _trialSight = g.TrialSight - 1;
                CloseTrial(); // the map where it weighs most
                SearchTrial([.. Enumerable.Range(0, g.TrialSight - 1).Select(i => 1000 - i)]); // each a size of its own, so they go from the furthest
                OpenTrial();
                return;
            }
        }
        (int rung, bool holds, int pace) = _trialFound!.Value;
        (int level, int percent) = _rungs[rung];
        _profile.Quality = level + 1;
        _profile.Looks.Clear();
        _profile.Resolution = percent;
        if (ChaseView) _profile.Sight = sight + 1;
        (_profile.FitTries, _profile.FitVersion) = (Profile.Fitted, FitVersion);
        SetFps(FramePacer.Default(_platform.Touch));
        int rate = (int)_pilot.Goal;
        string seen = ChaseView ? $", distancia {_content.View.Levels[sight].Id}" : "";
        _profile.FitReport = $"{_view.Width * _view.Scale}x{_view.Height * _view.Scale}: {string.Join(", ", _trialNotes)} -> {_content.Quality[level].Id} {percent}%{seen}";
        Persist();
        _trialResult = $"{_content.Text("suggestDone")} {_content.Quality[level].Name} {percent}%{(ChaseView ? $", {_content.Text("sightShort")} {_content.View.Levels[sight].Name}" : "")}. "
            + (holds ? WithRate("suggestHolds", rate) : WithRate("suggestLess", Math.Min(pace, rate)));
        _pilot.Cancel();
        _tryingSight = false;
        CloseTrial();
        if (_scene != Scene.FirstFit) Play("select");
    }

    private void OpenTrial()
    {
        _aside = (_sim, _looks, _particles, _chaseYaw, _chasePitch, _shake);
        _trial = new LoadScene(_content, _content.Monsters[Math.Clamp(_profile.LastMonster, 0, _content.Monsters.Length - 1)], workers: _workers, minSeparationEnemies: MinSeparationEnemies, map: _tryingSight ? _content.Graphics.TrialSightMap - 1 : null);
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
        (int level, int percent) = TrialRung;
        int middle = _view.Width / 2;
        // Behind the pictures of the first opening the same is drawn, so that both tests weigh the same. The first cannot be left (asked for by Igor).
        bool covered = _scene == Scene.FirstFit;
        ScreenProbe? probe = _font.Probe;
        if (covered) _font.Probe = null;
        Heading(_pilot.Confirming ? WithRate("suggestSure", (int)_pilot.Goal) : _content.Text("suggestTest"), middle, 14, Ui.Gold);
        Heading($"{_content.Quality[level].Name} {percent}%{(_tryingSight ? $", {_content.Text("sightShort")} {_content.View.Levels[_trialSight].Name}" : "")}", middle, 32);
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
        (int level, int percent) = TrialRung;
        _pilot.Update(PretendWork?.Invoke(level, percent, _trialSight) ?? work);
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
