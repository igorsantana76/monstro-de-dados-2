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
    public void The_composition_of_the_gains_gives_the_rarity_of_the_weapon_card()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 11);
        PlayerState p = sim.Player;
        foreach (PowerDef def in Data.Powers.Skip(1).Take(2)) p.Powers.Add(new PowerSlot { Def = def });
        foreach (ProtocolDef protocol in Data.Protocols) sim.Banned.Add(protocol.Id);
        var seen = new bool[5];
        for (int round = 0; round < 1000; round++)
        {
            Decision decision = Offers.LevelUp(sim);
            foreach (Card card in decision.Cards)
            {
                if (card.Kind != CardKind.PowerUp) continue;
                seen[card.Rarity] = true;
                PowerDef def = Data.Powers.First(d => d.Id == card.Id);
                string rank1 = def.UpgradeRank[0], rank2 = def.UpgradeRank[1];
                var gains = card.Gains.ToDictionary(g => g.Stat, g => g.Value);
                int specials = (gains.ContainsKey(rank1) ? 1 : 0) + (gains.ContainsKey(rank2) ? 1 : 0);
                bool common = gains.ContainsKey("damage") || gains.ContainsKey("attackSpeed");
                float min = Data.Cards.UpgradeMin * Data.Cards.UpgradeReward[card.Rarity];
                bool above = gains.Any(g => g.Key != "count" ? g.Value > min + 0.0001f : g.Value > 1);
                switch (card.Rarity)
                {
                    case 0:
                        Assert.Equal(0, specials);
                        Assert.True(common);
                        Assert.False(above);
                        break;
                    case 1:
                        Assert.Equal(1, specials);
                        Assert.False(common);
                        Assert.False(above);
                        break;
                    case 2:
                        Assert.Single(gains);
                        Assert.True(above, $"{def.Id}: {string.Join(", ", gains)}");
                        break;
                    case 3:
                        Assert.Equal(1, specials);
                        Assert.True(common);
                        break;
                    case 4:
                        Assert.Equal(2, specials);
                        break;
                }
                foreach (float value in gains.Values) Assert.True(value > 0);
                if (gains.TryGetValue("count", out float count)) Assert.InRange(count, 1, Data.Cards.UpgradeQuantityMax);
            }
        }
        Assert.Contains(true, seen);
        Assert.True(seen.Count(x => x) >= 4, "expected most rarity levels to show up");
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
        Assert.Equal(nevi.PassiveCap, sim.Stats[nevi.PassiveStat], 3);
        Assert.Equal(nevi.PassiveCap2, sim.Stats[nevi.PassiveStat2], 4);
        Assert.True(nevi.PassiveCap > 0 && nevi.PassiveCap2 > 0);
    }
}
