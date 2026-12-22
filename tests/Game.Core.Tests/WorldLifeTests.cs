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
            Assert.True(people.Length >= 2);
            var empty = new Map(seed, Data.World, Data.Maps[map]);
            Assert.Equal(empty.Structures.Select(s => s.Position), sim.Map.Structures.Where(s => s.Kind != StructureKind.Npc).Select(s => s.Position));
        }
    }

    [Fact]
    public void Every_offer_gives_what_it_says_and_takes_its_price()
    {
        foreach (NpcDef npc in Data.Npcs)
            for (int i = 0; i < npc.Offers.Length; i++)
            {
                NpcOffer offer = npc.Offers[i];
                using var sim = new Simulation(Data, Data.Monsters[0], 5, map: Array.FindIndex(Data.Maps, m => m.Id == npc.Map));
                Structure place = sim.Map.Structures.First(s => s.Kind == StructureKind.Npc && sim.Residents[s.Variant] == npc);
                sim.Player.Bits = 100;
                sim.Player.Hp = 50;
                float stat = Stats.Exists(offer.Gives) ? sim.Bonus[offer.Gives] : 0;
                sim.Decision = Offers.Npc(sim, place);
                Assert.Equal(npc.Offers.Length + 1, sim.Decision!.Cards.Length);
                sim.Choose(i);
                Assert.True(place.Used);
                Assert.Equal(100 - offer.Bits + (offer.Gives == "coins" ? (int)offer.Value : 0), sim.Player.Bits);
                if (Stats.Exists(offer.Gives)) Assert.Equal(stat + offer.Value, sim.Bonus[offer.Gives], 0.001f);
                if (offer.Hp > 0) Assert.Equal(50 * (1 - offer.Hp), sim.Player.Hp, 0.1f);
                if (offer.Gives == "module") Assert.Equal(CardKind.Module, sim.Decision!.Cards[0].Kind);
            }
    }

    [Fact]
    public void Without_bits_only_what_is_free_is_offered()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5, map: 2);
        Structure place = sim.Map.Structures.First(s => s.Kind == StructureKind.Npc && sim.Residents[s.Variant].Id == "k7");
        Assert.DoesNotContain(Offers.Npc(sim, place)!.Cards, c => c.Kind == CardKind.Npc && sim.Residents[place.Variant].Offers[(int)c.Value].Bits > 0);
    }

    [Fact]
    public void Events_start_on_time_hurt_only_after_the_warning_and_stop_for_the_boss()
    {
        foreach (EventDef e in Data.Events)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], 9, map: Array.FindIndex(Data.Maps, m => m.Id == e.Map)) { Immortal = true };
            void Step() { if (sim.Decision is not null) sim.Choose(0); sim.Step(default); }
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
