using System.Numerics;


namespace Game.Core;

public enum Tile : byte { Floor, Cable, Shock, Sand, Ice, Fan }

public enum StructureKind : byte { Statue, Mining, Download, Sync, Zip, Portal, Cache, Pirate, Quarantine, Copier, Seller, Node, Backup, Guardian, Npc }

public sealed class Structure
{
    public StructureKind Kind;
    public Vector2 Position;
    public bool Used;
    /// <summary>Seconds of charge while a player stands next to it.</summary>
    public float Charge;
    /// <summary>One bit per player: set after a refusal, cleared when that player walks away.</summary>
    public int DeclinedBy;
    public int Uses;
    /// <summary>The group has been told that it is waiting for someone.</summary>
    public bool Told;
    /// <summary>For someone living on the map: which one.</summary>
    public int Variant;

    public bool Declined(PlayerState p) => (DeclinedBy & 1 << p.Index) != 0;
    public void Decline(PlayerState p) => DeclinedBy |= 1 << p.Index;
    public void Welcome(PlayerState p) => DeclinedBy &= ~(1 << p.Index);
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

    /// <summary>Where walls stood until the end of the clock broke them.</summary>
    public List<Vector2> Rubble { get; } = [];

    /// <summary>Breaks every wall but the border.</summary>
    public void Shatter()
    {
        for (int y = 1; y < Size - 1; y++)
            for (int x = 1; x < Size - 1; x++)
                if (this[x, y] == Tile.Cable) { Set(x, y, Tile.Floor); Rubble.Add(Center(x, y)); }
    }

    public Tile this[int x, int y] => x < 0 || y < 0 || x >= Size || y >= Size ? Tile.Cable : _tiles[y * Size + x];

