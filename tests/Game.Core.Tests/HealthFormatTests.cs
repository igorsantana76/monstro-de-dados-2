using Game.Core;

namespace Game.Core.Tests;

public class HealthFormatTests
{
    [Theory]
    [InlineData(0, "0")]
    [InlineData(842.4f, "842")]
    [InlineData(999.4f, "999")]
    [InlineData(999.6f, "1,0k")]
    [InlineData(1000, "1,0k")]
    [InlineData(900_100, "900,1k")]
    [InlineData(999_400, "999,4k")]
    [InlineData(999_600, "999,6k")]
    [InlineData(999_960, "1,0kk")]
    [InlineData(1_000_000, "1,0kk")]
    [InlineData(1_500_000, "1,5kk")]
    [InlineData(12_340_000, "12,3kk")]
    public void Life_is_shown_short_in_normal_k_and_kk(float life, string shown) =>
        Assert.Equal(shown, HealthFormat.Short(life));
}
