using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// Graphics quality: the level in use, the parts the person changed, the automatic choice and its screen.
public sealed partial class GameApp
{
    // The steps each part of the graphics can be set to.
    private static readonly int[] ShadowSteps = [512, 1024, 2048, 4096], LightSteps = [0, 2, 4, 6], Switch = [0, 1], OutlineSteps = [0, 1, 2],
        ParticleSteps = [0, 120, 240, 420, 700, 1200], DetailSteps = [0, 1, 2], SightSteps = [1, 2, 3, 4, 5];

    private readonly RefreshMeter _meter = new();
    private readonly QualityPilot _pilot = new();
    private QualityDef _quality = null!;
    private PixelViewport _pilotView;
    private readonly SpeedTest _speedTest = new();
    /// <summary>How often the screen shows a new picture, per second.</summary>
    private int Refresh => OperatingSystem.IsBrowser() ? _meter.Rate
        : _platform.RefreshRate > 0 ? _platform.RefreshRate
        : Raylib.GetMonitorRefreshRate(Raylib.GetCurrentMonitor()) is (> 0 and var rate) ? rate : _meter.Rate;

    private void OpenGraphics()
    {
        Play("tap");
        _scene = Scene.Graphics;
        CancelTrial();
        _trialResult = "";
        _speedTest.Cancel();
    }

    /// <summary>What the person chose, in the menus and in the run alike. Only a test they asked for uses something else, while it lasts.</summary>
    private void ChooseQuality()
    {
        int level = Math.Clamp(_profile.Quality, 1, _content.Quality.Length) - 1;
        if (_pilot.Testing && _trial is not null) { _quality = _content.Quality[TrialRung.Level]; return; }
        QualityDef q = _content.Quality[level];
        // Shadows are never off (asked for by Igor): older saves below 512 start at the minimum, and anything above 4096 at the maximum.
        if (_profile.Looks.TryGetValue("shadows", out int shadows)) _profile.Looks["shadows"] = Math.Clamp(shadows, ShadowSteps[0], ShadowSteps[^1]);
        int Part(string id, int[] steps, int own) => _profile.Looks.TryGetValue(id, out int set) && Array.IndexOf(steps, set) >= 0 ? set : own;
        _quality = q with
        {
            Shadows = Part("shadows", ShadowSteps, q.Shadows),
            Lights = Part("lights", LightSteps, q.Lights),
            Glow = Part("glow", Switch, q.Glow),
            Outline = Part("outline", OutlineSteps, q.Outline),
            Particles = Part("particles", ParticleSteps, q.Particles),
            Details = Part("details", DetailSteps, q.Details),
            Sight = Part("sight", SightSteps, q.Sight),
        };
        _quality = _speedTest.Quality(_quality, _content.Quality[0]);
    }

    /// <summary>The size of the 3D scene the person chose, or that of the console for the way it is in use.</summary>
    private int ChosenScale => SceneScale.Nearest(_platform.Preset is { } preset && !_profile.OwnResolution ? preset.Percent : _profile.Resolution);

    // Corners for the frame rate: 0 is none, then top left, top right, bottom left and bottom right.
    private static readonly string[] Corners = ["off", "cornerTopLeft", "cornerTopRight", "cornerBottomLeft", "cornerBottomRight"];

    private static readonly string[] FpsSizes = ["sizeSmall", "sizeMedium", "sizeLarge"];
    private static readonly float[] FpsTimes = [0.75f, 1, 1.5f];
    private static readonly int[] FpsOpacities = [25, 50, 75, 100];
    private readonly GameFont _fpsFont = new();

    /// <summary>The frame rate, beside whatever the run already shows in that corner.</summary>
    private void DrawFps()
    {
        bool own = _profile.FpsCorner is > 0 and < 5;
        if (!own && !_platform.ShowsFps) return;
        int corner = own ? _profile.FpsCorner : 4;
        string text = $"{_stats.Rate} FPS";
        float times = FpsTimes[Math.Clamp(_profile.FpsSize, 0, 2)];
        // The largest still goes under the roll button, whose lowest point is 13 from the edge.
        float right = _view.Width - GameFont.Width(text) * times, bottom = _view.Height - 9.4f - 3 * times;
        (float x, float y) = corner switch
        {
            1 => (42, 30),
            2 => (right - 30, 45),
            3 => (4, _debug && _view.Wide ? bottom - 35 : bottom),
            _ => (right - 4, bottom),
        };
        DrawRate(text, x, y, times, own ? _profile.FpsOpacity : 100);
    }

