using Game.Core;

namespace Game.Engine;

// The first time the game opens on a device, it finds the graphics for it by itself, with the test of "Aplicar gráficos sugeridos". Decision 68.
public sealed partial class GameApp
{
    private Scene _fitNext = Scene.Title;

    private bool FitDue => _profile.FitDue || _profile.FitTries == Profile.FittedSeverely && _profile.Looks.Count == 0
        && _profile.FitReport.EndsWith($"-> {_content.Quality[Math.Clamp(_profile.Quality, 1, _content.Quality.Length) - 1].Id} {_profile.Resolution}%", StringComparison.Ordinal);

    private void OpenFirstFit(Scene next)
    {
        (_scene, _fitNext, _pilotView) = (Scene.FirstFit, next, _view);
        // Written down before it starts: should the test bring the page down, it must not do so for ever.
        _profile.FitTries++;
        Persist();
        StartTrial();
    }

    /// <summary>The test itself, which nobody sees: DrawLoading lays the pictures over it.</summary>
    private void DrawFirstFit()
    {
        if (_trial is { } trial) DrawTrial(trial);
        // Over, or skipped, and then the usual graphics stay.
        if (!_pilot.Testing) CloseFirstFit();
    }

    private void CloseFirstFit()
    {
        _profile.FitTries = Profile.Fitted;
        Persist();
        _trialResult = "";
        _titleSince = -1; // the name falls into place again on the first screen
        _scene = _fitNext;
    }
}
