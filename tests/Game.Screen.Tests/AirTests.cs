using System.Numerics;
using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>Birds, petals, dust and rain decorate; they never hide who is fighting.</summary>
[Collection("window")]
public class AirTests(GameWindow window)
{
    [Theory]
    [InlineData(360, 640, false)]
    [InlineData(640, 400, false)]
    [InlineData(360, 640, true)]
    [InlineData(640, 400, true)]
    public void WhatFloatsNeverCoversABody(int width, int height, bool above) => window.Play(width, height, _ =>
    {
        Content content = Content.Load("content");
        Graphics g = content.Graphics with { Glow = 0 };
        QualityDef quality = content.Quality[^1] with { Outline = 0, Glow = 0, Shadows = 0 };
        PixelViewport view = PixelViewport.Fit(width, height);
        using var stage = new Stage(new ModelLibrary("assets/models/models.json"));

        Color[] Picture(bool bodies, Surface? air)
        {
            stage.Begin(view, quality, 100);
            if (above) stage.Camera(new(0, 6, 0), 158, g.CameraPitch, 0, g.CameraFov);
            else stage.Chase(new(0, g.ChaseHeight, 0), g.ChaseDistance, g.ChasePitch, 0, g.ChaseFov, content.View.Levels[0], content.View.InkEnd);
            for (int i = 0; i < 900; i++) stage.Add(stage.Models.Get("floor_cabos_0"), new Vector3(i % 30 * 16 - 240, 0, i / 30 * 16 - 320), 0, 0, new Look(Color.White, 0, 0, 1, Surface.Ground));
            if (bodies)
                foreach (Vector3 at in (Vector3[])[new(0, 0, 0), new(-30, 0, 30), new(30, 0, -40)]) stage.Add(stage.Models.Get("e_tank"), at, 0.4f, 0, Look.Plain);
            // A curtain of cubes between the camera and the bodies, a few of them higher than the camera.
            if (air is { } surface)
                for (int i = 0; i < 400; i++)
                    stage.Add(stage.Models.Get("scrap_nucleo"), Vector3.Lerp(stage.Eye, new Vector3(i % 20 * 8 - 76, i / 20 * 6, -20), 0.45f), i, 0, new Look(Color.White, 0, 0, 1, surface));
            stage.Render(g, quality, content.Themes[0]);
            Image image = Raylib.LoadImageFromTexture(stage.Image);
            var pixels = new Color[image.Width * image.Height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Raylib.GetImageColor(image, i % image.Width, i / image.Width);
            Raylib.UnloadImage(image);
            return pixels;
        }

        Color[] empty = Picture(false, null), alone = Picture(true, null), air = Picture(true, Surface.Air), solid = Picture(true, Surface.Plain);
        int[] body = [.. Enumerable.Range(0, empty.Length).Where(i => !empty[i].Equals(alone[i]))];
        Assert.True(body.Length > 300, $"only {body.Length} pixels of bodies");
        // The soles touch the floor, so a line of single pixels may go either way.
        Assert.InRange(body.Count(i => !air[i].Equals(alone[i])), 0, body.Length / 200);
        Assert.True(body.Count(i => !solid[i].Equals(alone[i])) > body.Length / 4, "the curtain is not in front of the bodies, so this proves nothing");
        Assert.True(Enumerable.Range(0, empty.Length).Except(body).Count(i => !air[i].Equals(alone[i])) > 300, "nothing floats beside the bodies");
    });
}
