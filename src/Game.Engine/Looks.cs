using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// Graphics quality: the level in use, the parts the person changed, the automatic choice and its screen.
public sealed partial class GameApp
{
    // The steps each part of the graphics can be set to.
    private static readonly int[] ShadowSteps = [0, 512, 1024, 2048, 4096], LightSteps = [0, 2, 4, 6], Switch = [0, 1], OutlineSteps = [0, 1, 2],
        ParticleSteps = [0, 120, 240, 420, 700, 1200], DetailSteps = [0, 1, 2];

    private readonly RefreshMeter _meter = new();
    private readonly QualityPilot _pilot = new();
    private QualityDef _quality = null!;
    private PixelViewport _pilotView;
    private readonly SpeedTest _speedTest = new();
    private Scene _graphicsBack = Scene.Options;

    /// <summary>The graphics screen opened over a run, which stays in sight behind it.</summary>
    private bool GraphicsInRun => _scene == Scene.Graphics && _graphicsBack == Scene.Pause;

    /// <summary>How often the screen shows a new picture, per second.</summary>
    private int Refresh => OperatingSystem.IsBrowser() || Raylib.GetMonitorRefreshRate(Raylib.GetCurrentMonitor()) is not (> 0 and var rate) ? _meter.Rate : rate;

    private void OpenGraphics()
    {
        Play("tap");
        _graphicsBack = _scene;
        _scene = Scene.Graphics;
        CancelTrial();
        _trialResult = "";
        _speedTest.Cancel();
    }

    /// <summary>What the person chose, in the menus and in the run alike. Only a test they asked for uses something else, while it lasts.</summary>
    private void ChooseQuality()
    {
        int level = Math.Clamp(_profile.Quality, 1, _content.Quality.Length) - 1;
        if (_pilot.Testing && _trial is not null) { _quality = _content.Quality[_rungs[_pilot.Rung].Level]; return; }
        QualityDef q = _content.Quality[level];
        int Part(string id, int[] steps, int own) => _profile.Looks.TryGetValue(id, out int set) && Array.IndexOf(steps, set) >= 0 ? set : own;
        _quality = q with
        {
            Shadows = Part("shadows", ShadowSteps, q.Shadows),
            Lights = Part("lights", LightSteps, q.Lights),
            Glow = Part("glow", Switch, q.Glow),
            Outline = Part("outline", OutlineSteps, q.Outline),
            Particles = Part("particles", ParticleSteps, q.Particles),
            Details = Part("details", DetailSteps, q.Details),
        };
        _quality = _speedTest.Quality(_quality, _content.Quality[0]);
    }

    private int ChosenScale => Array.IndexOf(SceneScale.Steps, _profile.Resolution) >= 0 ? _profile.Resolution : 100;

    // Corners for the frame rate: 0 is none, then top left, top right, bottom left and bottom right.
    private static readonly string[] Corners = ["off", "cornerTopLeft", "cornerTopRight", "cornerBottomLeft", "cornerBottomRight"];

    private static readonly string[] FpsSizes = ["sizeSmall", "sizeMedium", "sizeLarge"];
    private static readonly float[] FpsTimes = [0.75f, 1, 1.5f];
    private static readonly int[] FpsOpacities = [25, 50, 75, 100];
    private readonly GameFont _fpsFont = new(FontPath);

    /// <summary>The frame rate, beside whatever the run already shows in that corner.</summary>
    private void DrawFps()
    {
        if (_profile.FpsCorner is not (> 0 and < 5)) return;
        string text = $"{_stats.Rate} FPS";
        float times = FpsTimes[Math.Clamp(_profile.FpsSize, 0, 2)];
        // The largest still goes under the roll button, whose lowest point is 13 from the edge.
        float right = _view.Width - GameFont.Width(text) * times, bottom = _view.Height - 9.4f - 3 * times;
        (float x, float y) = _profile.FpsCorner switch
        {
            1 => (42, 20),
            2 => (right - 30, 45),
            3 => (4, _debug && _view.Wide ? bottom - 35 : bottom),
            _ => (right - 4, bottom),
        };
        DrawRate(text, x, y, times);
    }

    private void DrawRate(string text, float x, float y, float times)
    {
        _fpsFont.Fit(_view.Scale, times);
        Color color = _stats.Rate < 30 ? Danger : _stats.Rate < 50 ? Ui.Gold : Ui.Bright;
        _fpsFont.Draw(text, x, y, color with { A = (byte)(Math.Clamp(_profile.FpsOpacity, FpsOpacities[0], 100) * 255 / 100) });
    }

