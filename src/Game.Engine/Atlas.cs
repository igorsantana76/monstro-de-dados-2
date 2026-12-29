using System.Text.Json;
using System.Text.Json.Serialization;
using Raylib_cs;

namespace Game.Engine;

public sealed record AtlasFile(string Image, Dictionary<string, SpriteInfo> Sprites);

/// <summary>A row of equally sized frames starting at (X, Y).</summary>
public sealed record SpriteInfo(int X, int Y, int W, int H, int Frames);

// Source-generated so JSON loading survives trimming in the web build.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(AtlasFile))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class EngineJson : JsonSerializerContext;

public sealed class Atlas : IDisposable
{
    private readonly Texture2D _texture;
    private readonly Dictionary<string, SpriteInfo> _sprites;

    public Atlas(string jsonPath)
    {
        AtlasFile file = JsonSerializer.Deserialize(File.ReadAllText(jsonPath), EngineJson.Default.AtlasFile)
            ?? throw new InvalidDataException($"{jsonPath}: file is empty");
        string imagePath = Path.Combine(Path.GetDirectoryName(jsonPath)!, file.Image);
        _texture = Raylib.LoadTexture(imagePath);
        if (_texture.Id == 0) throw new InvalidDataException($"{jsonPath}: image: cannot load {imagePath}");
        Raylib.SetTextureFilter(_texture, TextureFilter.Point);
        _sprites = file.Sprites;
    }

    /// <summary>Looks a sprite up by name. Do this once at load, not per frame.</summary>
    public SpriteInfo Get(string name) =>
        _sprites.TryGetValue(name, out SpriteInfo? sprite) ? sprite : throw new KeyNotFoundException($"atlas has no sprite '{name}'");

    public SpriteInfo? Find(string name) => _sprites.GetValueOrDefault(name);

    /// <summary>Draws the first frame as a square of this side.</summary>
    public void DrawSized(SpriteInfo sprite, float x, float y, int side, Color tint) =>
        DrawSized(sprite, x, y, side, side, tint);

    /// <summary>Draws the first frame at exactly this size, one texel to one virtual pixel when the sizes match.</summary>
    public void DrawSized(SpriteInfo sprite, float x, float y, int width, int height, Color tint) =>
        Raylib.DrawTexturePro(_texture, new Rectangle(sprite.X, sprite.Y, sprite.W, sprite.H), new Rectangle(x, y, width, height), System.Numerics.Vector2.Zero, 0, tint);

    /// <summary>Draws with the top-left corner on a whole virtual pixel.</summary>
    public void Draw(SpriteInfo sprite, int frame, int x, int y, bool flipX = false) =>
        Draw(sprite, frame, x, y, Color.White, flipX);

    public void Draw(SpriteInfo sprite, int frame, int x, int y, Color tint, bool flipX = false) =>
        Raylib.DrawTextureRec(_texture,
            new Rectangle(sprite.X + frame * sprite.W, sprite.Y, flipX ? -sprite.W : sprite.W, sprite.H),
            new System.Numerics.Vector2(x, y), tint);

    public void Dispose() => Raylib.UnloadTexture(_texture);
}
