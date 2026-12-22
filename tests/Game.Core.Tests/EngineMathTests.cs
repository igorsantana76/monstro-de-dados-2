using System.Numerics;
using Game.Engine;

namespace Game.Core.Tests;

public class EngineMathTests
{
    [Theory]
    [InlineData(1080, 1920, 6, 180, 320)]   // exact 9:16
    [InlineData(1170, 2532, 6, 195, 422)]   // 390x844 at 3x
    [InlineData(1080, 2400, 6, 180, 400)]   // 360x800 at 3x
    [InlineData(1920, 1080, 5, 384, 216)]   // PC, full screen
    [InlineData(2400, 1080, 5, 480, 216)]   // the same phone on its side
    [InlineData(1280, 720, 3, 427, 240)]
    [InlineData(1024, 768, 3, 342, 256)]    // 4:3
    [InlineData(1000, 1000, 3, 334, 334)]   // nearly square: the tall layout, filled
    [InlineData(100, 100, 1, 180, 320)]     // tiny window never goes below the base size
    public void Viewport_uses_integer_scale(int w, int h, int scale, int width, int height)
    {
        PixelViewport view = PixelViewport.Fit(w, h);
        Assert.Equal((scale, width, height), (view.Scale, view.Width, view.Height));
    }

    [Fact]
    public void Every_window_is_fully_covered()
    {
        foreach (float shape in new[] { 2.2f, 1.6f, 1, 0.75f, 0.56f, 0.42f })
            for (int w = 320; w < 2600; w += 7)
            {
                int h = (int)(w * shape);
                PixelViewport view = PixelViewport.Fit(w, h);
                Assert.True(view.OffsetX <= 0 && view.OffsetX + view.Width * view.Scale >= w);
                Assert.True(view.OffsetY <= 0 && view.OffsetY + view.Height * view.Scale >= h);
            }
    }

    [Fact]
    public void Screen_centre_maps_to_view_centre()
    {
        PixelViewport view = PixelViewport.Fit(1920, 1080);
        Assert.Equal(new Vector2(192, 108), view.ToVirtual(new Vector2(960, 540)));
    }

    [Fact]
    public void Fixed_step_carries_the_remainder_and_caps_catch_up()
    {
        var clock = new FixedStep(0.01, 5);
        Assert.Equal(0, clock.Advance(1));
        Assert.Equal(2, clock.Advance(1.025));
        Assert.Equal(0.5f, clock.Alpha, 0.01f);
        Assert.Equal(5, clock.Advance(9));
        Assert.Equal(0, clock.Advance(9.001));
    }
}
