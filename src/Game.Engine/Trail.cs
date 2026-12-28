using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// Waves of red light that run in the ground to the portal, or to a boss that is out of the picture (asked for by Igor, decision 90). From afar they are
// hardly there, and they grow as the hero comes near. They follow the way one can walk, around the walls. The shader of the ground draws them.
public sealed partial class GameApp
{
    private static readonly Color TrailRed = new(255, 48, 62, 255);
    private const float TrailStep = 7, TrailRefresh = 0.2f;

    private readonly List<Vector2> _trail = [], _trailRaw = [];
    private float _trailSince, _trailSeen, _trailStrength, _trailShown;
    private Vector2? _trailTo;
    private bool _trailNear;

    /// <summary>For automated checks: the way the light follows, from the hero to its end; empty when there is no light.</summary>
    public IReadOnlyList<Vector2> Trail => _trailShown > 0 ? _trail : [];
    /// <summary>For automated checks: how strong the light is, from 0 to 1.</summary>
    public float TrailStrength => _trailShown > 0 ? _trailStrength : 0;

    private bool HasTrail => _content.Graphics is { TrailWidth: > 0, TrailOpacity: > 0 };

    private void ResetTrail()
    {
        _trail.Clear();
        (_trailSince, _trailSeen, _trailStrength, _trailShown, _trailTo, _trailNear) = (9, 0, 0, 0, null, false);
    }

    /// <summary>Where the light leads now: the nearest boss, the place where one is about to come in, or the portal while it can be used.</summary>
    private (Vector2 At, bool Boss)? TrailGoal(Simulation sim, Vector2 from)
    {
        if (sim.TravelLeft > 0) return null;
        Vector2? boss = null;
        foreach (Entity e in sim.Bosses)
            if (sim.World.IsAlive(e) && sim.World.Get<Position>(e).Value is var at && (boss is null || Vector2.DistanceSquared(at, from) < Vector2.DistanceSquared(boss.Value, from))) boss = at;
        if (boss is null && sim.Entrance is { Waiting: true } entrance) boss = entrance.At;
        if (boss is { } there) return (there, true);
        if (sim.BossCalled) return null;
        return sim.Map.Structures.Find(s => s.Kind == StructureKind.Portal && !s.Used) is { } portal ? (portal.Position, false) : null;
    }

    private bool OnScreen(Vector2 place)
    {
        if (!Seen(place, 0) || _stage.Chasing && Vector2.Distance(place, _looks[_sim!.Local].Shown) > _content.Graphics.TrailReach) return false;
        Vector2 at = Screen(place, 8);
        return at.X > 0 && at.Y > 0 && at.X < _view.Width && at.Y < _view.Height;
    }

    /// <summary>
    /// The way from the hero to a place. The field of steps towards the hero, which the enemies walk by, is read backwards; then every stretch that can
    /// be walked straight is made straight, and the corners are rounded.
    /// </summary>
    private void FindTrail(Simulation sim, Vector2 from, Vector2 to)
    {
        Map map = sim.Map;
        FlowField field = sim.Player.Field;
        _trailRaw.Clear();
        _trail.Clear();
        Vector2 at = to;
        for (int i = 0; i < Map.Size * Map.Size && Vector2.DistanceSquared(at, from) > Map.TileSize * Map.TileSize; i++)
        {
            _trailRaw.Add(at);
            Vector2 way = field.Direction(at);
            if (way == Vector2.Zero) break;
            (int x, int y) = Map.TileOf(at + way * Map.TileSize);
            Vector2 next = Map.Center(x, y);
            if (next == at) break;
            at = next;
        }
        _trailRaw.Add(from);
        _trailRaw.Reverse();
        // From the hero on, the farthest place in a straight line, again and again. What lies far beyond the picture does not matter.
        float most = _content.Graphics.TrailReach * 1.6f, gone = 0;
        var corners = new List<Vector2> { _trailRaw[0] };
        for (int i = 0; i < _trailRaw.Count - 1 && gone < most;)
        {
            int next = i + 1;
            for (int j = Math.Min(_trailRaw.Count - 1, i + 24); j > next; j--) if (Clear(_trailRaw[i], _trailRaw[j])) { next = j; break; }
            gone += Vector2.Distance(_trailRaw[i], _trailRaw[next]);
            corners.Add(_trailRaw[i = next]);
        }
        // A bend instead of each corner, never longer than half of the stretches it joins.
        Vector2 last = corners[0];
        for (int i = 1; i < corners.Count; i++)
        {
            Vector2 corner = corners[i];
            if (i == corners.Count - 1) { Line(last, corner); break; }
            Vector2 before = corner - last, after = corners[i + 1] - corner;
            float cut = MathF.Min(11, MathF.Min(before.Length(), after.Length() / 2));
            if (cut < 1) { Line(last, corner); last = corner; continue; }
            Vector2 enter = corner - Vector2.Normalize(before) * cut, leave = corner + Vector2.Normalize(after) * cut;
            Line(last, enter);
            for (int k = 1; k <= 3; k++) { float t = k / 4f; _trail.Add(Vector2.Lerp(Vector2.Lerp(enter, corner, t), Vector2.Lerp(corner, leave, t), t)); }
            last = leave;
        }

        void Line(Vector2 a, Vector2 b)
        {
            int parts = Math.Max(1, (int)(Vector2.Distance(a, b) / TrailStep));
            for (int k = 0; k <= parts; k++) _trail.Add(Vector2.Lerp(a, b, (float)k / parts));
        }

        bool Clear(Vector2 a, Vector2 b)
        {
            float length = Vector2.Distance(a, b);
            for (float d = 0; d <= length; d += 6) if (map.Blocked(Vector2.Lerp(a, b, d / MathF.Max(0.01f, length)), 5)) return false;
            return true;
        }
    }

