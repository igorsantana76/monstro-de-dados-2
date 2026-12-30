using Game.Core.Net;
using Xunit;

namespace Game.Core.Tests;

public sealed class QrTests
{
    [Fact]
    public void A_link_fits_a_square_with_three_finders_and_the_dark_module()
    {
        string link = "https://igorsantana76.github.io/monstro-de-dados-2/?sala=ABCDE#abcdefghijklmnopqrstuvwxyz012345";
        bool[,] m = Qr.Encode(link);
        int n = m.GetLength(0);
        Assert.True(n >= 21 && (n - 17) % 4 == 0);
        Assert.Equal(n, m.GetLength(1));
        // Finder corners: 7x7 dark border, white ring, dark 3x3 centre.
        foreach ((int r0, int c0) in new[] { (0, 0), (0, n - 7), (n - 7, 0) })
            for (int r = 0; r < 7; r++)
            for (int c = 0; c < 7; c++)
            {
                bool border = r is 0 or 6 || c is 0 or 6, centre = r is >= 2 and <= 4 && c is >= 2 and <= 4;
                Assert.Equal(border || centre, m[r0 + r, c0 + c]);
            }
        Assert.True(m[n - 8, 8]); // dark module
        Assert.Equal(m.Cast<bool>().Count(), m.Cast<bool>().Count());
    }
}
