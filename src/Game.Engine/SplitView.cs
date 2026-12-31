using System.Diagnostics;
using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// Split screen for exactly two local players in third person: left/right in landscape, top/bottom in portrait.
public sealed partial class GameApp
{
    /// <summary>For checks: how many frames were drawn in the two split views.</summary>
    public int SplitFrames { get; private set; }
    /// <summary>For checks: how many times the letters were painted, which is far too slow for every frame.</summary>
    public static int LetterPaintings => GlyphSheet.Paintings;

    private bool SplitPlayNow => SplitActive && _scene == Scene.Play && !Staged && _sim is { Outcome: Outcome.Running } sim
        && !_falling && !_leaving && !_feasting && !sim.Cheering;

    /// <summary>The two halves of the window, in physical pixels, and how each is seen.</summary>
    private readonly record struct Halves(bool SideBySide, int Width, int Height, PixelViewport View)
    {
        public Vector2 Corner(int view) => view == 0 ? Vector2.Zero : SideBySide ? new(Width / 2, 0) : new(0, Height / 2);
        /// <summary>The view of one half, with its place in the window.</summary>
        public PixelViewport At(int view) => View with { OffsetX = View.OffsetX + (int)Corner(view).X, OffsetY = View.OffsetY + (int)Corner(view).Y };
        public int Of(Vector2 physical) => SideBySide ? physical.X >= Width / 2 ? 1 : 0 : physical.Y >= Height / 2 ? 1 : 0;
    }

    private Halves Halve(in PixelViewport full)
    {
        // Physical size of the window, from the viewport that fits it exactly (offsets may hide a partial pixel).
        int width = full.Width * full.Scale + full.OffsetX * 2, height = full.Height * full.Scale + full.OffsetY * 2;
        bool side = width > height;
        return new Halves(side, width, height, PixelViewport.Fit(side ? width / 2 : width, side ? height : height / 2, InterfaceRoom));
    }

    private PixelViewport _inputView;  // the view that the input of this frame was read in
    private bool _inputSplit;
    private Vector2? _splitTap;        // the tap of this frame in the half being drawn, when it fell there

    /// <summary>The input is read in the pixels of the picture: with the screen split, in those of the half of the first player, who has the touch, the keys and the mouse.</summary>
    private InputSnapshot ReadInput(double nowSeconds)
    {
        bool split = SplitPlayNow;
        if (split != _inputSplit) { _inputSplit = split; _input.Clear(); }
        PixelViewport full = _view;
        _inputView = split ? Halve(full).At(0) : full;
        bool playing = _scene == Scene.Play && !Staged && _sim is { WorldPaused: false, Idle: false };
        bool several = InCoop && _coop!.LocalCount > 1;
        PlayerState? first = playing ? _sim!.Player : null;
        _input.Playing = first is not null && (several || !first.Downed && !first.Choosing);
        try
        {
            if (split) (_view, _heldWide) = (_inputView, full.Wide);
            // Fingers on the cards are not on the controls below them.
            _input.Gamepad = _input.Playing && !first!.Downed && !first.Choosing ? Layout() : null;
        }
        finally { (_view, _heldWide) = (full, null); }
        _input.Expect(_platform.Touch);
        _input.Several = several;
        PrepareLook();
        return _input.Read(_inputView, nowSeconds, _platform, _profile, _content.Controls);
    }

    /// <summary>The tap of this frame in the pixels of a view.</summary>
    private Vector2? TapIn(in PixelViewport view) => _input.Tap is not { } tap ? null : _inputView == view ? tap : view.ToVirtual(InWindow(tap));
    private Vector2 InWindow(Vector2 read) => read * _inputView.Scale + new Vector2(_inputView.OffsetX, _inputView.OffsetY);

    /// <summary>Whether a place of the window, in physical pixels, is on a button of the panel.</summary>
    private bool OverPanel(Vector2 physical)
    {
        if (!_inputSplit) return _ui.Over(_view.ToVirtual(physical));
        Halves halves = Halve(_view);
        int view = halves.Of(physical);
        return _ui.Over(halves.At(view).ToVirtual(physical), view);
    }

    private Rectangle SplitCardRegion()
    {
        int w = _view.Width, h = _view.Height;
        int panelW = Math.Min(w - 8, 230), panelH = Math.Min(Math.Max(80, h - 100), 112);
        return new Rectangle(4, h - panelH - 4, panelW, panelH);
    }

