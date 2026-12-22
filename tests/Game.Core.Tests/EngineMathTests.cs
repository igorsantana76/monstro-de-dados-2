using System.Numerics;
using Game.Engine;

namespace Game.Core.Tests;

public class EngineMathTests
{
    [Theory]
    [InlineData(1080, 1920, 6, 180, 320)]   // exact 9:16
    [InlineData(1170, 2532, 6, 195, 422)]   // 390x844 at 3x
    [InlineData(1080, 2400, 6, 180, 400)]   // 360x800 at 3x
    [InlineData(1280, 720, 2, 202, 360)]    // wide window: portrait view with bars
    [InlineData(100, 100, 1, 180, 320)]     // tiny window never goes below the base size
    public void Viewport_uses_integer_scale(int w, int h, int scale, int width, int height)
    {
        PixelViewport view = PixelViewport.Fit(w, h);
        Assert.Equal((scale, width, height), (view.Scale, view.Width, view.Height));
    }

    [Fact]
    public void Portrait_windows_are_fully_covered()
    {
        for (int w = 320; w < 1500; w += 7)
        {
            PixelViewport view = PixelViewport.Fit(w, w * 2);
            Assert.True(view.OffsetX <= 0 && view.OffsetX + view.Width * view.Scale >= w);
            Assert.True(view.OffsetY <= 0 && view.OffsetY + view.Height * view.Scale >= w * 2);
        }
    }

    [Fact]
    public void Screen_centre_maps_to_view_centre()
    {
        PixelViewport view = PixelViewport.Fit(1280, 720);
        Assert.Equal(new Vector2(101, 180), view.ToVirtual(new Vector2(640, 360)));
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
