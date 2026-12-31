using System.Numerics;

namespace Game.Engine;

/// <summary>
/// Maps physical pixels to virtual pixels at an integer scale. The window is always filled: leftover space shows more of
/// the world. Wide windows (a PC, a phone on its side) have a smaller base height, so text and buttons keep their size.
/// </summary>
public readonly record struct PixelViewport(int Scale, int Width, int Height, int OffsetX, int OffsetY, bool Wide)
{
    public const int BaseWidth = 180, BaseHeight = 320;
    public const int WideBaseWidth = 320, WideBaseHeight = 200;
    private const float WideFrom = 1.3f;

    /// <param name="room">How much more fits than on a phone: 1 is the size for a finger, 1.2 has everything a fifth smaller, for who sits before a monitor or a TV.</param>
    public static PixelViewport Fit(int physicalWidth, int physicalHeight, float room = 1)
    {
        bool wide = physicalWidth > physicalHeight * WideFrom;
        int baseWidth = wide ? WideBaseWidth : BaseWidth, baseHeight = wide ? WideBaseHeight : BaseHeight;
        int scale = (int)MathF.Max(1, MathF.Min(physicalWidth / (baseWidth * room), physicalHeight / (baseHeight * room)));
        int height = Math.Max(baseHeight, CeilDiv(physicalHeight, scale)), width = Math.Max(baseWidth, CeilDiv(physicalWidth, scale));
        // Negative offsets hide a partial virtual pixel evenly at both edges.
        return new PixelViewport(scale, width, height,
            FloorHalf(physicalWidth - width * scale), FloorHalf(physicalHeight - height * scale), wide);
    }

    public Vector2 ToVirtual(Vector2 physical) =>
        new((physical.X - OffsetX) / Scale, (physical.Y - OffsetY) / Scale);

    private static int CeilDiv(int a, int b) => (a + b - 1) / b;
    private static int FloorHalf(int a) => a >> 1;
}
