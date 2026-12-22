using SpriteGen;

namespace ModelGen;

// The three worlds: windy fields with old stone markers, a neon acropolis of columns and battlements, and a broken space station.
internal static partial class Models
{
    public static readonly string[] Worlds = ["cabos", "deserto", "nucleo"];
    public static readonly string[] People = ["musgo", "brasa", "pitia", "ajax", "k7", "nara"];
    public const int FloorKinds = 6, LowWalls = 4, TallWalls = 3, Props = 4;

    // ---- Ground ------------------------------------------------------------------------------------------------

    /// <summary>One tile of ground. Kind 0 is the common one; the last two are rare finds.</summary>
    public static Canvas Floor(string world, int variant) => world switch { "cabos" => Meadow(variant), "deserto" => Temple(variant), _ => Deck(variant) };

    private static Canvas Meadow(int variant)
    {
        const int n = 32;
        Canvas c = Sheet.On("grass:meadow", n, n);
        uint[] g = R("meadow"), rock = R("granite");
        switch (variant)
        {
            case 0: break;
            case 1: // daisies
                foreach ((int x, int y) in new[] { (5, 7), (14, 4), (22, 12), (9, 20), (26, 25), (17, 27) })
                {
                    c[x - 1, y] = c[x + 1, y] = c[x, y - 1] = c[x, y + 1] = White;
                    c[x, y] = R("gold")[3];
                    c[x, y + 2] = g[0];
                }
                break;
            case 2: // clover, a shade deeper
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                    if ((i * 7 + j * 11) % 13 == 0 && Math.Abs(i - 16) + Math.Abs(j - 16) < 19) { c[i, j] = g[1]; c[i + 1, j] = g[0]; c[i, j + 1] = g[3]; }
                break;
            case 3: // pebbles
                foreach ((int x, int y, int w) in new[] { (6, 8, 3), (12, 11, 2), (21, 6, 2), (24, 20, 4), (10, 24, 3), (18, 17, 2) })
                { c.Fill(x, y + 1, w + 1, w, g[0]); c.Fill(x, y, w, w, rock[2]); c.Fill(x, y, w, 1, rock[4]); }
                break;
            default: // an old slab, half swallowed by the grass
                for (int x = 4; x < 28; x++) for (int y = 4; y < 28; y++)
                {
                    int edge = Math.Min(Math.Min(x - 4, 27 - x), Math.Min(y - 4, 27 - y));
                    if (edge < 2 && (x * 5 + y * 3) % 7 < 4 - edge) continue;
                    c[x, y] = edge == 0 ? rock[1] : (x * 3 + y * 7) % 17 == 0 ? rock[1] : rock[3];
                }
                c.Fill(8, 15, 7, 1, rock[1]); c.Fill(15, 9, 1, 7, rock[1]);
                if (variant == 5) // still lit
                {
                    uint glow = Sheet.Glow(R("amber")[3]);
                    c.Fill(10, 10, 12, 1, glow); c.Fill(10, 21, 12, 1, glow); c.Fill(10, 10, 1, 12, glow); c.Fill(21, 10, 1, 12, glow); c.Fill(14, 14, 4, 4, Sheet.Glow(R("cyan")[3]));
                }
                break;
        }
        return c;
    }

