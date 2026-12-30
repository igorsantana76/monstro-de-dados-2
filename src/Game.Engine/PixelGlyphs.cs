namespace Game.Engine;

/// <summary>
/// The bitmap shapes of the game's 16-bit font: 5x7 letters and numbers for the main text,
/// and 3x5 for the small text. Accents are drawn above the letter and the cedilla below it.
/// Every letter is stored upper-case and lower-case text uses the same shapes, as in a console pixel font.
/// </summary>
internal static class PixelGlyphs
{
    public const int NormalWidth = 5, NormalHeight = 7, SmallWidth = 3, SmallHeight = 5;
    public enum Accent { None, Acute, Grave, Circumflex, Tilde, Diaeresis }
    public readonly record struct Glyph(string[] Rows, Accent Accent, bool Cedilla);

    private static readonly Dictionary<char, string[]> Normal = Table(PixelGlyphsNormal.Rows);
    private static readonly Dictionary<char, string[]> Small = Table(PixelGlyphsSmall.Rows);

    private static Dictionary<char, string[]> Table(string[] flat)
    {
        var result = new Dictionary<char, string[]>();
        foreach (string entry in flat)
        {
            int sep = entry.IndexOf(':');
            result[entry[0]] = entry[(sep + 1)..].Split('/');
        }
        return result;
    }

    public static (string[] Rows, string[]? AccentRows, string[]? CedillaRows, bool Small) Lookup(char c, bool small)
    {
        (char baseChar, Accent accent, bool cedilla) = Decompose(c);
        Dictionary<char, string[]> table = small ? Small : Normal;
        if (!table.TryGetValue(baseChar, out string[]? rows)) rows = table['?'];
        int w = small ? SmallWidth : NormalWidth;
        string[]? accentRows = accent == Accent.None ? null : Accents(small)[accent];
        string[]? cedillaRows = !cedilla ? null : small ? [" .#.", "#.."] : ["..#..", ".#..."];
        return (rows, accentRows, cedillaRows, small);
    }

    private static Dictionary<Accent, string[]> Accents(bool small) => small ? SmallAccents : NormalAccents;

    private static readonly Dictionary<Accent, string[]> NormalAccents = new()
    {
        [Accent.Acute] = ["..##.", ".#..."],
        [Accent.Grave] = [".##..", "...#."],
        [Accent.Circumflex] = ["..#..", ".#.#."],
        [Accent.Tilde] = [".##.#", "#.##."],
        [Accent.Diaeresis] = [".#.#.", "....."],
    };

    private static readonly Dictionary<Accent, string[]> SmallAccents = new()
    {
        [Accent.Acute] = ["..#", ".#."],
        [Accent.Grave] = [".#.", "#.."],
        [Accent.Circumflex] = [".#.", "#.#"],
        [Accent.Tilde] = [".##", "##."],
        [Accent.Diaeresis] = ["#.#", "..."],
    };

    private static (char Base, Accent Accent, bool Cedilla) Decompose(char c) => c switch
    {
        'Á' or 'á' => ('A', Accent.Acute, false),
        'À' or 'à' => ('A', Accent.Grave, false),
        'Â' or 'â' => ('A', Accent.Circumflex, false),
        'Ã' or 'ã' => ('A', Accent.Tilde, false),
        'Ä' or 'ä' => ('A', Accent.Diaeresis, false),
        'É' or 'é' => ('E', Accent.Acute, false),
        'È' or 'è' => ('E', Accent.Grave, false),
        'Ê' or 'ê' => ('E', Accent.Circumflex, false),
        'Ë' or 'ë' => ('E', Accent.Diaeresis, false),
        'Í' or 'í' => ('I', Accent.Acute, false),
        'Ì' or 'ì' => ('I', Accent.Grave, false),
        'Î' or 'î' => ('I', Accent.Circumflex, false),
        'Ï' or 'ï' => ('I', Accent.Diaeresis, false),
        'Ó' or 'ó' => ('O', Accent.Acute, false),
        'Ò' or 'ò' => ('O', Accent.Grave, false),
        'Ô' or 'ô' => ('O', Accent.Circumflex, false),
        'Õ' or 'õ' => ('O', Accent.Tilde, false),
        'Ö' or 'ö' => ('O', Accent.Diaeresis, false),
        'Ú' or 'ú' => ('U', Accent.Acute, false),
        'Ù' or 'ù' => ('U', Accent.Grave, false),
        'Û' or 'û' => ('U', Accent.Circumflex, false),
        'Ü' or 'ü' => ('U', Accent.Diaeresis, false),
        'Ç' or 'ç' => ('C', Accent.None, true),
        'Ñ' or 'ñ' => ('N', Accent.Tilde, false),
        'Ý' or 'ý' => ('Y', Accent.Acute, false),
        'ª' => ('A', Accent.None, false),
        'º' => ('O', Accent.None, false),
        '³' => ('3', Accent.None, false),
        '×' => ('X', Accent.None, false),
        _ => (char.ToUpperInvariant(c), Accent.None, false),
    };
}
