using System.Numerics;

namespace Game.Engine;

/// <summary>
/// Maps physical pixels to virtual pixels at an integer scale. Leftover space shows more of the
/// world; only windows too wide to be portrait get side bars.
/// </summary>
public readonly record struct PixelViewport(int Scale, int Width, int Height, int OffsetX, int OffsetY)
{
    public const int BaseWidth = 180;
    public const int BaseHeight = 320;
    private const float WidestPortrait = 0.8f;

    public static PixelViewport Fit(int physicalWidth, int physicalHeight)
    {
        int scale = Math.Max(1, Math.Min(physicalWidth / BaseWidth, physicalHeight / BaseHeight));
        int height = Math.Max(BaseHeight, CeilDiv(physicalHeight, scale));
        bool portrait = physicalWidth <= physicalHeight * WidestPortrait;
        int width = portrait
            ? Math.Max(BaseWidth, CeilDiv(physicalWidth, scale))
            : Math.Max(BaseWidth, height * 9 / 16);
        // Negative offsets hide a partial virtual pixel evenly at both edges.
        return new PixelViewport(scale, width, height,
            FloorHalf(physicalWidth - width * scale), FloorHalf(physicalHeight - height * scale));
    }

    public Vector2 ToVirtual(Vector2 physical) =>
        new((physical.X - OffsetX) / Scale, (physical.Y - OffsetY) / Scale);

    private static int CeilDiv(int a, int b) => (a + b - 1) / b;
    private static int FloorHalf(int a) => a >> 1;
}