    private static Canvas Temple(int variant)
    {
        const int n = 32;
        Canvas c = Sheet.On("marble:marble", n, n);
        uint[] m = R("marble"), sand = R("sandstone");
        void Seams(int size)
        {
            for (int i = 0; i < n; i += size)
            {
                c.Fill(i, 0, 1, n, m[1]); c.Fill(0, i, n, 1, m[1]);
                c.Fill(i + 1, 0, 1, n, m[4]); c.Fill(0, i + 1, n, 1, m[4]);
            }
        }
        switch (variant)
        {
            case 0: Seams(16); break;
            case 1: // a cracked slab with light in the crack
                Seams(32);
                for (int i = 0; i < 24; i++) { int y = 6 + (i * 5 % 4) + i * 2 / 3; c[4 + i, y] = m[0]; c[4 + i, y + 1] = i % 5 < 2 ? Sheet.Glow(R("neon")[2]) : m[1]; }
                break;
            case 2: // a chequered floor
                for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) if ((x / 8 + y / 8) % 2 == 0) c[x, y] = sand[(x + y) % 8 == 0 || (x * 3 + y) % 11 == 0 ? 1 : 2];
                break;
            case 3: // grass between the stones
                Seams(16);
                for (int i = 0; i < n; i++) if (i * 7 % 5 < 3) { c[i, 0] = c[0, i] = R("ivy")[2]; c[i, 1] = R("ivy")[3]; c[16 + i % 3 - 1, i] = R("ivy")[i % 2 + 2]; }
                break;
            case 4: // a lit key pattern
            {
                Seams(32);
                uint glow = Sheet.Glow(R("cyan")[2]);
                for (int k = 0; k < 4; k++)
                {
                    int x = k * 8;
                    c.Fill(x, 6, 8, 1, m[1]);
                    c.Fill(x, 15, 1, 1, glow); c.Fill(x, 9, 7, 1, glow); c.Fill(x + 6, 9, 1, 6, glow); c.Fill(x + 3, 14, 4, 1, glow); c.Fill(x + 3, 12, 1, 3, glow); c.Fill(x, 9, 1, 8, glow); c.Fill(x, 17, 8, 1, glow);
                    c.Fill(x, 20, 8, 1, m[1]);
                }
                break;
            }
            default: // a round emblem
                Seams(32);
                for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
                {
                    float d = MathF.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)), a = MathF.Atan2(y - 15.5f, x - 15.5f);
                    if (d < 13) c[x, y] = d > 11.6f ? R("bronze")[3] : d > 9 ? R("royal")[1] : d > 8 ? R("bronze")[2] : MathF.Cos(a * 6) > 0.1f && d > 3 ? Sheet.Glow(R("neon")[3]) : R("royal")[2];
                }
                break;
        }
        return c;
    }

    private static Canvas Deck(int variant)
    {
        const int n = 32;
        var c = new Canvas(n, n);
        uint[] h = R("hull"), d = R("carbon");
        for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) c[x, y] = h[(x * 13 + y * 7) % 29 == 0 ? 1 : 2];
        void Panel(int x, int y, int w, int t, uint[] r)
        {
            c.Fill(x, y, w, t, r[2]);
            c.Fill(x, y, w, 1, r[4]); c.Fill(x, y, 1, t, r[3]); c.Fill(x, y + t - 1, w, 1, r[0]); c.Fill(x + w - 1, y, 1, t, r[1]);
            c[x + 2, y + 2] = c[x + w - 3, y + 2] = c[x + 2, y + t - 3] = c[x + w - 3, y + t - 3] = r[0];
        }
        switch (variant)
        {
            case 0: Panel(0, 0, 32, 32, h); break;
            case 1: Panel(0, 0, 32, 20, h); Panel(0, 20, 18, 12, h); Panel(18, 20, 14, 12, d); break;
            case 2: // an open grate over the machinery
                Panel(0, 0, 32, 32, d);
                for (int y = 5; y < 27; y += 3) { c.Fill(4, y, 24, 2, R("night")[1]); c.Fill(4, y, 24, 1, d[1]); }
                c.Fill(8, 14, 5, 1, Sheet.Glow(R("amber")[1])); c.Fill(18, 20, 6, 1, Sheet.Glow(R("amber")[1]));
                break;
            case 3: // scorched, with a warning stripe
                Panel(0, 0, 32, 32, h);
                for (int x = 2; x < 30; x++) for (int y = 11; y < 20; y++) c[x, y] = (x + y) % 10 < 5 ? R("gold")[3] : d[0];
                for (int i = 0; i < 40; i++) c[(i * 11 + 3) % 28 + 2, (i * 7) % 9 + 11] = h[1];
                break;
            case 4: // glass: the stars below
                Panel(0, 0, 32, 32, d);
                for (int x = 3; x < 29; x++) for (int y = 3; y < 29; y++) c[x, y] = (x + y) % 23 is 3 or 4 ? 0x3C4A8CFFu : 0x18183CFFu;
                foreach ((int x, int y, uint t) in new[] { (7, 9, White), (15, 6, R("ice")[3]), (22, 14, White), (10, 21, R("amber")[3]), (25, 24, White), (18, 25, R("ice")[3]), (13, 14, R("ice")[2]) }) c[x, y] = Sheet.Glow(t);
                c.Fill(15, 3, 2, 26, d[2]);
                break;
            default: // a strip of light that still works
                Panel(0, 0, 32, 32, h);
                c.Fill(0, 13, 32, 6, d[1]); c.Fill(0, 15, 32, 2, Sheet.Glow(R("cyan")[2])); c.Fill(9, 15, 6, 2, d[0]);
                break;
        }
        return c;
    }

    /// <summary>Ground that acts on whoever walks on it.</summary>
    public static Canvas Special(string kind)
    {
        const int n = 32;
        var c = new Canvas(n, n);
        switch (kind)
        {
            case "shock": // a pool where lightning lives
                for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
                {
                    float w = MathF.Sin((x + MathF.Sin(y * MathF.Tau / 32) * 3) * MathF.Tau / 16) + MathF.Sin((y + MathF.Sin(x * MathF.Tau / 32) * 3) * MathF.Tau / 16 + 1);
                    c[x, y] = R("water")[w > 1.5f ? 4 : w > 0.9f ? 3 : w > -0.6f || (x + y) % 2 == 0 ? 2 : 1];
                }
                foreach ((int x, int y) in new[] { (6, 10), (20, 22), (24, 7) })
                    for (int i = 0; i < 6; i++) c[x + i, y + (i % 3 == 0 ? 1 : 0) - i / 3] = Sheet.Glow(R("gold")[4]);
                return c;
            case "sand": // ivy grown over everything
                c = Sheet.On("leaf:ivy", n, n);
                foreach ((int x, int y) in new[] { (5, 6), (18, 4), (27, 14), (11, 17), (22, 24), (6, 28) }) { c.Fill(x, y, 2, 2, Sheet.Glow(R("neon")[3])); c[x + 2, y + 1] = R("neon")[1]; c[x - 1, y] = R("neon")[1]; }
                return c;
            case "ice": // a plate without gravity: lit hexagons
                for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
                {
                    int row = y / 8, sx = (x + row % 2 * 8) % 16, sy = y % 8;
                    bool line = sy == 0 || sx == 0;
                    c[x, y] = line ? Sheet.Glow(R("cyan")[2]) : R("royal")[sx < 4 && sy < 4 ? 3 : (sx + sy) % 5 == 0 ? 1 : 2];
                }
                return c;
            default: // a vent that still blows
                c = Deck(0);
                for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
                {
                    float d = MathF.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f));
                    if (d < 14.5f) c[x, y] = d > 13 ? R("gold")[(x + y) % 8 < 4 ? 3 : 0] : R("night")[1];
                }
                return c;
        }
    }

    /// <summary>A border along one side of a patch of special ground, on the side that looks down the screen.</summary>
    public static Rig Edge(Sheet s, string world)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        switch (world)
        {
            case "cabos":
                for (int i = 0; i < 4; i++) p.Box("rock:granite", 4.6f - i % 2, 2.2f + i % 3 * 0.6f, 3.4f, -6 + i * 4, 0.6f, 7.6f + i % 2 * 0.9f, 0.5f, 0.8f, ry: i * 37, seg: 1);
                p.Box("grass:meadow", 5, 1.6f, 2.4f, 1, 0.5f, 8.8f, 0, 0.6f);
                break;
            case "deserto": p.Box("stone:marble", 16, 2.6f, 2.4f, 0, 1.1f, 8.2f).Box("leaf:ivy", 6, 2, 3, -3, 2, 8, 0, 0.6f).Box("leaf:ivy", 4, 1.6f, 3.4f, 5, 1.8f, 7.6f, 0, 0.6f); break;
            default: p.Box("plate:carbon", 16, 1.6f, 2, 0, 0.7f, 8).Box("glow:amber", 5, 0.5f, 0.8f, 0, 1.6f, 8); break;
        }
        return rig;
    }

    // ---- Walls -------------------------------------------------------------------------------------------------

    /// <summary>Walls: one tile each. The first ones are low; the others are tall landmarks.</summary>
    public static Rig Wall(Sheet s, string world, int variant)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        if (world == "cabos") FieldWall(rig, p, variant); else if (world == "deserto") TempleWall(s, rig, p, variant); else StationWall(s, rig, p, variant);
        // Over a hundred walls can be in view, so they get few facets.
        foreach (Part part in rig.Parts)
            foreach (Shape shape in part.Shapes) shape.Seg = Math.Min(shape.Seg, shape.Round < 0.6f ? 2 : 3);
        return rig;
    }

    private static void FieldWall(Rig rig, Part p, int variant)
    {
        switch (variant)
        {
            case 0: // boulders with grass on their backs
                p.Box("rock:granite", 17, 12, 16.6f, 0, 5, 0, 0.42f, 0.84f, ry: 12).Box("grass:meadow", 13, 2.6f, 12.6f, 0, 11, 0, 0.6f, ry: 12).Box("rock:granite", 8, 6, 7, 5.6f, 2.6f, 6, 0.4f, 0.8f, ry: 40);
                break;
            case 1: // what is left of a wall
                p.Box("stone:granite", 16.4f, 9, 10, 0, 4.5f, 0).Box("stone:granite", 7, 5, 9, -4.4f, 11, 0).Box("stone:granite", 5, 3, 8, 5, 10.2f, 0.4f, ry: 12).Box("grass:meadow", 8, 1.4f, 10.4f, 3.6f, 9.4f, 0, 0.3f)
                    .Box("grass:meadow", 16, 2.6f, 15, 0, 0.8f, 0, 0.3f, 0.86f).Box("glow:amber", 5, 1, 10.6f, 1, 5.6f, 0);
                break;
            case 2: // a hedge in flower
                p.Box("leaf:leaf", 18, 13, 17.4f, 0, 5.8f, 0, 0.55f).Box("leaf:meadow", 10, 6, 10, -2, 10.6f, 1, 0.8f);
                for (int i = 0; i < 5; i++) p.Box(i % 2 == 0 ? "skin:snow" : "skin:blossom", 1.6f, 1.6f, 1.6f, -6 + i * 3, 9 + i % 3 * 2, 7.4f - i % 2 * 4, 0, ry: 45);
                break;
            case 3: // tall stones, one still humming
                p.Box("rock:granite", 10, 15, 9, -3, 7, -1, 0.3f, 0.76f, rz: 6, ry: 20).Box("rock:granite", 8, 10, 8, 5, 4.6f, 3, 0.35f, 0.8f, rz: -8).Box("grass:meadow", 16.6f, 3, 16.6f, 0, 0.9f, 0, 0.4f, 0.8f).Box("glow:cyan", 1.4f, 6, 9.4f, -3, 8, -1, 0, 0.8f, rz: 6, ry: 20);
                break;
            case 4 or 5: // an oak in summer, or a maple already gold
            {
                string crown = variant == 4 ? "leaf:leaf" : "leaf:autumn", light = variant == 4 ? "leaf:meadow" : "leaf:amber";
                p.Box("grass:meadow", 16.4f, 3, 16.4f, 0, 0.9f, 0, 0.5f, 0.8f).Box("skin:bark", 5.4f, 22, 5.4f, 0, 11, 0, 0.3f, 0.7f, rz: variant == 4 ? 3 : -4).Box("skin:bark", 8, 4, 8, 0, 2.6f, 0, 0.5f, 0.5f);
                rig.Bone("top", "root", 0, 22, 0).Box(crown, 27, 16, 26, 0, 3, 0, 0.72f).Box(crown, 18, 13, 17, 7, 9, -3, 0.75f).Box(light, 17, 12, 16, -6, 11, 3, 0.75f).Box(light, 11, 8, 11, 3, 17, 0, 0.8f);
                rig.Clip("move", "sway");
                break;
            }
            default: // a marker of the old network, leaning and overgrown
                p.Box("grass:meadow", 16.6f, 3, 16.6f, 0, 0.9f, 0, 0.4f, 0.8f).Box("stone:granite", 13, 5, 13, 0, 3, 0, 0, 0.9f).Box("rock:granite", 8.4f, 32, 8.4f, 0.6f, 20, 0, 0.1f, 0.66f, rz: -5, ry: 15).Box("glow:amber", 8.8f, 1.4f, 8.8f, 0, 14, 0, 0.1f, 1, rz: -5, ry: 15)
                    .Box("glow:amber", 7.6f, 1.2f, 7.6f, 0.9f, 22, 0, 0.1f, 1, rz: -5, ry: 15).Box("glow:cyan", 2.4f, 5, 7.8f, 1.6f, 29, 0, 0, 1, rz: -5, ry: 15).Box("leaf:leaf", 6, 9, 5, -3.4f, 8, 2.6f, 0.7f);
                break;
        }
    }

    /// <summary>A fluted shaft: two boxes turned against each other make eight sides.</summary>
    private static Part Column(Part p, float x, float y, float z, float wide, float high, string tex = "flute:marble") =>
        p.Box(tex, wide, high, wide, x, y + high / 2, z, 0, 0.9f).Box(tex, wide, high, wide, x, y + high / 2, z, 0, 0.9f, ry: 45);

    private static void TempleWall(Sheet s, Rig rig, Part p, int variant)
    {
        switch (variant)
        {
            case 0: // battlements
                p.Box("stone:sandstone", 16.4f, 11, 11, 0, 5.5f, 0).Box("stone:marble", 17, 2, 12.6f, 0, 11.4f, 0).Box("stone:sandstone", 5, 5, 5, -5.4f, 14.6f, 2.6f).Box("stone:sandstone", 5, 5, 5, 5.4f, 14.6f, 2.6f).Box("glow:neon", 16.6f, 0.9f, 11.4f, 0, 8.6f, 0);
                break;
            case 1: // fallen drums of a column
                p.Box("stone:marble", 16.4f, 3.4f, 16.4f, 0, 1.7f, 0);
                Column(p, -4, 3.4f, -3, 7, 8);
                p.Box("flute:marble", 7, 9, 7, 3.4f, 6.8f, 3.6f, 0, 1, rz: 90, ry: 25).Box("flute:marble", 7, 9, 7, 3.4f, 6.8f, 3.6f, 0, 1, rz: 90, ry: 25, rx: 45).Box("leaf:ivy", 7, 3, 6, -5, 11.6f, -2.6f, 0.7f);
                break;
            case 2: // a wall the ivy is winning
                p.Box("stone:sandstone", 16.4f, 10, 12, 0, 5, 0).Box("stone:sandstone", 8, 4, 11, -4, 12, 0).Box("leaf:ivy", 13, 8, 5, 2, 7, 5, 0.6f).Box("leaf:ivy", 9, 5, 12.6f, 3.4f, 10.6f, 0, 0.6f).Box("glow:neon", 1.6f, 1.6f, 1.6f, 5, 9, 8, 0.4f).Box("glow:neon", 1.4f, 1.4f, 1.4f, -1, 6, 8, 0.4f).Box("glow:cyan", 1.2f, 6, 12.6f, -6, 5, 0);
                break;
            case 3: // a pointed window of lit glass
                p.Box("stone:marble", 16.4f, 4, 9, 0, 2, 0).Box("stone:marble", 3.4f, 14, 7, -6.4f, 10, 0).Box("stone:marble", 3.4f, 14, 7, 6.4f, 10, 0).Box("stone:marble", 9, 3, 7, -3.8f, 18, 0, rz: 36).Box("stone:marble", 9, 3, 7, 3.8f, 18, 0, rz: -36);
                string glass = Picture(s, "stained", 9.4f, 14, StainedGlass);
                p.Box("glow:neon", 9.6f, 14, 1.4f, 0, 11, 0, 0, 0.9f, front: glass, back: glass);
                break;
            case 4: // a column that still carries its beam
                p.Box("stone:marble", 14, 4, 14, 0, 2, 0).Box("stone:marble", 11, 2, 11, 0, 5, 0);
                Column(p, 0, 6, 0, 7.6f, 28);
                p.Box("stone:marble", 10.6f, 2.4f, 10.6f, 0, 35, 0, 0, 1.1f).Box("skin:bronze", 9.6f, 1.2f, 9.6f, 0, 33.2f, 0).Box("stone:sandstone", 15, 4.6f, 9, 1.6f, 38.6f, 0, 0, 1, rz: 3).Box("glow:cyan", 8.8f, 1, 8.8f, 0, 12, 0).Box("glow:neon", 8.4f, 1, 8.4f, 0, 26, 0);
                break;
            case 5: // a hoplite of marble with a lit visor
                p.Box("stone:sandstone", 15, 9, 15, 0, 4.5f, 0, 0, 0.92f).Box("glow:cyan", 9, 1, 15.4f, 0, 5, 0).Box("marble:marble", 5, 9, 5, -2, 13, 0, 0.2f).Box("marble:marble", 5, 9, 5, 2.4f, 13, 0.8f, 0.2f)
                    .Box("cloth:royal", 9, 6, 7, 0, 18, 0, 0, 0.8f).Box("marble:marble", 10, 10, 6.6f, 0, 24, 0, 0.3f, 1.1f).Box("marble:marble", 7, 8, 7, 0, 32, 0, 0.45f).Box("glow:cyan", 5, 1.6f, 1.4f, 0, 32, 3.4f).Box("glow:neon", 1.8f, 6, 9, 0, 37, -0.6f, 0.5f)
                    .Box("skin:bronze", 9, 9, 1.8f, -6.4f, 23, 3, 0.7f).Box("glow:cyan", 3, 3, 2.2f, -6.4f, 23, 3.2f, 0.5f).Box("skin:bronze", 1.2f, 34, 1.2f, 7, 22, 2).Box("glow:neon", 2.4f, 5, 1.2f, 7, 40, 2, 0, 0.1f);
                break;
            default: // a turret flying its banner
                p.Box("stone:sandstone", 14.6f, 28, 14.6f, 0, 14, 0, 0, 0.94f).Box("stone:sandstone", 14.6f, 28, 14.6f, 0, 14, 0, 0, 0.94f, ry: 45).Box("stone:marble", 18, 4, 18, 0, 29.6f, 0, 0.1f);
                for (int i = 0; i < 4; i++) p.Box("stone:sandstone", 4.6f, 5, 4.6f, (i % 2 * 2 - 1) * 6.4f, 34, (i / 2 * 2 - 1) * 6.4f);
                p.Box("glow:amber", 3, 5, 15.2f, 0, 19, 0).Box("glow:neon", 18.4f, 1, 18.4f, 0, 27.4f, 0).Box("skin:bronze", 1, 14, 1, 0, 39, 0);
                rig.Bone("top", "root", 0, 43, 0).Box("cloth:royal", 9, 6, 0.8f, 4.8f, 0, 0).Box("glow:cyan", 3, 3, 1.2f, 4.8f, 0, 0, 0, 1, rz: 45);
                rig.Clip("move", "sway");
                break;
        }
    }

    private static Canvas StainedGlass(int w, int h)
    {
        var c = new Canvas(w, h);
        string[] ramps = ["neon", "cyan", "royal", "amber"];
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++)
        {
            int k = (x + y) / 5 + (x - y + 60) / 5 * 3;
            bool lead = (x + y) % 5 == 0 || (x - y + 60) % 5 == 0;
            c[x, y] = lead ? R("royal")[0] : Sheet.Glow(R(ramps[k % 4])[2 + k % 2]);
        }
        return c;
    }

    private static void StationWall(Sheet s, Rig rig, Part p, int variant)
    {
        switch (variant)
        {
            case 0: // a barricade of torn hull
                p.Box("plate:hull", 16.4f, 10, 9, 0, 5, 0, 0, 0.9f).Box("plate:hull", 10, 9, 2, -3, 11, 3, rx: -16, rz: 9).Box("plate:rust", 8, 7, 1.6f, 5, 9.4f, -4, rx: 14, rz: -12).Box("stripe:gold", 16.6f, 2, 9.3f, 0, 2, 0);
                break;
            case 1: // pipes, one of them leaking light
                p.Box("vent:carbon", 16.4f, 4, 15, 0, 2, 0);
                for (int i = 0; i < 3; i++) p.Box(i == 1 ? "cable:rust" : "cable:hull", 16.4f, 5.6f, 5.4f, 0, 6, -5 + i * 5, 0.42f);
                p.Box("cable:hull", 5, 9, 5, 3, 11, -2, 0.4f).Box("glow:amber", 5.6f, 1.6f, 5.6f, 3, 10, -2, 0.4f).Box("skin:rose", 5, 1.2f, 5, 3, 16, -2, 0.5f);
                break;
            case 2: // a console talking to nobody
                p.Box("plate:carbon", 15.6f, 13, 9, 0, 6.5f, -2).Box("plate:hull", 15.6f, 3, 7, 0, 6.6f, 4, rx: 18).Box("vent:carbon", 16, 3, 15, 0, 1.4f, 0);
                p.Box("glow:cyan", 11, 6, 1, 0, 10, 2.6f, front: Picture(s, "console", 11, 6, Console)).Box("glow:rose", 1.6f, 1, 1.6f, -5, 8.4f, 5).Box("glow:amber", 1.6f, 1, 1.6f, -2, 8.4f, 5).Box("plate:rust", 7, 5, 1, 5, 14, -4, rz: 20);
                break;
            case 3: // dented cargo
                p.Box("vent:rust", 15, 9, 13, -0.4f, 4.5f, 0, 0.06f).Box("vent:hull", 10, 8, 10, -1.6f, 12.6f, -1, 0.06f, ry: 14).Box("plate:gold", 7, 6, 6, 4.6f, 3, 6.4f, 0.1f, ry: -20).Box("glow:cyan", 3, 1, 13.4f, 3, 6.4f, 0);
                break;
            case 4: // a mast with half a dish
                p.Box("plate:carbon", 13, 5, 13, 0, 2.5f, 0, 0, 0.8f).Box("cable:hull", 3.4f, 34, 3.4f, 0, 20, 0, 0.3f, 0.7f, rz: 3).Box("plate:hull", 8, 2, 8, 0, 12, 0);
                rig.Bone("top", "root", -1, 34, 0).Box("plate:hull", 17, 3, 17, 0, 3, 3, 0.7f, 1.3f, rx: 48).Box("plate:rust", 6, 5, 1.4f, 6, 0, 6, rx: 40, rz: 20).Box("cable:carbon", 1.4f, 11, 1.4f, 0, 8, 7, rx: 48).Box("glow:rose", 2.6f, 2.6f, 2.6f, 0, 12, 10.6f, 0.6f);
                rig.Clip("move", "sway");
                break;
            case 5: // the nose of a ship that did not make it
                p.Box("plate:carbon", 16, 4, 16, 0, 1.6f, 0, 0.4f, 0.7f).Box("plate:hull", 13, 24, 13, 1, 14, 0, 0.2f, 0.78f, rz: 14, rx: -6).Box("plate:hull", 12, 24, 12, 1, 14, 0, 0.2f, 0.78f, rz: 14, rx: -6, ry: 45).Box("skin:rust", 10, 9, 10, -3.4f, 29, 1.6f, 0.5f, 0.2f, rz: 14, rx: -6)
                    .Box("glow:cyan", 6, 4, 2, -0.6f, 19, 6.2f, 0.4f, 1, rz: 14, rx: -6).Box("plate:rust", 3, 13, 9, 9.4f, 8, -2, 0, 0.5f, rz: -12).Box("glow:amber", 13.6f, 1.2f, 13.6f, 1.4f, 9, 0, 0.2f, 1, rz: 14, rx: -6);
                break;
            default: // girders of a fallen tower
                p.Box("plate:carbon", 15, 4, 15, 0, 2, 0, 0, 0.9f);
                foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) p.Box("plate:hull", 2, 38, 2, x * 3.6f - 2, 21, z * 3.6f, rz: 7);
                for (int i = 0; i < 4; i++) p.Box("plate:rust", 9.6f, 1.6f, 9.6f, 0.4f - i * 1.1f, 9 + i * 9, 0, rz: 7).Box("plate:hull", 1.4f, 11, 1.2f, -i * 1.1f, 13 + i * 8, 4, rz: i % 2 == 0 ? 44 : -34);
                p.Box("glow:rose", 3, 3, 3, -4.4f, 42, 0, 0.6f);
                break;
        }
    }

    private static Canvas Console(int w, int h)
    {
        var c = new Canvas(w, h);
        c.Fill(0, 0, w, h, R("night")[1]);
        for (int y = 1; y < h; y += 2) c.Fill(1, y, 3 + y * 5 % (w - 5), 1, Sheet.Glow(R(y % 4 == 1 ? "cyan" : "moss")[3]));
        c.Fill(w - 5, 1, 3, 3, Sheet.Glow(R("rose")[3]));
        return c;
    }

    // ---- Small things ------------------------------------------------------------------------------------------

    /// <summary>Blades that bend with the wind. One part and few faces: hundreds are in view.</summary>
    public static Rig Tuft(Sheet s, string world, int variant)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        switch (world)
        {
            case "cabos":
                for (int i = 0; i < 5; i++)
                    p.Box(i % 2 == 0 ? "skin:meadow" : "grass:meadow", 1.5f, 6.4f + i * 3 % 4, 1.1f, -3 + i * 1.5f, 3, i * 7 % 5 - 2, 0, 0.16f, rz: 16 - i * 8, ry: i * 31, rx: i * 13 % 20 - 10);
                if (variant == 1) p.Box("skin:snow", 2.4f, 1, 2.4f, 1.4f, 8, 1, 0, 1, ry: 45).Box("skin:gold", 1, 1.4f, 1, 1.4f, 8.2f, 1).Box("skin:ice", 2, 1, 2, -2.6f, 6.6f, -1, 0, 1, ry: 20);
                break;
            case "deserto":
                for (int i = 0; i < 4; i++) p.Box("leaf:ivy", 3.4f, 2.4f, 3.4f, -2.6f + i * 1.8f, 1, i * 5 % 4 - 1.5f, 0, 0.5f, ry: i * 40);
                p.Box(variant == 0 ? "glow:neon" : "glow:cyan", 1.6f, 1.6f, 1.6f, 0.6f, 3, 0.4f, 0, 0.6f, ry: 45);
                break;
            default:
                p.Box("cable:rust", 6, 1, 1, 0, 0.5f, 0, ry: 20).Box("cable:carbon", 5, 1, 1, 1, 0.5f, 2, ry: -35);
                if (variant == 1) p.Box("plate:hull", 3, 1, 2.4f, -2, 0.6f, -2, ry: 50);
                break;
        }
        return rig;
    }

    /// <summary>Small things on free floor; they never block anyone.</summary>
    public static Rig Prop(Sheet s, string world, int variant)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        switch (world, variant)
        {
            case ("cabos", 0): p.Box("rock:granite", 6, 4, 5, -1, 1.4f, 0, 0.4f, 0.8f, ry: 20).Box("grass:meadow", 4, 1, 3.4f, -1, 3.4f, 0, 0.5f, ry: 20).Box("rock:granite", 3, 2, 3, 3.4f, 0.7f, 2, 0.4f, ry: 50); break;
            case ("cabos", 1): // mushrooms
                p.Box("skin:snow", 1.8f, 3.4f, 1.8f, 0, 1.7f, 0, 0.3f).Box("skin:rose", 5, 2.4f, 5, 0, 4, 0, 0.6f, 0.6f).Box("skin:snow", 1.2f, 0.6f, 1.2f, 0.6f, 5.2f, 0.8f).Box("skin:snow", 1.4f, 2, 1.4f, 3.4f, 1, 1.4f).Box("skin:amber", 3.4f, 1.6f, 3.4f, 3.4f, 2.4f, 1.4f, 0.6f, 0.6f);
                break;
            case ("cabos", 2): // a stack of flat stones left by travellers
                p.Box("rock:granite", 6, 2, 5.4f, 0, 1, 0, 0.4f).Box("rock:sandstone", 4.6f, 1.8f, 4.2f, 0.4f, 2.8f, 0, 0.4f, ry: 30).Box("rock:granite", 3.2f, 1.6f, 3, 0, 4.4f, 0.2f, 0.4f, ry: 60).Box("rock:sandstone", 2, 1.4f, 2, 0.2f, 5.8f, 0, 0.4f);
                break;
            case ("cabos", _): p.Box("skin:bark", 10, 3.4f, 3.4f, 0, 1.6f, 0, 0.4f, ry: 24).Box("leaf:meadow", 5, 1.2f, 3.6f, -1, 3.2f, 0.4f, 0.4f, ry: 24).Box("skin:amber", 1.6f, 1.2f, 1.6f, 3, 3.4f, -1, 0.5f); break;
            case ("deserto", 0): // an amphora and its shards
                p.Box("skin:rust", 4.4f, 5.4f, 4.4f, -1, 2.7f, 0, 0.5f, 0.8f).Box("skin:rust", 2, 2, 2, -1, 6, 0).Box("skin:bronze", 3, 0.8f, 3, -1, 7.2f, 0).Box("glow:cyan", 4.6f, 0.7f, 4.6f, -1, 3.4f, 0, 0.4f).Box("skin:rust", 2.4f, 1, 2, 3, 0.4f, 2, 0, 1, ry: 30);
                break;
            case ("deserto", 1): // a brazier with a blue flame
            {
                p.Box("skin:bronze", 1.4f, 7, 1.4f, 0, 3.5f, 0).Box("skin:bronze", 4, 1, 4, 0, 0.5f, 0).Box("skin:bronze", 5, 2, 5, 0, 7.4f, 0, 0, 1.3f);
                rig.Bone("tip", "root", 0, 9, 0).Box("glow:cyan", 3.4f, 5, 3.4f, 0, 1.6f, 0, 0, 0.1f, ry: 45).Box("glow:snow", 1.6f, 3, 1.6f, 0, 1, 0, 0, 0.2f);
                return rig.Clip("move", "sway");
            }
            case ("deserto", 2): p.Box("stone:marble", 7, 2.6f, 5, 0, 1, 0, 0, 0.9f, ry: 16, rz: 6).Box("flute:marble", 5, 3, 5, -3, 1.4f, 3, 0, 1, ry: 40); break;
            case ("deserto", _): // a sword left in the floor
                p.Box("skin:steel", 1.6f, 9, 0.7f, 0, 4.4f, 0, 0, 1, rz: 7).Box("glow:cyan", 0.6f, 7, 0.9f, 0, 4.4f, 0, 0, 1, rz: 7).Box("skin:bronze", 5, 1, 1.2f, -0.5f, 9, 0, 0, 1, rz: 7).Box("skin:royal", 1, 3, 1, -0.8f, 10.8f, 0, 0, 1, rz: 7);
                break;
            case (_, 0): // an empty helmet
                p.Box("skin:hull", 6, 5.4f, 6, 0, 2.6f, 0, 0.8f, rz: 14).Box("skin:amber", 4.4f, 3.2f, 1.6f, 0.2f, 2.8f, 2.6f, 0.5f, rz: 14).Box("skin:night", 2, 0.6f, 0.6f, 0.6f, 3, 3.5f, rz: 50);
                break;
            case (_, 1): p.Box("cable:carbon", 9, 1.4f, 1.4f, 0, 0.7f, 0, 0.4f, ry: 30).Box("cable:rust", 1.2f, 5, 1.2f, -3.6f, 2.4f, 2, 0.3f, rz: 20).Box("glow:gold", 1.6f, 1.6f, 1.6f, -4.4f, 5, 2, 0, ry: 45); break;
            case (_, 2): p.Box("plate:hull", 7, 1, 6, 0, 0.7f, 0, 0, 1, ry: 24, rz: 7).Box("plate:rust", 4, 1, 4, 3, 1.2f, 3, 0, 1, ry: -20, rx: 12).Box("skin:steel", 1.6f, 1.6f, 1.6f, -4, 0.8f, 3, 0.3f); break;
            default: // the last plant, in a jar
                p.Box("plate:carbon", 5, 1.6f, 5, 0, 0.8f, 0, 0.2f).Box("skin:earth", 3.6f, 1.4f, 3.6f, 0, 2, 0).Box("skin:moss", 0.8f, 3, 0.8f, 0, 4, 0).Box("skin:meadow", 3, 0.8f, 1.4f, 0.8f, 5.2f, 0, 0, 1, rz: 20).Box("skin:meadow", 2.6f, 0.8f, 1.4f, -0.9f, 4.4f, 0, 0, 1, rz: -20).Box("plate:carbon", 5, 1, 5, 0, 7.4f, 0, 0.2f).Box("glow:cyan", 0.5f, 6, 0.5f, 2.2f, 4.4f, 2.2f).Box("glow:cyan", 0.5f, 6, 0.5f, -2.2f, 4.4f, 2.2f).Box("glow:cyan", 0.5f, 6, 0.5f, 0, 4.4f, -2.6f);
                break;
        }
        return rig;
    }

    /// <summary>What the towers of each world stand on.</summary>
    public static Rig Base(Sheet s, string world)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        for (int i = 0; i < 8; i++)
        {
            float t = i * MathF.Tau / 8, x = MathF.Sin(t) * 16, z = MathF.Cos(t) * 16, turn = t * 180 / MathF.PI;
            switch (world)
            {
                case "cabos":
                    p.Box("rock:granite", 7, i % 3 == 0 ? 6 : 3.4f, 4.4f, x, 1.2f, z, 0.3f, 0.8f, ry: turn, seg: 1);
                    if (i % 2 == 0) p.Box("grass:meadow", 5, 2, 3, x * 1.16f, 0.6f, z * 1.16f, 0, 0.6f, ry: turn).Box("glow:amber", 2.4f, 0.8f, 4.8f, x, 1.8f, z, ry: turn);
                    break;
                case "deserto":
                    p.Box("stone:marble", 12, 1.6f, 6, x * 0.94f, 0.5f, z * 0.94f, ry: turn);
                    if (i % 2 == 0) p.Box("skin:bronze", 2.6f, 3.4f, 2.6f, x, 2.4f, z, ry: turn).Box("glow:neon", 1.6f, 1.6f, 1.6f, x, 4.8f, z, 0, 0.3f, ry: turn + 45);
                    else p.Box("glow:cyan", 6, 0.5f, 1, x * 0.94f, 1.5f, z * 0.94f, ry: turn);
                    break;
                default:
                    p.Box("plate:hull", 12, 1.4f, 6, x * 0.94f, 0.4f, z * 0.94f, ry: turn);
                    if (i % 2 == 0) p.Box("stripe:gold", 6, 0.6f, 2, x * 0.96f, 1.3f, z * 0.96f, ry: turn); else p.Box("glow:cyan", 1.4f, 2.4f, 1.4f, x, 1.8f, z, ry: turn);
                    break;
            }
        }
        return rig;
    }

    // ---- On the horizon ----------------------------------------------------------------------------------------

    /// <summary>Landmarks hundreds of units tall, seen only from afar.</summary>
    public static Rig Far(Sheet s, string world, int variant)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        switch (world, variant)
        {
            case ("cabos", 0): // a snowy range
                p.Box("rock:granite", 260, 150, 120, 0, 60, 0, 0, 0.1f, ry: 20).Box("skin:snow", 92, 54, 44, 0, 110, 0, 0, 0.1f, ry: 20).Box("rock:granite", 200, 96, 110, 120, 40, 20, 0, 0.14f, ry: -14).Box("rock:granite", 180, 110, 100, -120, 44, 10, 0, 0.1f, ry: 40).Box("grass:meadow", 420, 40, 160, 0, 6, 50, 0, 0.6f);
                break;
            case ("cabos", 1): // a flat-topped hill with a waterfall
                p.Box("rock:earth", 150, 90, 110, 0, 40, 0, 0, 0.8f, ry: 10).Box("grass:meadow", 124, 10, 92, 0, 88, 0, 0, 0.94f, ry: 10).Box("glow:water", 14, 78, 8, 8, 46, 52, rx: -7).Box("rock:earth", 90, 60, 90, 96, 26, 6, 0, 0.8f, ry: -16).Box("grass:meadow", 74, 8, 74, 96, 58, 6, 0, 0.94f, ry: -16).Box("grass:meadow", 300, 26, 190, 20, 4, 30, 0, 0.7f)
                    .Box("leaf:leaf", 30, 22, 28, -30, 100, 0, 0.7f).Box("leaf:autumn", 24, 18, 24, 6, 98, 10, 0.7f);
                break;
            case ("cabos", _): // the great marker, awake, with stones floating around it
                p.Box("grass:meadow", 190, 40, 170, 0, 8, 0, 0, 0.5f).Box("stone:granite", 54, 26, 54, 0, 34, 0, 0, 0.8f).Box("rock:granite", 30, 150, 30, 0, 118, 0, 0, 0.5f, ry: 45).Box("glow:amber", 27, 5, 27, 0, 78, 0, 0, 1, ry: 45).Box("glow:amber", 23, 4, 23, 0, 122, 0, 0, 1, ry: 45).Box("glow:cyan", 12, 26, 12, 0, 206, 0, 0, 0.1f, ry: 45)
                    .Box("rock:granite", 22, 14, 18, 40, 150, 6, 0.3f).Box("grass:meadow", 20, 5, 16, 40, 158, 6, 0.3f).Box("rock:granite", 16, 11, 14, -38, 120, 10, 0.3f).Box("grass:meadow", 14, 4, 12, -38, 126, 10, 0.3f);
                break;
            case ("deserto", 0): // the temple on its rock
                p.Box("rock:sandstone", 260, 90, 170, 0, 36, 0, 0, 0.66f, ry: 8).Box("stone:marble", 150, 8, 84, 0, 84, 0);
                for (int i = 0; i < 7; i++) if (i != 4) p.Box("flute:marble", 11, 50, 11, -60 + i * 20, 112, 32).Box("flute:marble", 11, 50, 11, -60 + i * 20, 112, -32);
                p.Box("glow:neon", 122, 42, 40, 0, 110, 0).Box("stone:marble", 96, 12, 80, -26, 142, 0).Box("stone:sandstone", 96, 24, 78, -26, 158, 0, 0, 0.12f).Box("glow:cyan", 98, 3, 82, -26, 137, 0);
                break;
            case ("deserto", 1): // a castle that grew into a city
                p.Box("rock:sandstone", 230, 60, 130, 0, 20, 0, 0, 0.8f);
                for (int i = 0; i < 5; i++)
                {
                    float x = -84 + i * 42, high = 70 + i * 53 % 90;
                    p.Box("stone:sandstone", 30, high, 30, x, 40 + high / 2, i % 2 * 24 - 12).Box("stone:marble", 36, 8, 36, x, 42 + high, i % 2 * 24 - 12).Box(i % 2 == 0 ? "glow:neon" : "glow:cyan", 31, 4, 31, x, 40 + high * 0.6f, i % 2 * 24 - 12).Box(i % 2 == 0 ? "skin:royal" : "skin:neon", 34, 40, 34, x, 64 + high, i % 2 * 24 - 12, 0, 0.05f).Box("glow:amber", 6, 12, 31, x, 30 + high * 0.4f, i % 2 * 24 - 12);
                }
                break;
            case ("deserto", _): // a titan of marble, up to the shoulders in the clouds
                p.Box("marble:marble", 170, 60, 70, 0, 20, 0, 0.5f).Box("marble:marble", 40, 40, 40, 0, 62, 0, 0.3f).Box("marble:marble", 66, 80, 66, 0, 112, 0, 0.45f, rz: -6).Box("glow:cyan", 48, 11, 12, 1, 118, 31, 0, 1, rz: -6).Box("skin:bronze", 76, 16, 76, 2, 146, 0, 0.3f, 1, rz: -6).Box("glow:neon", 12, 40, 74, 4, 166, -6, 0.4f, 1, rz: -6).Box("marble:marble", 14, 22, 12, 0, 104, 34, 0, 0.6f, rz: -6);
                break;
            case (_, 0): // an arc of the ring that once turned here
                for (int i = 0; i < 9; i++)
                {
                    if (i is 3 or 7) continue;
                    float t = (i - 4) * 0.27f, x = MathF.Sin(t) * 190, y = MathF.Cos(t) * 190 - 40;
                    p.Box("plate:hull", 52, 26, 40, x, y, 0, 0, 1, rz: -t * 57.3f).Box("glow:cyan", 40, 4, 42, x, y, 0, 0, 1, rz: -t * 57.3f).Box("plate:rust", 20, 34, 28, x * 0.98f, y * 0.98f, 0, 0, 1, rz: -t * 57.3f);
                }
                p.Box("plate:carbon", 8, 120, 8, 60, 88, 0, 0, 1, rz: -30).Box("plate:carbon", 8, 90, 8, -74, 80, 0, 0, 1, rz: 34);
                break;
            case (_, 1): // a rock with the ruins of a town on it
                p.Box("rock:carbon", 170, 70, 120, 0, 70, 0, 0.5f, 1.5f).Box("rock:rust", 120, 50, 90, 0, 34, 0, 0.5f, 1.7f);
                for (int i = 0; i < 6; i++) { float high = 26 + i * 37 % 60; p.Box("plate:hull", 20, high, 20, -60 + i * 24, 98 + high / 2, i % 2 * 20 - 10, 0, 1, rz: i % 3 * 6 - 6).Box("glow:amber", 21, 3, 21, -60 + i * 24, 100 + high * 0.5f, i % 2 * 20 - 10, 0, 1, rz: i % 3 * 6 - 6); }
                break;
            default: // the wreck of a great ship
                p.Box("plate:hull", 230, 44, 56, 0, 90, 0, 0.2f, 1, rz: 12).Box("plate:carbon", 90, 30, 50, -60, 108, 0, 0, 0.8f, rz: 12).Box("skin:rust", 70, 40, 52, 132, 118, 0, 0.5f, 1, rz: 12).Box("plate:rust", 40, 60, 10, -96, 40, 10, 0, 1, rz: -30).Box("glow:amber", 30, 20, 58, -118, 66, 0, 0.3f, 1, rz: 12).Box("glow:cyan", 90, 4, 58, 30, 98, 0, 0, 1, rz: 12).Box("glow:rose", 8, 8, 8, -30, 134, 0, 0.6f);
                break;
        }
        foreach (Shape shape in p.Shapes) shape.Seg = 1 + (shape.Round > 0 ? 1 : 0);
        return rig;
    }

    // ---- Animals and drifting things ---------------------------------------------------------------------------

    /// <summary>Shy little creatures that run from the monsters.</summary>
    public static Rig Critter(Sheet s, string world)
    {
        var rig = new Rig(s, 1, light: true);
        switch (world)
        {
            case "cabos": // a hare
            {
                rig.Bone("root", null, 0, 0, 0);
                Part body = rig.Bone("body", "root", 0, 3, 0).Box("fur:earth", 4.4f, 4.4f, 6.4f, 0, 0, -0.6f, 0.8f).Ball("fur:snow", 2.4f, 0, 0.6f, -4).Box("fur:snow", 3, 2, 4, 0, -1.4f, -0.4f, 0.6f);
                body.Ball("fur:earth", 3.8f, 0, 2.4f, 3).Box("fur:earth", 1.1f, 4.4f, 0.9f, -1, 5.6f, 2.2f, 0.4f, rx: -14).Box("fur:earth", 1.1f, 4.4f, 0.9f, 1, 5.6f, 2.2f, 0.4f, rx: -14).Box("skin:night", 4, 0.8f, 0.8f, 0, 3, 4);
                rig.Bone("legL", "root", -1.4f, 1.4f, 0).Box("fur:earth", 1.4f, 1.6f, 3.6f, 0, -0.6f, 0.4f, 0.5f);
                rig.Bone("legR", "root", 1.4f, 1.4f, 0).Box("fur:earth", 1.4f, 1.6f, 3.6f, 0, -0.6f, 0.4f, 0.5f);
                return rig.Clip("move", "hop").Clip("idle", "idle");
            }
            case "deserto": // a marble kid with lit horns
            {
                rig.Bone("root", null, 0, 0, 0);
                rig.Bone("body", "root", 0, 5, 0).Box("fur:marble", 4.4f, 4.4f, 7.4f, 0, 0, 0, 0.5f).Box("skin:royal", 4.6f, 2.4f, 3, 0, 0.6f, 0, 0.3f);
                rig.Bone("head", "body", 0, 2.6f, 3.6f).Box("fur:marble", 3, 3.4f, 4, 0, 0.8f, 0.8f, 0.4f).Box("glow:cyan", 0.8f, 3.4f, 0.8f, -1, 3.6f, 0, 0, 0.4f, rx: -24).Box("glow:cyan", 0.8f, 3.4f, 0.8f, 1, 3.6f, 0, 0, 0.4f, rx: -24).Box("skin:night", 3.2f, 0.7f, 0.7f, 0, 1.4f, 1.8f);
                rig.Bone("legA", "body", 0, -1.6f, 0).Box("fur:marble", 1.2f, 3.6f, 1.2f, -1.4f, -1.6f, 2.4f).Box("fur:marble", 1.2f, 3.6f, 1.2f, 1.4f, -1.6f, -2.4f);
                rig.Bone("legB", "body", 0, -1.6f, 0).Box("fur:marble", 1.2f, 3.6f, 1.2f, 1.4f, -1.6f, 2.4f).Box("fur:marble", 1.2f, 3.6f, 1.2f, -1.4f, -1.6f, -2.4f);
                return rig.Clip("move", "trot").Clip("idle", "idle");
            }
            default: // a cleaner that never got the news
                rig.Bone("root", null, 0, 0, 0);
                rig.Bone("body", "root", 0, 2.4f, 0).Box("plate:hull", 8, 2.6f, 8, 0, 0, 0, 0.4f).Box("skin:gold", 8.2f, 0.9f, 8.2f, 0, -0.4f, 0, 0.4f).Box("glow:cyan", 3, 1, 1, 0, 0.4f, 3.8f).Box("skin:carbon", 6, 1.4f, 6, 0, -1.6f, 0);
                rig.Bone("head", "body", 0, 1.6f, -1).Box("cable:carbon", 0.8f, 3.4f, 0.8f, 0, 1.4f, 0).Box("glow:rose", 1.4f, 1.4f, 1.4f, 0, 3.4f, 0, 0.5f);
                return rig.Clip("move", "idle").Clip("idle", "idle");
        }
    }

    /// <summary>What crosses the sky.</summary>
    public static Rig Flyer(Sheet s, string world)
    {
        var rig = new Rig(s, 1, light: true);
        Part root = rig.Bone("root", null, 0, 0, 0);
        if (world == "nucleo") // a probe, still turning
        {
            root.Box("plate:hull", 4, 4, 6, 0, 0, 0).Box("vent:royal", 11, 0.6f, 4, 8, 0, 0, rz: 8).Box("vent:royal", 7, 0.6f, 4, -6, 0, 0, rz: -20).Box("glow:rose", 1.2f, 1.2f, 1.2f, 0, 2.6f, 0);
            return rig.Clip("move", "turn");
        }
        bool owl = world == "deserto";
        string skin = owl ? "plate:bronze" : "fur:snow";
        root.Box(skin, 2.4f, 2.2f, 6, 0, 0, 0, 0.6f).Box(skin, 2, 2, 2.2f, 0, 0.7f, 3.2f, 0.6f).Box(owl ? "glow:cyan" : "skin:amber", owl ? 1.8f : 0.8f, 0.7f, 1.2f, 0, 0.8f, 4.4f).Box(owl ? "skin:royal" : "skin:steel", 2.4f, 0.5f, 2.6f, 0, 0, -3.6f, 0, 1);
        foreach (int side in new[] { -1, 1 })
            rig.Bone(side < 0 ? "wingL" : "wingR", "root", side, 0.6f, 0).Box(skin, 6, 0.6f, 3.4f, side * 3, 0, 0).Box(owl ? "glow:neon" : "skin:steel", 3.4f, 0.5f, 2.2f, side * 7, 0, -0.4f);
        return rig.Clip("move", "flap");
    }

    /// <summary>What the wind carries: a petal, a page of light, a piece of hull.</summary>
    public static Rig Scrap(Sheet s, string world)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        if (world == "cabos") p.Box("skin:blossom", 2.2f, 0.4f, 1.5f, rz: 12); else if (world == "deserto") p.Box("glow:cyan", 2.6f, 3.4f, 0.3f); else p.Box("plate:hull", 7, 3, 5, 0, 0, 0, 0, 0.8f, ry: 20).Box("plate:rust", 4, 2, 4, 2, 1.6f, 0, 0, 1, rz: 24);
        return rig;
    }

    // ---- People ------------------------------------------------------------------------------------------------

    public static Rig Person(Sheet s, string id)
    {
        var rig = new Rig(s);
        Part root = rig.Bone("root", null, 0, 0, 0), body = rig.Bone("body", "root", 0, 0, 0);
        switch (id)
        {
            case "musgo": // a boulder that learned to walk, with a garden on its back
                body.Box("rock:granite", 15, 13, 12, 0, 8, 0, 0.55f, front: Picture(s, "musgo_face", 15, 13, (w, h) => Sheet.CuteFace("rock:granite", w, h, R("moss"), 0)))
                    .Box("grass:meadow", 13, 4, 11, 0, 14, -0.6f, 0.6f).Box("rock:granite", 4.4f, 4, 6, -3.6f, 1.6f, 1, 0.4f).Box("rock:granite", 4.4f, 4, 6, 3.6f, 1.6f, 1, 0.4f).Box("cloth:rust", 11, 10, 6, 0, 9, -7.6f, 0.4f).Box("rope:gold", 12, 1.4f, 6.4f, 0, 10, -7.6f, 0.4f);
                rig.Bone("head", "body", 0, 15.6f, 0).Box("skin:moss", 1, 5, 1, 0, 2, 0).Box("skin:meadow", 5, 1, 2.8f, 2.4f, 4.6f, 0, 0.3f, rz: 22).Box("skin:meadow", 4.4f, 1, 2.6f, -2.2f, 4.2f, 0, 0.3f, rz: -22).Box("skin:blossom", 2, 2, 2, 0, 5.2f, 0, 0.5f);
                rig.Bone("armR", "body", 8, 9, 1).Box("rock:granite", 3.4f, 6, 3.4f, 0, -2.4f, 0, 0.6f).Box("skin:bark", 0.9f, 12, 0.9f, 0, -4, 0.8f).Box("glow:amber", 3.4f, 4, 3.4f, 0, -10.6f, 0.8f, 0.3f).Box("skin:bronze", 4, 0.9f, 4, 0, -8.4f, 0.8f);
                rig.Bone("armL", "body", -8, 9, 1).Box("rock:granite", 3.4f, 6, 3.4f, 0, -2.4f, 0, 0.6f);
                break;
            case "brasa": // a badger and her cauldron
                body.Box("cloth:snow", 11, 12, 8.6f, 0, 7, 0, 0.5f, 0.76f).Box("cloth:rose", 8.6f, 9, 1, 0, 6.6f, 4.3f, 0, 0.8f).Box("rope:gold", 10, 1.2f, 8, 0, 9.6f, 0, 0.4f);
                rig.Bone("head", "body", 0, 12.6f, 0.4f).Box("fur:steel", 10, 8.6f, 9, 0, 3.6f, 0, 0.7f, front: Picture(s, "brasa_face", 10, 8.6f, BadgerFace)).Box("fur:night", 3, 3, 2, -4, 7.6f, 0, 0.6f).Box("fur:night", 3, 3, 2, 4, 7.6f, 0, 0.6f).Box("cloth:snow", 9, 4.6f, 8, 0, 9.4f, -0.6f, 0.7f, 1.2f);
                rig.Bone("armR", "body", 5.6f, 10.4f, 1).Box("fur:steel", 2.8f, 6.4f, 2.8f, 0, -2.4f, 0, 0.6f).Box("skin:bark", 0.9f, 9, 0.9f, 0, -7, 0.6f).Box("skin:bark", 2.4f, 1.6f, 2.4f, 0, -11.6f, 0.6f, 0.6f);
                rig.Bone("armL", "body", -5.6f, 10.4f, 1).Box("fur:steel", 2.8f, 6.4f, 2.8f, 0, -2.4f, 0, 0.6f);
                root.Box("skin:carbon", 12, 8, 12, 13, 6, 3, 0.6f).Box("skin:steel", 12.6f, 1.6f, 12.6f, 13, 9.6f, 3, 0.5f).Box("skin:amber", 9.4f, 1.2f, 9.4f, 13, 10, 3, 0.5f).Box("skin:rose", 2, 1.4f, 2, 11, 10.8f, 4).Box("skin:moss", 2, 1.4f, 2, 15, 10.8f, 2)
                    .Box("glow:fire", 8, 3, 8, 13, 1.2f, 3, 0, 0.4f, ry: 30).Box("skin:bark", 10, 1.6f, 1.6f, 13, 0.8f, 6, ry: 20).Box("skin:bark", 10, 1.6f, 1.6f, 13, 0.8f, 0, ry: -24);
                break;
            case "pitia": // the oracle: a marble mask over a dress of light
                body.Box("cloth:marble", 12, 17, 10, 0, 8, 0, 0.4f, 0.5f).Box("glow:neon", 12.2f, 1, 10.2f, 0, 1.4f, 0, 0.4f, 0.96f).Box("cloth:royal", 4, 15, 10.4f, 0, 8.4f, 0.2f, 0.3f, 0.5f).Box("skin:bronze", 7, 1.2f, 6.4f, 0, 15.4f, 0, 0.5f);
                rig.Bone("head", "body", 0, 16, 0.4f).Box("cloth:marble", 8.6f, 9, 8.4f, 0, 3.8f, -0.6f, 0.65f).Box("marble:marble", 6, 7, 2.4f, 0, 3.4f, 3.4f, 0.4f).Box("glow:cyan", 5.4f, 1.4f, 1, 0, 4.2f, 4.5f).Box("skin:bronze", 9.4f, 1.2f, 9, 0, 6.6f, -0.4f, 0.5f).Box("glow:gold", 1.2f, 3, 1.2f, -3.4f, 8.4f, 1, 0, 0.2f).Box("glow:gold", 1.2f, 4, 1.2f, 0, 8.8f, 1.6f, 0, 0.2f).Box("glow:gold", 1.2f, 3, 1.2f, 3.4f, 8.4f, 1, 0, 0.2f);
                rig.Bone("armR", "body", 5.4f, 13, 1).Box("cloth:marble", 3, 7, 3, 0, -2.6f, 0, 0.5f).Box("glow:cyan", 5, 5, 5, 0, -8.6f, 0, 0.9f).Box("glow:neon", 6.4f, 0.8f, 6.4f, 0, -8.6f, 0, 0.4f);
                rig.Bone("armL", "body", -5.4f, 13, 1).Box("cloth:marble", 3, 7, 3, 0, -2.6f, 0, 0.5f);
                root.Box("stone:marble", 18, 1.6f, 16, 0, 0.4f, 0, 0.1f);
                break;
            case "ajax": // half knight, half hoplite
                body.Box("plate:steel", 11, 9, 8, 0, 11, 0, 0.3f, 1.12f).Box("skin:bronze", 8, 5, 1, 0, 12, 4.2f, 0.4f).Box("cloth:royal", 10, 5, 7.6f, 0, 5.4f, 0, 0, 0.9f).Box("plate:steel", 3.4f, 5, 4, -2.6f, 2.2f, 0.4f, 0.2f).Box("plate:steel", 3.4f, 5, 4, 2.6f, 2.2f, 0.4f, 0.2f).Box("cloth:royal", 11, 13, 1.2f, 0, 8.6f, -4.6f, 0, 0.8f, rx: 8);
                rig.Bone("head", "body", 0, 15.6f, 0).Box("plate:bronze", 8, 8.6f, 8, 0, 3.8f, 0, 0.4f).Box("skin:night", 5.4f, 3, 1, 0, 4, 3.8f).Box("glow:cyan", 5, 1.2f, 1.2f, 0, 4.4f, 3.9f).Box("skin:bronze", 1.2f, 5, 1.6f, 0, 2.6f, 4).Box("glow:neon", 1.8f, 5, 11, 0, 9.6f, -1, 0.5f);
                rig.Bone("armR", "body", 6.8f, 14, 1).Box("plate:steel", 3.4f, 7, 3.4f, 0, -2.6f, 0, 0.5f).Box("skin:bark", 1, 24, 1, 0, -6, 1, rx: 72).Box("glow:cyan", 2, 5, 1, 0, -9.6f, 14, 0, 0.1f, rx: 72);
                rig.Bone("armL", "body", -6.8f, 14, 1).Box("plate:steel", 3.4f, 7, 3.4f, 0, -2.6f, 0, 0.5f).Box("skin:bronze", 10, 10, 1.6f, -1, -3.6f, 3, 0.6f).Box("glow:neon", 3.4f, 3.4f, 2, -1, -3.6f, 3.2f, 0, 1, rz: 45);
                break;
            case "k7": // a scrap dealer on one wheel
                body.Box("plate:rust", 12, 10, 9, 0, 9, 0, 0.12f).Box("vent:carbon", 8, 5, 1, 0, 8, 4.6f).Box("skin:gold", 12.4f, 1.4f, 9.4f, 0, 13, 0, 0.1f).Box("skin:night", 7, 7, 5, 0, 3.2f, 0, 0.8f).Box("skin:steel", 3, 3, 5.6f, 0, 3.2f, 0, 0.6f).Box("plate:hull", 9, 8, 6, -1, 11, -7, 0.1f, 1, rz: 8).Box("cable:rust", 1.6f, 8, 1.6f, -5, 16, -6, 0.3f, 1, rz: 20);
                rig.Bone("head", "body", 0, 14, 0.4f).Box("cable:steel", 2, 4, 2, 0, 1, 0).Box("plate:hull", 9, 6.4f, 7, 0, 5.4f, 0, 0.25f).Box("skin:night", 5.4f, 5, 1, 0, 5.4f, 3.4f, 0.6f).Box("glow:amber", 3.4f, 3.4f, 1.6f, 0, 5.4f, 3.6f, 0.7f).Box("skin:steel", 0.8f, 5, 0.8f, 3.4f, 10, 0).Box("glow:rose", 1.8f, 1.8f, 1.8f, 3.4f, 12.8f, 0, 0.6f);
                rig.Bone("armR", "body", 7, 12, 1).Box("cable:steel", 2, 8, 2, 0, -3, 0, 0.4f).Box("skin:gold", 4.4f, 2, 3, 0, -7.4f, 0).Box("skin:steel", 1.2f, 3.6f, 2, -1.6f, -9.6f, 0).Box("skin:steel", 1.2f, 3.6f, 2, 1.6f, -9.6f, 0);
                rig.Bone("armL", "body", -7, 12, 1).Box("cable:steel", 2, 8, 2, 0, -3, 0, 0.4f).Box("plate:hull", 5, 4, 5, 0, -8, 1, 0.1f);
                root.Box("plate:carbon", 7, 5, 6, -13, 2.4f, 2, 0, 1, ry: 20).Box("glow:cyan", 3, 1.2f, 3, -13, 5.4f, 2, 0, 1, ry: 20).Box("plate:hull", 6, 1, 5, 11, 0.6f, 4, 0, 1, ry: -30);
                break;
            default: // Nara and the flag she planted
                body.Box("cloth:hull", 10, 10, 7.6f, 0, 9.6f, 0, 0.5f).Box("plate:carbon", 5, 3.4f, 1.4f, 0, 10, 4).Box("glow:cyan", 1.2f, 1.2f, 1.6f, -1.2f, 10.4f, 4.2f).Box("glow:rose", 1.2f, 1.2f, 1.6f, 1.2f, 10.4f, 4.2f).Box("cloth:hull", 3.8f, 6, 4.2f, -2.5f, 3.2f, 0, 0.5f).Box("cloth:hull", 3.8f, 6, 4.2f, 2.5f, 3.2f, 0, 0.5f).Box("skin:amber", 4.4f, 2, 5.4f, -2.5f, 1, 0.6f, 0.4f).Box("skin:amber", 4.4f, 2, 5.4f, 2.5f, 1, 0.6f, 0.4f).Box("plate:hull", 9, 10, 4.4f, 0, 11, -5.4f, 0.2f);
                rig.Bone("head", "body", 0, 14.6f, 0.2f).Box("skin:snow", 9.6f, 9, 9.4f, 0, 4, 0, 0.8f).Box("skin:amber", 7, 5.4f, 2, 0, 4.2f, 4, 0.6f).Box("skin:snow", 2, 1, 1, -1.6f, 5.6f, 4.8f).Box("skin:night", 0.7f, 4, 0.8f, 1.8f, 4, 4.9f, 0, 1, rz: 28).Box("skin:night", 0.7f, 2.6f, 0.8f, 2.6f, 3, 4.8f, 0, 1, rz: -36);
                rig.Bone("armR", "body", 5.8f, 13, 0.6f).Box("cloth:hull", 3.2f, 7, 3.2f, 0, -2.6f, 0, 0.6f).Ball("skin:amber", 3.2f, 0, -6.4f, 0);
                rig.Bone("armL", "body", -5.8f, 13, 0.6f).Box("cloth:hull", 3.2f, 7, 3.2f, 0, -2.6f, 0, 0.6f).Ball("skin:amber", 3.2f, 0, -6.4f, 0);
                root.Box("skin:steel", 1, 26, 1, 13, 13, 0, 0, 1, rz: -4).Box("cloth:amber", 10, 6.4f, 0.8f, 9, 22, 0, 0, 1, rz: -4).Box("glow:cyan", 3, 3, 1.2f, 9, 22, 0, 0.6f);
                break;
        }
        return rig.Clip("move", "beckon");
    }

    private static Canvas BadgerFace(int w, int h)
    {
        Canvas c = Sheet.On("fur:snow", w, h);
        foreach (int side in new[] { -1, 1 })
        {
            int x = w / 2 + side * 4;
            c.Fill(x - 1, 0, 3, h - 3, R("night")[1]);
            c.Fill(x, h / 2 - 2, 1, 2, White);
        }
        c.Fill(w / 2 - 1, h / 2 + 1, 3, 2, Ink);
        c.Fill(w / 2 - 2, h / 2 + 4, 5, 1, R("rose")[1]);
        return c;
    }
}
