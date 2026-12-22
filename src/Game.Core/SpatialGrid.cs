using System.Numerics;
using Arch.Core;

namespace Game.Core;

/// <summary>Uniform grid over the map, rebuilt each step, for collision and target search.</summary>
public sealed class SpatialGrid
{
    private const float Cell = 32;
    private const int Side = (int)(Map.Pixels / Cell) + 1;

    public struct Body { public Entity Entity; public Vector2 Position; public float Radius; }

    private readonly int[] _head = new int[Side * Side];
    private Body[] _items = new Body[512];
    private int[] _next = new int[512];
    public int Count { get; private set; }
    public Body this[int index] => _items[index];

    public SpatialGrid() => Clear();

    public void Clear() { Array.Fill(_head, -1); Count = 0; }

    public void Add(Entity entity, Vector2 position, float radius)
    {
        if (Count == _items.Length)
        {
            Array.Resize(ref _items, Count * 2);
            Array.Resize(ref _next, Count * 2);
        }
        int cell = Index(position.Y) * Side + Index(position.X);
        _items[Count] = new Body { Entity = entity, Position = position, Radius = radius };
        _next[Count] = _head[cell];
        _head[cell] = Count++;
    }

    private static int Index(float v) => Math.Clamp((int)(v / Cell), 0, Side - 1);

    /// <summary>Fills <paramref name="into"/> with the items whose circle touches the given one.</summary>
    public int Query(Vector2 center, float radius, Span<int> into)
    {
        int found = 0;
        float reach = radius + 24; // largest body
        int x0 = Index(center.X - reach), x1 = Index(center.X + reach), y0 = Index(center.Y - reach), y1 = Index(center.Y + reach);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                for (int i = _head[y * Side + x]; i >= 0; i = _next[i])
                {
                    float r = radius + _items[i].Radius;
                    if (Vector2.DistanceSquared(center, _items[i].Position) > r * r) continue;
                    if (found == into.Length) return found;
                    into[found++] = i;
                }
        return found;
    }

    /// <summary>Index of the nearest item within range, skipping those listed, or -1.</summary>
    public int Nearest(Vector2 center, float range, ReadOnlySpan<int> skip)
    {
        int best = -1;
        float bestDistance = range * range;
        for (int i = 0; i < Count; i++)
        {
            float d = Vector2.DistanceSquared(center, _items[i].Position);
            if (d >= bestDistance || skip.Contains(i)) continue;
            best = i;
            bestDistance = d;
        }
        return best;
    }
}