    private void DrawRate(string text, float x, float y, float times, int opacity)
    {
        _fpsFont.Fit(_view.Scale, times);
        Color color = _stats.Rate < 30 ? Danger : _stats.Rate < 50 ? Ui.Gold : Ui.Bright;
        _fpsFont.Draw(text, x, y, color with { A = (byte)(Math.Clamp(opacity, FpsOpacities[0], 100) * 255 / 100) });
    }

    /// <summary>Settles the quality and the size of the scene for the frame about to be drawn.</summary>
    private void CalibrateGraphics()
    {
        int percent = ChosenScale;
        // What is found is good for one window size.
        if (_scene is not (Scene.Graphics or Scene.Advanced or Scene.FirstFit) || _view != _pilotView)
        {
            bool again = _pilot.Testing && _scene == Scene.FirstFit;
            CancelTrial();
            if (again) StartTrial(); else if (_scene != Scene.FirstFit) _trialResult = "";
        }
        _pilotView = _view;
        if (_scene != Scene.Advanced) _speedTest.Cancel();
        TurnTrial();
        ChooseQuality();
        if (_pilot.Testing) percent = TrialRung.Percent;
        if (_speedTest.Running) percent = _speedTest.Percent(percent);
        _stage.Begin(_view, _quality, percent);
    }

    /// <summary>More than the browser gives was chosen, and only opening the game again can bring it.</summary>
    private bool FpsWaits => _platform.HoldsClock && !_platform.ScreenClock && FramePacer.NeedsScreen(_profile.MaxFps);

    private string RateName => _profile.MaxFps switch
    {
        FramePacer.Unlimited => _content.Text("fpsFree"),
        FramePacer.Screen => string.Format(_content.Text("fpsAuto"), Refresh),
        _ => $"{_profile.MaxFps}",
    };

