using System.Numerics;
using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>Poses computed on the workers give exactly the same picture as on the main thread.</summary>
[Collection("window")]
[Trait("Group", "graphics")]
public class PoseTests(GameWindow window)
{
    [Theory]
    [InlineData(360, 640, false)]
    [InlineData(640, 400, false)]
    [InlineData(360, 640, true)]
    [InlineData(640, 400, true)]
    public void OneAndFourThreadsDrawTheSamePicture(int width, int height, bool above) => window.Play(width, height, _ =>
    {
        Content content = Content.Load("content");
        Graphics g = content.Graphics with { Glow = 0 };
        QualityDef quality = content.Quality[^1] with { Outline = 0, Glow = 0, Shadows = 0 };
        PixelViewport view = PixelViewport.Fit(width, height);

        Color[] Picture(int threads)
        {
            using Workers workers = threads == 1 ? Workers.None : new Workers(threads);
            using var stage = new Stage(new ModelLibrary("assets/models/models.json"), workers) { MinPoses = 0 };
            stage.Begin(view, quality, 100);
            if (above) stage.Camera(new(0, 6, 0), 158, g.CameraPitch, 0, g.CameraFov);
            else stage.Chase(new(0, g.ChaseHeight, 0), g.ChaseDistance, g.ChasePitch, 0, g.ChaseFov, content.View.Levels[0], content.View.InkEnd);
            Model3D floor = stage.Models.Get("floor_cabos_0"), body = stage.Models.Get("e_tank");
            for (int i = 0; i < 30; i++) stage.Add(floor, new Vector3(i % 6 * 16 - 40, 0, i / 6 * 16 - 40), 0, 0, new Look(Color.White, 0, 0, 1, Surface.Ground));
            for (int i = 0; i < 90; i++)
                stage.Add(body, new Vector3(i % 10 * 14 - 63, 0, i / 10 * 14 - 56), i * 0.2f, i * 0.13f, Look.Plain);
            stage.Render(g, quality, content.Themes[0]);
            Assert.True(stage.Triangles > 1000, $"only {stage.Triangles} triangles");
            Image image = Raylib.LoadImageFromTexture(stage.Image);
            var pixels = new Color[image.Width * image.Height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Raylib.GetImageColor(image, i % image.Width, i / image.Width);
            Raylib.UnloadImage(image);
            return pixels;
        }

        Assert.Equal(Picture(1), Picture(4));
    });
}
