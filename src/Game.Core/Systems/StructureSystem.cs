using System.Numerics;

namespace Game.Core.Systems;

/// <summary>Towers, Zips and the portal: stand next to one to use it.</summary>
public static class StructureSystem
{
    public const float Reach = 22;
    public const float UploadReach = 34;

    public static float ReachOf(StructureKind kind) => kind == StructureKind.Upload ? UploadReach : kind == StructureKind.Cache ? 12 : Reach;

    public static float ChargeSeconds(StructureKind kind) => kind switch
    {
        StructureKind.Upload => 3.5f,
        StructureKind.Cache => 0,
        _ => 0.5f,
    };

    public static void Run(Simulation sim)
    {
        const float dt = Simulation.StepSeconds;
        foreach (Structure s in sim.Map.Structures)
        {
            if (s.Used) continue;
            if (Vector2.Distance(s.Position, sim.Player.Position) > ReachOf(s.Kind))
            {
                s.Declined = false;
                s.Charge = MathF.Max(0, s.Charge - dt);
                continue;
            }
            if (s.Declined || sim.Decision is not null) continue;
            s.Charge += dt;
            if (s.Charge < ChargeSeconds(s.Kind)) continue;
            s.Charge = 0;
            Use(sim, s);
        }
    }

    private static void Use(Simulation sim, Structure s)
    {
        switch (s.Kind)
        {
            case StructureKind.Cache: // temporary files: break on touch
                s.Used = true;
                float roll = sim.Rng.NextFloat();
                if (roll < 0.55f) Spawning.Pickup(sim, s.Position, PickupKind.Bits, 8);
                else if (roll < 0.85f) Spawning.Pickup(sim, s.Position, PickupKind.Xp, 6);
                else Spawning.Pickup(sim, s.Position, PickupKind.Heal, 20);
                break;
            case StructureKind.Sync:
                s.Used = true;
                PickupSystem.PullAll(sim);
                sim.Messages.Add("syncDone");
                break;
            case StructureKind.Upload: sim.Decision = Offers.Upload(sim, s); break;
            case StructureKind.Download: sim.Decision = Offers.Download(sim, s); break;
            case StructureKind.Mining: sim.Decision = Offers.Mining(sim, s); break;
            case StructureKind.Zip: sim.Decision = Offers.Zip(sim, s); break;
            case StructureKind.Pirate: sim.Decision = Offers.Pirate(sim, s); break;
            case StructureKind.Quarantine:
                if (sim.ArenaLeft == 0) sim.Decision = Offers.Quarantine(sim, s);
                break;
            case StructureKind.Copier: sim.Decision = Offers.Copier(sim, s); break;
            case StructureKind.Contact: sim.Decision = Offers.Contact(sim, s); break;
            case StructureKind.Portal:
                if (!sim.BossCalled) sim.Decision = Offers.Portal(sim, s);
                break;
        }
    }
}
