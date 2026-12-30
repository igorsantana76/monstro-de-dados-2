using System.Numerics;

namespace Game.Core.Systems;

/// <summary>What happens on a map now and then: strikes from the sky, gifts, and moments that change everyone's speed.</summary>
public static class EventSystem
{
    /// <summary>Starts and ends events by the clock of the run. Nothing begins once the boss is called.</summary>
    public static void Watch(Simulation sim)
    {
        if (sim.Event is { } now)
        {
            sim.EventAge += Simulation.StepSeconds;
            if (sim.EventAge >= now.Seconds || sim.BossCalled) End(sim);
            return;
        }
        if (sim.BossCalled || sim.Formatting || sim.Surviving) return;
        foreach (EventDef e in sim.Content.Events)
            if (e.Map == sim.Area.Id)
                foreach (float at in e.Times)
                    if (sim.Time >= at && sim.Time - Simulation.StepSeconds < at) { Begin(sim, e); return; }
    }

    public static void Begin(Simulation sim, EventDef e)
    {
        (sim.Event, sim.EventAge) = (e, 0);
        sim.Messages.Add("event");
    }

    private static void End(Simulation sim) => (sim.Event, sim.EventAge) = (null, 0);

    public static void Run(Simulation sim)
    {
        if (sim.Event is not { } e || (int)(sim.EventAge / e.Every) == (int)((sim.EventAge - Simulation.StepSeconds) / e.Every)) return;
        // The last ones land before the event is over.
        if (sim.EventAge > e.Seconds - e.Delay) return;
        float minutes = sim.MapClock / 60;
        for (int i = 0; i < e.Strikes; i++) Drop(0);
        if (e.Gifts > 0) Drop(e.Gifts);

        void Drop(int gifts)
        {
            sim.UseAny();
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float angle = sim.SpawnRng.Range(0, MathF.Tau), far = sim.SpawnRng.Range(gifts > 0 ? e.Spread * 0.4f : 0, e.Spread);
                Vector2 at = sim.Player.Position + new Vector2(DetMath.Cos(angle), DetMath.Sin(angle)) * far;
                (int x, int y) = Map.TileOf(at);
                if (sim.Map[x, y] == Tile.Cable || !sim.Player.Field.Reaches(x, y)) continue;
                sim.Strikes.Add(new Zone
                {
                    Position = at, Radius = e.Radius, Life = e.Delay, Weather = true, Gifts = gifts,
                    Damage = gifts > 0 ? 0 : e.Damage * (1 + sim.Balance.DamagePerMinute * minutes) * sim.Foes.EnemyDamage,
                    EnemyDamage = e.EnemyDamage * (1 + sim.Balance.HpPerMinute * minutes),
                });
                return;
            }
        }
    }

    /// <summary>A strike of the sky lands: enemies under it are hurt, and a gift opens.</summary>
    public static void Land(Simulation sim, in Zone strike)
    {
        Span<int> found = stackalloc int[64];
        int count = sim.Grid.Query(strike.Position, strike.Radius, found);
        for (int i = 0; i < count; i++) sim.AddHit(sim.Grid[found[i]].Entity, strike.EnemyDamage, false, false);
        for (int i = 0; i < strike.Gifts; i++)
        {
            float a = i * MathF.Tau / strike.Gifts;
            Vector2 at = strike.Position + new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * 9;
            Spawning.Pickup(sim, sim.Map.Solid(at) ? strike.Position : at, PickupKind.Xp, sim.Event?.GiftValue ?? 1);
        }
        if (strike.Gifts > 0) Spawning.Pickup(sim, strike.Position, PickupKind.Bits, sim.Drops.BitsValue * strike.Gifts);
    }
}