    private void EnsureSplitFlat(int index, int width, int height)
    {
        ref RenderTexture2D flat = ref _splitFlat[index];
        if (flat.Id != 0 && flat.Texture.Width == width && flat.Texture.Height == height) return;
        if (flat.Id != 0) Raylib.UnloadRenderTexture(flat);
        flat = Raylib.LoadRenderTexture(width, height);
        Raylib.SetTextureFilter(flat.Texture, TextureFilter.Point);
    }

    private static void MapProbe(ScreenProbe probe, bool sideBySide, int view, int fullWidth, int fullHeight, int viewWidth, int viewHeight)
    {
        float halfW = sideBySide ? fullWidth / 2f : fullWidth, halfH = sideBySide ? fullHeight : fullHeight / 2f;
        float sx = halfW / Math.Max(1, viewWidth), sy = halfH / Math.Max(1, viewHeight);
        float ox = sideBySide && view == 1 ? fullWidth / 2f : 0, oy = !sideBySide && view == 1 ? fullHeight / 2f : 0;
        Rectangle Rect(Rectangle r) => new(ox + r.X * sx, oy + r.Y * sy, r.Width * sx, r.Height * sy);
        for (int i = 0; i < probe.Touch.Count; i++) probe.Touch[i] = (Rect(probe.Touch[i].Area), probe.Touch[i].Label);
        float times = MathF.Min(sx, sy);
        for (int i = 0; i < probe.Text.Count; i++)
        {
            var t = probe.Text[i];
            probe.Text[i] = (t.Text, new Vector2(ox + t.At.X * sx, oy + t.At.Y * sy), t.Times * times * 0.97f);
        }
        for (int i = 0; i < probe.Icons.Count; i++) probe.Icons[i] = (Rect(probe.Icons[i].Area), probe.Icons[i].Name);
        for (int i = 0; i < probe.Boxes.Count; i++) probe.Boxes[i] = Rect(probe.Boxes[i]);
        for (int i = 0; i < probe.Bars.Count; i++)
        {
            var b = probe.Bars[i];
            probe.Bars[i] = (Rect(b.Area), b.Color, b.Fill, b.ExtraColor, b.ExtraFill);
        }
    }

