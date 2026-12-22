namespace SpriteGen;

/// <summary>Our 5x7 capitals with Portuguese accents, one 6x11 cell per glyph.</summary>
internal static class Font
{
    public const int CellWidth = 6, CellHeight = 11;

    public const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,:;!?+-%/()>x'ÁÀÂÃÉÊÍÓÔÕÚÇº$";

    // Seven rows per glyph, five bits per row.
    private static readonly string[] Shapes =
    [
        "0E11111F111111", "1E11111E11111E", "0E11101010110E", "1E11111111111E", "1F10101E10101F", "1F10101E101010",
        "0E11101711110F", "1111111F111111", "0E04040404040E", "0702020202120C", "11121418141211", "1010101010101F",
        "111B1515111111", "11111915131111", "0E11111111110E", "1E11111E101010", "0E11111115120D", "1E11111E141211",
        "0F10100E01011E", "1F040404040404", "1111111111110E", "11111111110A04", "1111111515150A", "11110A040A1111",
        "1111110A040404", "1F01020408101F",
        "0E11131519110E", "040C040404040E", "0E11010204081F", "1F02040201110E", "02060A121F0202", "1F101E0101110E",
        "0608101E11110E", "1F010204080808", "0E11110E11110E", "0E11110F01020C",
        "00000000000000", "00000000000C0C", "000000000C0408", "000C0C000C0C00", "000C0C000C0408", "04040404040004",
        "0E110102040004", "0004041F040400", "0000001F000000", "18190204081303", "00010204081000", "02040808080402",
        "08040202020408", "08040201020408", "0000110A040A11", "04040800000000",
    ];

    public static Canvas Sheet()
    {
        var sheet = new Canvas(Characters.Length * CellWidth, CellHeight);
        for (int i = 0; i < Characters.Length; i++)
        {
            char c = Characters[i];
            (char plain, string accent) = c switch
            {
                'Á' => ('A', "0204"), 'À' => ('A', "0804"), 'Â' => ('A', "040A"), 'Ã' => ('A', "0D16"),
                'É' => ('E', "0204"), 'Ê' => ('E', "040A"), 'Í' => ('I', "0204"), 'Ó' => ('O', "0204"),
                'Ô' => ('O', "040A"), 'Õ' => ('O', "0D16"), 'Ú' => ('U', "0204"), 'Ç' => ('C', ""),
                'º' => (' ', ""), '$' => (' ', ""), _ => (c, ""),
            };
            string shape = c == 'º' ? "0C120C00000000" : c == '$' ? "040F140E051E04" : Shapes[Characters.IndexOf(plain)];
            Rows(sheet, i * CellWidth, 2, shape);
            if (accent != "") Rows(sheet, i * CellWidth, 0, accent);
            if (c == 'Ç') Rows(sheet, i * CellWidth, 9, "0408");
        }
        return sheet;
    }

    private static void Rows(Canvas sheet, int x, int y, string hex)
    {
        for (int row = 0; row < hex.Length / 2; row++)
        {
            int bits = Convert.ToInt32(hex.Substring(row * 2, 2), 16);
            for (int column = 0; column < 5; column++)
                if ((bits >> (4 - column) & 1) != 0) sheet[x + column, y + row] = 0xFFFFFFFF;
        }
    }
}