    private void DrawTrail(Simulation sim, float time)
    {
        Graphics g = _content.Graphics;
        if (!HasTrail || Staged || _trial is not null) { _trailShown = 0; _stage.Wave = default; return; }
        Vector2 hero = _looks[sim.Local].Shown;
        var goal = TrailGoal(sim, hero);
        bool seen = goal is { } end && OnScreen(end.At);
        // Sight at the edge of the picture comes and goes; the light does not.
        _trailSeen = seen ? MathF.Max(0, _trailSeen) + _delta : MathF.Min(0, _trailSeen) - _delta;
        if (_trailSeen > 0.25f) _trailNear = true; else if (_trailSeen < -1.2f) _trailNear = false;
        bool wanted = goal is { } g1 && !(g1.Boss && _trailNear) && !sim.Player.Downed;
        _trailShown = Math.Clamp(_trailShown + (wanted ? _delta : -_delta) / 0.5f, 0, 1);
        _trailSince += _delta;
        if (goal is { } to && (_trailSince > TrailRefresh || _trailTo is null))
        {
            FindTrail(sim, hero, to.At);
            (_trailSince, _trailTo) = (0, to.At);
        }
        if (_trailShown <= 0 || _trail.Count < 2) { _trail.Clear(); _trailTo = null; _stage.Wave = default; return; }

        // Hardly there from afar, and clear with the end of the way close by.
        float close = goal is { } away ? Math.Clamp((g.TrailFarAt - Vector2.Distance(away.At, hero)) / (g.TrailFarAt - g.TrailNearAt), 0, 1) : 0;
        float wanting = g.TrailFar + (g.TrailOpacity - g.TrailFar) * close;
        _trailStrength += (wanting - _trailStrength) * (1 - MathF.Exp(-_delta * 3));

        // Points evenly apart, faint at the hero's feet and where the drawing ends.
        Vector4[] points = _stage.Trail;
        float total = Lengths(), reach = MathF.Min(g.TrailReach, total), step = reach / (points.Length - 1), gone = 0;
        int put = 0;
        for (int i = 0; i < _trail.Count && put < points.Length; i++)
        {
            Vector2 from = _trail[Math.Max(0, i - 1)], here = _trail[i];
            float length = Vector2.Distance(from, here);
            for (; put < points.Length && (put * step <= gone + length || i == _trail.Count - 1); put++)
            {
                float at = put * step, show = _trailShown * Math.Clamp((at - g.TrailStart) / 24, 0, 1) * (total > reach + 5 ? Math.Clamp((reach - at) / 80, 0, 1) : 1);
                points[put] = new Vector4(Vector2.Lerp(from, here, length > 0.01f ? Math.Clamp((at - gone) / length, 0, 1) : 1), total - at, show);
            }
            gone += length;
        }
        _stage.Wave = new Vector4(_trailStrength, g.TrailWidth * (0.35f + 0.65f * close), time * g.TrailSpeed, g.TrailGap);

        float Lengths()
        {
            float sum = 0;
            for (int i = 1; i < _trail.Count; i++) sum += Vector2.Distance(_trail[i - 1], _trail[i]);
            return sum;
        }
    }

    /// <summary>The portal is a pit: the ground fell in, and red light and embers come up from the depth. Once used it is only a dark hole.</summary>
    private void DrawPortalGround(Structure s, float time)
    {
        float size = _content.Graphics.PortalSize, beat = 0.5f + 0.5f * MathF.Sin(time * 2.2f), seen = Staged ? FallOpacity(s.Position, 12) : 1;
        Cracks(s.Position, 1, s.Used ? 0 : 0.35f + 0.25f * beat, 7, 34 * size);
        _stage.Disc(At(s.Position, 0.9f), 24 * size, Night, seen);
        if (s.Used) return;
        _stage.Disc(At(s.Position, 1), 19 * size, Mix(Night, Blood, 0.7f), seen);
        _stage.Disc(At(s.Position, 1.1f), (12 + beat) * size, Mix(Blood, TrailRed, 0.35f + 0.3f * beat), seen);
        _stage.Disc(At(s.Position, 1.2f), (5 + beat) * size, Mix(TrailRed, Spark, 0.35f), seen);
        _stage.Lamp(At(s.Position, 12), 90, TrailRed, 0.5f + 0.4f * beat);
        for (int i = 0; i < 9; i++)
        {
            float t = (time * (0.16f + 0.1f * Chance(i, 1, 71)) + Chance(i, 2, 72)) % 1, a = i * 2.4f + time * 0.3f, r = 13 * size * (1 - 0.5f * t);
            _stage.Cube(At(s.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r, 3 + 34 * t), new Vector3(1.6f) * (1 - t * 0.6f), Mix(TrailRed, Spark, 1 - t), (1 - t) * seen, a);
        }
    }

    /// <summary>The ground that fell into the pit takes its plants and stones along.</summary>
    private bool InPit(Simulation sim, Vector2 place)
    {
        float reach = 24 * _content.Graphics.PortalSize + 8;
        foreach (Structure s in sim.Map.Structures)
            if (s.Kind == StructureKind.Portal && Vector2.DistanceSquared(s.Position, place) < reach * reach) return true;
        return false;
    }
}
