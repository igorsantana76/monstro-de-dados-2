using System.Numerics;
using Game.Core;
using Xunit;

namespace Game.Core.Tests;

public sealed class ExplorationTests
{
    private static readonly Content Files = Content.Load(SimulationTests.FindContent());
    private static Map NewMap() => new(7, Files.World, Files.Maps[0]);

    [Fact]
    public void ItStartsDarkAndShowsWhatIsNear()
    {
        Map map = NewMap();
        var seen = new Exploration(map);
        Assert.Equal(0, seen.Share);
        Assert.False(seen.Seen(map.Start));
        seen.Follow(0, map.Start, 6);
        (int x, int y) = Map.TileOf(map.Start);
        Assert.True(seen.Seen(x + 6, y) && seen.Seen(x, y - 6));
        Assert.False(seen.Seen(x + 7, y) || seen.Seen(x + 5, y + 5));
        Assert.InRange(seen.Share, 0.01f, 0.06f);
    }

    [Fact]
    public void ALongWayIsSeenWholeAndStandingStillChangesNothing()
    {
        Map map = NewMap();
        var seen = new Exploration(map);
        seen.Follow(0, Map.Center(5, 30), 3);
        seen.Follow(0, Map.Center(50, 30), 3);
        for (int x = 5; x <= 50; x++) Assert.True(seen.Seen(x, 30));
        int version = seen.Version;
        seen.Follow(0, Map.Center(50, 30) + new Vector2(2, 2), 3);
        Assert.Equal(version, seen.Version);
        // A friend elsewhere opens their own spot, and nothing on the way to it.
        seen.Follow(1, Map.Center(30, 55), 3);
        Assert.True(seen.Seen(30, 55));
        Assert.False(seen.Seen(40, 42));
    }

    [Fact]
    public void AllOfItCanBeFound()
    {
        Map map = NewMap();
        var seen = new Exploration(map);
        for (int y = 0; y < Map.Size; y++) seen.Follow(y, Map.Center(32, y), 64);
        Assert.Equal(1, seen.Share);
        Assert.False(seen.Seen(-1, 0) || seen.Seen(Map.Size, 0));
    }
}
