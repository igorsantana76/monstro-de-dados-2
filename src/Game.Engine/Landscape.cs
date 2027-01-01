using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The place around the bodies: ground, walls, plants, air, animals, people, weather and the horizon. Nothing here changes the run.
public sealed partial class GameApp
{
    private sealed record WorldModels(Model3D[] Floors, Model3D[] Walls, Model3D[] Props, Model3D[] Tufts, Model3D[] Far,
        Model3D Base, Model3D Edge, Model3D Critter, Model3D Flyer, Model3D Scrap, Model3D[] SimpleWalls, Model3D[] WallPictures);

    private const int LowWalls = 4;
    private const float PathScale = 0.011f, PathShift = 3; // the same numbers are in the shader of the ground
    private static readonly Look Still = new(Color.White, 0, 0, 1, Surface.Plain), Ground = new(Color.White, 0, 0, 1, Surface.Ground),
        Plant = new(Color.White, 0, 0, 1, Surface.Plant);

    /// <summary>Slow hills and valleys over the plane, about -2 to 2. The shader of the ground has the same.</summary>
    private static float Waves(Vector2 p) => MathF.Sin(p.X + MathF.Sin(p.Y * 0.7f) * 1.3f) + MathF.Sin(p.Y * 1.1f + MathF.Sin(p.X * 0.6f + 1.7f) * 1.4f);

    private bool OnPath(Vector2 place, float room = 0) => MathF.Abs(Waves(place * PathScale + new Vector2(PathShift))) < _theme.PathWidth + room;

    // ---- The ground ----------------------------------------------------------------------------------------------

    /// <summary>World units across the screen. A wide window sees further to the sides and less up and down.</summary>
    private float SeenWidth(Graphics g) =>
        (_view.Wide ? MathF.Min(g.CameraWideMax, g.CameraWideHeight * _view.Width / _view.Height) : g.CameraWidth * MathF.Max(1, _view.Width / 240f)) * 100 / ZoomOf(LensShape);

    private void DrawTiles(Simulation sim, Vector2 focus, float time)
    {
        WorldModels world = _worlds[sim.MapIndex];
        FindPits(sim);
        if (_stage.Chasing)
        {
            DrawFar(sim, world, focus, time);
            return;
        }
        Vector3 farLeft = _stage.OnFloor(Vector2.Zero), farRight = _stage.OnFloor(new(_view.Width, 0)), near = _stage.OnFloor(new(0, _view.Height + 30));
        int top = (int)MathF.Floor(farLeft.Z / 16), bottom = (int)MathF.Floor(near.Z / 16) + 1;
        for (int ty = top; ty <= bottom; ty++)
        {
            // The view is a trapezoid: rows far away are wider.
            float k = Math.Clamp((ty * 16 - farLeft.Z) / MathF.Max(1, near.Z - farLeft.Z), 0, 1);
            float half = (farRight.X - farLeft.X) / 2 * (1 - k) + (focus.X - near.X) * k + 20;
            for (int tx = (int)MathF.Floor((focus.X - half) / 16); tx <= (int)MathF.Floor((focus.X + half) / 16); tx++)
                DrawTile(sim, world, tx, ty, focus, time);
        }
    }

    /// <param name="bare">Too far for what grows on the ground.</param>
    private void DrawTile(Simulation sim, WorldModels world, int tx, int ty, Vector2 focus, float time, bool bare = false)
    {
        Vector2 center = Map.Center(tx, ty);
        float roll = Chance(tx, ty, 1), turn = (int)(Chance(tx, ty, 2) * 4) * MathF.PI / 2;
        Tile tile = sim.Map[tx, ty];
        switch (tile)
        {
            case Tile.Cable: DrawWall(sim, world, tx, ty, center, focus, time); return;
            case Tile.Shock:
            {
                Flat(_shock, center, 0, Still);
                // A spark runs over live water now and then.
                float beat = (time * 1.7f + roll * 9) % 1;
                if (beat < 0.22f)
                {
                    float a = roll * 40 + MathF.Floor(time * 1.7f + roll * 9) * 2.4f;
                    Vector3 from = At(center, 1) + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 6, to = At(center, 1) - new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 6;
                    Vector3 mid = (from + to) / 2 + new Vector3(0, 3 + beat * 20, 0);
                    _stage.Rod(from, mid, 0.9f, Spark);
                    _stage.Rod(mid, to, 0.9f, Spark);
                }
                break;
            }
            case Tile.Sand:
                Flat(_sand, center, turn, Still);
                if (_quality.Details > 0 && !bare) Tuft(world.Tufts[1], center + new Vector2(Chance(tx, ty, 6) - 0.5f, Chance(tx, ty, 7) - 0.5f) * 10, turn, 1.2f, focus, time);
                break;
            case Tile.Ice: Flat(_ice, center, turn, Still); break;
            case Tile.Fan:
            {
                Flat(_fan, center, 0, Still);
                _stage.Add(_fanBlades, At(center, 0.4f), 0, time, Look.Plain, 1.25f);
                Vector2 way = Map.FanDirection(tx, ty);
                for (int i = 0; i < 2; i++)
                {
                    float t = (time * 1.3f + roll * 3 + i * 0.5f) % 1;
                    _stage.Cube(At(center + way * (t * 22 - 8) + new Vector2(way.Y, way.X) * ((i - 0.5f) * 7), 3 + t * 6),
                        new Vector3(MathF.Abs(way.X) * 5 + 0.7f, 0.7f, MathF.Abs(way.Y) * 5 + 0.7f), Cold, MathF.Sin(t * MathF.PI) * 0.8f);
                }
                break;
            }
            default:
                if (PitNear(center, 0)) { Flat(world.Floors[0], center, turn, Ground); return; }
                Flat(world.Floors[KindOfFloor(roll, OnPath(center, 0.08f))], center, turn, Ground);
                if (_quality.Details == 0 || bare) return;
                float grown = Chance(tx, ty, 5);
                Vector2 spot = center + new Vector2(Chance(tx, ty, 6) - 0.5f, Chance(tx, ty, 7) - 0.5f) * 11;
                if (grown > 0.95f) _stage.Add(world.Props[(int)(Chance(tx, ty, 8) * 4)], At(spot), turn, time + roll * 7, Look.Plain);
                // Plants gather in patches and leave the trails free.
                else if (grown < _theme.Tufts * (0.8f + 0.5f * Waves(center * 0.02f)) && !OnPath(spot, 0.06f))
                {
                    Tuft(world.Tufts[roll < 0.25f ? 1 : 0], spot, turn, 0.8f + roll * 0.5f, focus, time);
                    if (_quality.Details > 1 && roll > 0.4f) Tuft(world.Tufts[0], spot + new Vector2(roll * 9 - 6, 4 - roll * 7), turn + 1, 0.6f + roll * 0.4f, focus, time);
                }
                return;
        }
        // A border where this ground meets the common one.
        if (sim.Map[tx, ty + 1] == Tile.Floor) Flat(world.Edge, center, 0, Still);
        if (sim.Map[tx + 1, ty] == Tile.Floor) Flat(world.Edge, center, MathF.PI / 2, Still);
        if (sim.Map[tx, ty - 1] == Tile.Floor) Flat(world.Edge, center, MathF.PI, Still);
        if (sim.Map[tx - 1, ty] == Tile.Floor) Flat(world.Edge, center, -MathF.PI / 2, Still);
    }