    /// <summary>Settles the quality and the size of the scene for the frame about to be drawn.</summary>
    private void CalibrateGraphics()
    {
        int percent = ChosenScale;
        // What is found is good for one window size.
        if (_scene is not (Scene.Graphics or Scene.FirstFit) || _view != _pilotView)
        {
            bool again = _pilot.Testing && _scene == Scene.FirstFit;
            CancelTrial();
            if (again) StartTrial(); else if (_scene != Scene.FirstFit) _trialResult = "";
        }
        _pilotView = _view;
        if (_scene != Scene.Graphics) _speedTest.Cancel();
        TurnTrial();
        ChooseQuality();
        if (_pilot.Testing) percent = _rungs[_pilot.Rung].Percent;
        if (_speedTest.Running) percent = _speedTest.Percent(percent);
        _stage.Begin(_view, _quality, percent);
    }

    private string RateName => _profile.FrameLimit switch
    {
        FramePacer.Unlimited => _content.Text("fpsFree"),
        FramePacer.Auto => string.Format(_content.Text("fpsAuto"), Refresh),
        _ => $"{_profile.FrameLimit}",
    };

    /// <summary>What the speed test says before its measures: the device, what is chosen, the sound, the last fitting and the last run.</summary>
    private string SpeedHeader()
    {
        string own = string.Join(", ", _profile.Looks.Select(l => $"{l.Key} {l.Value}"));
        string text = $"{_platform.About}\nqualidade {_content.Quality[Math.Clamp(_profile.Quality, 1, _content.Quality.Length) - 1].Id} {ChosenScale}%{(own == "" ? "" : $" ({own})")}, limite {_profile.FrameLimit}, "
            + $"{(GraphicsInRun ? $"mapa {_map + 1}" : "menu")}, camera {(ChaseView ? "atras" : "de cima")}, memoria do jogo {GC.GetTotalMemory(false) / 1_000_000} MB"
            + $"\nsom: {_audio.About}, musica {(_profile.Muted || _profile.NoMusic ? "desligada" : "ligada")}, efeitos {(_profile.Muted ? "desligados" : "ligados")}";
        if (_profile.FitReport != "") text += $"\nultimo ajuste automatico, {_profile.FitReport}";
        if (_runLog.Frames > 0)
        {
            double lost = _runLostEnd - _runLost;
            text += $"\nultima partida: {_runLog.Seconds:0} s, {_runLog}" + (_runLost >= 0 ? $", som falhou {lost:0} ms" : "") + (_runClockEnd >= 0 ? $", som tocou {_runClockEnd - _runClock:0} s" : "");
        }
        return text;
    }

    // How the last run went, frame by frame.
    private readonly FrameLog _runLog = new();
    private double _runLost, _runLostEnd, _runClock, _runClockEnd;
    private bool _runSeen;

    private void LogRun(float seconds)
    {
        // The first frame after a pause or an opened page says nothing.
        bool playing = _scene == Scene.Play && _runSeen;
        _runSeen = _scene == Scene.Play;
        if (!playing || seconds > 1) return;
        if (_runLog.Frames == 0) (_runLost, _runClock) = (_audio.Lost, _audio.Clock);
        _runLog.Add(seconds);
        (_runLostEnd, _runClockEnd) = (_audio.Lost, _audio.Clock);
    }

