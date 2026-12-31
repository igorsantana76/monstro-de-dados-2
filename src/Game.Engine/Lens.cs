using Game.Core;

namespace Game.Engine;

// Avançado > Câmera: how wide the third person sees and how close the view from above is, for each shape of the screen (asked for by Igor).
public sealed partial class GameApp
{
    private static readonly string[] Shapes = ["lensTall", "lensWide", "lensUltra"];
    // Width over height that the degrees of each shape are given for.
    private const float WideShape = 16 / 9f, UltraShape = 21 / 9f;

    /// <summary>The shape of the screen now: 0 upright, 1 like 16:9, 2 like 21:9.</summary>
    private int LensShape => !_view.Wide ? 0 : _view.Width < _view.Height * _content.Graphics.FovUltraFrom ? 1 : 2;

    private int FovOf(int shape)
    {
        Graphics g = _content.Graphics;
        return _profile.Fov[shape] is not 0 and int own ? Math.Clamp(own, g.FovMin, g.FovMax) : (int)MathF.Round(shape switch { 0 => g.FovTall, 1 => g.FovWide, _ => g.FovUltra });
    }

    private int ZoomOf(int shape) => _profile.Zoom[shape] is not 0 and int own ? Math.Clamp(own, _content.Graphics.ZoomMin, _content.Graphics.ZoomMax) : 100;

    /// <summary>The field of view in use, from the bottom of the screen to the top. Sideways the person chooses it across the screen, as in other games.</summary>
    private float ChaseLens => LensShape is not 0 and int shape
        ? MathF.Atan(MathF.Tan(FovOf(shape) * MathF.PI / 360) / (shape == 1 ? WideShape : UltraShape)) * 360 / MathF.PI
        : FovOf(0);

    /// <summary>The first person has one field of view across the screen, whatever its shape.</summary>
    private float EyesLens => MathF.Atan(MathF.Tan(_content.Graphics.FirstFov * MathF.PI / 360) * _view.Height / _view.Width) * 360 / MathF.PI;

    private void DrawLens()
    {
        if (!VideoPage("lens", _view.Wide ? 4 : 7, 3)) return;
        Graphics g = _content.Graphics;
        // On a wide window each shape has a row: the field of view beside the zoom.
        for (int i = 0; i < 6; i++)
        {
            (int shape, bool zoom) = _view.Wide ? (i / 2, i % 2 == 1) : (i % 3, i > 2);
            int value = zoom ? ZoomOf(shape) : FovOf(shape), step = zoom ? g.ZoomStep : g.FovStep, least = zoom ? g.ZoomMin : g.FovMin, most = zoom ? g.ZoomMax : g.FovMax;
            (int x, int y, int w, int h) = VideoPlace(_videoRow++);
            int side = _view.Wide ? 24 : 30;
            bool less = _ui.Button(x, y, side, h, "-", value > least ? Ui.Bright : null), more = _ui.Button(x + w - side, y, side, h, "+", value < most ? Ui.Bright : null);
            bool own = shape == LensShape;
            Ui.Box(x + side + 2, y, w - 2 * side - 4, h, SlotFill with { A = 120 }, own ? Ui.Gold : Ui.Border);
            _font.CenterIn($"{_content.Text(zoom ? "lensZoom" : "lensFov")} {_content.Text(Shapes[shape])}: {value}{(zoom ? "%" : "°")}", x + side + 2, y, w - 2 * side - 4, h, own ? Ui.Gold : Ui.Bright);
            if (!less && !more) continue;
            // To the next round number, also from one that is not.
            int next = Math.Clamp(more ? (value / step + 1) * step : (value - 1) / step * step, least, most);
            (zoom ? _profile.Zoom : _profile.Fov)[shape] = next;
            Play("select");
            Persist();
        }
        (int left, int top, int width, int tall) = VideoPlace(_videoRow++);
        if (_ui.Button(left, top, width, tall, _content.Text("lensReset")))
        {
            Play("select");
            (_profile.Fov, _profile.Zoom) = ([0, 0, 0], [0, 0, 0]);
            Persist();
        }
        VideoHelp(_content.Text("lensHelp"), top + tall + 3);
        VideoBack(Scene.Advanced);
    }
}