    /// <summary>The common ground, three kinds with something on them, and two rare ones.</summary>
    private static int KindOfFloor(float roll, bool path) => path || roll < 0.62f ? 0 : roll < 0.76f ? 1 : roll < 0.87f ? 2 : roll < 0.95f ? 3 : roll < 0.985f ? 4 : 5;

    /// <summary>A plant that leans with the gusts crossing the map, and away from the hero.</summary>
    private void Tuft(Model3D plant, Vector2 at, float turn, float size, Vector2 focus, float time)
    {
        time = AnimationClock.Hold(time, AnimationStep);
        float gust = MathF.Sin(at.X * 0.045f + at.Y * 0.02f - time * 2.4f) + 0.5f * MathF.Sin(at.X * 0.02f - at.Y * 0.05f - time * 1.3f);
        Vector2 lean = new Vector2(1, 0.35f) * (_gale * (0.14f + 0.22f * gust)), off = at - focus;
        float near = off.Length();
        if (near < 13) lean += off / MathF.Max(1, near) * (1 - near / 13) * 1.1f;
        (float sin, float cos) = MathF.SinCos(turn);
        var m = new Matrix4x4(cos * size, 0, -sin * size, 0, lean.X * size, size, lean.Y * size, 0, sin * size, 0, cos * size, 0, at.X, 0, at.Y, 1);
        plant.Meshes[0]!.Add(m, Plant.TintBits, Plant.Bits);
    }

    private void DrawWall(Simulation sim, WorldModels world, int tx, int ty, Vector2 center, Vector2 focus, float time)
    {
        WallPlan plan = PlanOf(sim.Map, tx, ty);
        if (!plan.Shown) return;
        Vector2 off = center - focus;
        float opacity = _stage.Chasing ? ChaseOpacity(center, focus) : plan.Tall && off.Y is > 0 and < 62 && MathF.Abs(off.X) < 26 ? _content.Graphics.TreeFade : 1;
        Flat(world.Floors[0], center, 0, Ground);
        if (opacity <= 0) return;
        DrawWallBody(world.Walls, plan, center, opacity, time + plan.Roll * 30);
    }

    private void DrawWallBody(Model3D[] models, in WallPlan plan, Vector2 center, float opacity, float time) =>
        _stage.Add(models[plan.Variant], At(center), plan.Yaw, time, new Look(Color.White, 0, 0, opacity, Surface.Plain));

    /// <summary>What stands on a tile of wall. On the map it is worked out only once: it never changes, and from afar there are a thousand of them.</summary>
    private readonly record struct WallPlan(byte Variant, bool Shown, bool Tall, float Yaw, float Roll);

    private WallPlan PlanWall(Map map, int tx, int ty)
    {
        // Beyond the station and the temple there is only the sky; the fields go on as a forest.
        bool outside = Outside(tx, ty);
        if (outside && _theme.Air != "day") return default;
        if (_theme.Air == "space" && Buried(map, tx, ty)) return default;
        float roll = Chance(tx, ty, 1);
        bool open = map[tx, ty - 1] != Tile.Cable || map[tx, ty - 2] != Tile.Cable;
        // Tall landmarks stand where little is hidden behind them.
        bool tall = roll < (outside ? 0.45f : open ? 0.07f : 0.24f);
        float region = Waves(Map.Center(tx, ty) * 0.021f), pick = Chance(tx, ty, 4);
        // One kind rules each region, with the others in between.
        int variant = tall ? LowWalls + (int)(Chance(tx, ty, 3) * 3) : pick < 0.6f ? region < -0.7f ? 0 : region < 0.1f ? 2 : region < 0.9f ? 1 : 3 : (int)((pick - 0.6f) * 10) % LowWalls;
        bool across = map[tx - 1, ty] != Tile.Cable && map[tx + 1, ty] != Tile.Cable;
        return new WallPlan((byte)variant, true, tall, tall ? 0 : (across ? MathF.PI / 2 : 0) + (Chance(tx, ty, 2) < 0.5f ? MathF.PI : 0), roll);
    }

    private static bool Outside(int tx, int ty) => tx < 0 || ty < 0 || tx >= Map.Size || ty >= Map.Size;

    private WallPlan PlanOf(Map map, int tx, int ty)
    {
        Survey(map);
        return Outside(tx, ty) ? PlanWall(map, tx, ty) : _wallPlans[ty * Map.Size + tx];
    }

    // ---- The third person, that sees far --------------------------------------------------------------------------

    private const int Block = 4, Blocks = Map.Size / Block;
    private Map? _surveyed;
    private readonly WallPlan[] _wallPlans = new WallPlan[Map.Size * Map.Size];
    private readonly bool[] _plainBlocks = new bool[Blocks * Blocks]; // nothing but common ground and what stands on it
    private readonly List<Vector2> _pits = [];

