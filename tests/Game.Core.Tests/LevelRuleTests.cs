using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public sealed class LevelRuleTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    [Fact]
    public void The_level_stops_at_the_cap()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        sim.Player.Xp = 1_000_000_000;
        LevelSystem.Run(sim);
        Assert.Equal(Data.Balance.MaxLevel, sim.Player.Level);
        Assert.Equal(Data.Balance.MaxLevel, sim.Player.TotalLevel);
        Assert.Equal(sim.XpNeeded(Data.Balance.MaxLevel), sim.Player.Xp);
        Assert.Equal(Data.Balance.MaxLevel - 1, sim.Player.PendingLevels);
    }

    [Fact]
    public void Evolution_comes_at_levels_25_and_40()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        PlayerState p = sim.Player;
        Assert.Equal([25, 40], Data.Balance.EvolutionLevels);
        p.Level = p.TotalLevel = 24;
        p.Xp = 0;
        LevelSystem.Run(sim);
        Assert.Null(sim.Decision);
        p.Xp = sim.XpNeeded(24);
        LevelSystem.Run(sim);
        Assert.Equal(25, p.TotalLevel);
        Assert.NotNull(sim.Decision);
        Assert.All(sim.Decision!.Cards, card => Assert.Equal(CardKind.Evolve, card.Kind));
    }

    [Fact]
    public void An_item_stops_coming_at_fifteen_copies()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        ModuleDef[] modules = Data.Modules;
        foreach (ModuleDef module in modules.Where(m => m.Id != "ram"))
            for (int i = 0; i < Data.Balance.MaxModuleCopies; i++) sim.Player.Modules.Add(module);
        Assert.True(Offers.ModuleAtCap(sim, modules.First(m => m.Id != "ram").Id));
        Assert.False(Offers.ModuleAtCap(sim, "ram"));
        for (int i = 0; i < Data.Balance.MaxModuleCopies; i++)
        {
            sim.Decision = null;
            Offers.FreeModule(sim);
            Assert.NotNull(sim.Decision);
            Card card = Assert.Single(sim.Decision!.Cards);
            Assert.Equal(CardKind.Module, card.Kind);
            Assert.Equal("ram", card.Id);
            sim.Choose(0);
        }
        Assert.Equal(Data.Balance.MaxModuleCopies, sim.Player.Modules.Count(m => m.Id == "ram"));
        Assert.True(Offers.ModuleAtCap(sim, "ram"));
        sim.Decision = null;
        Offers.FreeModule(sim);
        Assert.Equal(CardKind.Bits, Assert.Single(sim.Decision!.Cards).Kind);
    }
}
