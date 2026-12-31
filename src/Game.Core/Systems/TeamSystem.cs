using System.Numerics;

namespace Game.Core.Systems;

/// <summary>
/// The shared screen keeps a local group together: nobody moves farther than the limit from the others, and somebody
/// choosing or downed is carried along at the edge instead of holding the group back.
/// </summary>
public static class TeamSystem
{
    public static void Run(Simulation sim)
    {
        if (sim.Players.Length < 2) return;
        float limit = sim.Content.Coop.TeamMaxDistance;
        var screens = new HashSet<int>();
        foreach (int s in sim.Screens) screens.Add(s);
        foreach (int screen in screens)
        {
            int count = 0;
            foreach (int s in sim.Screens) if (s == screen) count++;
            if (count < 2) continue;
            if (sim.IsSplit(screen)) continue;
            if (sim.GatherAt(screen))
            {
                if (sim.SplitPairApart(screen)) continue;
                sim.GatherScreens[screen] = false;
            }
            var players = new List<PlayerState>();
            foreach (PlayerState p in sim.Players) if (sim.Screens[p.Index] == screen) players.Add(p);
            var active = new List<PlayerState>();
            foreach (PlayerState p in players) if (!p.Downed && !p.Choosing) active.Add(p);
            if (active.Count == 0) continue;
            if (limit > 0 && active.Count >= 2)
            {
                // The edge of the screen is measured from where the group was before this step, so one person leaving
                // is held back without pulling anybody else.
                Vector2 center = Vector2.Zero;
                foreach (PlayerState p in active) center += p.Previous;
                center /= active.Count;
                foreach (PlayerState p in active)
                {
                    Vector2 off = p.Position - center;
                    float far = DetMath.Length(off);
                    if (far <= limit) continue;
                    Clamp(sim, p, center, off / far, limit);
                }
            }
            // Whoever cannot walk is carried along by the screen edge, without damage.
            Vector2 anchor = Vector2.Zero, before = Vector2.Zero;
            foreach (PlayerState p in active) { anchor += p.Position; before += p.Previous; }
            anchor /= active.Count;
            before /= active.Count;
            if (limit > 0)
                foreach (PlayerState p in players)
                {
                    if (!p.Downed && !p.Choosing) continue;
                    Vector2 off = p.Position - anchor;
                    float far = DetMath.Length(off);
                    // The pair may already be a little farther apart than the limit, each on a side of the middle: that is kept, not cut in one step.
                    float allowed = MathF.Max(limit, DetMath.Distance(p.Previous, before));
                    if (far <= allowed) continue;
                    Clamp(sim, p, anchor, off / far, allowed);
                    p.Previous = p.Position;
                }
        }
    }

    /// <summary>Puts the player on the edge of the allowed circle along that way, sliding to the nearest free spot when a wall is there.</summary>
    private static void Clamp(Simulation sim, PlayerState p, Vector2 anchor, Vector2 way, float limit)
    {
        float radius = sim.Balance.PlayerRadius;
        for (int i = 0; i < 16; i++)
        {
            float turn = i == 0 ? 0 : (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * (MathF.Tau / 32);
            float c = DetMath.Cos(turn), s = DetMath.Sin(turn);
            Vector2 dir = new(way.X * c - way.Y * s, way.X * s + way.Y * c);
            Vector2 target = anchor + dir * limit;
            if (sim.Map.Blocked(target, radius)) continue;
            p.Position = target;
            return;
        }
    }
}
