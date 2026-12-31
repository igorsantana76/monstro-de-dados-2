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
        int panelW = Math.Min(w - 8, 230), panelH = Math.Min(h - 24, 155);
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
        try
        {
            for (int view = 0; view < 2; view++)
            {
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
