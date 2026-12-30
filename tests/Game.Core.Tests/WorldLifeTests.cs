using System.Numerics;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>The people and the events of each map.</summary>
public class WorldLifeTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Everyone_who_lives_on_a_map_is_there_and_moves_nothing_else(int map)
    {
        for (ulong seed = 0; seed < 30; seed++)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], seed, map: map);
            Structure[] people = [.. sim.Map.Structures.Where(s => s.Kind == StructureKind.Npc)];
            Assert.Equal(sim.Residents.Length, people.Length);
            Assert.InRange(people.Length, Data.World.NpcCount[0], Data.World.NpcCount[1]);
            Assert.Equal(people.Length, sim.Residents.Distinct().Count());
            float luck = sim.TeamStat("luck");
            var empty = new Map(seed, Data.World, Data.Maps[map], luck: luck, gentle: map == 0);
            Assert.Equal(empty.Structures.Select(s => s.Position), sim.Map.Structures.Where(s => s.Kind != StructureKind.Npc).Select(s => s.Position));
        }
    }

    [Fact]
    public void Every_offer_is_free_raises_one_attribute_and_lowers_another()
    {
        foreach (NpcDef npc in Data.Npcs)
            for (int i = 0; i < npc.Offers.Length; i++)
            {
                NpcOffer offer = npc.Offers[i];
                (Simulation sim, Structure place) = Meet(npc.Id);
                using var _ = sim;
                (float up, float down) = (sim.Bonus[offer.Gives], sim.Bonus[offer.Takes]);
                sim.Player.Bits = 100;
                (float gives, float takes) = (offer.Value * (offer.Gives == "maxHp" ? sim.MaxHp : 1), offer.Cost * (offer.Takes == "maxHp" ? sim.MaxHp : 1));
                sim.Decision = Offers.Npc(sim, place);
                Assert.Equal(npc.Offers.Length + 1, sim.Decision!.Cards.Length);
                Assert.StartsWith("+", sim.Decision.Cards[i].Text);
                Assert.StartsWith("-", sim.Decision.Cards[i].Cost);
                sim.Choose(i);
                Assert.True(place.Used);
                Assert.Equal(100, sim.Player.Bits);
                Assert.Equal(up + gives, sim.Bonus[offer.Gives], offer.Gives == "maxHp" ? 0.6f : 0.001f);
                Assert.Equal(down - takes, sim.Bonus[offer.Takes], offer.Takes == "maxHp" ? 0.6f : 0.001f);
                Assert.Contains(npc.Id, sim.Dealt);
            }
    }

    private static (Simulation, Structure) Meet(string id)
    {
        int map = Array.FindIndex(Data.Maps, m => m.Id == Data.Npcs.First(n => n.Id == id).Map);
        for (ulong seed = 0; ; seed++)
        {
            var sim = new Simulation(Data, Data.Monsters[0], seed, map: map);
            if (sim.Map.Structures.FirstOrDefault(s => s.Kind == StructureKind.Npc && sim.Residents[s.Variant].Id == id) is { } place) return (sim, place);
            sim.Dispose();
        }
    }

    private static Simulation At(StructureKind kind, out Structure place, int bits = 100_000, int map = 1)
    {
        for (ulong seed = 1; ; seed++)
        {
            var sim = new Simulation(Data, Data.Monsters[0], seed, map: map) { Immortal = true };
            sim.Player.Bits = bits;
            if (sim.Map.Structures.FirstOrDefault(s => s.Kind == kind) is { } found) { place = found; return sim; }
            sim.Dispose();
        }
    }

    [Fact]
    public void Luck_brings_more_towers_and_never_passes_the_limits()
    {
        double Mean(float luck, int[] range) => Enumerable.Range(0, 400).Average(i =>
        {
            int count = Map.Draw(new Rng((ulong)i), range, Data.World, luck);
            Assert.InRange(count, range[0], range[1]);
            return count;
        });
        Assert.True(Mean(1, Data.World.SellerCount) > Mean(0, Data.World.SellerCount) + 0.3);
        using var first = new Simulation(Data, Data.Monsters[0], 3);
        Assert.Equal(Data.World.PirateQuarantineFirst[0], first.Map.Structures.Count(s => s.Kind == StructureKind.Pirate));
        Assert.Equal(Data.World.PirateQuarantineFirst[1], first.Map.Structures.Count(s => s.Kind == StructureKind.Quarantine));
    }

    [Fact]
    public void The_seller_shows_prices_to_whoever_has_no_money_and_sells_one_thing()
    {
        using Simulation sim = At(StructureKind.Seller, out Structure place, bits: 0);
        sim.Decision = Offers.Seller(sim, place);
        Card[] goods = [.. sim.Decision!.Cards.Where(c => c.Kind == CardKind.Deal)];
        Assert.Equal(Data.World.SellerGoods, goods.Length);
        Assert.All(goods, c => Assert.True(c.Price > 0));
        sim.Choose(0);
        Assert.NotNull(sim.Decision);
        Assert.Empty(sim.Player.Deals);
        sim.Player.Bits = goods[0].Price;
        sim.Choose(0);
        Assert.Equal(0, sim.Player.Bits);
        Assert.Equal([goods[0].Id], sim.Player.Deals);
        Assert.True(place.Used);
        Assert.DoesNotContain(Offers.Seller(sim, place)!.Cards, c => c.Id == goods[0].Id);
    }

    [Fact]
    public void What_the_seller_sells_does_what_it_says()
    {
        using Simulation sim = At(StructureKind.Zip, out Structure zip);
        int price = Offers.ZipPrice(sim), bits = sim.Player.Bits;
        Deals.Buy(sim, "masterKey");
        for (int i = 0; i < 3; i++)
        {
            sim.Decision = Offers.Zip(sim, zip);
            sim.Choose(0);
            sim.Choose(0);
        }
        Assert.Equal(bits, sim.Player.Bits);
        Assert.Equal(price, Offers.ZipPrice(sim));
        Assert.Equal(0, sim.Player.FreeZips);

        Assert.Equal(3, Offers.LevelUp(sim).Cards.Count(c => c.Kind != CardKind.Leave));
        Deals.Buy(sim, "loadedDie");
        Assert.Equal(4, Offers.LevelUp(sim).Cards.Count(c => c.Kind != CardKind.Leave));

        sim.Player.Hp = 10;
        Deals.Fell(sim);
        Assert.Equal(10, sim.Player.Hp);
        Deals.Buy(sim, "bloodPact");
        Deals.Fell(sim);
        Assert.Equal(10 + sim.MaxHp * 0.1f, sim.Player.Hp, 0.01f);
    }

    [Fact]
    public void The_closed_box_is_a_legendary_or_a_curse()
    {
        int good = 0, bad = 0;
        for (ulong seed = 0; seed < 80; seed++)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], seed);
            Deals.Buy(sim, "closedBox");
            Card card = sim.Decision!.Cards[0];
            if (card.Kind == CardKind.Curse) { bad++; Assert.True(card.Gains[0].Value < 0); float was = sim.Bonus[card.Gains[0].Stat]; sim.Choose(0); Assert.True(sim.Bonus[card.Gains[0].Stat] < was); }
            else { good++; Assert.Equal(3, Data.Modules.First(m => m.Id == card.Id).Rarity); }
        }
        Assert.InRange(good, 45, 75);
        Assert.InRange(bad, 5, 35);
    }

    [Fact]
    public void Download_is_paid_and_dearer_for_the_rarer()
    {
        using Simulation sim = At(StructureKind.Download, out Structure place);
        Assert.True(Offers.DownloadPrice(sim, 3) > Offers.DownloadPrice(sim, 0));
        Assert.True(Offers.DownloadPrice(sim, 0) > Offers.ZipPrice(sim));
        int bits = sim.Player.Bits;
        sim.Decision = Offers.Download(sim, place);
        Card card = sim.Decision.Cards[0];
        sim.Choose(0);
        Assert.Equal(bits - card.Price, sim.Player.Bits);
        Assert.Contains(sim.Player.Modules, m => m.Id == card.Id);
    }

    [Fact]
    public void A_download_tower_with_every_item_at_its_cap_offers_only_leaving()
    {
        using Simulation sim = At(StructureKind.Download, out Structure place);
        foreach (ModuleDef module in Data.Modules)
            for (int i = 0; i < Data.Balance.MaxModuleCopies; i++) sim.Player.Modules.Add(module);
        Decision decision = Offers.Download(sim, place);
        Assert.Equal(CardKind.Leave, Assert.Single(decision.Cards).Kind);
    }

    [Fact]
    public void Mining_gives_the_status_it_shows_and_makes_the_run_harder()
    {
        using Simulation sim = At(StructureKind.Mining, out Structure place, bits: 0);
        sim.Decision = Offers.Mining(sim, place);
        Card card = sim.Decision.Cards[0];
        float was = sim.Bonus[card.Gains[0].Stat], hard = sim.Bonus["difficulty"];
        sim.Choose(0);
        Assert.True(sim.Player.Bits > 0);
        Assert.Equal(was + card.Gains[0].Value, sim.Bonus[card.Gains[0].Stat], 0.001f);
        Assert.Equal(hard + Data.World.MiningDifficulty, sim.Bonus["difficulty"], 0.001f);
    }

    [Fact]
    public void What_the_copier_made_more_of_is_never_given_up()
    {
        using Simulation sim = At(StructureKind.Copier, out Structure place);
        ModuleDef[] common = [.. Data.Modules.Where(m => m.Rarity == 0 && m.Stat != "revive" && m.Stat != "count").Take(3)];
        sim.Player.Modules.AddRange(common);
        for (int i = 0; i < 40; i++)
        {
            Decision? offer = Offers.Copier(sim, place);
            if (offer is null) break;
            string[] ids = offer.Cards[0].Id.Split('|');
            Assert.NotEqual(ids[0], ids[1]);
            Assert.DoesNotContain(ids[1], sim.Player.Copied);
            int count = sim.Player.Modules.Count, bits = sim.Player.Bits;
            sim.Decision = offer;
            sim.Choose(0);
            Assert.Equal(count, sim.Player.Modules.Count);
            Assert.Equal(bits - offer.Cards[0].Price, sim.Player.Bits);
            place.Used = false;
        }
        Assert.NotEmpty(sim.Player.Copied);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Each_pirate_tower_brings_one_more_boss(int pirated)
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 4) { Immortal = true };
        sim.Step(default);
        sim.CheatBoss();
        int plain = Fought(sim);
        using var hard = new Simulation(Data, Data.Monsters[0], 4) { Immortal = true, Pirated = pirated };
        hard.Step(default);
        hard.CheatBoss();
        Assert.Equal(plain + pirated, Fought(hard));

        static int Fought(Simulation sim)
        {
            for (int i = 0; i < 60 * 20 && sim.Bosses.Count(b => sim.World.IsAlive(b)) == 0; i++) { sim.Answer(); sim.Step(default); }
            for (int i = 0; i < 30; i++) { sim.Answer(); sim.Step(default); }
            return sim.Bosses.Count(b => sim.World.IsAlive(b));
        }
    }

    [Fact]
    public void Each_quarantine_brings_half_a_miniboss_more_for_each()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 4);
        Assert.Equal(0, SpawnSystem.More(sim, 2));
        sim.Quarantined = 2;
        Assert.Equal(2, SpawnSystem.More(sim, 2));
    }

    [Fact]
    public void Events_start_on_time_hurt_only_after_the_warning_and_stop_for_the_boss()
    {
        foreach (EventDef e in Data.Events)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], 9, map: Array.FindIndex(Data.Maps, m => m.Id == e.Map)) { Immortal = true };
            void Step() { sim.Answer(); sim.Step(default); }
            while (sim.Time < e.Times[0] - 0.1f) Step();
            Assert.Null(sim.Event);
            bool fell = false;
            for (int i = 0; i < 60 * 5; i++)
            {
                Step();
                foreach (Zone z in sim.Strikes.Where(z => z.Weather)) { fell = true; Assert.False(sim.Map.Solid(z.Position)); }
            }
            Assert.Equal(e, sim.Event);
            Assert.True(fell, e.Id);
            sim.CheatBoss();
            for (int i = 0; i < 5; i++) Step();
            Assert.Null(sim.Event);
        }
    }
}
