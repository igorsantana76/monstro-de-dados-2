using System.Numerics;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>
/// What the one-hand mode does by itself: it gets the hero off a wall and casts the special when it is needed. It only presses
/// the buttons of its own player, so the run and the other players of a room see the same input as from a joystick.
/// </summary>
public sealed class OneHand
{
    // Straight ahead first, then the smallest turn to either side.
    private static readonly int[] Turns = [0, 20, -20, 40, -40, 60, -60, 80, -80, 100, -100, 130, -130, 180];
    private float _stuck;

    public void Forget() => _stuck = 0;

    /// <summary>Whether a wall takes more than half of the way. Sliding along one does not count.</summary>
    public static bool Pressed(Map map, Vector2 at, Vector2 way, float radius) =>
        way != Vector2.Zero && Vector2.Dot(map.Move(at, way * 2, radius) - at, way) < 1;

    /// <summary>The direction to roll now, after long enough against a wall, or null.</summary>
    /// <param name="p">The hero as this device sees it: in co-op, ahead of the confirmed one.</param>
    public Vector2? Unstick(Simulation sim, PlayerState p, Vector2 move, float seconds)
    {
        Controls c = sim.Content.Controls;
        Vector2 way = move == Vector2.Zero ? move : DetMath.Normalize(move);
        if (p.RollTime > 0 || p.LeapTime > 0) _stuck = 0;
        // Corners let go for an instant, which must not start the count again.
        else _stuck = Pressed(sim.Map, p.Position, way, sim.Balance.PlayerRadius) ? _stuck + seconds : MathF.Max(0, _stuck - 2 * seconds);
        if (_stuck < c.WallSeconds || p.RollCooldown > 0) return null;
        _stuck = 0;
        float angle = DetMath.Atan2(way.Y, way.X);
        foreach (int turn in Turns)
        {
            float a = angle + turn * MathF.PI / 180;
            Vector2 to = new(DetMath.Cos(a), DetMath.Sin(a)), landing = PlayerSystem.RollTarget(sim.Map, p.Position, to, sim.Balance);
            (int x, int y) = Map.TileOf(landing);
            if (DetMath.Distance(landing, p.Position) < c.WallRollMin || sim.Map[x, y] == Tile.Shock) continue;
            if (sim.ArenaLeft > 0 && p.Trapped && DetMath.Distance(landing, sim.ArenaCenter) > sim.World_.ArenaRadius) continue;
            return to;
        }
        return null;
    }

    /// <summary>Whether the special is charged and there is a reason to use it: danger, a crowd or somebody big.</summary>
    public static bool NeedsUlt(Simulation sim)
    {
        if (!UltSystem.Ready(sim)) return false;
        Controls c = sim.Content.Controls;
        PlayerState p = sim.Player;
        Span<int> near = stackalloc int[128];
        int close = sim.Grid.Query(p.Position, c.UltCloseRange, near);
        if (close >= c.UltClose || close > 0 && p.Hp < sim.MaxHp * c.UltHealth) return true;
        int around = sim.Grid.Query(p.Position, c.UltCrowdRange, near);
        if (around >= c.UltCrowd) return true;
        for (int i = 0; i < around; i++)
        {
            Arch.Core.Entity body = sim.Grid[near[i]].Entity;
            if (sim.World.IsAlive(body) && (sim.World.Get<Enemy>(body).Miniboss || sim.Bosses.Contains(body))) return true;
        }
        return false;
    }
}