    public static (int X, int Y) TileOf(Vector2 p) => ((int)DetMath.Floor(p.X / TileSize), (int)DetMath.Floor(p.Y / TileSize));
    public static Vector2 Center(int x, int y) => new((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

    public bool Solid(Vector2 p) { (int x, int y) = TileOf(p); return this[x, y] == Tile.Cable; }

    public bool Blocked(Vector2 p, float r) =>
        Solid(p + new Vector2(-r, -r)) || Solid(p + new Vector2(r, -r)) || Solid(p + new Vector2(-r, r)) || Solid(p + new Vector2(r, r));

    /// <summary>Whether a body of this size can walk straight from one place to the other.</summary>
    public bool Clear(Vector2 from, Vector2 to, float radius)
    {
        Vector2 way = to - from;
        float length = DetMath.Length(way);
        if (length < 0.01f) return true;
        way /= length;
        var side = new Vector2(-way.Y, way.X) * radius;
        for (float at = 0; at < length; at += TileSize / 3f)
            if (Solid(from + way * at + side) || Solid(from + way * at - side)) return false;
        return !Solid(to + side) && !Solid(to - side);
    }

    /// <summary>Moves one axis at a time so bodies slide along walls.</summary>
    public Vector2 Move(Vector2 from, Vector2 delta, float radius)
    {
        radius = MathF.Min(radius, 7);
        var x = new Vector2(from.X + delta.X, from.Y);
        if (!Blocked(x, radius)) from = x;
        var y = new Vector2(from.X, from.Y + delta.Y);
        return Blocked(y, radius) ? from : y;
    }

    /// <summary>Which way the fan under a tile blows.</summary>
    public static Vector2 FanDirection(int x, int y) => ((x / 2 + y / 2) % 4) switch
    {
        0 => Vector2.UnitX, 1 => Vector2.UnitY, 2 => -Vector2.UnitX, _ => -Vector2.UnitY,
    };

    /// <summary>How many of something the map has: the least is certain, and luck helps each of the others to come.</summary>
    public static int Draw(Rng rng, int[] range, WorldConfig world, float luck)
    {
        int count = range[0];
        for (int i = range[0]; i < range[1]; i++) if (rng.NextFloat() < world.LuckExtra * (1 + luck)) count++;
        return count;
    }

    /// <param name="npcs">How many people live here; the simulation knows who.</param>
    /// <param name="luck">Of the heroes who arrive.</param>
    /// <param name="gentle">The first map on the easiest difficulty, with fewer of the towers that make a run harder.</param>
    /// <param name="scale">More of what is shared, for a group.</param>
    public Map(ulong seed, WorldConfig world, MapDef def, bool withObjective = false, int npcs = 0, float luck = 0, bool gentle = false, float scale = 1)
    {
        var rng = new Rng(seed ^ 0x9E3779B97F4A7C15UL);
        for (int i = 0; i < Size; i++) Set(i, 0, Set(i, Size - 1, Set(0, i, Set(Size - 1, i, Tile.Cable))));
        for (int n = 0; n < def.CableRuns; n++) // cable runs
        {
            int x = rng.Range(2, Size - 2), y = rng.Range(2, Size - 2), length = rng.Range(def.WallMin, def.WallMax + 1);
            bool horizontal = rng.NextFloat() < 0.5f;
            for (int i = 0; i < length; i++) Set(horizontal ? x + i : x, horizontal ? y : y + i, Tile.Cable);
        }
        Patches(rng, Tile.Shock, def.ShockPatches, def.ShockSize);
        Patches(rng, Tile.Sand, def.SandPatches, def.SandSize);
        Patches(rng, Tile.Ice, def.IcePatches, 4);
        Patches(rng, Tile.Fan, def.FanPatches, 2);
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

        // Drawn apart, so that luck moves nothing that was already there.
        var extras = new Rng(seed ^ 0xD1B54A32D192ED03UL);
        int Some(int[] range) => Draw(extras, range, world, luck);
        int Shared(int count) => (int)DetMath.Round(count * scale);
        int statues = Shared(Some(world.StatueCount)), pirates = Some(world.PirateCount), quarantines = Some(world.QuarantineCount), sellers = Some(world.SellerCount);
        int mines = Some(world.MiningCount), downloads = Shared(Some(world.DownloadCount)), syncs = Some(world.SyncCount);
        if (gentle) (pirates, quarantines) = (world.PirateQuarantineFirst[0], world.PirateQuarantineFirst[1]);

        Place(rng, StructureKind.Portal, 1, world.PortalMinTiles);
        Place(rng, StructureKind.Statue, statues, 6);
        Place(rng, StructureKind.Pirate, pirates, 12);
        Place(rng, StructureKind.Quarantine, quarantines, 10);
        Place(rng, StructureKind.Copier, world.CopierCount, 10);
        Place(rng, StructureKind.Seller, sellers, 8);
        Place(rng, StructureKind.Mining, mines, 8);
        Place(rng, StructureKind.Download, downloads, 10);
        Place(rng, StructureKind.Sync, syncs, 10);
        Place(rng, StructureKind.Zip, Shared(world.ZipCount + def.ExtraZips), 5);
        Place(rng, StructureKind.Cache, Shared(world.CacheCount), 4);
        if (withObjective) PlaceGoals(rng, def);
        // Last, so that people never move anything else on a known seed.
        int first = Structures.Count;
        Place(rng, StructureKind.Npc, npcs, 6);
        for (int i = first; i < Structures.Count; i++) Structures[i].Variant = i - first;
    }

    private void PlaceGoals(Rng rng, MapDef def)
    {
        StructureKind goal = def.Objective switch { "collect" => StructureKind.Backup, "hunt" => StructureKind.Guardian, _ => StructureKind.Node };
        Place(rng, goal, def.ObjectiveCount, 14);
    }

    private void Patches(Rng rng, Tile tile, int count, int size)
    {
        for (int n = 0; n < count; n++)
        {
            int x = rng.Range(2, Size - size - 2), y = rng.Range(2, Size - size - 2);
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                    if (this[x + i, y + j] == Tile.Floor) Set(x + i, y + j, tile);
        }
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
            if (this[x, y] != Tile.Floor || DetMath.Distance(p, Start) < minTilesFromStart * TileSize) continue;
            float spacing = attempt < 3000 ? 4 * TileSize : TileSize;
            if (Structures.Any(s => DetMath.Distance(s.Position, p) < spacing)) continue;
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

    /// <summary>The farthest point of the way that can be walked to in a straight line, looking up to so many tiles ahead.</summary>
    public Vector2 Farthest(Map map, Vector2 from, float radius, int tiles)
    {
        (int x, int y) = Map.TileOf(from);
        Vector2 seen = from;
        for (int i = 0; i < tiles; i++)
        {
            if (x < 1 || y < 1 || x >= Size - 1 || y >= Size - 1) break;
            int here = _distance[y * Size + x], bx = x, by = y, best = here;
            Try(x + 1, y); Try(x - 1, y); Try(x, y + 1); Try(x, y - 1);
            if (bx == x && by == y) break;
            (x, y) = (bx, by);
            Vector2 center = Map.Center(x, y);
            // The next tile always counts: whoever is against a wall has to leave it.
            if (i > 0 && !map.Clear(from, center, radius)) break;
            seen = center;

            void Try(int nx, int ny)
            {
                int d = _distance[ny * Size + nx];
                if (d >= 0 && (best < 0 || d < best)) (best, bx, by) = (d, nx, ny);
            }
        }
        return seen;
    }

    /// <summary>Unit vector towards the next tile on the way, or zero when there is none.</summary>
    public Vector2 Direction(Vector2 from)
    {
        (int x, int y) = Map.TileOf(from);
        if (x < 1 || y < 1 || x >= Size - 1 || y >= Size - 1) return Vector2.Zero;
        int best = _distance[y * Size + x], bx = x, by = y;
        Try(x + 1, y); Try(x - 1, y); Try(x, y + 1); Try(x, y - 1);
        Vector2 toward = Map.Center(bx, by) - from;
        return toward.LengthSquared() < 0.01f ? Vector2.Zero : DetMath.Normalize(toward);

        void Try(int nx, int ny)
        {
            int d = _distance[ny * Size + nx];
            if (d >= 0 && (best < 0 || d < best)) (best, bx, by) = (d, nx, ny);
        }
    }
}
