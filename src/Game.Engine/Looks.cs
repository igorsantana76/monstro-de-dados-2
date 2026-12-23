using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// Graphics quality: the level in use, the parts the person changed, the automatic choice and its screen.
public sealed partial class GameApp
{
    // The steps each part of the graphics can be set to.
    private static readonly int[] ShadowSteps = [0, 512, 1024, 2048, 4096], LightSteps = [0, 2, 4, 6], Switch = [0, 1],
        ParticleSteps = [0, 120, 240, 420, 700, 1200], DetailSteps = [0, 1, 2];

    private readonly SceneScale _scale = new();
    private readonly RefreshMeter _meter = new();
    private QualityPilot _pilot = null!;
    private QualityDef _quality = null!;
    private PixelViewport _pilotView;
    private Scene _graphicsBack = Scene.Options;

    /// <summary>The graphics screen opened over a run, which stays in sight behind it.</summary>
    private bool GraphicsInRun => _scene == Scene.Graphics && _graphicsBack == Scene.Pause;

    /// <summary>How often the screen shows a new picture, per second.</summary>
    private int Refresh => OperatingSystem.IsBrowser() || Raylib.GetMonitorRefreshRate(Raylib.GetCurrentMonitor()) is not (> 0 and var rate) ? _meter.Rate : rate;

    private void StartGraphics()
    {
        _pilot = new QualityPilot(_content.Quality.Length);
        ChooseQuality();
    }

    private void OpenGraphics()
    {
        Play("tap");
        _graphicsBack = _scene;
        _scene = Scene.Graphics;
        _pilot.Cancel();
    }

    /// <summary>What the person chose, in the menus and in the run alike. Only a test they asked for uses something else, while it lasts.</summary>
    private void ChooseQuality()
    {
        int level = Math.Clamp(_profile.Quality, 1, _content.Quality.Length) - 1;
        if (_pilot.Testing) { _quality = _content.Quality[Math.Min(_pilot.Level, _content.Quality.Length - 1)]; return; }
        QualityDef q = _content.Quality[level];
        int Part(string id, int[] steps, int own) => _profile.Looks.TryGetValue(id, out int set) && Array.IndexOf(steps, set) >= 0 ? set : own;
        _quality = q with
        {
            Shadows = Part("shadows", ShadowSteps, q.Shadows),
            Lights = Part("lights", LightSteps, q.Lights),
            Glow = Part("glow", Switch, q.Glow),
            Outline = Part("outline", Switch, q.Outline),
            Particles = Part("particles", ParticleSteps, q.Particles),
            Details = Part("details", DetailSteps, q.Details),
        };
    }

    private int ChosenScale => Array.IndexOf(SceneScale.Steps, _profile.Resolution) >= 0 ? _profile.Resolution : 100;

    // Corners for the frame rate: 0 is none, then top left, top right, bottom left and bottom right.
    private static readonly string[] Corners = ["off", "cornerTopLeft", "cornerTopRight", "cornerBottomLeft", "cornerBottomRight"];

    /// <summary>The frame rate, beside whatever the run already shows in that corner.</summary>
    private void DrawFps()
    {
        if (_profile.FpsCorner is not (> 0 and < 5)) return;
        string text = $"{_stats.Rate} FPS";
        int right = _view.Width - GameFont.Width(text), bottom = _view.Height - 12;
        (int x, int y) = _profile.FpsCorner switch
        {
            1 => (42, 20),
            2 => (right - 30, 45),
            3 => (4, _debug && _view.Wide ? bottom - 35 : bottom),
            _ => (right - 4, bottom),
        };
        _font.Draw(text, x, y, _stats.Rate < 30 ? Danger : _stats.Rate < 50 ? Ui.Gold : Ui.Bright);
    }

    /// <summary>Settles the quality and the size of the scene for the frame about to be drawn.</summary>
    private void CalibrateGraphics(int limit, float seconds)
    {
        int refresh = Refresh, target = Math.Min(SceneScale.Target(_profile.HoldFps, refresh), limit), chosen = ChosenScale;
        // What was found is good for one window size.
        if (_scene != Scene.Graphics || _view != _pilotView) _pilot.Cancel();
        _pilotView = _view;
        _pilot.Update(refresh, Math.Min(refresh, limit), seconds);
        ChooseQuality();
        if (_pilot.Testing) (chosen, target) = (SceneScale.ForBudget(_view, _quality.Pixels), SceneScale.Off);
        _scale.Update(chosen, target, _view, _content.Graphics.AutoRaiseSeconds, seconds);
        _stage.Begin(_view, _quality, _scale.Percent);
    }

