using Raylib_cs;

namespace Game.Engine;

// The build version at the bottom centre of every native screen, like the web page's data-version label.
public sealed partial class GameApp
{
    private const float VersionScale = 0.85f;
    private readonly GameFont _versionFont = new(FontPath);

    private void DrawVersion()
    {
        if (OperatingSystem.IsBrowser() || PictureOnly) return;
        string version = BuildStamp.Version;
        int width = (int)MathF.Ceiling((version.Length * GameFont.Advance - 1) * VersionScale);
        int screenWidth = Raylib.GetRenderWidth(), screenHeight = Raylib.GetRenderHeight();
        const int height = 12, pad = 4;
        int x = (screenWidth - width) / 2, y = screenHeight - height;
        Raylib.DrawRectangle(x - pad, y, width + pad * 2, height, new Color(12, 14, 34, 140));
        _versionFont.Draw(version, x, y, new Color(255, 255, 255, 141), flat: true);
    }
}