    /// <summary>What never changes in a map, once.</summary>
    private void Survey(Map map)
    {
        if (_surveyed == map) return;
        _surveyed = map;
        Array.Fill(_plainBlocks, true);
        for (int y = 0; y < Map.Size; y++)
            for (int x = 0; x < Map.Size; x++)
            {
                bool wall = map[x, y] == Tile.Cable;
                WallPlan plan = _wallPlans[y * Map.Size + x] = wall ? PlanWall(map, x, y) : default;
                if (wall ? !plan.Shown : map[x, y] != Tile.Floor) _plainBlocks[y / Block * Blocks + x / Block] = false;
            }
    }

    private void FindPits(Simulation sim)
    {
        _pits.Clear();
        foreach (Structure s in sim.Map.Structures) if (s.Kind == StructureKind.Portal) _pits.Add(s.Position);
    }

    /// <summary>The level of "Distância de visão" in use, which comes with the quality unless it was chosen apart. Only a run played from behind the hero has one; the scenes of any other are as near as ever.</summary>
    private ViewLevel Sight => _content.View.Levels[UsesChase(HeldWide) ? Math.Clamp(_quality.Sight, 1, _content.View.Levels.Length) - 1 : 0];

    /// <summary>The ground and the walls around the hero, simpler the further they are (view.json).</summary>
    private void DrawFar(Simulation sim, WorldModels world, Vector2 focus, float time)
    {
        ViewLevel view = Sight;
        Survey(sim.Map);
        ViewRules rules = _content.View;
        float reach = view.Sight > 0 ? view.Sight + 12 : float.MaxValue, corner = Block * Map.TileSize * 0.71f;
        (int left, int back) = (-view.Rows, -view.Rows);
        (int right, int front) = (Map.Size - 1 + view.Rows, Map.Size - 1 + view.Rows);
        if (view.Sight > 0)
        {
            (int x0, int y0) = Map.TileOf(focus - new Vector2(reach));
            (int x1, int y1) = Map.TileOf(focus + new Vector2(reach));
            (left, back, right, front) = view.Rows == 0 ? (x0, y0, x1, y1) : (Math.Max(left, x0), Math.Max(back, y0), Math.Min(right, x1), Math.Min(front, y1));
        }
        for (int by = back >> 2; by <= front >> 2; by++)
            for (int bx = left >> 2; bx <= right >> 2; bx++)
            {
                Vector2 middle = new Vector2(bx + 0.5f, by + 0.5f) * (Block * Map.TileSize);
                float away = Vector2.Distance(middle, focus);
                if (away - corner > reach || !ChaseSees(middle, corner + 14)) continue;
                bool whole = view.Ground > 0 && away - corner > view.Ground && (uint)bx < Blocks && (uint)by < Blocks && _plainBlocks[by * Blocks + bx] && !PitNear(middle, corner);
                if (whole) Flat(world.Floors[0], middle, 0, Ground, Block);
                for (int y = Math.Max(back, by * Block); y <= Math.Min(front, by * Block + Block - 1); y++)
                    for (int x = Math.Max(left, bx * Block); x <= Math.Min(right, bx * Block + Block - 1); x++)
                    {
                        Vector2 center = Map.Center(x, y);
                        float far = Vector2.Distance(center, focus);
                        bool wall = sim.Map[x, y] == Tile.Cable;
                        // Behind the fog of the edge there is nothing to see.
                        if (far > rules.RimFar && Outside(x, y) && MathF.Max(MathF.Max(-center.X, center.X - Map.Pixels), MathF.Max(-center.Y, center.Y - Map.Pixels)) > RimOutside + Map.TileSize) continue;
                        if (whole && !wall || far >= reach || !ChaseSees(center, 14)) continue;
                        if (wall) DrawFarWall(world, PlanOf(sim.Map, x, y), center, focus, far, view, !whole, time);
                        else DrawTile(sim, world, x, y, focus, time, bare: view.Ground > 0 && far > view.Ground);
                    }
            }
    }

    /// <summary>The forest goes on for a while beyond the edge and ends in fog; where there is only sky beyond it, the fog closes at the edge itself.</summary>
    private float RimOutside => _theme.Air == "day" ? _content.View.RimOutside : 0;

    private bool PitNear(Vector2 place, float room)
    {
        float reach = 24 * _content.Graphics.PortalSize + 8 + room;
        foreach (Vector2 pit in _pits) if (Vector2.DistanceSquared(pit, place) < reach * reach) return true;
        return false;
    }

    /// <summary>The model for this distance. Around each limit the next one appears bit by bit before the last goes away, so that nothing jumps.</summary>
    private void DrawFarWall(WorldModels world, in WallPlan plan, Vector2 center, Vector2 focus, float far, ViewLevel view, bool floor, float time)
    {
        if (!plan.Shown) return;
        // The camera is behind the hero, so only what is near can be in its way.
        float opacity = far < 230 ? ChaseOpacity(center, focus) : 1;
        if (floor) Flat(world.Floors[0], center, 0, Ground);
        if (opacity <= 0) return;
        if (view.Full <= 0) { DrawWallBody(world.Walls, plan, center, opacity, time + plan.Roll * 30); return; }
        float half = MathF.Max(0.01f, _content.View.Swap / 2);
        if (far < view.Full + half) DrawWallBody(world.Walls, plan, center, opacity * Math.Clamp((view.Full + half - far) / half, 0, 1), time + plan.Roll * 30);
        if (far > view.Full - half && far < view.Simple + half) DrawWallBody(world.SimpleWalls, plan, center, opacity * Math.Clamp(MathF.Min(far - view.Full + half, view.Simple + half - far) / half, 0, 1), 0);
        if (far <= view.Simple - half) return;
        // The picture always faces the camera.
        Vector2 way = new Vector2(_stage.Eye.X, _stage.Eye.Z) - center;
        _stage.Add(world.WallPictures[plan.Variant], At(center), MathF.Atan2(way.X, way.Y), 0, new Look(Color.White, 0, 0, Math.Clamp((far - view.Simple + half) / half, 0, 1), Surface.Picture));
    }

    /// <summary>Few lamps can burn at once, so in third person the far ones leave them to the near.</summary>
    private bool LampNear(Vector2 place) => !_stage.Chasing || Vector2.Distance(place, _looks[_sim!.Local].Shown) <= _content.View.Lights;

    /// <summary>Wall on every side: nobody ever gets near.</summary>
    private static bool Buried(Map map, int x, int y)
    {
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
                if (map[x + i, y + j] != Tile.Cable) return false;
        return true;
    }

