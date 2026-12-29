using System.Numerics;
using Raylib_cs;

namespace Game.Switch;

/// <summary>Static loading picture shown right after the window opens, while files are copied and the game loads.</summary>
internal static class Splash
{
    private static Texture2D _texture;

    public static void Show()
    {
        try
        {
            Texture2D texture = Load();
            if (texture.Id == 0)
            {
                SwitchLog.Line("splash skipped: image unavailable");
                return;
            }
            _texture = texture;
            int width = Raylib.GetRenderWidth(), height = Raylib.GetRenderHeight();
            float scale = MathF.Max(width / (float)_texture.Width, height / (float)_texture.Height);
            float sourceW = width / scale, sourceH = height / scale;
            Raylib.BeginDrawing();
            Raylib.ClearBackground(Color.Black);
            Raylib.DrawTexturePro(_texture,
                new Rectangle((_texture.Width - sourceW) / 2, (_texture.Height - sourceH) / 2, sourceW, sourceH),
                new Rectangle(0, 0, width, height), Vector2.Zero, 0, Color.White);
            Raylib.EndDrawing();
            SwitchLog.Line($"splash shown ({_texture.Width}x{_texture.Height} on {width}x{height})");
        }
        catch (Exception error)
        {
            SwitchLog.Exception("splash", error);
            Release();
        }
    }

    private static Texture2D Load()
    {
        using Stream? stream = typeof(Splash).Assembly.GetManifestResourceStream("splash.png");
        if (stream is null) return default;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        Image image = Raylib.LoadImageFromMemory(".png", memory.ToArray());
        if (image.Width == 0 || image.Height == 0) return default;
        Texture2D texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        if (texture.Id != 0) Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
        return texture;
    }

    public static void Release()
    {
        if (_texture.Id == 0) return;
        try { Raylib.UnloadTexture(_texture); }
        catch (Exception) { }
        _texture = default;
    }
}