    private void DrawSplitFrame(long started, float took, double nowSeconds, InputSnapshot input, int steps)
    {
        Simulation sim = _sim!;
        CoopSession room = _coop!;
        SplitFrames++;
        int originalLocal = sim.Local;
        PixelViewport full = _view;
        Halves halves = Halve(full);
        (bool sideBySide, int physW, int physH, PixelViewport hv) = halves;
        EnsureSplitFlat(0, hv.Width * hv.Scale, hv.Height * hv.Scale);
        EnsureSplitFlat(1, hv.Width * hv.Scale, hv.Height * hv.Scale);
        Graphics g = _content.Graphics;
        _stageB ??= new Stage(_stage.Models, _workers) { MinPoses = _stage.MinPoses };
        Stage stageA = _stage, stageB = _stageB;
        Stage[] stages = [stageA, stageB];

        float alpha = 1;
        bool prepared = PreparePlay(sim, input, steps, out alpha);
        if (!prepared) return; // shared scenes (fall, feast...) just ran full screen
        int percent = Math.Clamp(Math.Min(ChosenScale, g.SplitScale), 33, 200);
        _drawWorldPass = 0;
        ScreenProbe? probe = Probe;
        List<(Rectangle Area, string Label)> savedTouch = [];
        List<(string Text, Vector2 At, float Times)> savedText = [];
        List<(Rectangle Area, string Name)> savedIcons = [];
        List<Rectangle> savedBoxes = [];
        var savedBars = new List<(Rectangle Area, Color Color, float Fill, Color ExtraColor, float ExtraFill)>();
        try
        {
            for (int view = 0; view < 2; view++)
            {
                if (probe is not null)
                {
                    if (view == 0) probe.Clear();
                    else
                    {
                        savedTouch.AddRange(probe.Touch); savedText.AddRange(probe.Text); savedIcons.AddRange(probe.Icons); savedBoxes.AddRange(probe.Boxes); savedBars.AddRange(probe.Bars);
                        probe.Clear();
                    }
                }
                int seat = room.Slot + view;
                _view = hv;
                _heldWide = full.Wide;
                _splitTap = _input.Tap is { } tap && halves.Of(InWindow(tap)) == view ? halves.At(view).ToVirtual(InWindow(tap)) : null;
                _ui.BeginView(view, _splitTap);
                _font.Fit(hv.Scale);
                GlyphSheet.Fit(hv.Scale);
                Stage stage = stages[view];
                stage.AnimationStep = AnimationStep;
                stage.Begin(hv, _quality, percent);
                _stage = stage;
                sim.ViewSeat(seat);
                sim.Use(seat);
                _drawingSplitView = true;
                _splitViewLocal = view;
                Raylib.BeginTextureMode(_splitFlat[view]);
                Raylib.ClearBackground(Color.Blank);
                Rlgl.SetBlendFactorsSeparate(Rlgl.SRC_ALPHA, Rlgl.ONE_MINUS_SRC_ALPHA, Rlgl.ONE, Rlgl.ONE_MINUS_SRC_ALPHA, Rlgl.FUNC_ADD, Rlgl.FUNC_ADD);
                Raylib.BeginBlendMode(BlendMode.CustomSeparate);
                Raylib.BeginMode2D(new Camera2D { Zoom = hv.Scale });
                DrawPlayView(sim, alpha, steps);
                if (_scene == Scene.Play && !Staged || _platform.ShowsFps) DrawFps();
                AnswerTap();
                if (view == 0)
                {
                    FillAtFirstTouch();
                    PlayMusic();
                }
                EndDevices();
                Raylib.EndMode2D();
                Raylib.EndBlendMode();
                Raylib.EndTextureMode();
                stage.Finish();
                stage.Render(_content.Graphics, _quality, _theme);
                if (probe is not null) MapProbe(probe, sideBySide, view, full.Width, full.Height, hv.Width, hv.Height);
            }
            if (probe is not null)
            {
                // Keep both views' reading in full-screen coordinates: first half then second half.
                probe.Touch.InsertRange(0, savedTouch); probe.Text.InsertRange(0, savedText); probe.Icons.InsertRange(0, savedIcons); probe.Boxes.InsertRange(0, savedBoxes); probe.Bars.InsertRange(0, savedBars);
                probe.View = full;
            }
        }
        finally
        {
            _drawingSplitView = false;
            _splitViewLocal = -1;
            _stage = stageA;
            sim.ViewSeat(originalLocal);
            sim.Use(originalLocal);
            (_view, _heldWide) = (full, null);
            _font.Fit(full.Scale);
            GlyphSheet.Fit(full.Scale);
        }
        _shake = MathF.Max(0, _shake - steps * Simulation.StepSeconds);
        int bodies = sim.World.Size;
        PlayAhead();
        Raylib.BeginDrawing();
        Raylib.ClearBackground(Color.Black);
        for (int view = 0; view < 2; view++)
        {
            int hx = sideBySide ? (view == 0 ? 0 : physW / 2) : 0;
            int hy = sideBySide ? 0 : (view == 0 ? 0 : physH / 2);
            int hw = sideBySide ? (view == 0 ? physW / 2 : physW - physW / 2) : physW;
            int hh = sideBySide ? physH : (view == 0 ? physH / 2 : physH - physH / 2);
            var dest = new Rectangle(hx + hv.OffsetX, hy + hv.OffsetY, hv.Width * hv.Scale, hv.Height * hv.Scale);
            Raylib.BeginScissorMode(hx, hy, hw, hh);
            stages[view].Show(dest, _quality.Smooth != 0);
            if (_speedTest.Panel && !PictureOnly)
            {
                RenderTexture2D flat = _splitFlat[view];
                Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
                Raylib.DrawTexturePro(flat.Texture, new Rectangle(0, 0, flat.Texture.Width, -flat.Texture.Height), dest, Vector2.Zero, 0, Color.White);
                Raylib.EndBlendMode();
            }
            Raylib.EndScissorMode();
        }
        // Divider between the two views.
        int divider = Math.Max(0, g.SplitDivider * full.Scale);
        if (divider > 0)
        {
            (float br, float bg, float bb) = ThemeDef.Color(_theme.Border);
            Color line = new() { R = (byte)(br * 255), G = (byte)(bg * 255), B = (byte)(bb * 255), A = 255 };
            if (sideBySide) Raylib.DrawRectangle(physW / 2 - divider / 2, 0, divider, physH, line);
            else Raylib.DrawRectangle(0, physH / 2 - divider / 2, physW, divider, line);
        }
        DrawVersion();
        Raylib.EndDrawing();
        double cpu = Stopwatch.GetElapsedTime(started).TotalSeconds;
        LogRun(took);
        WatchClock(took);
        _stats.Frame(nowSeconds, cpu, bodies, full, stageA.Triangles + stageB.Triangles, stageA.Size);
    }
}
