using Xunit;

namespace Game.Core.Tests;

public sealed class DetMathTests
{
    [Fact]
    public void Our_maths_agrees_with_the_library()
    {
        float[] angles = [-1000f, -100f, -3 * MathF.PI, -MathF.PI, -1.5f, -0.3f, 0f, 0.3f, 1.5f, MathF.PI, 3 * MathF.PI, 100f, 1000f];
        foreach (float a in angles)
        {
            Assert.InRange(DetMath.Sin(a), MathF.Sin(a) - 2e-5f, MathF.Sin(a) + 2e-5f);
            Assert.InRange(DetMath.Cos(a), MathF.Cos(a) - 2e-5f, MathF.Cos(a) + 2e-5f);
            (float s, float c) = DetMath.SinCos(a);
            Assert.Equal(DetMath.Sin(a), s);
            Assert.Equal(DetMath.Cos(a), c);
        }
        (float[] ys, float[] xs) = ([0f, 1f, 1f, 0f, -1f, -1f, 0.3f, -0.7f, 5f], [0f, 0f, 1f, 1f, 0f, -1f, 0.9f, 0.2f, 5f]);
        for (int i = 0; i < ys.Length; i++)
            Assert.InRange(DetMath.Atan2(ys[i], xs[i]), MathF.Atan2(ys[i], xs[i]) - 2e-5f, MathF.Atan2(ys[i], xs[i]) + 2e-5f);
        foreach (float x in new[] { 0f, 1e-6f, 0.25f, 1f, 2f, 100f, 1e6f })
            Assert.InRange(DetMath.Sqrt(x), MathF.Sqrt(x) * (1 - 1e-5f) - 1e-8f, MathF.Sqrt(x) * (1 + 1e-5f) + 1e-8f);
        foreach (float x in new[] { -20f, -2f, -0.5f, 0f, 0.5f, 1f, 2f, 10f })
        {
            Assert.InRange(DetMath.Exp(x), MathF.Exp(x) * (1 - 1e-5f) - 1e-8f, MathF.Exp(x) * (1 + 1e-5f) + 1e-8f);
            if (x >= 0) Assert.InRange(DetMath.Pow(x, 1.7f), MathF.Pow(x, 1.7f) * (1 - 1e-5f) - 1e-8f, MathF.Pow(x, 1.7f) * (1 + 1e-5f) + 1e-8f);
        }
        foreach (float x in new[] { -3.5f, -2.5f, -1.5f, -0.5f, -0.499f, 0f, 0.5f, 1.5f, 2.5f, 3.5f })
        {
            Assert.Equal(MathF.Round(x), DetMath.Round(x));
            Assert.Equal(MathF.Floor(x), DetMath.Floor(x));
            Assert.Equal(MathF.Ceiling(x), DetMath.Ceiling(x));
        }
    }
}
