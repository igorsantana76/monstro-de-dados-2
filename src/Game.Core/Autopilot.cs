using System.Numerics;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>
/// Plays for somebody who lost the connection, and in the balance checks: picks somewhere worth going, then the safest of 16 directions (or standing still)
/// ten times a second. It produces the same input a thumb would, with no hidden bonuses.
/// </summary>
public sealed class Autopilot
{
    public int Style = 1; // 0 cautious, 1 balanced, 2 greedy
    private readonly FlowField _route = new();
    private Structure? _goal;
    private Vector2? _shard, _hunt, _chest;
    private PlayerState? _friend;
    private Vector2 _heading, _smooth;
    private int _tick;
    private bool _roll;

    public void Forget() { _goal = null; _friend = null; _tick = 0; }

    public InputSnapshot Steer(Simulation sim)
    {
        if (_tick % 30 == 0) ChooseGoal(sim);
        if (_tick++ % 6 == 0) _heading = ChooseDirection(sim);
        _smooth = DetMath.Lerp(_smooth, _heading, sim.Content.Autopilot.Smoothing);
        bool roll = _roll;
        _roll = false;
        // The ult goes off when there is something worth hitting; a leaping ult waits while charging an objective.
        bool charging = _goal is { Used: false } goal && sim.Player.TotalLevel >= 8 && goal.Kind is StructureKind.Node or StructureKind.Backup or StructureKind.Guardian
            && DetMath.Distance(sim.Player.Position, goal.Position) <= StructureSystem.ReachOf(sim.World_, goal.Kind) * 0.7f;
        bool ult = Systems.UltSystem.Ready(sim) && !(charging && sim.Ult.Kind == "guillotine") && (sim.BossesLeft > 0 || Crowd(sim, sim.Player.Position, stackalloc int[48]) > 0.6f ||
                                                   sim.Grid.Count > 45);
        return new InputSnapshot(DetMath.Length(_smooth) > 0.2f ? DetMath.Normalize(_smooth) : Vector2.Zero, roll, ult);
    }