    private void DrawGraphics()
    {
        if (GraphicsInRun && _sim is { } sim) DrawWorld(sim, InCoop ? _coop!.Alpha : 1);
        else Backdrop();
        _font.Center($"{_content.Text("graphics")} - {_stats.Rate} FPS", _view.Width / 2, 14, Ui.Gold);
        int w = _view.Wide ? (_view.Width - 28) / 2 : _view.Width - 24, next = 0;
        (int X, int Y, int W, int H) Place(int i) => _view.Wide ? (12 + i % 2 * (w + 4), 30 + i / 2 * 21, w, 19) : (12, 28 + i * 20, w, 18);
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
        if (Row("fps", _profile.FrameLimit == 0 ? _content.Text("fpsFree") : $"{_profile.FrameLimit}")) { _profile.FrameLimit = FramePacer.After(_profile.FrameLimit); Persist(); }
        int chosen = ChosenScale;
        if (Row("scale", $"{chosen}%")) { _profile.Resolution = SceneScale.After(SceneScale.Steps, chosen); Persist(); }
        int target = SceneScale.Target(_profile.HoldFps, Refresh);
        if (Row("scaleTarget", target == SceneScale.Off ? _content.Text("off") : $"{target}")) { _profile.HoldFps = SceneScale.TargetAfter(target, Refresh); Persist(); }
        Part("shadows", ShadowSteps, _quality.Shadows, _quality.Shadows == 0 ? _content.Text("off") : $"{_quality.Shadows}");
        Part("lights", LightSteps, _quality.Lights, $"{_quality.Lights}");
        Part("glow", Switch, _quality.Glow, State(_quality.Glow));
        Part("outline", Switch, _quality.Outline, State(_quality.Outline));
        Part("particles", ParticleSteps, _quality.Particles, $"{_quality.Particles}");
        Part("details", DetailSteps, _quality.Details, _content.Text(_quality.Details switch { 0 => "someNone", 1 => "someProps", _ => "someAll" }));

        int corner = Math.Clamp(_profile.FpsCorner, 0, Corners.Length - 1);
        if (Row("showFps", _content.Text(Corners[corner]))) { _profile.FpsCorner = (corner + 1) % Corners.Length; Persist(); }

        // A test would slow the friends' run down.
        if (!InCoop) DrawSuggestion(Place(next), levels);

        int x = _view.Wide ? 68 : 12, y = _view.Wide ? _view.Height - 40 : Place(12).Y + 2;
        if (GraphicsInRun) Raylib.DrawRectangle(x - 3, y - 2, _view.Width - x - 6, _view.Wide ? 14 : 24, Ui.Panel);
        foreach (string line in GameFont.Wrap(_content.Text("suggestHelp"), _view.Width - x - 12)) { _font.Draw(line, x, y, Ui.Soft); y += 10; }
        if (!_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) return;
        Play("back");
        _scene = _graphicsBack;
    }

    /// <summary>Asks for a suggestion, waits for it, then offers it: nothing changes until it is accepted.</summary>
    private void DrawSuggestion((int X, int Y, int W, int H) at, QualityDef[] levels)
    {
        const int no = 32;
        if (_pilot.Found is not { } found)
        {
            if (_ui.Button(at.X, at.Y, at.W, at.H, _content.Text(_pilot.Testing ? "suggestTest" : "suggest"), Ui.Bright) && !_pilot.Testing) { Play("tap"); _pilot.Start(); }
            return;
        }
        QualityDef level = levels[Math.Min(found, levels.Length - 1)];
        int percent = SceneScale.ForBudget(_view, level.Pixels);
        if (_ui.Button(at.X, at.Y, at.W - no - 4, at.H, $"{_content.Text("suggestUse")} {level.Name} {percent}%", Ui.Gold))
        {
            Play("tap");
            _profile.Quality = found + 1;
            _profile.Looks.Clear();
            _profile.Resolution = percent;
            Persist();
            _pilot.Cancel();
        }
        else if (_ui.Button(at.X + at.W - no, at.Y, no, at.H, _content.Text("suggestNo"))) { Play("back"); _pilot.Cancel(); }
    }
}
