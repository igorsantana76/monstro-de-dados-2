using System.Numerics;
using Arch.Core;

namespace Game.Core;

/// <summary>Uniform grid over the map, rebuilt each step, for collision and target search.</summary>
public sealed class SpatialGrid
{
    private const float Cell = 32;
    private const int Side = (int)(Map.Pixels / Cell) + 1;
    /// <summary>The old linked-list path is kept for common crowds; the flattened/vector path only starts above the old 300 cap.</summary>
    private const int FlattenFrom = 320;
    /// <summary>From here on the cells are also laid out in a row, for <see cref="Push"/>.</summary>
    private const int LayFrom = 24;

    public struct Found
    {
        public Entity Entity;
        public Body Body;
        public readonly Vector2 Position => Body.Position;
        public readonly float Radius => Body.Radius;
    }

    private readonly int[] _head = new int[Side * Side];
    private readonly float[] _cellWidest = new float[Side * Side];
    private readonly byte[] _cellHasBoxed = new byte[Side * Side];
    private readonly int[] _cellStart = new int[Side * Side];
    private readonly int[] _cellCount = new int[Side * Side];
    private Found[] _items = new Found[512];
    private float _widest;
    private int[] _next = new int[512];
    private int[] _cellItems = new int[512];
    private float[] _cellX = new float[512];
    private float[] _cellY = new float[512];
    private float[] _cellRad = new float[512];
    private bool _flat, _laid;
    public int Count { get; private set; }
    public Found this[int index] => _items[index];

    public SpatialGrid() => Clear();

    public void Clear()
    {
        Array.Fill(_head, -1);
        Count = 0;
        _widest = 24;
        _flat = _laid = false;
    }

    public void Add(Entity entity, in Body body)
    {
        if (Count == _items.Length)
        {
            Array.Resize(ref _items, Count * 2);
            Array.Resize(ref _next, Count * 2);
        }
        int cell = Index(body.Position.Y) * Side + Index(body.Position.X);
        _items[Count] = new Found { Entity = entity, Body = body };
        if (body.Boxed) _widest = MathF.Max(_widest, body.Extent);
        _next[Count] = _head[cell];
        _head[cell] = Count++;
        _flat = _laid = false;
    }

    /// <summary>Copies the cell lists into one shared array, keeping the insertion order of each cell.</summary>
    public void FinishBuild()
    {
        _flat = _laid = false;
        if (Count < LayFrom) return;
        if (_cellItems.Length < Count)
        {
            int size = Math.Max(Count, _cellItems.Length * 2);
            Array.Resize(ref _cellItems, size);
            Array.Resize(ref _cellX, size);
            Array.Resize(ref _cellY, size);
            Array.Resize(ref _cellRad, size);
        }
        int at = 0;
        for (int cell = 0; cell < _head.Length; cell++)
        {
            int start = at;
            byte boxed = 0;
            float widest = 0;
            for (int i = _head[cell]; i >= 0; i = _next[i])
            {
                ref Body body = ref _items[i].Body;
                _cellItems[at] = i;
                _cellX[at] = body.Position.X;
                _cellY[at] = body.Position.Y;
                _cellRad[at] = body.Radius;
                float extent = body.Boxed ? body.Extent : body.Radius;
                if (extent > widest) widest = extent;
                if (body.Boxed) boxed = 1;
                at++;
            }
            _cellStart[cell] = start;
            _cellCount[cell] = at - start;
            _cellHasBoxed[cell] = boxed;
            _cellWidest[cell] = widest;
        }
        _laid = true;
        _flat = Count >= FlattenFrom;
    }

    private static int Index(float v) => Math.Clamp((int)(v / Cell), 0, Side - 1);

