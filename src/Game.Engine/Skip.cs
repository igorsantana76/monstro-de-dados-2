using Game.Core;

namespace Game.Engine;

// Test panel skip: runs the game for X minutes at the chosen multiplier and FPS, taking the first card of each level.
public sealed partial class GameApp
{
    private long _skipUntil = -1;

    /// <summary>True while the run is skimming forward for the test panel.</summary>
    public bool Skipping => _skipUntil >= 0;

    private void StartSkip()
    {
        if (_sim is not { Outcome: Outcome.Running } sim || InCoop) return;
        int minutes = Math.Clamp(_content.Tools.SkipMinutes, 1, 60);
        _skipUntil = sim.StepCount + (long)MathF.Round(minutes * 60f / Simulation.StepSeconds);
        (_scene, _message, _messageUntil) = (Scene.Play, _content.Text("skipping"), _now + 2);
        _clock.Reset();
        _guard.Reset();
        _input.Clear();
        Play("start");
    }

    private void StopSkip()
    {
        _skipUntil = -1;
        _guard.Reset();
    }

    /// <summary>During the skip every decision takes its first affordable option at once, so time never stops on cards.</summary>
    private bool SettleSkipDecision(Simulation sim)
    {
        for (int guard = 0; guard < 16 && sim.Decision is { } decision; guard++)
        {
            int pick = Array.FindIndex(decision.Cards, card => card.Price <= sim.Player.Bits);
            if (pick < 0) pick = Array.FindIndex(decision.Cards, card => card.Kind is CardKind.Leave or CardKind.Stay);
            if (pick < 0) return false;
            int serial = sim.Player.DecisionSerial;
            sim.Choose(pick);
            if (sim.Decision is not null && sim.Player.DecisionSerial == serial) return false;
        }
        return sim.Decision is null;
    }
}
