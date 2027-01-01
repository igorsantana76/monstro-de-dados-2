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
    public void Evolution_comes_at_levels_25_and_35()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        PlayerState p = sim.Player;
        Assert.Equal([25, 35], Data.Balance.EvolutionLevels);
        p.Level = p.TotalLevel = 24;
        p.Xp = 0;
        LevelSystem.Run(sim);
        Assert.Null(sim.Decision);
        p.Xp = sim.XpNeeded(24);
        LevelSystem.Run(sim);
        Assert.Equal(25, p.TotalLevel);
        Assert.NotNull(sim.Decision);
        Assert.All(sim.Decision!.Cards, card => Assert.Equal(CardKind.Evolve, card.Kind));
        sim.Decision = null;
        p.Level = p.TotalLevel = 34;
        p.Xp = sim.XpNeeded(34);
        LevelSystem.Run(sim);
        Assert.Equal(35, p.TotalLevel);
        Assert.NotNull(sim.Decision);
        Assert.All(sim.Decision!.Cards, card => Assert.Equal(CardKind.Evolve, card.Kind));
    }

    [Fact]
    public void Minibosses_use_the_boss_moment_at_one_sixth_each_without_group_split()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        sim.CheatSkipTime(120);
        float moment = 40 + 20f * 4 / 12;
        int type = Data.EnemyIndex(sim.Area.Miniboss);
        Enemy one = Spawning.Make(sim, type, miniboss: true);
        Enemy another = Spawning.Make(sim, type, miniboss: true);
        float baseHp = Data.Enemies[type].Hp * Data.Balance.MinibossHp;
        Assert.Equal(baseHp * moment / Data.Finale.MinibossMomentDivisor * Data.Finale.MinibossHpBonus, one.MaxHp, 1f);
        Assert.Equal(one.MaxHp, another.MaxHp, 1f);
        int captain = Data.EnemyIndex("titan_cabos");
        Enemy boss = Spawning.Make(sim, captain, miniboss: true);
        Assert.Equal(Data.Enemies[captain].Hp * moment / Data.Finale.MinibossMomentDivisor * Data.Finale.MinibossHpBonus, boss.MaxHp, 1f);
    }

    [Fact]
    public void Difficulty_and_luck_are_independent_stats()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        sim.Bonus.Add("difficulty", 0.2f);
        sim.RecomputeStats();
        Assert.Equal(0f, sim.Stats["luck"], 3);
        Assert.Equal(0.2f, sim.Stats["difficulty"], 3);
    }

    [Fact]
    public void The_only_luck_tome_is_the_tigrinho_and_old_malware_is_gone()
    {
        ProtocolDef luck = Data.Protocols.Single(p => p.Id == "tigrinho");
        Assert.Equal("Tenho a senha do Tigrinho", luck.Name);
        Assert.Equal("luck", luck.Stat);
        Assert.Equal(0.08f, luck.Value, 4);
        Assert.DoesNotContain(Data.Protocols, p => p.Id is "malware" or "algorithm");
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        Card? card = null;
        for (int i = 0; i < 3000 && card is null; i++) card = Offers.LevelUp(sim).Cards.FirstOrDefault(c => c.Id == "tigrinho");
        Assert.NotNull(card);
        Assert.Contains("sorte", card!.Text);
        Assert.DoesNotContain("Dificuldade", card.Text);
    }

    [Fact]
    public void All_improvements_have_equal_weight()
    {
        Assert.All(Data.Protocols, p => Assert.Equal(1f, p.Weight));
    }

    [Fact]
    public void At_the_weapon_and_improvement_cap_level_up_offers_items_and_attributes()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        foreach (PowerDef def in Data.Powers.Skip(1).Take(2)) sim.Player.Powers.Add(new PowerSlot { Def = def });
        foreach (PowerSlot slot in sim.Player.Powers) slot.Level = Data.Balance.MaxPowerLevel;
        foreach (ProtocolDef def in Data.Protocols.Take(Data.Balance.ProtocolSlots)) sim.Player.Protocols[def] = Data.Balance.MaxProtocolLevel;
        Decision decision = Offers.LevelUp(sim);
        Assert.True(decision.Cards.Length >= 3);
        Assert.DoesNotContain(decision.Cards, c => c.Kind is CardKind.PowerUp or CardKind.NewPower or CardKind.Protocol);
        Assert.Contains(decision.Cards, c => c.Kind is CardKind.Module or CardKind.Stat);
    }

    [Fact]
    public void Items_have_no_copy_cap()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        ModuleDef ram = Data.Modules.First(m => m.Id == "ram");
        sim.Player.Modules.AddRange(Enumerable.Repeat(ram, 60));
        sim.Decision = null;
        Offers.FreeModule(sim);
        Assert.NotNull(sim.Decision);
        Assert.Equal(CardKind.Module, Assert.Single(sim.Decision!.Cards).Kind);
        sim.Choose(0);
        Assert.True(sim.Player.Modules.Count > 60);
    }
}
