using SpriteGen;

namespace ModelGen;

/// <summary>
/// The minibosses of the events: a crooked giant with javelins, five hooded walkers, two brothers with two heads each, and the young of the six bosses.
/// One body for each kind; what changes from map to map is the cloth, the metal and the colours.
/// </summary>
internal static partial class Models
{
    /// <summary>Skin, hair, cloth and spear of the giant of each map.</summary>
    private static readonly Dictionary<string, string[]> Giants = new()
    {
        ["cabos"] = ["skin:peach", "fur:bark", "cloth:ruin", "glow:fire"], ["deserto"] = ["marble:marble", "stone:ivy", "cloth:royal", "glow:neon"], ["nucleo"] = ["plate:rust", "cable:carbon", "cloth:night", "glow:cyan"],
    };
    /// <summary>Robe and lining of the walkers of each map. The sash and the eyes tell one from the other.</summary>
    private static readonly Dictionary<string, string[]> Orders = new()
    {
        ["cabos"] = ["cloth:night", "skin:gold"], ["deserto"] = ["cloth:marble", "skin:bronze"], ["nucleo"] = ["cloth:carbon", "skin:hull"],
    };
    private static readonly string[] Sashes = ["ember", "water", "leaf", "amber", "royal"];
    /// <summary>What the two heads of each brother are made of, from left to right.</summary>
    private static readonly Dictionary<string, string[]> Brothers = new()
    {
        ["cabos_1"] = ["fire", "water"], ["cabos_2"] = ["earth", "air"], ["deserto_1"] = ["air", "fire"], ["deserto_2"] = ["water", "earth"], ["nucleo_1"] = ["fire", "earth"], ["nucleo_2"] = ["air", "water"],
    };
    /// <summary>The colours of the young ones, in place of those of the boss they grow into.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Young = new()
    {
        ["boss"] = new() { ["moss"] = "royal", ["rose"] = "amber", ["fire"] = "cyan" }, ["boss_thorn"] = new() { ["rose"] = "ivy", ["gold"] = "blossom" },
        ["boss_pharaoh"] = new() { ["dune"] = "ice", ["gold"] = "neon", ["steel"] = "marble" }, ["boss_worm"] = new() { ["dune"] = "leaf", ["ruin"] = "plum", ["gold"] = "neon" },
        ["boss_zero"] = new() { ["ice"] = "autumn", ["frost"] = "rust", ["snow"] = "bone" }, ["boss_cooler"] = new() { ["steel"] = "rose", ["ice"] = "gold" },
    };

    public static IEnumerable<string> CaptainNames =>
    [
        .. Giants.Keys.Select(m => "e_titan_" + m), .. Orders.Keys.SelectMany(m => Enumerable.Range(1, 5).Select(i => $"e_order_{m}_{i}")), .. Brothers.Keys.Select(b => "e_cyclops_" + b),
        .. Young.Keys.Select(b => "boss_young" + (b == "boss" ? "_root" : b[4..])),
    ];

    public static Rig Captain(Sheet s, string id)
    {
        if (id.StartsWith("boss_young", StringComparison.Ordinal))
        {
            string old = id == "boss_young_root" ? "boss" : "boss" + id["boss_young".Length..];
            Ramps.Dye = Young[old];
            var small = new Rig(s, 0.62f, fine: true);
            small.Bone("root", null, 0, 0, 0);
            Rig young = Boss(s, small, old);
            Ramps.Dye = null;
            return young;
        }
        string[] name = id.Split('_');
        var rig = new Rig(s, name[1] == "titan" ? 1.35f : name[1] == "order" ? 1.25f : 1.05f);
        rig.Bone("root", null, 0, 0, 0);
        return name[1] switch { "titan" => Giant(s, rig, name[2]), "order" => Walker(rig, name[2], int.Parse(name[3]) - 1), _ => Cyclops(s, rig, name[2] + "_" + name[3]) };
    }