    /// <summary>Fills <paramref name="into"/> with the items whose body touches the given circle, each only once.</summary>
    public int Query(Vector2 center, float radius, Span<int> into)
    {
        int found = 0;
        float reach = radius + _widest;
        int x0 = Index(center.X - reach), x1 = Index(center.X + reach), y0 = Index(center.Y - reach), y1 = Index(center.Y + reach);
        if (!_flat)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int cell = y * Side + x;
                    if (_head[cell] < 0) continue;
                    for (int i = _head[cell]; i >= 0; i = _next[i])
                    {
                        if (!_items[i].Body.Touches(center, radius)) continue;
                        if (found == into.Length) return found;
                        into[found++] = i;
                    }
                }
            return found;
        }
        const int laneCount = 8;
        Span<int> maskBuf = stackalloc int[Vector<float>.Count];
        Vector<float> vcx = new(center.X), vcy = new(center.Y), vradius = new(radius);
        for (int y = y0; y <= y1; y++)
        {
            float bottom = y * Cell, top = (y + 1) * Cell;
            float dy = center.Y < bottom ? bottom - center.Y : center.Y > top ? center.Y - top : 0;
            for (int x = x0; x <= x1; x++)
            {
                int cell = y * Side + x;
                int count = _cellCount[cell];
                if (count == 0) continue;
                float left = x * Cell, right = (x + 1) * Cell;
                float dx = center.X < left ? left - center.X : center.X > right ? center.X - right : 0;
                float limit = radius + _cellWidest[cell] + 0.001f;
                if (dx * dx + dy * dy > limit * limit) continue;
                int start = _cellStart[cell], end = start + count;
                if (_cellHasBoxed[cell] != 0)
                {
                    for (int q = start; q < end; q++)
                    {
                        int i = _cellItems[q];
                        if (!_items[i].Body.Touches(center, radius)) continue;
                        if (found == into.Length) return found;
                        into[found++] = i;
                    }
                    continue;
                }
                int p = start;
                if (count >= laneCount && Vector.IsHardwareAccelerated)
                {
                    for (; p + Vector<float>.Count <= end; p += Vector<float>.Count)
                    {
                        Vector<float> px = new(_cellX, p), py = new(_cellY, p), pr = new(_cellRad, p);
                        Vector<float> ddx = vcx - px, ddy = vcy - py, sum = vradius + pr;
                        Vector<float> d2 = ddx * ddx + ddy * ddy, lim = sum * sum;
                        Vector<int> cmp = Vector.LessThanOrEqual(d2, lim);
                        if (Vector.EqualsAll(cmp, Vector<int>.Zero)) continue;
                        cmp.CopyTo(maskBuf);
                        for (int lane = 0; lane < Vector<float>.Count; lane++)
                        {
                            if (maskBuf[lane] == 0) continue;
                            int i = _cellItems[p + lane];
                            if (found == into.Length) return found;
                            into[found++] = i;
                        }
                    }
                }
                for (; p < end; p++)
                {
                    float sum = radius + _cellRad[p];
                    float ddx = center.X - _cellX[p], ddy = center.Y - _cellY[p];
                    if (ddx * ddx + ddy * ddy > sum * sum) continue;
                    if (found == into.Length) return found;
                    into[found++] = _cellItems[p];
                }
            }
        }
        return found;
    }

    /// <summary>
    /// The way out of the first <paramref name="most"/> items that <see cref="Query"/> would find: one unit away from each. The same sum as
    /// adding them one by one, without a copy of each item; it is asked for every enemy in every step.
    /// </summary>
    public Vector2 Push(Vector2 center, float radius, int most)
    {
        float sumX = 0, sumY = 0;
        if (!_laid)
        {
            Span<int> near = stackalloc int[most];
            int count = Query(center, radius, near);
            for (int n = 0; n < count; n++)
            {
                ref Body body = ref _items[near[n]].Body;
                Away(center.X - body.Position.X, center.Y - body.Position.Y);
            }
            return new Vector2(sumX, sumY);
        }
        float reach = radius + _widest, cx = center.X, cy = center.Y;
        int found = 0, x0 = Index(cx - reach), x1 = Index(cx + reach), y0 = Index(cy - reach), y1 = Index(cy + reach);
        for (int y = y0; y <= y1; y++)
        {
            float bottom = y * Cell, top = bottom + Cell, dy = cy < bottom ? bottom - cy : cy > top ? cy - top : 0;
            for (int x = x0; x <= x1; x++)
            {
                int cell = y * Side + x, count = _cellCount[cell];
                if (count == 0) continue;
                float left = x * Cell, right = left + Cell, dx = cx < left ? left - cx : cx > right ? cx - right : 0, limit = radius + _cellWidest[cell] + 0.001f;
                if (dx * dx + dy * dy > limit * limit) continue;
                int start = _cellStart[cell];
                ReadOnlySpan<float> xs = _cellX.AsSpan(start, count), ys = _cellY.AsSpan(start, count), radii = _cellRad.AsSpan(start, count);
                bool boxed = _cellHasBoxed[cell] != 0;
                for (int k = 0; k < xs.Length; k++)
                {
                    float ox = cx - xs[k], oy = cy - ys[k], sum = radius + radii[k];
                    if (boxed ? !_items[_cellItems[start + k]].Body.Touches(center, radius) : ox * ox + oy * oy > sum * sum) continue;
                    Away(ox, oy);
                    if (++found == most) return new Vector2(sumX, sumY);
                }
            }
        }
        return new Vector2(sumX, sumY);

        void Away(float x, float y)
        {
            if (x == 0 && y == 0) return;
            float length = DetMath.Sqrt(x * x + y * y);
            sumX += x / length;
            sumY += y / length;
        }
    }

    /// <summary>Index of the nearest item within range, skipping those listed, or -1.</summary>
    public int Nearest(Vector2 center, float range, ReadOnlySpan<int> skip)
    {
        int best = -1;
        float bestDistance = range * range;
        for (int i = 0; i < Count; i++)
        {
            float d = _items[i].Body.FarSquared(center);
            if (d >= bestDistance || skip.Contains(i)) continue;
            best = i;
            bestDistance = d;
        }
        return best;
    }
}
