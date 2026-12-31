using Game.Core;

namespace Game.Core.Tests;

/// <summary>Luck is the only rarity engine: the Megabonk table, with no pity or guaranteed draws.</summary>
public class LuckTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    private static float Share(int rarityAtLeast, ulong seed, float luck, int draws = 4000)
    {
        using var sim = new Simulation(Data, Data.Monsters[0], seed);
        sim.Bonus.Add("luck", luck);
        sim.RecomputeStats();
        int high = 0;
        for (int i = 0; i < draws; i++)
        {
            Decision decision = Offers.Statue(sim, new Structure { Kind = StructureKind.Statue, Position = System.Numerics.Vector2.Zero });
            foreach (Card card in decision.Cards)
                if (card.Rarity >= rarityAtLeast) high++;
        }
        return (float)high / (draws * 3);
    }

    [Fact]
    public void Higher_luck_gives_more_epic_and_legendary_cards()
    {
        float zero = Share(3, 11, 0f), hundred = Share(3, 11, 1f), fiveHundred = Share(3, 11, 5f);
        Assert.True(zero < hundred && hundred < fiveHundred, $"{zero} < {hundred} < {fiveHundred}");
        Assert.InRange(Share(4, 12, 0f), 0.008f, 0.025f);       // 1.62% legendary at 0% luck
        Assert.InRange(Share(4, 12, 10f), 0.28f, 0.37f);         // 32.69% legendary at 1000% luck
    }

    [Fact]
    public void There_is_no_pity_and_no_guaranteed_rarity_in_the_content()
    {
        Assert.DoesNotContain("pity", string.Join(' ', typeof(Cards).GetProperties().Select(p => p.Name)), StringComparison.OrdinalIgnoreCase);
        Assert.All(Data.Protocols, p => Assert.Equal(1f, p.Weight));
    }
}