    /// <summary>Ugly on purpose: a small brow, a mouth too wide, a paunch, one shoulder higher than the other and arms down to the knees.</summary>
    private static Rig Giant(Sheet s, Rig rig, string map)
    {
        string[] look = Giants[map];
        (string skin, string hair, string cloth, string tip) = (look[0], look[1], look[2], look[3]);
        Part body = rig.Bone("body", "root", 0, 17, 0).Box(skin, 17, 17, 12, 0, 13, -1, 0.6f, 1.15f).Box(skin, 19, 14, 16, 0, 4, 1.6f, 0.9f).Box("skin:night", 1.6f, 1.6f, 1, 0, 3.4f, 9.4f, 0.8f)
            .Box(cloth, 18, 6, 14, 0, -2.6f, 0.4f, 0.4f, 0.85f).Box(cloth, 8, 10, 2, 0, -7, 6.4f, 0.2f, 1.2f).Box("rope:gold", 19, 2, 15, 0, 0.6f, 0.4f, 0.6f)
            .Box(skin, 9, 8, 9, -9, 20, -1, 0.8f).Box(skin, 8, 7, 8, 9, 18, -1, 0.8f);
        for (int i = 0; i < 4; i++) body.Box("rope:bark", 1.2f, 30, 1.2f, -5 + i * 2.6f, 16, -8.4f, rz: 14 + i * 3).Spike(tip, 2.6f, 5, -9 + i * 2 - i * 0.6f, 30 - i, -8.4f, 0, 14 + i * 3, depth: 1.4f); // spare javelins
        Part head = rig.Bone("head", "body", 0, 21, 3).Box(skin, 14, 15, 13, 0, 6.4f, 0, 0.6f, 0.78f, front: Picture(s, "face_giant_" + map, 14, 15, (w, h) => GiantFace(skin, w, h)))
            .Box(skin, 4, 4.4f, 5, 0.6f, 5.4f, 7, 0.8f, rz: 12).Box(skin, 13, 4, 5, 0, -0.4f, 3, 0.6f).Box(hair, 12, 4, 11, 0, 13.4f, -1.6f, 0.8f);
        foreach (int side in Sides)
        {
            head.Box(skin, 2, 5.4f, 4, side * 7.6f, 6, -0.6f, 0.6f, rz: side * 14);
            for (int i = 0; i < 3; i++) head.Spike(hair, 4, 9 + i * 1.6f, side * (3 + i * 1.6f), 13 - i * 2, -3 - i, -30, -side * (120 + i * 22), taper: 0.2f, depth: 2);
            Part arm = rig.Bone(side < 0 ? "armL" : "armR", "body", side * 12.4f, side < 0 ? 19 : 17, 0).Box(skin, 6, 14, 6, side * 0.6f, -6, 0, 0.6f).Box(skin, 5.4f, 14, 5.4f, side, -17.4f, 1.4f, 0.6f).Box("rope:gold", 6.4f, 2.4f, 6.4f, side, -20.4f, 1.6f, 0.6f).Box(skin, 6.4f, 6.4f, 6, side, -25, 2, 0.8f);
            if (side > 0) arm.Box("rope:bark", 1.8f, 46, 1.8f, 1, -25, 4, rx: 90).Spike(tip, 5, 11, 1, -25, 26, 90, taper: 0.05f, depth: 2).Box("skin:steel", 3.4f, 3.4f, 3.4f, 1, -25, 25, 0.3f);
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * 5.4f, -4, 0).Box(skin, 7, 9, 7.6f, 0, -3, 0, 0.6f).Box(skin, 6, 7, 6.4f, 0, -9, 0, 0.5f).Box(skin, 7.4f, 3.4f, 11, 0, -11.4f, 2, 0.6f);
        }
        return rig.Clip("move", "stomp").Clip("cast", "hurl").Clip("slam", "bossslam");
    }

    private static Canvas GiantFace(string skin, int w, int h)
    {
        Canvas c = Sheet.On(skin, w, h);
        // Two small eyes that do not match, and teeth from ear to ear.
        c.Fill(w / 2 - 7, h * 30 / 100, 5, 4, Ink); c.Fill(w / 2 - 6, h * 30 / 100 + 1, 3, 2, White); c[w / 2 - 5, h * 30 / 100 + 1] = Ink;
        c.Fill(w / 2 + 3, h * 26 / 100, 4, 5, Ink); c.Fill(w / 2 + 4, h * 26 / 100 + 1, 2, 3, White); c[w / 2 + 5, h * 26 / 100 + 2] = Ink;
        int top = h * 62 / 100;
        c.Fill(2, top, w - 4, 6, Ink);
        c.Fill(1, top - 1, 2, 3, Ink); c.Fill(w - 3, top - 1, 2, 3, Ink);
        for (int x = 3; x < w - 4; x += 3) { c.Fill(x, top + 1, 2, 2, White); if (x % 2 == 1) c.Fill(x, top + 4, 2, 1, White); }
        return c;
    }

    /// <summary>A robe that floats, with a deep hood under a broken halo of metal.</summary>
    private static Rig Walker(Rig rig, string map, int who)
    {
        (string robe, string lining) = (Orders[map][0], Orders[map][1]);
        string sash = "skin:" + Sashes[who], glow = "glow:" + Sashes[who];
        Part body = rig.Bone("body", "root", 0, 3, 0).Box(robe, 13, 15, 11, 0, 6.4f, 0, 0.45f, 0.62f).Box(lining, 13.6f, 1.6f, 11.6f, 0, -0.6f, 0, 0.5f)
            .Box(robe, 9.4f, 7, 7, 0, 14.4f, 0, 0.55f).Box(sash, 9.8f, 2.4f, 7.8f, 0, 10.4f, 0, 0.5f).Box(sash, 2.8f, 9.4f, 1, 2, 5.6f, 5.2f, 0.1f, rx: -12).Box(glow, 2, 2, 1, 0, 14.6f, 3.6f, rz: 45);
        body.Box(robe, 11.6f, 4, 9, 0, 18, -0.6f, 0.5f, 1.2f).Box(lining, 12.2f, 0.9f, 9.6f, 0, 20.2f, -0.6f, 0.5f); // the collar
        Part head = rig.Bone("head", "body", 0, 18, 0.4f).Box(robe, 9, 9, 9, 0, 4.4f, -0.4f, 0.65f).Spike(robe, 6, 7, 0, 7, -1.6f, -44, taper: 0.1f, round: 0.4f).Box("skin:night", 6.4f, 6, 2, 0, 3.8f, 3.6f, 0.6f);
        foreach (int side in Sides) head.Box(glow, 1.7f, 1, 1, side * 1.5f, 4.2f, 4.6f, rz: side * 18);
        // Each one wears a different sign over the head, so that the shape tells them apart as well as the colour.
        Part ring = rig.Bone("ring", "head", 0, 12.4f, -1);
        for (int i = 0; i < who + 2; i++)
        {
            float a = i * MathF.Tau / (who + 2);
            ring.Box(i == 0 ? glow : lining, 2.2f, 1.2f, 2.2f, MathF.Sin(a) * 5.4f, 0, MathF.Cos(a) * 5.4f, ry: a * 180 / MathF.PI + 45);
        }
        foreach (int side in Sides)
            rig.Bone(side < 0 ? "armL" : "armR", "body", side * 5.4f, 16, 0).Box(robe, 4.4f, 9, 4.8f, side * 1.2f, -4, 0.6f, 0.3f, 0.6f, rz: side * 14).Box(lining, 4.8f, 1, 5.2f, side * 2.3f, -8.2f, 0.6f, 0.3f, rz: side * 14).Ball(glow, 2.6f, side * 2.6f, -9.6f, 1);
        return rig.Clip("move", "glide").Clip("cast", "chant").Clip("slam", "chant").Clip("charge", "glide").Clip("always", "halo");
    }

    private static readonly Dictionary<string, (string Skin, string Glow, string Iris)> Elements = new()
    {
        ["fire"] = ("rock:ember", "glow:fire", "fire"), ["water"] = ("scale:water", "glow:ice", "ice"), ["earth"] = ("rock:earth", "glow:gold", "gold"), ["air"] = ("fur:marble", "glow:cyan", "cyan"),
    };

    /// <summary>A stout ogre with two necks. Each head has one eye, a horn and an element of its own.</summary>
    private static Rig Cyclops(Sheet s, Rig rig, string which)
    {
        string[] of = Brothers[which];
        string hide = which[^1] == '1' ? "fur:ruin" : "fur:frost", metal = which.StartsWith("cabos", StringComparison.Ordinal) ? "plate:bronze" : which.StartsWith("deserto", StringComparison.Ordinal) ? "plate:marble" : "plate:hull";
        Part body = rig.Bone("body", "root", 0, 11, 0).Box(hide, 24, 15, 14, 0, 11, 0, 0.6f, 1.1f).Box("skin:bark", 18, 10, 13, 0, 3, 0.6f, 0.7f).Box("cloth:night", 18, 7, 13, 0, -1.6f, 0, 0.3f, 0.85f).Box(metal, 7, 5, 1.6f, 0, 1.4f, 7, 0.3f).Box("rope:gold", 3, 19, 15, 0, 10, 0, 0.3f, rz: 40);
        foreach (int side in Sides)
        {
            (string skin, string glow, string iris) = Elements[of[side < 0 ? 0 : 1]];
            Part head = rig.Bone(side < 0 ? "hydraL" : "hydraR", "body", side * 6.4f, 17, 1.4f).Spike(skin, 6, 7, 0, -1, 0, 6, -side * 16, taper: 0.9f, round: 0.5f)
                .Box(skin, 11, 11, 10.4f, side * 1.8f, 9, 0.6f, 0.65f, front: Picture(s, "face_cyclops_" + of[side < 0 ? 0 : 1], 11, 11, (w, h) => Sheet.GreatEye(skin, w, h, R(iris), false, 0.34f, true)))
                .Spike("skin:bone", 3.4f, 8, side * 1.8f, 14, 2, 24, 0, taper: 0.05f).Box(skin, 3, 4, 3, side * 7.4f, 8.6f, 0, 0.6f);
            for (int i = -1; i <= 1; i++) head.Spike(glow, 3, 6.4f - MathF.Abs(i), side * 1.8f + i * 3, 13, -2.4f, -34, -i * 24, taper: 0.1f, depth: 2);
            Part arm = rig.Bone(side < 0 ? "armL" : "armR", "body", side * 14, 15, 0).Box(hide, 6.4f, 9, 6.4f, 0, -4, 0, 0.6f).Box(skin, 5.8f, 8, 5.8f, 0, -10.4f, 0.8f, 0.5f).Box(metal, 7, 3.4f, 7, 0, -12, 0.8f, 0.4f).Box(skin, 7.4f, 7, 7.4f, 0, -16, 1.4f, 0.8f);
            if ((side > 0) == (which[^1] == '1')) arm.Box("rope:bark", 2.6f, 20, 2.6f, 0, -16, 8, 0.4f, rx: 74).Box(metal, 8, 9, 8, 0, -13.6f, 19, 0.5f, rx: 74).Box(glow, 4, 10, 4, 0, -13.6f, 19.4f, 0.3f, rx: 74);
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * 5.6f, -3, 0).Box(hide, 7.6f, 7, 8, 0, -1.6f, 0, 0.6f).Box("skin:night", 7.4f, 4, 9.4f, 0, -6, 1, 0.4f);
        }
        return rig.Clip("move", "march").Clip("cast", "bosscast").Clip("slam", "bossslam");
    }
}
