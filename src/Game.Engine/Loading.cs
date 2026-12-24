using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

// The pictures shown the first time the game opens, over the test of the graphics (asked for by Igor). Decision 73.
// They are drawn after the frame was timed and the chip is waited for before the next one, so the test finds the same as without them.
public sealed partial class GameApp
{
    private const int Slides = 5;
    private readonly List<Texture2D> _slides = [];
    private bool _slidesWide;
    private double _slidesSince;
    private float _loaded;

    private void DropSlides()
    {
        foreach (Texture2D slide in _slides) Raylib.UnloadTexture(slide);
        _slides.Clear();
    }

    /// <summary>One picture for each frame, while the crowd of the test still gathers and nothing is timed.</summary>
    private void LoadSlide()
    {
        if (_slidesWide != _view.Wide) DropSlides();
        _slidesWide = _view.Wide;
        if (_slides.Count == Slides) return;
        if (_slides.Count == 0) _slidesSince = _now;
        string path = $"assets/loading/{(_slidesWide ? "wide" : "tall")}_{_slides.Count + 1}.png";
        Texture2D slide = Raylib.LoadTexture(path);
        if (slide.Id == 0) throw new InvalidDataException($"cannot load {path}");
        Raylib.SetTextureFilter(slide, TextureFilter.Bilinear);
        _slides.Add(slide);
    }

    private void DrawLoading()
    {
        // It was the last frame of the test: the next screen comes, and the pictures are not needed again.
        bool over = _scene != Scene.FirstFit;
        if (!over) LoadSlide();
        Core.Graphics g = _content.Graphics;
        float each = MathF.Max(0.5f, g.LoadingSlide), since = (float)(_now - _slidesSince);
        int turn = (int)(since / each), now = turn % Slides;
        float inside = since - turn * each, fade = g.LoadingFade > 0 ? Math.Clamp(inside / g.LoadingFade, 0, 1) : 1;
        Raylib.ClearBackground(Color.Black);
        Raylib.BeginMode2D(new Camera2D { Offset = new Vector2(_view.OffsetX, _view.OffsetY), Zoom = _view.Scale });
        if (turn > 0 && fade < 1) Slide((now + Slides - 1) % Slides, inside + each, 1);
        Slide(now, inside, turn > 0 ? fade : 1);

        int w = _view.Width, h = _view.Height;
        bool wide = _view.Wide;
        float name = wide ? MathF.Min(w * 0.4f, h * 0.36f * LogoShape) : w - 24;
        DrawLogo(_content.Starts[0], wide ? 8 : 12, wide ? 6 : 14, name);

        // The words over the button that skips, which DrawTrial hears; beside it on a wide window, where they would cover the monster.
        int from = wide ? 72 : 0, center = (from + w) / 2;
        List<string> tip = GameFont.Wrap(_content.Text($"loading{now + 1}"), w - from - 28), about = GameFont.Wrap(_content.Text("loading"), w - from - 28);
        int rows = Math.Max(2, tip.Count + about.Count), bar = h - (wide ? 15 + rows * 11 : 40), y = wide ? h - 5 - rows * 11 : bar - 8 - about.Count * 11 - 4 - tip.Count * 11, top = wide ? bar - 5 : y - 7;
        Raylib.DrawRectangle(0, top, w, h - top, new Color(10, 12, 28, 205));
        foreach (string line in tip) { _font.Center(line, center, y, Ui.Gold); y += 11; }
        if (!wide) y += 4;
        foreach (string line in about) { _font.Center(line, center, y, Ui.Bright); y += 11; }

        // How many choices there still are to try is a guess, so the bar slows down instead of going back.
        float steps = MathF.Ceiling(MathF.Log2(Math.Max(2, _rungs.Length))) + 2;
        float goal = over ? 1 : MathF.Min(0.97f, (_pilot.Tests.Count + (_warm > 0 ? 0.2f : 0.8f)) / steps);
        _loaded = MathF.Max(_loaded, _loaded + (goal - _loaded) * MathF.Min(1, _delta * 0.6f));
        Raylib.DrawRectangle(13, bar - 1, w - 26, 6, Color.Black);
        Raylib.DrawRectangle(14, bar, w - 28, 4, Ui.Panel);
        Raylib.DrawRectangleRec(new Rectangle(14, bar, (w - 28) * _loaded, 4), Ui.Gold);
        Ui.Box(8, h - 28, 60, 24, Ui.Panel, Ui.Border);
        _font.Center(_content.Text("skip"), 38, h - 28 + (24 - GameFont.LineHeight) / 2, Ui.Soft);
        Raylib.EndMode2D();
        // The chip is done with the pictures before the next frame is timed.
        Rlgl.DrawRenderBatchActive();
        WaitForChip();
        if (over) { DropSlides(); _loaded = 0; }

        // A picture over the whole window, cut where it is too long, coming slowly nearer.
        void Slide(int index, float age, float opacity)
        {
            if (index >= _slides.Count) return;
            Texture2D slide = _slides[index];
            float zoom = 1 + g.LoadingZoom * age / each, scale = MathF.Max(_view.Width / (float)slide.Width, _view.Height / (float)slide.Height);
            float sw = _view.Width / scale / zoom, sh = _view.Height / scale / zoom;
            Raylib.DrawTexturePro(slide, new Rectangle((slide.Width - sw) / 2, (slide.Height - sh) / 2, sw, sh), new Rectangle(0, 0, _view.Width, _view.Height), Vector2.Zero, 0, Color.White with { A = (byte)(255 * opacity) });
        }
    }
}
