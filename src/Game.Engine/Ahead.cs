using Game.Core;

namespace Game.Engine;

// Rules and drawing at once. A frame first shows what the rules left, and while its drawing goes to the graphics card, which only the main
// thread can send, a worker already plays the steps of the next frame. Everything appears one frame later, in exchange for a frame that takes
// the longer of the two and not the sum. Whoever asks for the run on the main thread waits for the worker first, so nobody sees it half done.
public sealed partial class GameApp
{
    private Simulation? _running;
    private Simulation? _sim
    {
        get { _workers?.Join(); return _running; }
        set { _workers?.Join(); _running = value; }
    }

    /// <summary>Steps handed to a worker: what to play and, for the frame that shows them, the moment between two steps they were asked at.</summary>
    private readonly record struct Batch(InputSnapshot Input, int Steps, bool Paused, float Alpha);

    private Batch? _asked, _played;
    private Action? _playAsked;
    private Simulation _aheadOf = null!;
    private Batch _batch;

    /// <summary>Whether the rules of a run are played while the frame before is drawn; off unless asked for a measurement, and never in the browser or co-op.</summary>
    public bool PlaysAhead => _workers.Threads > 1 && !InCoop && _trial is null && !Skipping && _platform.PlaysAheadOverride == true;

    private void PlaySteps(Simulation sim, in Batch batch)
    {
        bool pressed = batch.Input.Roll || batch.Input.Ult;
        for (int i = 0; i < batch.Steps; i++)
        {
            if (Skipping && !SettleSkipDecision(sim)) { StopSkip(); break; }
            if (Skipping && sim.Cheering) sim.GoOnPlaying();
            sim.Step(i == 0 ? batch.Input : batch.Input with { Roll = false, Ult = false });
            if (AutoChoose) while (sim.Decision is not null) sim.Choose(0);
            if (Skipping)
            {
                if (!SettleSkipDecision(sim) || sim.Outcome != Outcome.Running) { StopSkip(); break; }
                if (sim.StepCount >= _skipUntil) { StopSkip(); break; }
            }
        }
        if (pressed && batch.Steps == 0 && !batch.Paused && !Skipping)
        {
            sim.Step(batch.Input);
            if (AutoChoose) while (sim.Decision is not null) sim.Choose(0);
        }
    }

    /// <summary>The steps that this frame shows: played now, or while the last frame was drawn.</summary>
    private Batch TakeSteps(Simulation sim, InputSnapshot input, int steps)
    {
        var batch = new Batch(input, steps, sim.WorldPaused, _clock.Alpha);
        if (!PlaysAhead || Staged || sim.Outcome != Outcome.Running)
        {
            int before = _played?.Steps ?? 0;
            if (_played is null) NoteBefore();
            _played = null;
            PlaySteps(sim, batch);
            return batch with { Steps = before + steps };
        }
        _asked = batch;
        if (_played is { } done) { _played = null; return done; }
        NoteBefore();
        return batch with { Steps = 0 };
    }

    /// <summary>Called when the frame needs nothing more from the run.</summary>
    private void PlayAhead()
    {
        if (_asked is not { } batch) return;
        _asked = null;
        if (_scene != Scene.Play || Staged || _sim is not { Outcome: Outcome.Running } sim) return;
        NoteBefore();
        // Cards may have been chosen since the steps were asked for.
        (_batch, _aheadOf) = (batch with { Paused = sim.WorldPaused }, sim);
        _played = _batch;
        _workers.Start(_playAsked ??= () => PlaySteps(_aheadOf, _batch));
    }
}
