using Game.Core;

namespace Game.Core.Tests;

public sealed class UpgradeRuleTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    [Fact]
    public void Every_power_has_four_upgradeable_attributes_including_two_own_ones()
    {
        foreach (PowerDef power in Data.Powers)
        {
            Assert.Equal(2, power.Upgrades.Count);
            Assert.Equal(2, power.UpgradeRank.Length);
            Assert.Equal(power.Upgrades.Keys.Order(), power.UpgradeRank.Order());
        }
    }

    [Fact]
    public void Weapon_cards_roll_one_or_two_lines_and_rarity_multiplies_the_gain()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 11);
        PlayerState p = sim.Player;
        foreach (PowerDef def in Data.Powers.Skip(1).Take(Math.Max(0, Data.Balance.PowerSlots - 1))) p.Powers.Add(new PowerSlot { Def = def });
        foreach (ProtocolDef protocol in Data.Protocols) sim.Banned.Add(protocol.Id);
        var seen = new bool[5];
        for (int round = 0; round < 2500; round++)
        {
            Decision decision = Offers.LevelUp(sim);
            foreach (Card card in decision.Cards)
            {
                if (card.Kind != CardKind.PowerUp) continue;
                seen[card.Rarity] = true;
                PowerDef def = Data.Powers.First(d => d.Id == card.Id);
                var gains = card.Gains.ToDictionary(g => g.Stat, g => g.Value);
                Assert.InRange(gains.Count, 1, 2);
                if (card.Rarity > 0) Assert.Equal(2, gains.Count);
                Assert.Equal(gains.Count, gains.Keys.Distinct().Count());
                foreach ((string stat, float value) in gains)
                {
                    if (stat == "count") Assert.InRange(value, 1, Data.Cards.UpgradeQuantityMax);
                    else Assert.Equal(Data.Cards.UpgradeMin * Data.Cards.RarityScale[card.Rarity] * (stat == "range" ? Data.Cards.RangeUpgradeScale : 1), value, 3);
                }
                Assert.All(gains.Keys, stat => Assert.True(stat is "damage" or "attackSpeed" || def.UpgradeRank.Contains(stat)));
            }
        }
        Assert.Contains(true, seen);
        Assert.Equal(5, seen.Count(x => x));
    }

    [Fact]
    public void Extra_passives_raise_their_attribute_with_the_visible_level()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        MonsterDef brass = Data.Monsters[0];
        Assert.Equal("crit", brass.PassiveStat2);
        sim.Player.TotalLevel = 40;
        sim.RecomputeStats();
        Assert.Equal(MathF.Min(brass.PassivePerLevel2 * 39, brass.PassiveCap2), sim.Stats["crit"], 3);
        Assert.True(Data.Monsters.First(m => m.Id == "marombyte").PassivePerLevel2 > 0);
    }

    [Fact]
    public void Both_passives_stop_at_their_caps()
    {
        MonsterDef nevi = Data.Monsters.First(m => m.Id == "nevi");
        using var sim = new Simulation(Data, nevi, 7);
        sim.Player.TotalLevel = 80;
        sim.RecomputeStats();
        Assert.Equal(nevi.PassiveCap + Data.Balance.HpPerLevel * 79, sim.Stats[nevi.PassiveStat], 3); // passive cap plus the +1 HP per level
        Assert.Equal(nevi.PassiveCap2, sim.Stats[nevi.PassiveStat2], 4);
        Assert.True(nevi.PassiveCap > 0 && nevi.PassiveCap2 > 0);
    }
    [Fact]
    public void Boomerang_upgrades_are_size_and_quantity()
    {
        PowerDef boom = Data.Powers.First(p => p.Id == "boomerang");
        Assert.Equal(["size", "count"], boom.UpgradeRank);
        Assert.Equal("Tamanho", boom.Upgrades["size"]);
        Assert.Equal("Quantidade", boom.Upgrades["count"]);
        var slot = new PowerSlot { Def = boom };
        slot.Gain("size", 1f);
        Assert.Equal(2f, slot.Of("size"), 3);
        slot.Gain("count", 2f);
        Assert.Equal(2, slot.More);
        PowerDef orbit = Data.Powers.First(p => p.Id == "ice_orbit");
        Assert.Equal(["count", "size"], orbit.UpgradeRank);
        Assert.Equal("Tamanho", orbit.Upgrades["size"]);
        PowerDef chain = Data.Powers.First(p => p.Id == "chain");
        Assert.Equal(["count", "size"], chain.UpgradeRank);
        Assert.Equal("Sobrecarga", chain.Upgrades["size"]);
    }
}