    private static void Flat(Model3D tile, Vector2 center, float yaw, in Look look, float size = 1)
    {
        Matrix4x4 m = Matrix4x4.CreateScale(size, 1, size) * Matrix4x4.CreateRotationY(yaw);
        m.Translation = At(center);
        tile.Meshes[0]!.Add(m, look.TintBits, look.Bits);
    }

    // ---- The air -------------------------------------------------------------------------------------------------

    private static Color Shade(string hex)
    {
        (float r, float g, float b) = ThemeDef.Color(hex);
        return new Color((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), (byte)255);
    }

    /// <summary>A place that follows the camera in a box, so that what floats in it never pops.</summary>
    private static float Wrap(float at, float middle, float box) => middle + ((at - middle) % box + box) % box - box / 2;

    /// <summary>How many of these are left of the scenery that only decorates.</summary>
    private int Fewer(int all) => (int)MathF.Ceiling(all * _content.Graphics.AirAmount);

    /// <summary>How solid something in the air is: light everywhere, and gone right in front of the camera behind the hero, where it would fill the picture.</summary>
    private float Airy(Vector3 at) => _content.Graphics.AirOpacity * (_stage.Chasing ? Math.Clamp((Vector3.Distance(at, _stage.Eye) - 60) / 60, 0, 1) : 1);

    /// <summary>Dust of light, what the wind carries, and birds. All of it passes behind the hero and the enemies (<see cref="Surface.Air"/>).</summary>
    private void DrawAir(WorldModels world, Vector2 focus, float time, bool birds = true)
    {
        if (_quality.Details < 1) return;
        float box = _view.Wide || _stage.Chasing ? 380 : 260, small = _content.Graphics.AirSize;
        for (int i = 0; birds && i < (_content.Graphics.AirAmount > 0 ? 3 : 0); i++)
        {
            // High up, crossing now and then. From above only their shadows are seen, which Igor liked; from behind the hero, they are also faint in the sky.
            float way = 0.6f + i * 2.1f, far = time * (26 + i * 5) * (_theme.Air == "space" ? 0.4f : 1) + i * 230;
            var at = new Vector2(Wrap(MathF.Sin(way) * far + i * 170, focus.X, 760), Wrap(MathF.Cos(way) * far + i * 90, focus.Y, 760));
            Vector3 high = At(at, 58 + i * 9);
            _stage.Add(world.Flyer, high, way, time + i * 0.7f, new Look(Color.White, 0, 0, _stage.Chasing ? Airy(high) : 0, Surface.Flyer), 1.2f);
        }
        if (_quality.Details < 2) return;
        _stage.InAir = true;
        Color color = Shade(_theme.Motes);
        for (int i = 0; i < Fewer(26); i++)
        {
            float x = Chance(i, 1, 9) * box + time * (3 + i % 5), z = Chance(i, 2, 9) * box + MathF.Sin(time * 0.5f + i) * 8, life = (Chance(i, 3, 9) + time * 0.06f) % 1;
            var at = new Vector3(Wrap(x, focus.X, box), 4 + life * 46, Wrap(z, focus.Y, box));
            _stage.Cube(at, new Vector3(1), color, MathF.Sin(life * MathF.PI) * Airy(at), time + i, time);
        }
        int scraps = Fewer(_theme.Air == "space" ? 9 : 16);
        for (int i = 0; i < scraps; i++)
        {
            float seed = Chance(i, 4, 9), life = (Chance(i, 5, 9) + time * (0.05f + seed * 0.04f)) % 1, there = MathF.Min(1, MathF.Sin(life * MathF.PI) * 4);
            Vector3 at;
            float size = 1;
            switch (_theme.Air)
            {
                case "day": // petals on the wind
                    at = new(Wrap(seed * box + time * (26 + i % 4 * 6), focus.X, box), 6 + (1 - life) * 34 + MathF.Sin(time * 2 + i) * 3, Wrap(Chance(i, 6, 9) * box + time * 9 + MathF.Sin(time + i) * 10, focus.Y, box));
                    break;
                case "dusk": // pages of light rising
                    at = new(Wrap(seed * box, focus.X, box), 2 + life * 60, Wrap(Chance(i, 6, 9) * box, focus.Y, box));
                    break;
                default: // hull that never came down
                    at = new(Wrap(seed * box + time * 2, focus.X, box), 26 + seed * 34 + MathF.Sin(time * 0.4f + i) * 4, Wrap(Chance(i, 6, 9) * box + time, focus.Y, box));
                    size = 0.5f + seed * 0.8f;
                    there = 1;
                    break;
            }
            Matrix4x4 m = Matrix4x4.CreateScale(size * small) * Rotation.YawPitchRoll(time * (0.3f + seed) + i, _theme.Air == "dusk" ? 0 : time * (0.4f + seed), 0) * Matrix4x4.CreateTranslation(at);
            world.Scrap.Meshes[0]!.Add(m, Still.TintBits, new Look(Color.White, 0, 0, there * Airy(at), Surface.Air).Bits);
        }
        if (_gale > 0.5f) DrawWind(focus, time, box);
        _stage.InAir = false;
    }

    private void DrawWind(Vector2 focus, float time, float box)
    {
        // The wind itself, drawn as long thin curls.
        for (int i = 0; i < Fewer(3); i++)
        {
            float life = (time * 0.22f + i / 3f) % 1, turn = MathF.Floor(time * 0.22f + i / 3f);
            // Each curl belongs to a place of the map, near the hero when it begins.
            var from = new Vector2(Wrap(Chance(i, (int)turn, 11) * box, focus.X - 40, box), Wrap(Chance(i, (int)turn, 12) * box, focus.Y, box));
            Vector3 last = Curl(0);
            for (int k = 1; k <= 8; k++)
            {
                Vector3 next = Curl(k);
                _stage.Rod(last, next, 0.7f, Color.White, 1.1f * Airy(next) * MathF.Sin(k / 9f * MathF.PI) * MathF.Sin(life * MathF.PI));
                last = next;
            }
            Vector3 Curl(int k)
            {
                float s = life * 150 + k * 9;
                return new Vector3(from.X + s, 13 + i * 6 + MathF.Sin(s * 0.05f + i) * 4, from.Y + s * 0.3f + MathF.Sin(s * 0.04f + i * 2) * 8);
            }
        }
    }