    /// <summary>What the speed test says before its measures: the device, what is chosen, the sound, the last fitting and the last run.</summary>
    private string SpeedHeader()
    {
        string own = string.Join(", ", _profile.Looks.Select(l => $"{l.Key} {l.Value}"));
        string text = $"{_platform.About}\nqualidade {_content.Quality[Math.Clamp(_profile.Quality, 1, _content.Quality.Length) - 1].Id} {ChosenScale}%{(own == "" ? "" : $" ({own})")}, limite {_profile.MaxFps}{(_profile.FpsFell ? " (voltou sozinho para 60)" : "")}, relogio {Pace}, navegador segura em 60: {(_platform.HoldsClock ? "sim" : "nao")}, "
            + $"{(MenuOverRun ? $"mapa {_map + 1}" : "menu")}, camera {(ChaseView ? "atras" : "de cima")}, memoria do jogo {GC.GetTotalMemory(false) / 1_000_000} MB"
            + $"\nsom: {_audio.About}, musica {_profile.MusicVolume}%, efeitos {_profile.SoundVolume}%";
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

    // The rows of the two pages of the video options.
    private int _videoRow, _videoStep;

    private (int X, int Y, int W, int H) VideoPlace(int i)
    {
        int w = _view.Wide ? (_sheet.Width - 6) / 2 : _sheet.Width;
        return _view.Wide ? (_sheet.Left + i % 2 * (w + 6), _sheet.Top + i / 2 * _videoStep, w, _videoStep - 2) : (_sheet.Left, _sheet.Top + i * _videoStep, w, _videoStep - 2);
    }

    private bool VideoRow(string name, string value, bool own = false)
    {
        int i = _videoRow++;
        (int x, int y, int w, int h) = VideoPlace(i);
        bool hit = _ui.Button(x, y, w, h, $"{_content.Text(name)}: {value}", i == 0 ? Ui.Bright : own ? Ui.Gold : null);
        if (hit) Play("select");
        return hit;
    }

    /// <summary>What both pages share: the picture behind, a test in its place, and the title. False while a test has the screen.</summary>
    /// <param name="rows">How many rows it has, and how many lines of small text go under them.</param>
    private bool VideoPage(string title, int rows, int lines)
    {
        Sheet s = Measure();
        (_videoRow, _videoStep) = (0, Math.Clamp((s.Height - lines * (int)SmallLine - 4) / rows, 15, _platform.Compact ? 20 : _view.Wide ? 23 : 26));
        if (_trial is { } trial)
        {
            DrawTrial(trial);
            if (!_speedTest.Running) return false;
        }
        else if (MenuOverRun && _sim is { } sim) DrawWorld(sim, InCoop ? _coop!.Alpha : 1); // without a veil, to see each change
        else Backdrop(0);
        if (_speedTest.Running)
        {
            Heading(_speedTest.Waiting ? _content.Text("slowTurn") : $"{_content.Text("slowTest")} {_speedTest.Step}/{_speedTest.Steps}", _view.Width / 2, _view.Height / 2 - 6);
            if (_ui.Button(8, _view.Height - 28, 60, 24, _content.Text("cancel"))) { Play("tap"); _speedTest.Cancel(); }
            // A computer's window has no other way up.
            if (_speedTest.Waiting && _ui.Button(74, _view.Height - 28, _view.Width - 82, 24, _content.Text("slowEnough"))) { Play("tap"); _platform.Show(_content.Text("slowDone"), _speedTest.Finish()); }
            return false;
        }
        // The frame rate beside the title looks as it will in the run.
        // Over a run the sheet is lighter, for the same reason.
        string rate = $"{_stats.Rate} FPS";
        float times = FpsTimes[Math.Clamp(_profile.FpsSize, 0, 2)];
        OpenSheet(_content.Text(title), keep: GameFont.Width("000 FPS") * times + 6, alpha: (byte)(MenuOverRun ? 120 : 232));
        DrawRate(rate, s.Right - GameFont.Width(rate) * times, s.Top - TitleGap + 6 - 9 * times, times, _profile.FpsOpacity);
        return true;
    }

    private void VideoHelp(string text, int y)
    {
        Divide(_sheet.Left, y, _sheet.Width);
        Explain(text, _sheet.Left, y + 3, _sheet.Width);
    }

    private bool VideoBack(Scene to)
    {
        if (!FootBack()) return false;
        Play("back");
        _scene = to;
        return true;
    }

    /// <summary>The simple page (asked for by Igor): what anyone may want to choose. Everything else is under "Avançado".</summary>
    private void DrawGraphics()
    {
        if (!VideoPage("graphics", _view.Wide ? 3 : 6, 3)) return;
        if (VideoRow("quality", _quality.Name))
        {
            // A new quality takes every part with it.
            _profile.Quality = _profile.Quality % _content.Quality.Length + 1;
            _profile.Looks.Clear();
            Persist();
        }
        if (VideoRow("fps", RateName)) { SetFps(FramePacer.After(_profile.MaxFps, Refresh)); }
        int corner = Math.Clamp(_profile.FpsCorner, 0, Corners.Length - 1);
        if (VideoRow("showFps", _content.Text(Corners[corner]))) { _profile.FpsCorner = (corner + 1) % Corners.Length; Persist(); }
        if (VideoRow("fullDefault", _content.Text(!_platform.HasFullscreen ? "missing" : _profile.FullByDefault ? "fullAtStart" : "fullByButton")) && _platform.HasFullscreen)
        {
            // It also happens now, so that one sees what was chosen.
            _platform.Fullscreen = _profile.FullByDefault = !_profile.FullByDefault;
            Persist();
        }
        // On a wide window these two share a row, as the others do. A test would slow the friends' run down.
        (int x, int y, int w, int h) = VideoPlace(_videoRow);
        if (!InCoop)
        {
            if (_ui.Button(x, y, w, h, _content.Text("suggest"), Ui.Gold)) { Play("tap"); StartTrial(); }
            (x, y, w, h) = VideoPlace(++_videoRow);
        }
        if (_ui.Button(x, y, w, h, _content.Text("advanced") + " >>", Ui.Bright)) { Play("tap"); _scene = Scene.Advanced; _trialResult = ""; }
        if (!InCoop) VideoHelp(_trialResult != "" ? _trialResult : _profile.FpsFell ? _content.Text("fpsFell") : FpsWaits ? _content.Text("fpsReopen") : WithRate("suggestHelp", (int)_content.Graphics.TrialFps), y + h + 3);
        VideoBack(Scene.Options);
    }

    /// <summary>Each part of the picture alone, how the frame rate looks, and the speed test.</summary>
    private void DrawAdvanced()
    {
        const int cells = 12;
        if (!VideoPage("videoAdvanced", _view.Wide ? (cells + 1) / 2 : cells, _view.Wide ? 2 : 3 + (_platform.HasText ? 4 : 0))) return;
        // A tap goes to the next step, and a gold border marks a part that no longer follows the quality.
        void Part(string id, int[] steps, int value, string shown)
        {
            if (!VideoRow(id, shown, _profile.Looks.ContainsKey(id))) return;
            _profile.Looks[id] = steps[(Array.FindLastIndex(steps, s => s <= value) + 1) % steps.Length];
            Persist();
        }
        int chosen = ChosenScale;
        if (VideoRow("scale", $"{chosen}%")) { (_profile.Resolution, _profile.OwnResolution) = (SceneScale.After(chosen), true); Persist(); }
        // It comes with the quality (decision 160). Only the third person has it: from above, the map is always seen as it is.
        Part("sight", SightSteps, _quality.Sight, _content.View.Levels[Math.Clamp(_quality.Sight, 1, _content.View.Levels.Length) - 1].Name);
        Part("shadows", ShadowSteps, _quality.Shadows, $"{_quality.Shadows}");
        Part("lights", LightSteps, _quality.Lights, $"{_quality.Lights}");
        Part("glow", Switch, _quality.Glow, _content.Text(_quality.Glow != 0 ? "on" : "off"));
        Part("outline", OutlineSteps, _quality.Outline, _content.Text(_quality.Outline switch { 0 => "off", 1 => "inkSimple", _ => "inkFull" }));
        Part("particles", ParticleSteps, _quality.Particles, $"{_quality.Particles}");
        Part("details", DetailSteps, _quality.Details, _content.Text(_quality.Details switch { 0 => "someNone", 1 => "someProps", _ => "someAll" }));
        if (!OperatingSystem.IsBrowser() && VideoRow("cores", _content.Text(ThreadsChoice == 1 ? "coresOff" : "coresAuto")))
        {
            _profile.Threads = ThreadsChoice == 1 ? 0 : 1;
            Persist();
            Play("select");
        }
        int size = Math.Clamp(_profile.FpsSize, 0, 2);
        if (VideoRow("fpsSize", _content.Text(FpsSizes[size]))) { _profile.FpsSize = (size + 1) % 3; Persist(); }
        int opacity = Math.Max(0, Array.IndexOf(FpsOpacities, _profile.FpsOpacity));
        if (VideoRow("fpsOpacity", $"{FpsOpacities[opacity]}%")) { _profile.FpsOpacity = FpsOpacities[(opacity + 1) % FpsOpacities.Length]; Persist(); }
        {
            (int left, int top, int wide, int tall) = VideoPlace(_videoRow++);
            if (_ui.Button(left, top, wide, tall, _content.Text("lens") + " >>", Ui.Bright)) { Play("tap"); _scene = Scene.Lens; }
        }
        (_, int y, _, int h) = VideoPlace(cells - 1);
        VideoHelp(_content.Text("advancedHelp"), y + h + 2);
        if (_platform.HasText && !InCoop)
        {
            // Upright they have a row of their own, over the button that goes back.
            int from = _sheet.Left + (_view.Wide ? FootBackWidth + 4 : 0), half = (_sheet.Right - from - 4) / 2, low = _sheet.Foot - (_view.Wide ? 0 : FootHeight + 3);
            for (int i = 0; i < 2; i++)
            {
                if (!_ui.Button(from + i * (half + 4), low, half, FootHeight, _content.Text(i == 0 ? "slowShort" : "slowStart"))) continue;
                Play("tap");
                _speedTest.Start(_view, SpeedHeader(), i == 0 ? [] : Rungs(_content.Quality, _content.Graphics, _platform.Touch), _content.Quality, FramePacer.Choices(Refresh), quick: i == 0);
            }
        }
        VideoBack(Scene.Graphics);
    }
}
