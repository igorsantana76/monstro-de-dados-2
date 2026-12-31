using Game.Core;

namespace Game.Engine;

// The first time each version of the game opens on a device, it finds the graphics for it by itself, with the test of "Aplicar gráficos sugeridos". Decisions 68 and 134.
public sealed partial class GameApp
{
    private Scene _fitNext = Scene.Title;
    private double _fitBegan;

    /// <summary>The version whose graphics were fitted: vX.Y.Z, without the commit.</summary>
    public static string FitVersion { get; } = BuildStamp.Version.Split('-', '+')[0];

    private bool FitDue => _profile.FitDue(FitVersion);

    private void OpenFirstFit(Scene next)
    {
        (_scene, _fitNext, _pilotView) = (Scene.FirstFit, next, _view);
        // Written down before it starts: should the test bring the page down, it must not do so for ever.
        _profile.FitTries = _profile.FitVersion == FitVersion ? _profile.FitTries + 1 : 1;
        _profile.FitVersion = FitVersion;
        Persist();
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
        (_profile.FitTries, _profile.FitVersion) = (Profile.Fitted, FitVersion);
        Persist();
        _trialResult = "";
        _titleSince = -1; // the name falls into place again on the first screen
        _scene = _fitNext;
    }
}