    /// <summary>Great shapes around the map. They stay where they are: walking changes the view of them only a little, as with anything far.</summary>
    private void DrawHorizon(WorldModels world)
    {
        const float middle = Map.Pixels / 2, away = 1050;
        for (int i = 0; i < 6; i++)
        {
            float a = i * MathF.Tau / 6 + 0.35f * MathF.Sin(i * 5) + MathF.PI + 0.3f;
            var way = new Vector2(MathF.Sin(a), MathF.Cos(a));
            bool adrift = _theme.Air == "space";
            _stage.Add(world.Far[i % 3], At(new Vector2(middle) + way * away, adrift ? 70 + i % 2 * 50 : -6), a + MathF.PI, 0, new Look(Color.White, 0, 0, 1, Surface.Distant), adrift ? 0.9f : 1.15f + i % 2 * 0.25f);
        }
    }

    // ---- Those who live here -------------------------------------------------------------------------------------

    private struct Animal { public Vector2 At; public float Yaw, Run, Wait; public bool Alive; }
    private readonly Animal[] _animals = new Animal[5];
    private Dictionary<string, Model3D> _people = null!;

    /// <summary>Small animals graze until someone comes near, and then run.</summary>
    private void DrawLife(Simulation sim, Vector2 focus, float time)
    {
        if (_quality.Details < 1) return;
        Model3D body = _worlds[sim.MapIndex].Critter;
        for (int i = 0; i < Fewer(_animals.Length); i++)
        {
            ref Animal a = ref _animals[i];
            if (!a.Alive || Vector2.Distance(a.At, focus) > 300)
            {
                if (!FirstView) continue; // they live around the first view of a split screen
                float round = _particles.Random(0, MathF.Tau);
                a = new Animal { At = focus + new Vector2(MathF.Sin(round), MathF.Cos(round)) * _particles.Random(a.Alive ? 200 : 60, 280), Yaw = round, Alive = true };
                if (sim.Map.Solid(a.At)) { a.Alive = false; continue; }
            }
            Vector2 off = a.At - focus;
            if (_stepTime > 0 && FirstView)
            {
                if (off.Length() < 52 && a.Run <= 0) (a.Run, a.Yaw) = (_particles.Random(0.8f, 1.4f), MathF.Atan2(off.X, off.Y) + _particles.Random(-0.6f, 0.6f));
                else if (a.Run <= 0 && (a.Wait -= _stepTime) < 0) (a.Wait, a.Run, a.Yaw) = (_particles.Random(1, 5), 0.35f, _particles.Random(0, MathF.Tau));
                if (a.Run > 0)
                {
                    a.Run -= _stepTime;
                    Vector2 next = sim.Map.Move(a.At, new Vector2(MathF.Sin(a.Yaw), MathF.Cos(a.Yaw)) * (off.Length() < 70 ? 92 : 34) * _stepTime, 4);
                    if (next == a.At) a.Yaw += 1.4f;
                    a.At = next;
                }
            }
            if (!Seen(a.At)) continue;
            Matrix4x4 world = Matrix4x4.CreateRotationY(a.Yaw) * Matrix4x4.CreateTranslation(At(a.At, _afloat * 6));
            _stage.Add(body, world, [new Play(body.Clip(a.Run > 0 ? "move" : "idle"), AnimationClock.Hold(time + i, AnimationStep), 1)], new Look(Color.White, 0, 0, 1, Surface.Air));
        }
    }

    /// <summary>Someone who lives on the map: turns to whoever comes near, says hello, and thanks after the deal.</summary>
    private void DrawPerson(Simulation sim, Structure s, float time)
    {
        bool shady = s.Kind == StructureKind.Seller;
        NpcDef? who = shady ? null : sim.Residents[s.Variant % sim.Residents.Length];
        Model3D body = who is null ? _seller : _people[who.Id];
        Vector2 off = _looks[sim.Local].Shown - s.Position;
        float near = off.Length(), turn = MathF.Atan2(off.X, off.Y);
        // Never the back to the camera above.
        if (!_stage.Chasing) turn = Math.Clamp(turn, -1.1f, 1.1f);
        float care = Ease(Math.Clamp((110 - near) / 60, 0, 1));
        _stage.Add(body, At(s.Position), turn * care, time + s.Position.X, Look.Plain);
        if (!s.Used)
        {
            Color color = StructureColor(s.Kind);
            _stage.Ring(At(s.Position, 0.8f), 17, color, 1.2f, time * 0.5f, 0.8f);
            if (LampNear(s.Position)) _stage.Lamp(At(s.Position, 24) + new Vector3(0, 0, 10), 60, color, 0.4f);
            // A mark that can be seen over the walls.
            float high = body.Height + 9 + MathF.Sin(time * 3) * 1.5f;
            _stage.Cube(At(s.Position, high + 3), new Vector3(2, 5, 2), color, 1, time * 2);
            _stage.Cube(At(s.Position, high - 2.4f), new Vector3(2, 2, 2), color, 1, time * 2);
        }
        float seen = Math.Clamp((64 - near) / 10, 0, 1);
        if (seen <= 0 || sim.WorldPaused) return;
        string words = who is null ? _content.Text(s.Used ? "sellerThanks" : "sellerHello") : s.Used ? who.Thanks : who.Hello;
        Balloon(words, Screen(s.Position, body.Height + (s.Used ? 5 : 19)), seen);
    }

    private static readonly Color Paper = new(250, 246, 232, 255), Ink = new(24, 26, 44, 255);

