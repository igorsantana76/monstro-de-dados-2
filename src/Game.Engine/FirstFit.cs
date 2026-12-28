using Game.Core;

namespace Game.Engine;

// The first time the game opens on a device, it finds the graphics for it by itself, with the test of "Aplicar gráficos sugeridos". Decision 68.
public sealed partial class GameApp
{
    private Scene _fitNext = Scene.Title;
    private double _fitBegan;

    private bool FitDue => _profile.FitDue || _profile.FitTries is >= Profile.FittedBefore and < Profile.Fitted && _profile.Looks.Count == 0
        && _profile.FitReport.EndsWith($"-> {_content.Quality[Math.Clamp(_profile.Quality, 1, _content.Quality.Length) - 1].Id} {_profile.Resolution}%", StringComparison.Ordinal);

    private void OpenFirstFit(Scene next)
    {
        (_scene, _fitNext, _pilotView) = (Scene.FirstFit, next, _view);
        // Written down before it starts: should the test bring the page down, it must not do so for ever.
        _profile.FitTries++;
        Persist();
        _fitBegan = _now;
        StartTrial();
    }

    /// <summary>The test itself, which nobody sees: DrawLoading lays the pictures over it.</summary>
    private void DrawFirstFit()
    {
        if (_trial is { } trial) DrawTrial(trial);
        // The person cannot leave (asked for by Igor), so the wait has an end of its own.
        if (_pilot.Testing && _now - _fitBegan > _content.Graphics.TrialMost) { _pilot.GiveUp(); return; } // what it found is put to use before the next frame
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
