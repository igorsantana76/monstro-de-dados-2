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
    private string _pilotScreen = "";

    /// <summary>How often the screen shows a new picture, per second.</summary>
    private int Refresh => OperatingSystem.IsBrowser() || Raylib.GetMonitorRefreshRate(Raylib.GetCurrentMonitor()) is not (> 0 and var rate) ? _meter.Rate : rate;

    private void StartGraphics()
    {
        _pilot = new QualityPilot(_content.Quality.Length);
        _pilotScreen = ScreenKey();
        if (_profile.AutoQuality > 0) _pilot.Resume(_profile.AutoQuality - 1);
        if (_profile.AutoQualityFor != _pilotScreen) _pilot.Restart();
        ChooseQuality();
    }

    /// <summary>What a result of the automatic quality is good for.</summary>
    private string ScreenKey() => $"{_view.Width * _view.Scale}x{_view.Height * _view.Scale}";

    private void ChooseQuality()
    {
        int level = _profile.Quality is > 0 and var chosen && chosen <= _content.Quality.Length ? chosen - 1 : Math.Min(_pilot.Level, _content.Quality.Length - 1);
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

    /// <summary>Settles the quality and the size of the scene for the frame about to be drawn.</summary>
    private void CalibrateGraphics(int limit, float seconds)
    {
        int refresh = Refresh, target = Math.Min(SceneScale.Target(_profile.SceneTarget, refresh), limit);
        bool auto = _profile.Quality == 0, menu = _scene is not (Scene.Play or Scene.Pause or Scene.Result);
        if (ScreenKey() is var screen && screen != _pilotScreen) { _pilotScreen = screen; _pilot.Restart(); }
        if (auto)
        {
            bool settled = _pilot.Settled;
            _pilot.Update(menu, refresh, menu ? Math.Min(refresh, limit) : target, _scale.Exhausted, seconds);
            if (!settled && _pilot.Settled)
            {
                (_profile.AutoQuality, _profile.AutoQualityFor) = (_pilot.Level + 1, screen);
                Persist();
            }
        }
        ChooseQuality();
        // While the quality is being tested in the menus, the scene keeps the size of the level under test.
        bool still = auto && menu;
        _scale.Update(_profile.SceneScale, target, _view, _quality.Density, _quality.Pixels, _content.Graphics.AutoRaiseSeconds, still ? 0 : seconds);
        _stage.Begin(_view, _quality, _scale.Pixel);
    }

    private void DrawGraphics()
    {
        Backdrop();
        _font.Center(_content.Text("graphics"), _view.Width / 2, 14, Ui.Gold);
        int w = _view.Wide ? (_view.Width - 28) / 2 : _view.Width - 24, next = 0;
        bool Row(string name, string value, bool own = false)
        {
            int i = next++;
            string label = $"{_content.Text(name)}: {value}";
            Color? border = i == 0 ? Ui.Bright : own ? Ui.Gold : null;
            bool hit = _view.Wide ? _ui.Button(12 + i % 2 * (w + 4), 30 + i / 2 * 22, w, 20, label, border) : _ui.Button(12, 28 + i * 22, w, 20, label, border);
            if (hit) Play("tap");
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
        bool auto = _profile.Quality == 0;
        string level = auto ? $"{_content.Text("scaleAuto")} ({levels[Math.Min(_pilot.Level, levels.Length - 1)].Name})" : _quality.Name;
        if (Row("quality", level))
        {
            // A new quality takes every part with it.
            _profile.Quality = (_profile.Quality + 1) % (levels.Length + 1);
            _profile.Looks.Clear();
            _profile.SceneScale = SceneScale.Auto;
            if (_profile.Quality == 0) _pilot.Restart();
            Persist();
        }
        if (Row("fps", _profile.FrameLimit == 0 ? _content.Text("fpsFree") : $"{_profile.FrameLimit}")) { _profile.FrameLimit = FramePacer.After(_profile.FrameLimit); Persist(); }
        bool scaled = _profile.SceneScale == SceneScale.Auto;
        if (Row("scale", $"{(scaled ? _content.Text("scaleAuto") + " " : "")}{SceneScale.Percent(_scale.Pixel)}%", !scaled)) { _profile.SceneScale = SceneScale.After(_profile.SceneScale, _view); Persist(); }
        int target = SceneScale.Target(_profile.SceneTarget, Refresh);
        if (Row("scaleTarget", $"{target}")) { _profile.SceneTarget = SceneScale.TargetAfter(target, Refresh); Persist(); }
        Part("shadows", ShadowSteps, _quality.Shadows, _quality.Shadows == 0 ? _content.Text("off") : $"{_quality.Shadows}");
        Part("lights", LightSteps, _quality.Lights, $"{_quality.Lights}");
        Part("glow", Switch, _quality.Glow, State(_quality.Glow));
        Part("outline", Switch, _quality.Outline, State(_quality.Outline));
        Part("particles", ParticleSteps, _quality.Particles, $"{_quality.Particles}");
        Part("details", DetailSteps, _quality.Details, _content.Text(_quality.Details switch { 0 => "someNone", 1 => "someProps", _ => "someAll" }));

        int x = _view.Wide ? 68 : 12, y = _view.Wide ? 142 : 28 + next * 22;
        if (_view.Wide) y = Math.Max(y, _view.Height - 44);
        string help = _content.Text(auto && !_pilot.Settled ? "qualityTest" : "qualityHelp");
        foreach (string line in GameFont.Wrap(help, _view.Width - x - 12)) { _font.Draw(line, x, y, Ui.Soft); y += 10; }
        if (!_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) return;
        Play("tap");
        _scene = Scene.Options;
    }
}