    /// <summary>What somebody says, as in a comic: a small white balloon in small letters, whose tail points at the head and that follows it (asked for by Igor, decision 91).</summary>
    private void Balloon(string words, Vector2 tip, float seen)
    {
        FitSmall();
        const int tail = 4, room = 3;
        List<string> lines = SmallWrap(words, _content.Graphics.BalloonWidth);
        float wide = lines.Max(SmallWidth) + room * 2 + 1, tall = lines.Count * SmallLine + room * 2 - 2, pixel = 1f / _view.Scale;
        float x = Snap(Math.Clamp(tip.X - wide / 2, 2, MathF.Max(2, _view.Width - wide - 2))), y = Snap(tip.Y - tail - tall);
        if (tip.X < 0 || tip.X > _view.Width || y < 40) return; // under the figures of the run
        wide = Snap(wide);
        tall = Snap(tall);
        Color paper = Paper with { A = (byte)(235 * seen) }, ink = Ink with { A = (byte)(255 * seen) };
        // Round corners made of steps, then the paper inside, then the tail.
        Raylib.DrawRectangleRec(new Rectangle(x + 2, y, wide - 4, 0.75f), ink);
        Raylib.DrawRectangleRec(new Rectangle(x + 2, y + tall - 0.75f, wide - 4, 0.75f), ink);
        Raylib.DrawRectangleRec(new Rectangle(x, y + 2, 0.75f, tall - 4), ink);
        Raylib.DrawRectangleRec(new Rectangle(x + wide - 0.75f, y + 2, 0.75f, tall - 4), ink);
        foreach ((float cx, float cy) in ((float, float)[])[(x + 0.75f, y + 0.75f), (x + wide - 2, y + 0.75f), (x + 0.75f, y + tall - 2), (x + wide - 2, y + tall - 2)])
            Raylib.DrawRectangleRec(new Rectangle(cx, cy, 1.25f, 1.25f), ink);
        Raylib.DrawRectangleRec(new Rectangle(x + 2, y + 0.75f, wide - 4, tall - 1.5f), paper);
        Raylib.DrawRectangleRec(new Rectangle(x + 0.75f, y + 2, 1.25f, tall - 4), paper);
        Raylib.DrawRectangleRec(new Rectangle(x + wide - 2, y + 2, 1.25f, tall - 4), paper);
        float middle = Math.Clamp(tip.X, x + 7, x + wide - 7);
        for (float d = 0; d < tail; d += pixel)
        {
            float half = 2.5f * (1 - d / tail), at = Snap(middle + (tip.X - middle) * d / tail);
            Raylib.DrawRectangleRec(new Rectangle(at - half - 0.75f, y + tall - 0.75f + d, half * 2 + 1.5f, pixel), ink);
            Raylib.DrawRectangleRec(new Rectangle(at - half, y + tall - 0.75f + d, half * 2, pixel), paper);
        }
        for (int i = 0; i < lines.Count; i++) _smallFont.Draw(lines[i], x + (wide - SmallWidth(lines[i])) / 2, y + room - 0.5f + i * SmallLine, ink, flat: true);

        float Snap(float v) => MathF.Round(v * _view.Scale) / _view.Scale;
    }

    // ---- Weather -------------------------------------------------------------------------------------------------

    private float _afloat; // how much everything floats
    private float _gale;   // the wind now

    /// <summary>Light, rain and wind of what is happening on the map.</summary>
    private void DrawEvent(Simulation sim, Vector2 focus, float ahead, float time)
    {
        (_afloat, _gale) = (0, _theme.Wind);
        if (sim.Event is not { } e) return;
        float age = sim.EventAge + ahead, k = Ease(Math.Clamp(MathF.Min(age, e.Seconds - age) / 1.6f, 0, 1));
        Vector3 mood = e.Look switch
        {
            "storm" => new(0.74f, 0.8f, 0.92f), "stars" => new(0.72f, 0.76f, 1.02f), "judgement" => new(1.02f, 0.8f, 0.7f),
            "gods" => new(1, 0.96f, 1.12f), "debris" => new(1, 0.8f, 0.74f), _ => new(0.8f, 0.88f, 1.14f),
        };
        _stage.Mood = Vector3.Lerp(Vector3.One, mood, k);
        if (e.Look == "gravity") _afloat = k;
        if (e.Look != "storm") return;
        _gale += 1.4f * k;
        // Lightning far away.
        float roll = Chance((int)(age * 9), 3, 21);
        if (!_profile.NoShake && roll > 0.94f) _stage.Flash = 0.14f * k;
        if (_quality.Details < 1) return;
        float box = _view.Wide || _stage.Chasing ? 340 : 240;
        int drops = Fewer(_quality.Details > 1 ? 110 : 50);
        _stage.InAir = true;
        for (int i = 0; i < drops; i++)
        {
            float fall = (Chance(i, 1, 22) + time * 2.1f) % 1, turn = MathF.Floor(Chance(i, 1, 22) + time * 2.1f);
            var at = new Vector3(Wrap(Chance(i, (int)turn, 23) * box, focus.X, box) + (1 - fall) * -24, (1 - fall) * 100, Wrap(Chance(i, (int)turn, 24) * box, focus.Y, box));
            if (_stage.Chasing && Vector3.Distance(at, _stage.Eye) < 60) continue; // would cover the picture
            _stage.Rod(at, at + new Vector3(-2.4f, 10, 0), 0.6f, Cold, 1.2f * Airy(at) * k);
        }
        _stage.InAir = false;
    }

