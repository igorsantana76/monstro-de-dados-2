using System.Numerics;


namespace Game.Core;

public enum Tile : byte { Floor, Cable, Shock }

public enum StructureKind : byte { Upload, Mining, Download, Sync, Zip, Portal, Cache, Pirate, Quarantine, Copier, Contact }

public sealed class Structure
{
    public StructureKind Kind;
    public Vector2 Position;
    public bool Used;
    /// <summary>Seconds of charge while the player stands next to it.</summary>
    public float Charge;
    /// <summary>Set after a refusal; cleared when the player walks away.</summary>
    public bool Declined;
    public int Uses;
}

/// <summary>A closed world generated from a seed: the same seed always gives the same layout.</summary>
public sealed class Map
{
    public const int Size = 64;
    public const int TileSize = 16;
    public const float Pixels = Size * TileSize;

    private readonly Tile[] _tiles = new Tile[Size * Size];
    public List<Structure> Structures { get; } = [];
    public Vector2 Start { get; } = new(Pixels / 2, Pixels / 2);

    public Tile this[int x, int y] => x < 0 || y < 0 || x >= Size || y >= Size ? Tile.Cable : _tiles[y * Size + x];

    public static (int X, int Y) TileOf(Vector2 p) => ((int)MathF.Floor(p.X / TileSize), (int)MathF.Floor(p.Y / TileSize));
    public static Vector2 Center(int x, int y) => new((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

    public bool Solid(Vector2 p) { (int x, int y) = TileOf(p); return this[x, y] == Tile.Cable; }

    public bool Blocked(Vector2 p, float r) =>
        Solid(p + new Vector2(-r, -r)) || Solid(p + new Vector2(r, -r)) || Solid(p + new Vector2(-r, r)) || Solid(p + new Vector2(r, r));

    /// <summary>Moves one axis at a time so bodies slide along walls.</summary>
    public Vector2 Move(Vector2 from, Vector2 delta, float radius)
    {
        radius = MathF.Min(radius, 7);
        var x = new Vector2(from.X + delta.X, from.Y);
        if (!Blocked(x, radius)) from = x;
        var y = new Vector2(from.X, from.Y + delta.Y);
        return Blocked(y, radius) ? from : y;
    }

    public Map(ulong seed, WorldConfig world)
    {
        var rng = new Rng(seed ^ 0x9E3779B97F4A7C15UL);
        for (int i = 0; i < Size; i++) Set(i, 0, Set(i, Size - 1, Set(0, i, Set(Size - 1, i, Tile.Cable))));
        for (int n = 0; n < world.CableRuns; n++) // cable runs
        {
            int x = rng.Range(2, Size - 2), y = rng.Range(2, Size - 2), length = rng.Range(2, 8);
            bool horizontal = rng.NextFloat() < 0.5f;
            for (int i = 0; i < length; i++) Set(horizontal ? x + i : x, horizontal ? y : y + i, Tile.Cable);
        }
        for (int n = 0; n < world.ShockPatches; n++) // live patches
        {
            int x = rng.Range(2, Size - 4), y = rng.Range(2, Size - 4);
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                    if (this[x + i, y + j] == Tile.Floor) Set(x + i, y + j, Tile.Shock);
        }
        const int mid = Size / 2;
        int clear = world.ClearStartTiles;
        for (int y = mid - clear; y <= mid + clear; y++)
            for (int x = mid - clear; x <= mid + clear; x++) Set(x, y, Tile.Floor);

        // Seal every pocket the player cannot walk to.
        var field = new FlowField();
        field.Build(this, Start);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (this[x, y] != Tile.Cable && !field.Reaches(x, y)) Set(x, y, Tile.Cable);

        Place(rng, StructureKind.Portal, 1, world.PortalMinTiles);
        Place(rng, StructureKind.Upload, world.UploadCount, 6);
        Place(rng, StructureKind.Pirate, world.PirateCount, 12);
        Place(rng, StructureKind.Quarantine, world.QuarantineCount, 10);
        Place(rng, StructureKind.Copier, world.CopierCount, 10);
        Place(rng, StructureKind.Contact, world.ContactCount, 8);
        Place(rng, StructureKind.Mining, world.MiningCount, 8);
        Place(rng, StructureKind.Download, world.DownloadCount, 10);
        Place(rng, StructureKind.Sync, world.SyncCount, 10);
        Place(rng, StructureKind.Zip, world.ZipCount, 5);
        Place(rng, StructureKind.Cache, world.CacheCount, 4);
    }

    private Tile Set(int x, int y, Tile tile)
    {
        if (x >= 0 && y >= 0 && x < Size && y < Size) _tiles[y * Size + x] = tile;
        return tile;
    }

    private void Place(Rng rng, StructureKind kind, int count, float minTilesFromStart)
    {
        for (int attempt = 0; count > 0 && attempt < 5000; attempt++)
        {
            int x = rng.Range(2, Size - 2), y = rng.Range(2, Size - 2);
            Vector2 p = Center(x, y);
            if (this[x, y] != Tile.Floor || Vector2.Distance(p, Start) < minTilesFromStart * TileSize) continue;
            float spacing = attempt < 3000 ? 4 * TileSize : TileSize;
            if (Structures.Any(s => Vector2.Distance(s.Position, p) < spacing)) continue;
            Structures.Add(new Structure { Kind = kind, Position = p });
            count--;
        }
    }
}

/// <summary>One breadth-first map of directions towards a target, shared by everyone walking there.</summary>
public sealed class FlowField
{
    private const int Size = Map.Size;
    private readonly int[] _distance = new int[Size * Size];
    private readonly int[] _queue = new int[Size * Size];
    public (int X, int Y) Target { get; private set; } = (-1, -1);

    public bool Reaches(int x, int y) => _distance[y * Size + x] >= 0;

    /// <param name="avoidShock">Also walk around live floor, unless the target can only be reached across it.</param>
    public void Build(Map map, Vector2 target, bool avoidShock = false)
    {
        (int tx, int ty) = Map.TileOf(target);
        tx = Math.Clamp(tx, 0, Size - 1);
        ty = Math.Clamp(ty, 0, Size - 1);
        Target = (tx, ty);
        Array.Fill(_distance, -1);
        int head = 0, tail = 0;
        _distance[ty * Size + tx] = 0;
        _queue[tail++] = ty * Size + tx;
        while (head < tail)
        {
            int cell = _queue[head++], x = cell % Size, y = cell / Size;
            Visit(x + 1, y, cell); Visit(x - 1, y, cell); Visit(x, y + 1, cell); Visit(x, y - 1, cell);
        }

        void Visit(int x, int y, int from)
        {
            if (map[x, y] == Tile.Cable || (avoidShock && map[x, y] == Tile.Shock) || _distance[y * Size + x] >= 0) return;
            _distance[y * Size + x] = _distance[from] + 1;
            _queue[tail++] = y * Size + x;
        }
    }

    /// <summary>Unit vector towards the next tile on the way, or zero when there is none.</summary>
    public Vector2 Direction(Vector2 from)
    {
        (int x, int y) = Map.TileOf(from);
        if (x < 1 || y < 1 || x >= Size - 1 || y >= Size - 1) return Vector2.Zero;
        int best = _distance[y * Size + x], bx = x, by = y;
        Try(x + 1, y); Try(x - 1, y); Try(x, y + 1); Try(x, y - 1);
        Vector2 toward = Map.Center(bx, by) - from;
        return toward.LengthSquared() < 0.01f ? Vector2.Zero : Vector2.Normalize(toward);

        void Try(int nx, int ny)
        {
            int d = _distance[ny * Size + nx];
            if (d >= 0 && (best < 0 || d < best)) (best, bx, by) = (d, nx, ny);
        }
    }
}
