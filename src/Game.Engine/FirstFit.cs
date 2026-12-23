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

    private void DrawFirstFit()
    {
        if (_trial is { } trial)
        {
            DrawTrial(trial);
            int line = 52;
            foreach (string about in GameFont.Wrap(_content.Text("fitAbout"), _view.Width - 28)) { Heading(about, _view.Width / 2, line, Ui.Soft); line += 14; }
            if (_pilot.Testing) return;
        }
        // Skipped: the usual graphics stay.
        if (_trialResult == "") { CloseFirstFit(); return; }
        if (_trial is null) Backdrop();
        int middle = _view.Width / 2, y = _view.Height / 2 - 44;
        Heading(_content.Text("fitDone"), middle, y);
        y += 20;
        foreach (string line in GameFont.Wrap(_trialResult, _view.Width - 28).Concat(GameFont.Wrap(_content.Text("fitLater"), _view.Width - 28))) { Heading(line, middle, y, Ui.Bright); y += 14; }
        int w = Math.Min(_view.Width - 24, 180);
        if (_ui.Button(middle - w / 2, y + 8, w, 28, _content.Text("resume"), Ui.Gold)) { Play("start"); CloseFirstFit(); }
    }

    private void CloseFirstFit()
    {
        _profile.FitTries = Profile.Fitted;
        Persist();
        _trialResult = "";
        _scene = _fitNext;
    }
}