    /// <summary>What an event drops: a warning on the ground, then a strike or a gift, each map in its own way.</summary>
    private void DrawWeatherStrike(Simulation sim, in Zone strike, float ahead, float time)
    {
        float life = MathF.Max(0, strike.Life - ahead), left = Math.Clamp(life / (sim.Event?.Delay ?? 1.2f), 0, 1), radius = strike.Radius;
        Vector2 place = strike.Position;
        Vector3 foot = At(place, 1);
        bool gift = strike.Gifts > 0;
        Color color = gift ? Ui.Gold : Danger;
        string look = sim.Event?.Look ?? (gift ? "stars" : "storm");
        _stage.Ring(At(place, 0.8f), radius * (gift ? 0.6f : 1), color, gift ? 1.2f : 2, time);
        if (!gift) _stage.Disc(At(place, 0.5f), radius * (1 - left), Danger, 0.4f);
        switch (look)
        {
            case "storm":
                for (int i = 0; i < 3; i++) _stage.Cube(foot + new Vector3(MathF.Sin(time * 9 + i * 2) * radius * left, (1 - left) * 14, MathF.Cos(time * 9 + i * 2) * radius * left), new Vector3(1.4f), Spark);
                if (life > 0.12f) break;
                Vector3 last = foot;
                for (int i = 1; i <= 9; i++)
                {
                    Vector3 next = foot + new Vector3(MathF.Sin(i * 2.7f + place.X) * 7, i * 19, MathF.Cos(i * 1.9f + place.Y) * 5);
                    _stage.Rod(last, next, 3.2f, Spark);
                    if (i % 3 == 0) _stage.Rod(next, next + new Vector3(MathF.Sin(i) * 15, -13, 4), 1.6f, Cold);
                    last = next;
                }
                _stage.Lamp(foot + new Vector3(0, 16, 0), 150, Spark, 1.6f);
                if (!_profile.NoShake) _stage.Flash = MathF.Max(_stage.Flash, 0.12f);
                break;
            case "stars":
            {
                Vector3 at = foot + new Vector3(-left * 110, 4 + left * 180, -left * 60);
                Matrix4x4 m = Rotation.YawPitchRoll(time * 5, time * 3, 0);
                foreach (float a in new[] { 0, MathF.PI / 4 }) _stage.Cube(at, new Vector3(6), Spark, 1, time * 4 + a, a);
                _stage.Rod(at, at + new Vector3(-26, 42, -14), 2.4f, Ui.Gold, 0.7f);
                _stage.Rod(at, at + new Vector3(-46, 75, -25), 1.2f, Color.White, 0.5f);
                _stage.Lamp(at, 90, Ui.Gold, 0.9f);
                if (_stepTime > 0) _particles.Add(at, new Vector3(_particles.Random(-9, 9), 6, _particles.Random(-9, 9)), Ui.Gold, 1.8f, 0.6f, 20);
                break;
            }
            case "judgement":
            {
                // A thread of light from above that opens into a column.
                float open = life > 0.1f ? 0.05f + 0.05f * (1 - left) : 1 - life / 0.1f * 0.5f;
                Color light = open > 0.3f ? Color.White : Ui.Gold;
                _stage.Rod(foot, foot + new Vector3(0, 220, 0), radius * 0.8f * open, new Color(255, 150, 70, 255), 0.45f);
                _stage.Rod(foot, foot + new Vector3(0, 220, 0), radius * 0.36f * open + 0.8f, light, 0.8f);
                for (int i = 0; i < 4; i++) _stage.Cube(At(place, 0.9f) + new Vector3(MathF.Sin(i * MathF.PI / 2 + time), 0, MathF.Cos(i * MathF.PI / 2 + time)) * radius * 0.7f, new Vector3(5, 0.6f, 1.6f), Ui.Gold, 1, i * MathF.PI / 2 + time);
                _stage.Lamp(foot + new Vector3(0, 20, 0), 110, Ui.Gold, 0.5f + open);
                break;
            }
            case "debris":
            {
                Vector3 at = foot + new Vector3(left * 70, 3 + left * 190, -left * 40);
                Model3D scrap = _worlds[sim.MapIndex].Scrap;
                for (int i = 0; i < 3; i++)
                    _stage.Add(scrap, Matrix4x4.CreateScale(2.4f - i * 0.6f) * Rotation.YawPitchRoll(time * 3 + i, time * 4, i) * Matrix4x4.CreateTranslation(at + new Vector3(i * 7 - 7, i * 9, i * 5 - 5)), [], Look.Plain);
                _stage.Rod(at, at + new Vector3(16, 44, -9), 4, Fire, 0.6f);
                _stage.Lamp(at, 90, Fire, 1);
                if (_stepTime > 0) _particles.Add(at + new Vector3(3, 8, -2), new Vector3(_particles.Random(-12, 12), 26, _particles.Random(-12, 12)), Fire, 3, 0.5f, 0);
                break;
            }
            default:
            {
                // Something good comes down slowly, inside a column of light.
                float high = 6 + left * left * 90;
                Color light = look == "gods" ? new Color(110, 240, 240, 255) : Cold;
                _stage.Rod(foot, foot + new Vector3(0, 190, 0), 11, light, 0.18f);
                for (int i = 0; i < 3; i++) _stage.Ring(foot + new Vector3(0, (time * 30 + i * 22) % 66, 0), 9, light, 0.9f, time, 0.6f);
                _stage.Add(_zip, At(place, high), time * 1.4f, time, new Look(light, 0, 0.5f), 0.9f);
                _stage.Lamp(foot + new Vector3(0, 20, 0), 80, light, 0.7f);
                break;
            }
        }
    }

    // ---- The view behind the menus -------------------------------------------------------------------------------

    private const float VistaEye = 72, VistaFar = 420;
    /// <summary>Where bodies shown inside menus stand, in front of everything else.</summary>
    private const float ShowDepth = 60;

    /// <summary>The menus look over the newest world the player has opened.</summary>
    private int MenuMap
    {
        get
        {
            int map = _content.Maps.Length - 1;
            while (map > 0 && !_profile.MapReached(_content, map)) map--;
            return map;
        }
    }