    private void DrawGraphics()
    {
        if (_trial is { } trial)
        {
            DrawTrial(trial);
            if (!_speedTest.Running) return;
        }
        else if (GraphicsInRun && _sim is { } sim) DrawWorld(sim, InCoop ? _coop!.Alpha : 1);
        else Backdrop();
        if (_speedTest.Running)
        {
            Heading(_speedTest.Waiting ? _content.Text("slowTurn") : $"{_content.Text("slowTest")} {_speedTest.Step}/{SpeedTest.Steps}", _view.Width / 2, _view.Height / 2 - 6);
            if (_ui.Button(8, _view.Height - 28, 60, 24, _content.Text("cancel"))) { Play("tap"); _speedTest.Cancel(); }
            // A computer's window has no other way up.
            if (_speedTest.Waiting && _ui.Button(74, _view.Height - 28, _view.Width - 82, 24, _content.Text("slowEnough"))) { Play("tap"); _platform.Show(_content.Text("slowDone"), _speedTest.Finish()); }
            return;
        }
        // The frame rate beside the title looks as it will in the run.
        string title = _content.Text("graphics"), rate = $"{_stats.Rate} FPS";
        float times = FpsTimes[Math.Clamp(_profile.FpsSize, 0, 2)], start = (_view.Width - GameFont.Width(title) - 10 - GameFont.Width(rate) * times) / 2;
        _font.Draw(title, start, 14, Ui.Gold);
        DrawRate(rate, start + GameFont.Width(title) + 10, 23 - 9 * times, times);
        int w = _view.Wide ? (_view.Width - 28) / 2 : _view.Width - 24, next = 0;
        const int cells = 13;
        // Closer together on the shortest screens; below come two lines of help and the way back.
        int step = _view.Wide ? Math.Min(21, (_view.Height - 72) / ((cells + 1) / 2)) : Math.Min(20, (_view.Height - 80) / cells);
        (int X, int Y, int W, int H) Place(int i) => _view.Wide ? (12 + i % 2 * (w + 4), 30 + i / 2 * step, w, step - 2) : (12, 28 + i * step, w, step - 2);
        bool Row(string name, string value, bool own = false)
        {
            int i = next++;
            string label = $"{_content.Text(name)}: {value}";
            Color? border = i == 0 ? Ui.Bright : own ? Ui.Gold : null;
            (int left, int top, int width, int height) = Place(i);
            bool hit = _ui.Button(left, top, width, height, label, border);
            if (hit) Play("select");
            return hit;
        }
        // A part of the graphics: a tap goes to the next step, and a gold border marks one that no longer follows the quality.
        void Part(string id, int[] steps, int value, string shown)
        {
            if (!Row(id, shown, _profile.Looks.ContainsKey(id))) return;
            _profile.Looks[id] = steps[(Array.FindLastIndex(steps, s => s <= value) + 1) % steps.Length];
            Persist();
        }
        string State(int on) => _content.Text(on != 0 ? "on" : "off");

        QualityDef[] levels = _content.Quality;
        if (Row("quality", _quality.Name))
        {
            // A new quality takes every part with it.
            _profile.Quality = _profile.Quality % levels.Length + 1;
            _profile.Looks.Clear();
            Persist();
        }
        if (Row("fps", RateName)) { _profile.FrameLimit = FramePacer.After(_profile.FrameLimit); Persist(); }
        int chosen = ChosenScale;
        if (Row("scale", $"{chosen}%")) { _profile.Resolution = SceneScale.After(chosen); Persist(); }
        Part("shadows", ShadowSteps, _quality.Shadows, _quality.Shadows == 0 ? _content.Text("off") : $"{_quality.Shadows}");
        Part("lights", LightSteps, _quality.Lights, $"{_quality.Lights}");
        Part("glow", Switch, _quality.Glow, State(_quality.Glow));
        Part("outline", OutlineSteps, _quality.Outline, _content.Text(_quality.Outline switch { 0 => "off", 1 => "inkSimple", _ => "inkFull" }));
        Part("particles", ParticleSteps, _quality.Particles, $"{_quality.Particles}");
        Part("details", DetailSteps, _quality.Details, _content.Text(_quality.Details switch { 0 => "someNone", 1 => "someProps", _ => "someAll" }));

        int corner = Math.Clamp(_profile.FpsCorner, 0, Corners.Length - 1);
        if (Row("showFps", _content.Text(Corners[corner]))) { _profile.FpsCorner = (corner + 1) % Corners.Length; Persist(); }
        int size = Math.Clamp(_profile.FpsSize, 0, 2);
        if (Row("fpsSize", _content.Text(FpsSizes[size]))) { _profile.FpsSize = (size + 1) % 3; Persist(); }
        int opacity = Math.Max(0, Array.IndexOf(FpsOpacities, _profile.FpsOpacity));
        if (Row("fpsOpacity", $"{FpsOpacities[opacity]}%")) { _profile.FpsOpacity = FpsOpacities[(opacity + 1) % FpsOpacities.Length]; Persist(); }

        // A test would slow the friends' run down.
        if (!InCoop)
        {
            (int left, int top, int width, int height) = Place(next);
            // Its name is the longest: on a wide screen it has a row of its own, and an upright phone gives it the margins.
            if (_view.Wide) (left, top, width, height) = Place(next + next % 2) with { W = 2 * w + 4 };
            else (left, width) = (left - 6, width + 12);
            if (_ui.Button(left, top, width, height, _content.Text("suggest"), Ui.Bright)) { Play("tap"); StartTrial(); }
        }

        int x = 12, y = _view.Wide ? _view.Height - 40 : Place(cells).Y + 2;
        if (GraphicsInRun) Raylib.DrawRectangle(x - 3, y - 2, _view.Width - x - 6, _view.Wide ? 14 : 24, Ui.Panel);
        foreach (string line in GameFont.Wrap(_trialResult != "" ? _trialResult : WithRate("suggestHelp", (int)_content.Quality[0].TrialFps), _view.Width - x - 12)) { _font.Draw(line, x, y, Ui.Soft); y += 10; }
        if (_platform.HasText && !InCoop && _ui.Button(64, _view.Height - 28, _view.Width - 76, 24, _content.Text("slowStart")))
        {
            Play("tap");
            _speedTest.Start(_view, SpeedHeader());
        }
        if (!_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) return;
        Play("back");
        _scene = _graphicsBack;
    }
}
