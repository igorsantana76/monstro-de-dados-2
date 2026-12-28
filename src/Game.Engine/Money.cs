using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

/// <summary>
/// The two currencies as 16-bit drawings. In any text a "$" is drawn as the gold coin of Ouro and a "¢" as the purple crystal of Fichas,
/// and the number after it takes the colour of the drawing.
/// </summary>
public static class Money
{
    public const char Gold = '$', Chips = '¢';
    public const int Side = 10;
    /// <summary>How many letters wide a drawing is.</summary>
    public const int Letters = 2;

    private static readonly string[] Coin =
    [
        "...kkkk...", "..kwyyyk..", ".kwyyyygk.", "kwyyooyygk", "kyyoyygygk", "kyyoyygygk", "kyyyggyygk", ".kyyyyggk.", "..kggggk..", "...kkkk...",
    ];
    private static readonly string[] Crystal =
    [
        "....kk....", "...kssk...", "..ksqqpk..", ".ksqqpppk.", ".ksqqpprk.", ".kqqqpprk.", ".kqqpprrk.", "..kqpprk..", "...kprk...", "....kk....",
    ];

    public static bool Is(char c) => c is Gold or Chips;
    /// <summary>What belongs to the number that follows the drawing.</summary>
    public static bool Counts(char c) => c is >= '0' and <= '9' or '+' or '-' or '.' or ',';
    public static Color ColorOf(char c) => c == Gold ? Ui.Gold : Ui.Token;

    /// <summary>Both drawings side by side, the coin first.</summary>
    public static Texture2D Load()
    {
        Image image = Raylib.GenImageColor(Side * 2, Side, Color.Blank);
        for (int i = 0; i < 2; i++)
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                    if ((i == 0 ? Coin : Crystal)[y][x] is not '.' and var paint) Raylib.ImageDrawPixel(ref image, i * Side + x, y, Paint(paint));
        Texture2D texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        return texture;
    }

    public static Rectangle Place(char c) => new(c == Gold ? 0 : Side, 0, Side, Side);

    private static Color Paint(char c) => c switch
    {
        'k' => new(20, 16, 31, 255), 'o' => new(138, 74, 16, 255), 'g' => new(224, 154, 28, 255), 'y' => new(255, 210, 62, 255), 'w' => new(255, 246, 192, 255),
        'r' => new(90, 31, 122, 255), 'p' => new(162, 75, 224, 255), 'q' => new(217, 155, 255, 255), _ => new(247, 236, 255, 255),
    };
}