    /// <summary>A wide view of a world, from the foreground to the horizon.</summary>
    /// <param name="low">Seen from the ground, so that who stands in front rises over the horizon.</param>
    /// <param name="bare">Without its floor, where something else fills the view.</param>
    private void DrawVista(int map, bool low = false, bool bare = false)
    {
        _theme = _content.Themes.First(t => t.Id == _content.Maps[map].Id);
        float time = (float)_now, sway = MathF.Sin(time * 0.16f) * 3;
        (_afloat, _gale, _stage.Time) = (0, _theme.Wind, time);
        bool wide = _view.Wide;
        const float k = MathF.PI / 180, distance = 500;
        float fov = wide ? 40 : 48, pitch = low ? wide ? -7 : -3 : wide ? 7.9f : 13.2f, eye = low ? 16 : VistaEye, aspect = (float)_view.Width / _view.Height, tan = MathF.Tan(fov * k / 2);
        var focus = new Vector3(0, eye - distance * MathF.Sin(pitch * k), VistaFar - distance * MathF.Cos(pitch * k));
        _stage.Camera(focus, 2 * distance * tan * aspect, pitch, sway, fov);
        _stage.FogSpan = new(430, 1150);
        WorldModels world = _worlds[map];
        bool fields = _theme.Air == "day", temple = _theme.Air == "dusk";

        // The ground, in tiles of two; the station ends where space begins.
        int end = fields ? -22 : temple ? -16 : -5;
        for (int z = 11; z >= end && !bare; z--)
        {
            float half = (VistaFar - z * 32) * tan * aspect * 1.08f + 40;
            for (int x = (int)MathF.Floor(-half / 32); x <= (int)(half / 32); x++)
            {
                if (!fields && !temple && Chance(x, z, 31) < (z + 4 < 0 ? 0.35f : z < 2 && Math.Abs(x) > 5 ? 0.4f : 0)) continue; // torn off
                var center = new Vector2(x * 32 + 16, z * 32 + 16);
                Flat(world.Floors[KindOfFloor(Chance(x, z, 1), OnPath(center, 0.1f))], center, (int)(Chance(x, z, 2) * 4) * MathF.PI / 2, Ground, 2);
            }
        }

        float stand = (VistaFar + 130) * tan * aspect * (wide ? 0.55f : 0.85f);
        // Plants in the middle distance.
        if (_quality.Details > 0 && _theme.Tufts > 0 && !bare)
            for (int i = 0; i < (fields ? 420 : 90); i++)
            {
                float z = 250 - Chance(i, 1, 32) * 520, half = (VistaFar - z) * tan * aspect + 10;
                var at = new Vector2((Chance(i, 2, 32) * 2 - 1) * half, z);
                if (!fields && !temple && z < -120 || OnPath(at, 0.05f)) continue;
                if (z is > -130 and < 60 && MathF.Abs(at.X) < stand || low && z > 200) continue; // the monsters stand here
                Tuft(world.Tufts[i % 4 == 0 ? 1 : 0], at, i, 1 + Chance(i, 3, 32) * 0.7f, new(9999, 9999), time);
            }

        void Wall(int kind, float x, float z, float yaw = 0, float size = 1) => _stage.Add(world.Walls[kind], new Vector3(x, 0, z), yaw, time + x, Still, size);
        void Far(int kind, float x, float z, float size, float yaw = 0, float y = -8) => _stage.Add(world.Far[kind], new Vector3(x, y, z), yaw, 0, new Look(Color.White, 0, 0, 1, Surface.Distant), size);
        float side = 300 * tan * aspect; // half of what is seen around the middle of the view
        if (fields)
        {
            Far(0, -side * 1.5f, -900, 1.25f, 0.2f);
            Far(0, side * 1.7f, -960, 1.1f, -0.3f);
            Far(1, side * 0.9f, -560, 0.8f, -0.25f);
            Far(2, -side * 0.62f, -470, 0.72f);
            for (int i = 0; i < 34; i++)
            {
                float z = 120 - Chance(i, 1, 33) * 520, at = (VistaFar - z) * tan * aspect, x = (i % 2 * 2 - 1) * at * ((z > -150 ? wide ? 0.98f : 1.2f : 0.6f) + Chance(i, 2, 33) * 0.55f);
                Wall(Chance(i, 3, 33) < 0.6f ? 4 + i % 3 / 2 : i % 4, x, z, Chance(i, 4, 33) * 6, 1.1f + Chance(i, 5, 33) * 0.7f);
            }
            if (wide) Wall(6, side * 0.75f, -20, 0.3f, 1.5f);
            Wall(1, -side * 0.86f, 40, 0.4f, 1.3f);
        }
        else if (temple)
        {
            Far(0, -side * (wide ? 1.15f : 1.7f), -620, 0.9f, 0.2f);
            Far(1, side * 1.05f, -640, 0.8f, -0.2f);
            Far(2, -side * 2.6f, -760, 1.1f, 0.5f);
            for (int i = 0; i < 8; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    float z = 130 - i * 74, at = MathF.Max(60, (VistaFar - z) * tan * aspect * ((wide ? 0.9f : 1.25f) - i * (wide ? 0.05f : 0.1f)));
                    bool fallen = Chance(i, s, 34) < 0.25f;
                    Wall(fallen ? 1 : i % 3 == 2 ? 5 : 4, s * at, z, s < 0 ? 0.25f : -0.25f, 1.5f);
                    if (i % 2 == 0) Wall(i % 4 == 0 ? 3 : 2, s * at * 1.32f, z - 24, s * -0.4f, 1.6f);
                }
        }
        else
        {
            Far(0, side * 0.9f, -640, 1.1f, -0.3f, 60);
            Far(2, -side * 1.5f, -520, 0.7f, 0.5f, 20);
            Far(1, side * 1.35f, -420, 0.55f, 0.2f, -70);
            for (int i = 0; i < 12; i++)
            {
                float z = 120 - i * 24, at = (VistaFar - z) * tan * aspect;
                int s = i % 2 * 2 - 1;
                Wall(i % 3 == 0 ? 4 + i / 3 % 3 : i % 4, s * at * ((wide ? 0.72f : 1.2f - i * 0.04f) + Chance(i, 1, 35) * 0.3f), z, i, 1.3f);
            }
            for (int i = 0; i < 14; i++)
            {
                Matrix4x4 m = Matrix4x4.CreateScale(1 + Chance(i, 2, 36) * 3) * Rotation.YawPitchRoll(time * 0.12f + i, time * 0.09f + i, 0)
                    * Matrix4x4.CreateTranslation((Chance(i, 3, 36) * 2 - 1) * side * 1.6f, 30 + Chance(i, 4, 36) * 150 + MathF.Sin(time * 0.3f + i) * 5, -180 - Chance(i, 5, 36) * 200);
                world.Scrap.Meshes[0]!.Add(m, Still.TintBits, Still.Bits);
            }
        }

        // Someone lives here too.
        NpcDef[] here = [.. _content.Npcs.Where(n => n.Map == _theme.Id)];
        for (int i = 0; i < here.Length; i++) _stage.Add(_people[here[i].Id], new Vector3((i % 2 * 2 - 1) * side * (wide ? 0.62f : 0.95f), 0, (wide ? -60 : -190) - i * 60), (i % 2 * 2 - 1) * -0.5f, time + i, Look.Plain, 1.5f);
        for (int i = 0; i < 4; i++)
        {
            float t = time * 0.09f + i * 1.7f;
            _stage.Add(world.Flyer, new Vector3(MathF.Sin(t) * side, 118 + i * 14 + MathF.Sin(time + i) * 3, -120 + MathF.Cos(t) * 160), t + MathF.PI / 2, time + i * 0.3f, Look.Plain, 1.6f);
        }
        DrawAir(world, new Vector2(0, 60), time, false);
    }
}
