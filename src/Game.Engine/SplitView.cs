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

    private bool SplitPlayNow => SplitActive && _scene == Scene.Play && !Staged && _sim is { Outcome: Outcome.Running } sim
        && !_falling && !_leaving && !_feasting && !sim.Cheering;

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
        // Physical size of the window, from the viewport that fits it exactly (offsets may hide a partial pixel).
        int physW = full.Width * full.Scale + full.OffsetX * 2;
        int physH = full.Height * full.Scale + full.OffsetY * 2;
        bool sideBySide = physW > physH;
        int halfW = sideBySide ? physW / 2 : physW, halfH = sideBySide ? physH : physH / 2;
        PixelViewport hv = PixelViewport.Fit(halfW, halfH);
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
                if (view == 0)
                {
                    AnswerTap();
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
                probe.Touch.AddRange(savedTouch); probe.Text.AddRange(savedText); probe.Icons.AddRange(savedIcons); probe.Boxes.AddRange(savedBoxes); probe.Bars.AddRange(savedBars);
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
            _view = full;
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
