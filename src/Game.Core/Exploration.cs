using System.Numerics;

namespace Game.Core;

/// <summary>
/// Which tiles of the map the group has been close to. It is kept beside the run and never read by it, so what one
/// screen shows cannot change a co-op run.
/// </summary>
public sealed class Exploration
{
    private const int Size = Map.Size;
    private readonly Map _map;
    private readonly bool[] _seen = new bool[Size * Size];
    private readonly Dictionary<int, Vector2> _last = [];
    private readonly int _ground;
    private int _found;

    public Exploration(Map map)
    {
        _map = map;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++) if (map[x, y] != Tile.Cable) _ground++;
    }

    /// <summary>Goes up whenever something new is seen.</summary>
    public int Version { get; private set; }

    /// <summary>How much of the ground was seen, from 0 to 1.</summary>
    public float Share => _ground == 0 ? 1 : (float)_found / _ground;

    public bool Seen(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size && _seen[y * Size + x];

    public bool Seen(Vector2 place) { (int x, int y) = Map.TileOf(place); return Seen(x, y); }

    /// <summary>A hero is here now. Many steps may have passed since the last call, so the whole way is seen.</summary>
    /// <param name="sight">How far the hero sees, in tiles.</param>
    public void Follow(int hero, Vector2 place, float sight)
    {
        bool known = _last.TryGetValue(hero, out Vector2 from);
        if (known && Map.TileOf(from) == Map.TileOf(place)) return;
        _last[hero] = place;
        int steps = known ? (int)MathF.Ceiling(Vector2.Distance(from, place) / Map.TileSize) : 0;
        for (int i = 0; i < steps; i++) Reveal(Vector2.Lerp(from, place, (float)i / steps), sight);
        Reveal(place, sight);
    }

    private void Reveal(Vector2 place, float sight)
    {
        (int cx, int cy) = Map.TileOf(place);
        int reach = (int)MathF.Ceiling(sight);
        bool changed = false;
        for (int y = Math.Max(0, cy - reach); y <= Math.Min(Size - 1, cy + reach); y++)
            for (int x = Math.Max(0, cx - reach); x <= Math.Min(Size - 1, cx + reach); x++)
            {
                // Half a tile more makes a round spot without lonely tiles at its four ends.
                if (_seen[y * Size + x] || (x - cx) * (x - cx) + (y - cy) * (y - cy) > (sight + 0.5f) * (sight + 0.5f)) continue;
                _seen[y * Size + x] = changed = true;
                if (_map[x, y] != Tile.Cable) _found++;
            }
        if (changed) Version++;
    }
}
