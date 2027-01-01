using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>Every entity is created here, through the command buffer.</summary>
public static class Spawning
{
    private static readonly ComponentType[] ShotTypes = [typeof(Position), typeof(PreviousPosition), typeof(Velocity), typeof(Projectile)];
    private static readonly ComponentType[] PickupTypes = [typeof(Position), typeof(PreviousPosition), typeof(Pickup)];
    private static readonly ComponentType[] EnemyTypes = [typeof(Position), typeof(PreviousPosition), typeof(Enemy)];

    public static void Shot(Simulation sim, Vector2 from, Vector2 direction, float damage, Entity source = default) =>
        Projectile(sim, from, direction * sim.Combat.EnemyShotSpeed,
            new Projectile { Kind = ProjectileKind.EnemyShot, Damage = damage, Life = sim.Combat.EnemyShotSeconds, SourceEnemy = source });

    public static void Projectile(Simulation sim, Vector2 from, Vector2 velocity, Projectile projectile)
    {
        Entity entity = sim.Commands.Create(ShotTypes);
        sim.Commands.Set(entity, new Position { Value = from });
        sim.Commands.Set(entity, new PreviousPosition { Value = from });
        sim.Commands.Set(entity, new Velocity { Value = velocity });
        projectile.Owner = sim.Player.Index;
        sim.Commands.Set(entity, projectile);
    }

    public static void Pickup(Simulation sim, Vector2 at, PickupKind kind, int value, int rewardLevels = 0)
    {
        if (kind is PickupKind.Xp or PickupKind.Bits && sim.World.CountEntities(in PickupSystem.Pickups) >= sim.Balance.PickupCap
            && PickupSystem.Merge(sim, at, kind, value)) return;
        Entity entity = sim.Commands.Create(PickupTypes);
        sim.Commands.Set(entity, new Position { Value = at });
        sim.Commands.Set(entity, new PreviousPosition { Value = at });
        sim.Commands.Set(entity, new Pickup { Kind = kind, Value = value, RewardLevels = rewardLevels });
    }