    private void ChooseGoal(Simulation sim)
    {
        Pilot pilot = sim.Content.Autopilot;
        Vector2 me = sim.Player.Position;
        float health = sim.Player.Hp / sim.MaxHp;
        Structure? best = null;
        float bestScore = 0;
        foreach (Structure s in sim.Map.Structures)
        {
            if (s.Used || s.Declined(sim.Player)) continue;
            float value = s.Kind switch
            {
                StructureKind.Statue => health > pilot.StatueMinHealth[Style] ? pilot.StatueValue : 0,
                StructureKind.Download => sim.Player.Bits >= Offers.DownloadPrice(sim, 1) ? pilot.DownloadValue : 0,
                StructureKind.Quarantine => Style > 0 && health > 0.8f ? pilot.QuarantineValue : 0,
                StructureKind.Pirate => Style == 2 && health > 0.8f ? pilot.PirateValue : 0,
                StructureKind.Seller => Style > 0 && sim.Player.Bits >= Offers.ZipPrice(sim) * 2 ? pilot.SellerValue : 0,
                StructureKind.Zip => sim.Player.Bits >= Offers.ZipPrice(sim) ? pilot.ZipValue : 0,
                StructureKind.Mining => Style == 2 ? pilot.MiningValue : Style == 1 && health > 0.8f ? pilot.MiningValue / 2 : 0,
                StructureKind.Cache => pilot.CacheValue,
                StructureKind.Npc => pilot.NpcValue,
                StructureKind.Sync => sim.World.CountEntities(in PickupSystem.Pickups) > pilot.SyncMinPickups ? pilot.SyncValue : 0,
                StructureKind.Portal => !sim.BossCalled && !sim.Surviving && sim.Time > sim.RunLength * pilot.PortalTime[Style] ? pilot.PortalValue : 0,
                // The objective matters more than anything once the monster has grown a little.
                StructureKind.Node or StructureKind.Backup or StructureKind.Guardian => sim.Player.TotalLevel >= 8 ? pilot.ObjectiveValue : 0,
                _ => 0,
            };
            float score = value / (100 + DetMath.Distance(me, s.Position));
            if (score > bestScore) (best, bestScore) = (s, score);
        }
        // Guardians already out are hunted down.
        _hunt = null;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
                if (enemies[i].Guardian) _hunt = positions[i].Value;
        }
        _chest = null;
        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<Pickup> items = chunk.GetSpan<Pickup>();
            for (int i = 0; i < chunk.Count; i++)
            {
                if (items[i].Kind != PickupKind.Chest) continue;
                float score = pilot.ChestValue / (100 + DetMath.Distance(me, positions[i].Value));
                if (score > bestScore) (_chest, bestScore, best) = (positions[i].Value, score, null);
            }
        }
        // In co-op, a fallen teammate comes before everything else.
        _friend = null;
        foreach (PlayerState p in sim.Players)
            if (p.Downed && (_friend is null || Vector2.DistanceSquared(me, p.Position) < Vector2.DistanceSquared(me, _friend.Position))) _friend = p;
        if (_friend is not null) { _hunt = _chest = null; best = null; _route.Build(sim.Map, _friend.Position, avoidShock: true); }
        else if (_hunt is { } prey) { best = null; _chest = null; _route.Build(sim.Map, prey, avoidShock: true); }
        else if (_chest is { } loot) _route.Build(sim.Map, loot, avoidShock: true);
        _goal = best;
        if (best is not null) _route.Build(sim.Map, best.Position, avoidShock: true);

        _shard = null;
        float nearest = 130 * 130;
        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            for (int i = 0; i < chunk.Count; i++)
            {
                float d = Vector2.DistanceSquared(me, positions[i].Value);
                (int x, int y) = Map.TileOf(positions[i].Value);
                if (d < nearest && sim.Map[x, y] != Tile.Cable) (nearest, _shard) = (d, positions[i].Value);
            }
        }
    }

    private static float Crowd(Simulation sim, Vector2 at, Span<int> near)
    {
        float danger = 0;
        int count = sim.Grid.Query(at, 30, near);
        for (int i = 0; i < count; i++)
        {
            var item = sim.Grid[near[i]];
            float gap = MathF.Max(0, item.Body.Gap(at) - sim.Balance.PlayerRadius);
            danger += gap < 6 ? 1.6f : 4 / (gap + 3);
        }
        return danger;
    }

    private Vector2 ChooseDirection(Simulation sim)
    {
        Vector2 me = sim.Player.Position;
        Vector2 want = Vector2.Zero;
        bool holding = false;

        // A boss on the field comes first: circle it at a middle distance.
        Entity target = Entity.Null;
        if (_friend is { Downed: true } friend)
        {
            float d = DetMath.Distance(me, friend.Position);
            holding = d < sim.Content.Coop.ReviveRadius * 0.6f;
            if (!holding) want = d < 24 ? DetMath.Normalize(friend.Position - me) : _route.Direction(me);
        }
        else
        foreach (Entity boss in sim.Bosses) if (sim.World.IsAlive(boss)) { target = boss; break; }
        if (_friend is { Downed: true }) { }
        else if (target == Entity.Null && EntranceSystem.Waiting(sim))
        {
            // Out of the circle, and then it waits there.
            Vector2 away = me - sim.Entrance!.At;
            float d = DetMath.Length(away);
            holding = d > sim.Combat.BossEntranceSafe + 50;
            if (!holding) want = d > 0.1f ? away / d : Vector2.UnitX;
        }
        else if (target != Entity.Null)
        {
            Vector2 to = sim.World.Get<Position>(target).Value - me;
            float d = DetMath.Length(to);
            Vector2 n = d > 0.1f ? to / d : Vector2.UnitX;
            want = d > sim.Content.Autopilot.BossMaxDistance ? n : d < sim.Content.Autopilot.BossMinDistance ? -n : new Vector2(-n.Y, n.X);
        }
        else if (_hunt is { } guardian)
        {
            float d = DetMath.Distance(me, guardian);
            want = d > 60 ? _route.Direction(me) : d < 30 ? DetMath.Normalize(me - guardian + new Vector2(0.01f, 0)) : new Vector2(-(guardian - me).Y, (guardian - me).X) / d;
        }
        else if (_chest is { } chest) want = DetMath.Distance(me, chest) is < 24 and > 0.1f ? DetMath.Normalize(chest - me) : _route.Direction(me);
        else if (_goal is { Used: false } goal && !goal.Declined(sim.Player))
        {
            float d = DetMath.Distance(me, goal.Position);
            (int mx, int my) = Map.TileOf(me);
            holding = d < StructureSystem.ReachOf(sim.World_, goal.Kind) * 0.7f && sim.Map[mx, my] != Tile.Shock;
            if (!holding) want = d < 24 ? DetMath.Normalize(goal.Position - me) : _route.Direction(me);
        }
        else if (_shard is { } shard && Vector2.DistanceSquared(me, shard) > 16) want = DetMath.Normalize(shard - me);
        else want = new Vector2(DetMath.Cos(sim.Time * 0.3f), DetMath.Sin(sim.Time * 0.23f));

        // Powers only hit what is close, so a healthy monster hunts instead of only fleeing.
        if (!holding && sim.Player.Hp > sim.MaxHp * sim.Content.Autopilot.HuntHealth)
        {
            int prey = sim.Grid.Nearest(me, 130, default);
            if (prey >= 0)
            {
                Vector2 to = sim.Grid[prey].Position - me;
                if (DetMath.Length(to) > sim.Content.Autopilot.HuntDistance) want = want * 0.7f + DetMath.Normalize(to) * 0.5f;
            }
        }

        // Charging a tower is not worth being mobbed.
        if (holding && Crowd(sim, me, stackalloc int[48]) > 1.2f) holding = false;

        float fear = sim.Content.Autopilot.Fear[Style];
        Span<int> near = stackalloc int[48];
        Vector2 best = Vector2.Zero;
        float bestScore = float.NegativeInfinity, standing = 0;
        for (int k = 0; k <= 16; k++)
        {
            float a = (k - 1) * MathF.Tau / 16;
            Vector2 dir = k == 0 ? Vector2.Zero : new Vector2(DetMath.Cos(a), DetMath.Sin(a));
            // Look at where this direction leads, close by and a little further on.
            Vector2 probe = me + dir * 18;
            float danger = Crowd(sim, probe, near) + 0.5f * Crowd(sim, me + dir * 44, near);
            foreach (ref Chunk chunk in sim.World.Query(in ProjectileSystem.Projectiles))
            {
                Span<Position> positions = chunk.GetSpan<Position>();
                Span<Velocity> velocities = chunk.GetSpan<Velocity>();
                Span<Projectile> shots = chunk.GetSpan<Projectile>();
                for (int i = 0; i < chunk.Count; i++)
                    if (shots[i].Kind == ProjectileKind.EnemyShot &&
                        Vector2.DistanceSquared(probe, positions[i].Value + velocities[i].Value * 0.35f) < 18 * 18) danger += 1.4f;
            }
            foreach (Zone strike in sim.Strikes)
                if (DetMath.Distance(probe, strike.Position) < strike.Radius + 6 && strike.Gifts == 0) danger += 3;

            // Marked ground is left by the shortest way, and not entered.
            foreach (Area area in sim.Areas)
            {
                if (area.Struck) continue;
                if (area.Covers(me)) { for (int far = 8; far <= 56 && area.Covers(me + dir * far); far += 8) danger += 0.6f; }
                else if (area.Covers(probe) || area.Covers(me + dir * 9)) danger += 4;
            }

            float wall = dir != Vector2.Zero && sim.Map.Blocked(me + dir * 9, 5) ? 6 : 0;
            if (dir != Vector2.Zero && sim.Map.Blocked(me + dir * 30, 5)) wall += 1;
            (int x, int y) = Map.TileOf(probe);
            if (sim.Map[x, y] == Tile.Shock) wall += 3.5f;

            float score = Vector2.Dot(dir, want) * 1.5f - danger * fear * 2 - wall + Vector2.Dot(dir, _heading) * 0.25f;
            if (holding && k == 0) score += 1;
            if (k == 0) standing = danger;
            if (score > bestScore) (best, bestScore) = (dir, score);
        }
        if (standing > sim.Content.Autopilot.DashDanger && best != Vector2.Zero) _roll = true;
        return best;
    }
}
