using System.Numerics;

namespace Game.Core.Systems;

/// <summary>Towers, Zips and the portal: stand next to one to use it.</summary>
public static class StructureSystem
{
    /// <summary>Towers have an area around them and take their time, more so the rarer they are.</summary>
    public static bool IsTower(StructureKind kind) => kind is StructureKind.Statue or StructureKind.Mining or StructureKind.Sync
        or StructureKind.Download or StructureKind.Quarantine or StructureKind.Pirate;

    public static float ReachOf(WorldConfig world, StructureKind kind) =>
        kind switch
        {
            _ when IsTower(kind) => world.TowerArea,
            StructureKind.Cache or StructureKind.Backup => world.CacheReach,
            StructureKind.Guardian => world.GuardianRange,
            StructureKind.Portal => world.PortalReach,
            _ => world.TowerReach,
        };

    public static float ChargeSeconds(WorldConfig world, StructureKind kind) => kind switch
    {
        StructureKind.Statue => world.StatueSeconds,
        StructureKind.Mining => world.MiningSeconds,
        StructureKind.Sync => world.SyncSeconds,
        StructureKind.Download => world.DownloadSeconds,
        StructureKind.Quarantine => world.QuarantineSeconds,
        StructureKind.Pirate => world.PirateSeconds,
        StructureKind.Cache or StructureKind.Backup or StructureKind.Guardian => 0,
        _ => world.UseSeconds,
    };

    /// <summary>What this player is charging now, if anything.</summary>
    public static Structure? ChargedBy(Simulation sim, PlayerState player)
    {
        if (player.Downed || player.Decision is not null) return null;
        foreach (Structure s in sim.Map.Structures)
        {
            if (s.Used || s.Charge <= 0 || s.Declined(player)) continue;
            float reach = ReachOf(sim.World_, s.Kind);
            if (Vector2.Distance(s.Position, player.Position) > reach) continue;
            // As in Run: the first of the group who is there.
            if (!sim.Players.Any(p => p.Index < player.Index && !p.Downed && p.Decision is null && !s.Declined(p) && Vector2.Distance(s.Position, p.Position) <= reach)) return s;
        }
        return null;
    }

    /// <summary>Seconds that a use of it takes on this map.</summary>
    public static float Needs(Simulation sim, StructureKind kind) => kind == StructureKind.Node ? sim.Area.ObjectiveSeconds : ChargeSeconds(sim.World_, kind);

    public static void Run(Simulation sim)
    {
        const float dt = Simulation.StepSeconds;
        foreach (Structure s in sim.Map.Structures)
        {
            if (s.Used) continue;
            float reach = ReachOf(sim.World_, s.Kind);
            PlayerState? user = null;
            bool someone = false;
            foreach (PlayerState p in sim.Players)
            {
                if (p.Downed || Vector2.Distance(s.Position, p.Position) > reach) { s.Welcome(p); continue; }
                someone = true;
                if (user is null && !s.Declined(p) && p.Decision is null) user = p;
            }
            if (!someone) { (s.Charge, s.Told) = (MathF.Max(0, s.Charge - dt), false); continue; }
            if (user is null) continue;
            // Leaving ends the run for everybody, so everybody has to be there.
            if (s.Kind == StructureKind.Portal && sim.Surviving && !sim.GroupAt(s.Position, reach))
            {
                if (!s.Told) sim.Messages.Add("waitGroup");
                s.Told = true;
                continue;
            }
            sim.Use(user.Index);
            s.Charge += dt;
            float need = Needs(sim, s.Kind);
            if (s.Charge < need) continue;
            s.Charge = 0;
            Use(sim, s);
        }
    }

    private static void Use(Simulation sim, Structure s)
    {
        switch (s.Kind)
        {
            case StructureKind.Node:
                s.Used = true;
                sim.ObjectiveDone++;
                sim.Messages.Add(sim.ObjectiveMet ? "objectiveDone" : "node");
                break;
            case StructureKind.Backup:
                s.Used = true;
                sim.ObjectiveDone++;
                sim.Messages.Add(sim.ObjectiveMet ? "objectiveDone" : "backup");
                for (int i = 0; i < sim.World_.GuardsPerBackup; i++)
                {
                    Enemy guard = Spawning.Make(sim, sim.Content.EnemyIndex(sim.Area.Miniboss), elite: true);
                    float a = i * MathF.Tau / sim.World_.GuardsPerBackup;
                    Vector2 at = s.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 60;
                    Spawning.At(sim, sim.Map.Solid(at) ? s.Position : at, guard);
                }
                break;
            case StructureKind.Guardian:
            {
                s.Used = true;
                Enemy guardian = Spawning.Make(sim, sim.Content.EnemyIndex(sim.Area.Miniboss), miniboss: true);
                guardian.Hp = guardian.MaxHp = guardian.MaxHp / sim.Balance.MinibossHp * sim.World_.GuardianHp;
                guardian.Guardian = true;
                Spawning.At(sim, s.Position, guardian);
                sim.Messages.Add("challenge");
                break;
            }
            case StructureKind.Cache: // temporary files: break on touch
                s.Used = true;
                Drops drops = sim.Drops;
                float roll = sim.LootRng.NextFloat();
                if ((roll -= drops.CacheBitsChance) < 0) Spawning.Pickup(sim, s.Position, PickupKind.Bits, drops.CacheBits);
                else if ((roll -= drops.CacheXpChance) < 0) Spawning.Pickup(sim, s.Position, PickupKind.Xp, drops.CacheXp);
                else Spawning.Pickup(sim, s.Position, PickupKind.Heal, drops.CacheHeal);
                break;
            case StructureKind.Sync:
                s.Used = true;
                PickupSystem.PullAll(sim);
                sim.Messages.Add("syncDone");
                break;
            case StructureKind.Statue: sim.Decision = Offers.Statue(sim, s); break;
            case StructureKind.Download: sim.Decision = Offers.Download(sim, s); break;
            case StructureKind.Mining: sim.Decision = Offers.Mining(sim, s); break;
            case StructureKind.Zip: sim.Decision = Offers.Zip(sim, s); break;
            case StructureKind.Pirate: sim.Decision = Offers.Pirate(sim, s); break;
            case StructureKind.Quarantine:
                if (sim.ArenaLeft == 0) sim.Decision = Offers.Quarantine(sim, s);
                break;
            case StructureKind.Copier: sim.Decision = Offers.Copier(sim, s); break;
            case StructureKind.Npc: sim.Decision = Offers.Npc(sim, s); break;
            case StructureKind.Seller: sim.Decision = Offers.Seller(sim, s); break;
            case StructureKind.Portal:
                if (!sim.BossCalled) sim.Decision = sim.Surviving ? Offers.WayOut(sim, s) : Offers.Portal(sim, s);
                break;
        }
    }
}
