using System.Numerics;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>Something only the shady seller has. Price counts in Zips; what Value, Value2 and Seconds mean depends on the effect.</summary>
public sealed record DealDef(string Id, string Name, string Text, float Price, float Value, float Value2, float Seconds);

/// <summary>What the goods of the shady seller do. Each is bought once in a run.</summary>
public static class Deals
{
    public static readonly string[] Ids = ["masterKey", "loadedDie", "brokenMirror", "ghostSteps", "forbiddenMagnet", "bloodPact", "closedBox"];

    /// <summary>The good, if the player in use has it.</summary>
    public static DealDef? Of(Simulation sim, string id) => sim.Player.Deals.Contains(id) ? sim.Content.Deals.First(d => d.Id == id) : null;

    /// <summary>What happens at the counter; the other goods only act later.</summary>
    public static void Buy(Simulation sim, string id)
    {
        DealDef deal = sim.Content.Deals.First(d => d.Id == id);
        sim.Player.Deals.Add(id);
        if (id == "masterKey") sim.Player.FreeZips += (int)deal.Value;
        if (id == "closedBox") sim.Decision = sim.CardRng.NextFloat() < deal.Value ? Offers.LegendaryBox(sim) : Offers.Curse(sim, deal.Value2);
    }

    /// <summary>Passos Fantasma: the ground a roll leaves blows up.</summary>
    public static void Rolled(Simulation sim, Vector2 from)
    {
        if (Of(sim, "ghostSteps") is not { } deal) return;
        float reach = deal.Value2 * sim.Stats.Area;
        sim.Effect(EffectKind.Blast, from, from, reach, 0.3f);
        Span<int> found = stackalloc int[96];
        int hits = sim.Grid.Query(from, reach, found);
        for (int i = 0; i < hits; i++) sim.AddHit(sim.Grid[found[i]].Entity, deal.Value * (1 + 0.1f * (sim.Player.TotalLevel - 1)) * sim.Stats.Damage, false, false);
    }

    /// <summary>Ímã Proibido: every so often it pulls every fragment of the map.</summary>
    public static void Pull(Simulation sim)
    {
        if (Of(sim, "forbiddenMagnet") is not { } deal || (sim.Player.MagnetWait += Simulation.StepSeconds) < deal.Seconds) return;
        sim.Player.MagnetWait = 0;
        PickupSystem.PullAll(sim);
    }

    /// <summary>Contrato de Sangue: an elite that falls gives life back.</summary>
    public static void Fell(Simulation sim)
    {
        if (Of(sim, "bloodPact") is { } deal && !sim.Player.Downed) sim.Player.Hp = MathF.Min(sim.MaxHp, sim.Player.Hp + sim.MaxHp * deal.Value);
    }
}
