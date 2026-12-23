namespace Game.Core.Tests;

/// <summary>The first screen follows the monsters and the maps: docs/START_SCREEN.md.</summary>
public sealed class StartScreenTests
{
    private static readonly Content C = Content.Load(SimulationTests.FindContent());

    [Fact]
    public void EveryMonsterHasOneFirstScreenAndNoneIsLeftOver() =>
        Assert.Equal(C.Monsters.Select(m => m.Id).Order(), C.Starts.Select(s => s.Id).Order());

    [Fact]
    public void EveryMapHasOneThemeAndNoneIsLeftOver() =>
        Assert.Equal(C.Maps.Select(m => m.Id).Order(), C.Themes.Select(t => t.Id).Order());
}