    /// <summary>Left by a regular chest (0), a boss (1) or a miniboss (2), always where somebody can walk.</summary>
    public static void Chest(Simulation sim, Vector2 at, int kind, int rewardLevels = 0)
    {
        (int cx, int cy) = Map.TileOf(at);
        for (int ring = 0; ring < 12; ring++)
        {
            Vector2? best = null;
            for (int y = Math.Max(1, cy - ring); y <= Math.Min(Map.Size - 2, cy + ring); y++)
                for (int x = Math.Max(1, cx - ring); x <= Math.Min(Map.Size - 2, cx + ring); x++)
                {
                    if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != ring || sim.Map[x, y] == Tile.Cable || !sim.Player.Field.Reaches(x, y)) continue;
                    Vector2 center = Map.Center(x, y);
                    if (best is null || Vector2.DistanceSquared(center, at) < Vector2.DistanceSquared(best.Value, at)) best = center;
                }
            if (best is null) continue;
            Pickup(sim, ring == 0 ? at : best.Value, PickupKind.Chest, kind, rewardLevels);
            return;
        }
        Pickup(sim, sim.Player.Position, PickupKind.Chest, kind, rewardLevels);
    }

    public static Enemy Make(Simulation sim, int type, bool elite = false, bool miniboss = false, Frame? body = null)
    {
        EnemyDef def = sim.Content.Enemies[type];
        Balance b = sim.Balance;
        float minutes = sim.MapClock / 60; // a new map starts its own clock of strength
        float over = MathF.Max(0, sim.Time - sim.FormatStart) / 60; // Formatação grows exponentially
        float difficulty = 1 + sim.TeamStat("difficulty");
        bool boss = def.Behavior == "boss", captain = def.Behavior == "captain";
        // Harder maps and difficulties start gentle, so the first level-ups can happen.
        float ramp = b.ToughnessRampSeconds <= 0 ? 1 : MathF.Min(1, sim.MapClock / b.ToughnessRampSeconds);
        float mapHp = 1 + (sim.Area.EnemyHp * sim.Foes.EnemyHp - 1) * ramp;
        float mapDamage = 1 + (sim.Area.EnemyDamage * sim.Foes.EnemyDamage - 1) * ramp;
        // Enemy damage no longer grows with the map clock; the mode, map, difficulty stat and formation handle it.
        float damage = def.Damage * difficulty * DetMath.Pow(b.FormationDamageGrowth, over) * mapDamage;
        float hp;
        Finale finale = sim.Content.Finale;
        if (boss)
        {
            // Boss life is fixed at the old 7:00 value (finale.json bossHpBase): no time multiplier, no map or minute factor.
            hp = def.Hp * finale.BossHpBase * sim.Foes.BossHp * (sim.Travels > 0 ? FinaleSystem.Trip(sim, finale.TravelBossHp) : 1)
                * difficulty * sim.PerPlayer(sim.Content.Coop.BossHpPerPlayer);
        }
        else if (miniboss && !sim.Surviving)
        {
            // Minibosses still use the boss moment divided by the divisor, with the +10% bonus.
            float moment = sim.BossMoment > 0 ? sim.BossMoment : FinaleSystem.Moment(sim, sim.Time - sim.WaitedForBoss);
            hp = def.Hp * (moment / finale.MinibossMomentDivisor) * finale.MinibossHpBonus * sim.Foes.BossHp * (sim.Travels > 0 ? FinaleSystem.Trip(sim, finale.TravelBossHp) : 1)
                * difficulty * sim.PerPlayer(sim.Content.Coop.BossHpPerPlayer);
        }
        else
        {
            hp = def.Hp * b.NormalHp * (1 + sim.Balance.HpPerMinute * minutes) * difficulty * DetMath.Pow(b.FormationHpGrowth, over) * mapHp
                * sim.PerPlayer(sim.Content.Coop.EnemyHpPerPlayer) * SurvivalSystem.Hp(sim) * FinaleSystem.Fade(sim, finale.TravelHp, finale.TravelHpEnd);
            damage *= FinaleSystem.Fade(sim, sim.Content.Finale.TravelDamage, sim.Content.Finale.TravelDamageEnd);
        }
        damage *= SurvivalSystem.Damage(sim);
        if (elite) { hp *= b.EliteHp; damage *= b.EliteDamage; }
        if (miniboss && !captain) { hp *= b.MinibossHp; damage *= b.MinibossDamage; }
        // Skeletons are not all alike: each gets a body of its own, or keeps the one it has when the files change.
        Frame frame = def.Behavior == Skeletons.Behavior && !miniboss ? body ?? Skeletons.Roll(sim) : default;
        SkeletonRules bones = sim.Content.Skeletons;
        hp *= Skeletons.Hp(bones, frame);
        int nick = miniboss && !captain ? sim.NanoBosses++ : 0;
        return new Enemy
        {
            Nick = nick, Type = type, Frame = frame, Hp = hp, MaxHp = hp, Damage = damage,
            Speed = def.Speed * sim.SpawnRng.Range(0.9f, 1.1f) * sim.Foes.EnemySpeed * (1 + (difficulty - 1) * b.DifficultySpeed) * Skeletons.Speed(bones, frame), Radius = def.Radius * (captain ? 1 : miniboss ? b.MinibossSize : elite ? b.EliteSize : boss ? 1 : b.CommonSize) * Skeletons.Scale(bones, frame),
            Elite = elite, Miniboss = miniboss, Lane = boss ? 0 : sim.SpawnRng.Range(-1f, 1f), State = def.Behavior == "popup" ? EnemySystem.Rising : 0,
        };
    }

    public static void At(Simulation sim, Vector2 at, Enemy enemy)
    {
        Entity entity = sim.Commands.Create(EnemyTypes);
        sim.Commands.Set(entity, new Position { Value = at });
        sim.Commands.Set(entity, new PreviousPosition { Value = at });
        sim.Commands.Set(entity, enemy);
    }

    public static void Around(Simulation sim, int type, Vector2 center, float spread, bool tight = false, bool noLoot = false)
    {
        Vector2 at = center + new Vector2(sim.SpawnRng.Range(-spread, spread), sim.SpawnRng.Range(-spread, spread));
        At(sim, sim.Map.Solid(at) ? center : at, Make(sim, type) with { Tight = tight, NoLoot = noLoot });
    }
}
