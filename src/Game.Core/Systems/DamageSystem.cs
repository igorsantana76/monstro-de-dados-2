using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

public static class DamageSystem
{
    /// <summary>One hit, then a short moment of safety so a crowd does not delete the player at once.</summary>
    public static bool HurtPlayer(Simulation sim, float damage, bool boss = false, Entity source = default)
    {
        PlayerState p = sim.Player;
        if (sim.TravelLeft > 0 || p.Downed || p.Choosing || p.DecisionSafety > 0 || p.Invulnerable > 0 || p.Proxy > 0) return false;
        float evasion = sim.Stats["evasion"];
        Combat rules = sim.Combat;
        if (evasion > 0 && sim.CombatRng.NextFloat() < evasion / (evasion + rules.EvasionConstant)) { p.Invulnerable = sim.Balance.DodgeSafetySeconds; return false; }
        if (p.Monster.PoseSeconds > 0 && p.PoseCooldown <= 0) { Pose(sim); return false; }
        float armor = MathF.Min(sim.Stats["armor"], rules.ArmorMax) * (boss || sim.BossCalled ? rules.ArmorAgainstBoss : 1); // armour counts for less against bosses and never reaches 100%
        damage *= 1 - armor / (armor + rules.ArmorConstant);
        p.ShieldDelay = rules.ShieldDelay;
        float absorbed = MathF.Min(p.Shield, damage);
        p.Shield -= absorbed;
        float taken = damage - absorbed;
        p.DamageTaken += taken;
        if (!sim.Immortal)
        {
            p.Hp -= taken; // immortal only keeps life from falling; the blow still lands
            if (taken > 0.01f) sim.Effect(EffectKind.Number, p.Position, p.Position, 0, 0.45f, -(int)DetMath.Ceiling(taken));
            if (p.Hp <= 0) sim.NoteLethalHit(source);
        }
        p.Invulnerable = sim.Balance.HurtSafetySeconds;
        p.Flash = 0.15f;
        return true;
    }

    /// <summary>The blow is shrugged off with a show of muscle that leaves whoever is near stunned, and the damage grows for the rest of the run.</summary>
    private static void Pose(Simulation sim)
    {
        PlayerState p = sim.Player;
        Combat c = sim.Combat;
        p.PoseCooldown = MathF.Max(c.PoseMinSeconds, p.Monster.PoseSeconds - c.PosePerLevel * (p.TotalLevel - 1));
        p.PoseAge = 0;
        p.Poses++;
        p.Invulnerable = sim.Balance.HurtSafetySeconds;
        Span<int> found = stackalloc int[96];
        int near = sim.Grid.Query(p.Position, c.PoseRadius, found);
        for (int i = 0; i < near; i++)
        {
            Entity entity = sim.Grid[found[i]].Entity;
            if (sim.World.IsAlive(entity)) Stun(sim, entity, c.PoseStun);
        }
        sim.Effect(EffectKind.Pose, p.Position, p.Position, c.PoseRadius, 0.5f);
        sim.RecomputeStats();
    }

    /// <summary>Bosses and captains are never stunned.</summary>
    public static void Stun(Simulation sim, Entity entity, float seconds)
    {
        ref Enemy e = ref sim.World.Get<Enemy>(entity);
        if (!sim.Content.Enemies[e.Type].IsBig) e.Stun = MathF.Max(e.Stun, seconds);
    }

    /// <summary>Megabonk lifesteal: 0.4 = 40% for 1 HP, 1.4 = 1 HP guaranteed + 40% for a second, 2.0 = 2 HP.</summary>
    public static int LifestealPoints(Simulation sim, float lifesteal)
    {
        if (lifesteal <= 0) return 0;
        int whole = (int)lifesteal;
        float extra = lifesteal - whole;
        return extra > 0 && sim.CombatRng.NextFloat() < extra ? whole + 1 : whole;
    }

    public static void Run(Simulation sim)
    {
        foreach (Hit hit in sim.Hits)
        {
            sim.Use(hit.Owner);
            if (!sim.World.IsAlive(hit.Target)) continue;
            if (sim.World.Get<Enemy>(hit.Target).State == EnemySystem.Down) continue;
            ref Enemy e = ref sim.World.Get<Enemy>(hit.Target);
            if (e.Killer) continue;
            if (e.Hp > 0 && hit.Damage > 0)
            {
                float damage = hit.Damage;
                // Every 100% of chance guarantees one more tier of critical: x2, x4, x6.25.
                float chance = sim.Balance.BaseCrit + sim.Stats["crit"];
                int tier = (int)chance + (sim.CombatRng.NextFloat() < chance - (int)chance ? 1 : 0);
                bool crit = tier > 0;
                float[] multipliers = sim.Combat.CritMultipliers;
                if (crit) damage *= multipliers[Math.Min(tier, multipliers.Length) - 1];
                if (sim.Stats["fatal"] > 0 && sim.CombatRng.NextFloat() < sim.Stats["fatal"]) { damage *= sim.Combat.FatalMultiplier; crit = true; }
                if (e.Elite || e.Miniboss) damage *= 1 + sim.Stats["eliteDamage"] + sim.ConditionalBonus("elite");
                // Lifesteal: each 100% heals 1 HP guaranteed; the fraction is a chance of one more HP.
                float lifesteal = sim.Stats["lifesteal"];
                if (lifesteal > 0)
                {
                    int heal = LifestealPoints(sim, lifesteal);
                    if (heal > 0)
                    {
                        float before = sim.Player.Hp;
                        sim.Player.Hp = MathF.Min(sim.MaxHp, sim.Player.Hp + heal);
                        sim.Player.LifestealHealed += sim.Player.Hp - before;
                    }
                }
                e.Hp -= damage;
            if (hit.Source != "")
                sim.DamageBy[hit.Source] = sim.DamageBy.GetValueOrDefault(hit.Source) + MathF.Min(damage, MathF.Max(0, e.Hp + damage));
                e.Flash = 0.08f;
                bool boss = sim.Content.Enemies[e.Type].IsBig;
                if (hit.Freeze && !boss) e.Freeze = sim.Combat.FreezeSeconds;
                if (hit.Slow && !boss) e.Slow = sim.Combat.SlowSeconds;
                ref Position body = ref sim.World.Get<Position>(hit.Target);
                Vector2 at = body.Value;
                if (sim.Stats["knockback"] > 0 && !boss && !e.Miniboss)
                {
                    Vector2 away = at - sim.Player.Position;
                    if (away != Vector2.Zero) body.Value = sim.Map.Move(at, DetMath.Normalize(away) * sim.Combat.KnockbackDistance * sim.Stats["knockback"], e.Radius * 0.7f);
                }
                sim.Effect(crit ? EffectKind.Crit : EffectKind.Number, at, at, 0, 0.45f, (int)DetMath.Ceiling(damage));
            }
        }
    }
}
