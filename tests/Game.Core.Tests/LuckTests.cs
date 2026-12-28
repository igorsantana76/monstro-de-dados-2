namespace Game.Core.Tests;

/// <summary>Asked for by Igor: what luck keeps away for long comes in the end.</summary>
public class LuckTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    [Fact]
    public void Epic_cards_and_weapons_never_stay_away_for_long()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 11);
        int dry = 0, weaponless = 0, legendless = 0;
        for (int level = 0; level < 100; level++)
        {
            Decision d = Offers.LevelUp(sim);
            bool epic = d.Cards.Any(c => c.Kind is CardKind.PowerUp or CardKind.Protocol && c.Rarity >= 3);
            bool legend = d.Cards.Any(c => c.Kind is CardKind.PowerUp or CardKind.Protocol && c.Rarity >= 4);
            bool weapon = d.Cards.Any(c => c.Kind is CardKind.PowerUp or CardKind.NewPower);
            bool rated = d.Cards.Any(c => c.Kind is CardKind.PowerUp or CardKind.Protocol);
            Offers.Settle(sim, d);
            if (!rated) continue;
            dry = epic ? 0 : dry + 1;
            legendless = legend ? 0 : legendless + 1;
            weaponless = weapon ? 0 : weaponless + 1;
            Assert.True(dry < Data.Cards.PityRareGuarantee, $"level {level}: {dry} without an epic card");
            Assert.True(legendless <= Data.Cards.PityLegendAfter, $"level {level}: {legendless} without a legendary card");
            Assert.True(weaponless <= Data.Cards.PityWeaponAfter, $"level {level}: {weaponless} without a weapon");
        }
    }

    [Fact]
    public void The_sixth_chest_without_an_epic_module_brings_one()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 3);
        int dry = 0;
        for (int chest = 0; chest < 200; chest++)
        {
            sim.Decision = null;
            Offers.OpenChest(sim, false);
            dry = sim.Decision!.Cards.Any(c => c.Kind == CardKind.Module && c.Rarity >= 3) ? 0 : dry + 1;
            Assert.True(dry <= Data.Cards.PityChestAfter, $"chest {chest}: {dry} dry");
        }
    }
}
