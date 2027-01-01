using SpriteGen;

namespace ModelGen;

/// <summary>Every body in the game, facing +Z (towards the camera). One unit is one virtual pixel.</summary>
internal static partial class Models
{
    private const uint Ink = Sheet.Ink, White = Sheet.White;
    private static uint[] R(string ramp) => Ramps.All[Ramps.Dyed(ramp)];
    private static int Texels(float units) => Math.Max(4, (int)MathF.Round(units * 1.5f));

    private static string Picture(Sheet s, string name, float w, float h, Func<int, int, Canvas> draw) => s.Add(Ramps.Dye is null ? name : name + "_" + Ramps.Tag, draw(Texels(w), Texels(h)));

    // ---- The player's monsters ----------------------------------------------------------------------------------

    /// <summary>Form 0 is the young monster, 1-2 the first evolutions, 3-4 the final ones.</summary>
    public static Rig Monster(Sheet s, int kind, int form)
    {
        if (kind == 5) return Marombyte(s, form);
        string hide = kind switch { 0 => "plum", 1 => "teal", 2 => "snow", 3 => "moss", _ => "steel" };
        string crest = kind switch { 0 => "fire", 1 => "gold", 2 => "ice", 3 => "gold", _ => "rose" };
        if (form == 2) (hide, crest) = (crest, hide);
        if (form == 3) hide = kind switch { 0 => "rose", 1 => "steel", 2 => "ice", 3 => "teal", _ => "plum" };
        if (form == 4) { hide = kind switch { 0 => "gold", 1 => "plum", 2 => "steel", 3 => "rose", _ => "snow" }; crest = kind == 2 ? "ice" : "fire"; }
        string belly = kind == 2 ? "ice" : hide == "gold" ? "snow" : "gold";
        var rig = new Rig(s, form == 0 ? 1 : form < 3 ? 1.16f : 1.32f, fine: true);
        int mood = form == 0 ? 0 : form < 3 ? 1 : 2;
        string id = $"face_{kind}_{form}";
        switch (kind)
        {
            case 0: Brasito(s, rig, hide, crest, belly, form, mood, id); break;
            case 1: Voltik(s, rig, hide, crest, belly, form, mood, id); break;
            case 2: Nevi(s, rig, hide, crest, form, mood, id); break;
            case 3: Glub(s, rig, hide, crest, belly, form, mood, id); break;
            default: Zunzo(s, rig, hide, crest, form, mood, id); break;
        }
        if (kind == 4) Grow(rig, head: 0.8f, legs: 1.15f, chest: 1, arms: 1);
        else Grow(rig, head: kind == 3 ? 0.68f : 0.66f, legs: kind == 3 ? 1.5f : 1.45f, chest: 1.18f, arms: 1.25f);
        if (form > 2)
        {
            // The final forms keep two companions in orbit.
            string orb = kind == 2 ? "crystal:ice" : "glow:" + (crest == "steel" ? "teal" : crest);
            foreach (int side in new[] { -1, 1 })
                rig.Bone(side < 0 ? "orbL" : "orbR", "root", side * 11.5f, 15, -3).Ball(orb, 3.6f).Box("plate:steel", 4.8f, 1, 4.8f, round: 0.4f);
        }
        return rig.Clip("idle", kind == 4 ? "hover" : "idle").Clip("walk", kind switch { 3 => "hop", 4 => "fly", _ => "walk" })
            .Clip("attack", "attack").Clip("roll", "roll").Clip("ult", "ult").Clip("win", "win").Clip("lose", "lose").Clip("stance", kind == 4 ? "idle" : "stance").Clip("always", kind == 4 ? "flap" : "");
    }

    /// <summary>From the sketch's baby proportions to those of a fighter: a smaller head over a taller body with longer limbs.</summary>
    private static void Grow(Rig rig, float head, float legs, float chest, float arms)
    {
        static void Stretch(Part part, float by)
        {
            foreach (Shape shape in part.Shapes)
            {
                shape.At[1] *= by;
                // Only what stands upright grows; a tilted spike would be bent.
                if (shape.Rot.All(r => MathF.Abs(r) < 15) && shape.Size[1] > 2 * part.Scale) shape.Size[1] *= by;
            }
        }

        var inHead = new bool[rig.Parts.Count];
        for (int i = 0; i < rig.Parts.Count; i++)
        {
            Part part = rig.Parts[i];
            bool under = part.Parent >= 0 && inHead[part.Parent], onBody = part.Parent >= 0 && rig.Parts[part.Parent].Name == "body";
            inHead[i] = under || part.Name == "head";
            if (under) part.Pivot = [.. part.Pivot.Select(v => v * head)];
            if (inHead[i])
                foreach (Shape shape in part.Shapes) (shape.Size, shape.At) = ([.. shape.Size.Select(v => v * head)], [.. shape.At.Select(v => v * head)]);
            if (onBody) part.Pivot[1] *= part.Name.StartsWith("leg", StringComparison.Ordinal) ? 1 : chest;
            if (part.Name.StartsWith("leg", StringComparison.Ordinal)) Stretch(part, legs);
            if (part.Name.StartsWith("arm", StringComparison.Ordinal)) Stretch(part, arms);
        }
        Part body = rig.Parts.Single(p => p.Name == "body"), leg = rig.Parts.Single(p => p.Name == "legL");
        Stretch(body, chest);
        if (chest > 1)
        {
            (body.Shapes[0].Taper, body.Shapes[0].Size[0]) = (1.2f, body.Shapes[0].Size[0] * 0.9f); // a chest over a waist, not a pear
            body.Shapes[1].At[2] += body.Scale; // the belly's plate stays in front of it
        }
        body.Pivot[1] -= leg.Shapes[^1].At[1] * (1 - 1 / legs); // the feet stay on the floor
    }

    private static void Arms(Rig rig, string skin, string hand, float x, float y, bool evolved, string claw = "glow:gold")
    {
        foreach (int side in new[] { -1, 1 })
        {
            Part arm = rig.Bone(side < 0 ? "armL" : "armR", "body", side * x, y, 0.4f).Box(skin, 2.8f, 5, 2.8f, side * 0.3f, -1.8f, 0, 0.8f).Ball(hand, 3.2f, side * 0.4f, -4.4f, 0.3f);
            if (evolved) arm.Box(claw, 1.6f, 4, 1.6f, side * 1.8f, -2, -0.6f, 0, 0.15f, rz: -side * 70);
        }
    }

    private static void Legs(Rig rig, string skin, string foot, float x, float length)
    {
        foreach (int side in new[] { -1, 1 })
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * x, 0.8f, 0).Box(skin, 3.6f, length + 1, 3.8f, 0, -length / 2 - 0.2f, 0, 0.7f)
                .Box(foot, 4, 2, 5.4f, 0, -4.1f + (length - 4) * -0.5f, 0.9f, 0.6f);
    }

    private static void Shoulders(Rig rig, string plate, string spike)
    {
        foreach (int side in new[] { -1, 1 })
            rig.Parts[1].Box(plate, 4.6f, 3, 5, side * 5.6f, 6.2f, 0, 0.5f, rz: -side * 14).Box(spike, 1.8f, 5, 1.8f, side * 7, 8.6f, 0, 0, 0.12f, rz: -side * 36);
    }

    private static Canvas Snout(string skin, int w, int h)
    {
        Canvas c = Sheet.On(skin, w, h);
        c[w / 2 - 2, 1] = Ink; c[w / 2 + 1, 1] = Ink;
        c.Fill(w / 2 - 3, h - 3, 6, 1, Ink);
        c[w / 2 - 3, h - 2] = White; c[w / 2 + 2, h - 2] = White;
        return c;
    }

    // ---- Painted faces -----------------------------------------------------------------------------------------

    private static Canvas HoodFace(int w, int h)
    {
        Canvas c = Sheet.On("cloth:steel", w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w / 2f) / (w * 0.36f), dy = (y + 0.5f - h * 0.58f) / (h * 0.36f);
                if (dx * dx + dy * dy < 1) c[x, y] = Ink;
            }
        foreach (int side in new[] { -1, 1 }) { int big = Math.Max(2, w / 6), x = w / 2 + (side < 0 ? -big - w / 12 : w / 12); c.Fill(x, h / 2, big, Math.Max(2, big * 2 / 3), Sheet.Glow(R("gold")[4])); }
        return c;
    }

    private static Canvas PharaohChest(int w, int h)
    {
        Canvas c = Sheet.On("stone:dune", w, h);
        for (int y = h * 4 / 10; y < h - 4; y += 5) { c.Fill(5, y, w - 10, 2, Ink); c.Fill(6, y, 3, 1, Sheet.Glow(R("teal")[4])); c.Fill(w - 12, y, 2, 1, Sheet.Glow(R("fire")[3])); }
        return c;
    }

    private static Canvas PharaohFace(int w, int h)
    {
        Canvas c = Sheet.On("skin:steel", w, h);
        foreach (int side in new[] { -1, 1 })
        {
            int x = w / 2 + side * w / 4 - 4 + (side < 0 ? 1 : 0);
            c.Fill(x - 1, 8, 9, 7, Ink); c.Fill(x, 9, 7, 5, Sheet.Glow(R("fire")[3])); c.Fill(x + 2, 9, 3, 5, Ink); c.Fill(x + 3, 10, 1, 2, White);
            c.Fill(side < 0 ? x - 4 : x + 7, 14, 4, 2, R("gold")[2]); c.Fill(x, 5, 8, 2, R("gold")[1]);
        }
        c.Fill(w / 2 - 7, h - 6, 14, 3, Ink); for (int x = w / 2 - 6; x < w / 2 + 6; x += 3) c.Fill(x, h - 6, 2, 2, White);
        return c;
    }

    private static Canvas WormMouth(int w, int h)
    {
        Canvas c = Sheet.On("scale:dune", w, h);
        float cx = w / 2f, cy = h * 0.52f, r = h * 0.4f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - cx) / 1.25f, dy = y + 0.5f - cy, d = MathF.Sqrt(dx * dx + dy * dy), a = MathF.Atan2(dy, dx);
                if (d > r) continue;
                bool tooth = (a * 14 / MathF.Tau + 14) % 1 < 0.6f;
                c[x, y] = d > r * 0.92f ? Ink : d > r * 0.62f && tooth ? White : d < r * 0.3f ? Sheet.Glow(R("fire")[2]) : d < r * 0.45f ? R("rose")[0] : Ink;
            }
        return c;
    }

    // ---- Structures ---------------------------------------------------------------------------------------------

    public static Rig Tower(Sheet s, int kind)
    {
        string ramp = kind switch { 0 => "gold", 1 => "ice", 2 => "moss", 3 => "rose", _ => "fire" };
        string glow = "glow:" + ramp;
        var rig = new Rig(s);
        Part mast = rig.Bone("root", null, 0, 0, 0).Box("plate:steel", 17, 3, 17, 0, 1.5f, 0, 0.1f, 0.86f).Box("skin:" + ramp, 11, 1.6f, 11, 0, 3.6f, 0, 0.1f, 0.9f);
        foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
                mast.Box("plate:steel", 1.7f, 22, 1.7f, x * 3, 14, z * 3, rx: -z * 7, rz: x * 7).Box(glow, 1.8f, 1.8f, 1.8f, x * 6.4f, 3.6f, z * 6.4f, 0.3f);
        for (int i = 0; i < 3; i++) mast.Box("plate:steel", 8.6f - i * 1.7f, 1.2f, 8.6f - i * 1.7f, 0, 9 + i * 6, 0);
        mast.Box(glow, 1.4f, 22, 1.4f, 0, 14, 0);
        Part orb = rig.Bone("orb", "root", 0, 31, 0);
        Part ring = rig.Bone("ring", "root", 0, 31, 0);
        switch (kind)
        {
            case 1: // an arrow down from the cloud
                orb.Box(glow, 3, 7, 3, 0, 2.6f, 0).Box(glow, 9, 6, 3.4f, 0, -3, 0, 0, 0.1f, rx: 180);
                break;
            case 0: orb.Box("skin:gold", 9, 9, 2.4f, 0, 0, 0, 0.8f).Box(glow, 4, 5, 3.4f, 0, 0, 0, 0.2f).Box("plate:steel", 4, 1.8f, 4, 0, -6, 0); break;
            case 2: orb.Ball(glow, 7).Box("skin:moss", 1.6f, 11, 1.6f, 0, 0, 0, 0.4f); break;
            case 3: // skull and a black flag
                orb.Box("skin:snow", 8, 7, 7, 0, 1, 0, 0.7f, front: Picture(s, "skull", 8, 7, Skull)).Box("skin:snow", 5, 3, 4.6f, 0, -3, 0.6f, 0.2f);
                rig.Bone("flag", "root", 0, 24, 0).Box("cloth:night", 9, 6, 0.6f, 6, 0, 0).Box(glow, 3, 2, 0.9f, 6, 0, 0);
                break;
            default: // a caged ember
                orb.Ball(glow, 6);
                for (int i = 0; i < 4; i++) ring.Box("plate:gold", 1.2f, 11, 1.2f, MathF.Sin(i * MathF.PI / 2) * 5.4f, 0, MathF.Cos(i * MathF.PI / 2) * 5.4f);
                ring.Box("plate:gold", 12.4f, 1.4f, 12.4f, 0, 6, 0, 0.2f, 0.7f).Box("plate:gold", 12.4f, 1.4f, 12.4f, 0, -6, 0, 0.2f);
                return rig.Clip("move", "tower");
        }
        for (int i = 0; i < 8; i++) // a turning halo of dashes
        {
            float t = i * MathF.Tau / 8;
            ring.Box("skin:" + ramp, 4.4f, 1, 1.2f, MathF.Sin(t) * 8.4f, 0, MathF.Cos(t) * 8.4f, ry: t * 180 / MathF.PI);
        }
        return rig.Clip("move", "tower");
    }

    private static Canvas Skull(int w, int h)
    {
        Canvas c = Sheet.On("skin:snow", w, h);
        c.Fill(2, 4, 3, 4, Ink); c.Fill(w - 5, 4, 3, 4, Ink); c[3, 5] = Sheet.Glow(R("rose")[3]); c[w - 4, 5] = Sheet.Glow(R("rose")[3]); c.Fill(w / 2 - 1, 8, 2, 1, Ink);
        return c;
    }

    /// <summary>The pit a boss is called from: slabs of the floor of this map tipped up around it, and four claws of dark rock closing over the hole.</summary>
    public static Rig Pit(Sheet sheet, string world)
    {
        string slab = world switch { "deserto" => "stone:marble", "nucleo" => "plate:steel", _ => "stone:ivy" };
        var rig = new Rig(sheet);
        Part root = rig.Bone("root", null, 0, 0, 0);
        for (int i = 0; i < 13; i++)
        {
            float t = i * MathF.Tau / 13, wide = 6.5f + i * 7 % 5 * 0.9f, high = 3.2f + i * 5 % 4 * 1.3f, r = 18 + i * 3 % 4 * 0.7f;
            root.Box(i % 3 == 1 ? slab : "stone:night", wide, high, 5.5f, MathF.Sin(t) * r, high * 0.35f, MathF.Cos(t) * r, 0.12f, 0.82f, rx: -24 - i * 11 % 16, ry: t * 180 / MathF.PI);
        }
        for (int i = 0; i < 4; i++)
        {
            float t = i * MathF.PI / 2 + MathF.PI / 4, turn = t * 180 / MathF.PI, x = MathF.Sin(t), z = MathF.Cos(t), k = 1 - 0.12f * (i % 2);
            root.Box("stone:night", 7, 12 * k, 7, x * 20, 5, z * 20, 0.2f, 0.78f, ry: turn, rx: 10)
                .Box("stone:night", 5.4f, 11 * k, 5.4f, x * 19.6f, 13.5f * k, z * 19.6f, 0.2f, 0.66f, ry: turn, rx: -16)
                .Box("stone:night", 3.5f, 9 * k, 3.5f, x * 16.4f, 20.5f * k, z * 16.4f, 0.1f, 0.12f, ry: turn, rx: -42)
                .Box("glow:ember", 1.1f, 6, 0.8f, x * 16.6f, 9, z * 16.6f, 0, 0.5f, ry: turn, rx: -8);
        }
        return rig;
    }

    /// <summary>A Greek statue that holds out a light: mossy in the meadow, lit by neon in the ruins, and broken and afloat in space.</summary>
    public static Rig Statue(Sheet s, string world)
    {
        const string stone = "marble:marble";
        bool broken = world == "nucleo", neon = world == "deserto";
        var rig = new Rig(s);
        Part root = rig.Bone("root", null, 0, 0, 0)
            .Box("stone:" + (broken ? "hull" : "marble"), 17, 3, 17, 0, 1.5f, 0, 0.06f).Box(stone, 14, 5, 14, 0, 5, 0, 0.06f, 0.94f).Box("stone:" + (broken ? "hull" : "marble"), 15.4f, 1.8f, 15.4f, 0, 8.2f, 0, 0.06f)
            .Box("skin:gold", 7, 2.4f, 0.8f, 0, 5, 7);
        // In space the pieces came apart and hang where they were.
        float gap = broken ? 2.4f : 0;
        Part legs = rig.Bone("legs", "root", 0, 9, 0).Box(stone, 9.4f, 12, 7.6f, 0, 6, 0, 0.45f, 0.82f);
        for (int i = -2; i <= 2; i++) legs.Box("cloth:marble", 1.3f, 11.4f, 1.2f, i * 1.8f, 5.8f, 3.7f - MathF.Abs(i) * 0.3f, 0.5f, 0.8f, rz: i * 2);
        Part chest = rig.Bone("shards", "legs", 0, 12 + gap, 0).Box(stone, 8.6f, 9, 6.2f, 0, 4.4f, 0, 0.45f, 1.16f).Box("cloth:marble", 2.6f, 11, 7, 0.6f, 4.4f, 0, 0.4f, rz: 38).Box("skin:gold", 8.8f, 1.2f, 6.6f, 0, 0.6f, 0, 0.4f);
        if (broken) chest.Box(stone, 3, 2.4f, 2.6f, 8, -2, -2, 0.2f, ry: 30, rz: 20).Box(stone, 2, 2.2f, 2, -8.4f, 1, 2, 0.2f, ry: 50, rx: 24).Box(stone, 1.6f, 1.4f, 1.8f, 5, -5, 5, 0.2f, ry: 12);
        // The head looks at who comes, with a wreath of gold.
        Part head = rig.Bone("head", "shards", 0, 9.6f + gap, 0.4f).Box(stone, 3, 3, 3, 0, 0, -0.2f, 0.5f).Box(stone, 6, 6.6f, 6, 0, 4, 0, 0.55f, front: Picture(s, "statue_face", 6, 6.6f, StatueFace))
            .Box("fur:marble", 6.8f, 3.4f, 6.2f, 0, 6.6f, -0.7f, 0.6f).Box("fur:marble", 5.6f, 5, 2.6f, 0, 4, -3, 0.6f);
        for (int i = 0; i < 8; i++) { float a = (i + 0.5f) * MathF.Tau / 8; if (MathF.Cos(a) < 0.95f) head.Box("skin:gold", 2.2f, 1.2f, 0.9f, MathF.Sin(a) * 3.5f, 5.9f, MathF.Cos(a) * 3.4f, 0.3f, ry: a * 180 / MathF.PI, rz: 24); }
        // One hand holds the cloth, the other is held out with the light.
        rig.Bone("armL", "shards", -5.4f, 7.6f, 0).Box(stone, 2.8f, 7, 2.8f, -0.8f, -3, 0, 0.5f, rz: -14).Box(stone, 2.5f, 5.4f, 2.5f, 0, -7, 1.8f, 0.5f, rx: -58);
        Part arm = rig.Bone("armR", "shards", 5.4f + gap * 0.6f, 7.6f, 0).Box(stone, 2.8f, 6, 2.8f, 0.6f, -2, 1, 0.5f, rx: -26, rz: 10).Box(stone, 2.5f, 7, 2.5f, 1.2f, -3.4f, 5, 0.5f, rx: -84).Box(stone, 3.4f, 1.2f, 3.6f, 1.2f, -2.8f, 9.4f, 0.5f);
        rig.Bone("orb", "armR", 1.2f, 1.4f, 9.6f).Ball("glow:gold", 4.4f);
        if (world == "cabos")
        {
            root.Box("fur:moss", 6, 1.6f, 5, -5, 9, 4.4f, 0.6f).Box("fur:moss", 2, 6, 1.4f, 6.8f, 5.6f, 5, 0.6f).Box("fur:moss", 7, 1.4f, 3, 3, 3.2f, 7.2f, 0.6f);
            legs.Box("fur:moss", 3, 5, 2, -3.4f, 3, 2.8f, 0.6f);
            chest.Box("fur:moss", 4, 1.6f, 4, -4, 8.8f, 0, 0.6f);
            arm.Box("fur:moss", 1.6f, 4.4f, 1, 1.6f, -6, 6, 0.6f);
        }
        if (neon)
            for (int side = -1; side <= 1; side += 2)
            {
                root.Box("glow:neon", 15.8f, 0.9f, 0.9f, 0, 8.2f, side * 7.7f).Box("glow:neon", 0.9f, 0.9f, 15.8f, side * 7.7f, 8.2f, 0);
                head.Box("glow:neon", 1.6f, 0.9f, 0.5f, side * 1.5f, 4.4f, 3);
            }
        // Cracks: dark lines on the stone, and more of them where it broke.
        (float X, float Y, float Turn)[] cracks = [(-2.4f, 7, 34), (-1.4f, 5, -28), (2.6f, 3, 40)];
        foreach ((float x, float y, float turn) in cracks[..(broken ? 3 : 2)]) chest.Box("skin:night", 0.5f, 2.8f, 0.4f, x, y, 3.3f, 0, rz: turn);
        return rig.Clip("move", broken ? "adrift" : "offering");
    }

    private static Canvas StatueFace(int w, int h)
    {
        Canvas c = Sheet.On("skin:marble", w, h);
        uint shade = R("marble")[0];
        int mid = w / 2, eye = h * 2 / 5;
        c.Fill(1, eye, Math.Max(1, mid - 2), 1, shade); c.Fill(mid + 1, eye, Math.Max(1, mid - 2), 1, shade);
        c.Fill(mid, eye, 1, h / 4, shade); c.Fill(mid - 1, h * 3 / 4, 3, 1, shade);
        return c;
    }

    public static Rig Structure(Sheet s, string id)
    {
        var rig = new Rig(s);
        Part root = rig.Bone("root", null, 0, 0, 0);
        switch (id)
        {
            case "zip": // a zipped folder that rattles
                root.Box("cloth:gold", 14, 8, 10, 0, 4, 0, 0.12f, front: Picture(s, "zip_front", 14, 8, (w, h) => Zipper(w, h))).Box("plate:steel", 14.6f, 1.2f, 10.6f, 0, 1, 0);
                rig.Bone("lid", "root", 0, 8, -5).Box("skin:gold", 14.6f, 3, 10.6f, 0, 1.4f, 5, 0.25f, 0.92f).Box("skin:gold", 5, 2, 9, -4, 3.4f, 4.4f, 0.1f).Box("plate:steel", 2, 3.6f, 1.6f, 0, 0, 10.6f, 0.3f);
                return rig.Clip("move", "jiggle");
            case "p_chest": // left by minibosses
            case "chest_boss": // left by bosses: bigger, crowned and with horns
            {
                bool boss = id == "chest_boss";
                float k = boss ? 1.3f : 1, w = 17 * k, d = 11 * k, h = 8 * k;
                string wood = boss ? "plate:plum" : "plate:rose", trim = "skin:gold", glow = boss ? "glow:rose" : "glow:gold";
                root.Box(wood, w, h, d, 0, h / 2, 0, 0.1f).Box(trim, w + 1, 1.6f * k, d + 1, 0, 0.8f * k, 0, 0.1f).Box(trim, w + 1, 1.4f * k, d + 1, 0, h - 0.7f * k, 0, 0.1f)
                    .Box(glow, w - 3 * k, 0.8f, d - 3 * k, 0, h + 0.1f, 0);
                foreach (int side in new[] { -1, 1 })
                    root.Box(trim, 2.2f * k, h, d + 1.2f, side * w * 0.34f, h / 2, 0, 0.1f);
                // The lid turns around its back edge.
                Part lid = rig.Bone("lid", "root", 0, h, -d / 2).Box(wood, w, 4.4f * k, d, 0, 2.4f * k, d / 2, 0.45f, 0.86f).Box(trim, w + 1, 1.4f * k, d + 1, 0, 0.7f * k, d / 2, 0.1f);
                foreach (int side in new[] { -1, 1 }) lid.Box(trim, 2.2f * k, 5 * k, d + 0.8f, side * w * 0.34f, 2.5f * k, d / 2, 0.45f, 0.86f);
                lid.Box(trim, 5 * k, 5 * k, 1.6f * k, 0, 0, d + 0.6f * k, 0.3f).Box(glow, 2 * k, 2.4f * k, 2 * k, 0, 0, d + 0.9f * k, 0.6f);
                if (boss)
                    foreach (int side in new[] { -1, 1 })
                        lid.Box("skin:snow", 2.6f, 8, 2.6f, side * (w / 2 + 1.4f), 6, d / 2, 0.2f, 0.1f, rz: -side * 28);
                return rig.Clip("move", "jiggle").Clip("rattle", "rattle").Clip("open", "unlid");
            }
            case "cache": // a bin of temporary files
                root.Box("vent:steel", 8, 8.6f, 8, 0, 4.3f, 0, 0.3f, 1.16f).Box("plate:steel", 10, 1.6f, 10, 0, 9, 0, 0.3f).Box("skin:snow", 5, 5, 0.8f, 1, 11, 0.6f, rz: -14, rx: 8).Box("skin:snow", 4, 4, 0.8f, -2, 10.6f, -1, rz: 18);
                return rig;
            case "copier":
                root.Box("plate:snow", 18, 9, 13, 0, 4.6f, 0, 0.1f).Box("plate:steel", 18.6f, 2.4f, 13.6f, 0, 10, 0, 0.15f).Box("skin:night", 10, 2, 1, 0, 5, 6.4f).Box("plate:steel", 12, 1, 5, 0, 3, 8.4f, rx: 10).Box("glow:moss", 1.4f, 1, 1.4f, 7, 11.4f, 4);
                rig.Bone("light", "root", 0, 11.4f, -0.6f).Box("glow:teal", 1.8f, 0.8f, 9, 0, 0, 0);
                rig.Bone("paper", "root", 0, 4.4f, 7).Box("skin:snow", 8, 0.6f, 6, 0, 0, 1.4f, rx: 10);
                return rig.Clip("move", "scan");
            case "seller": // a shady seller: hooded, only the eyes lit, always checking who comes
                rig.Bone("body", "root", 0, 0, 0).Box("cloth:night", 13, 15, 11, 0, 7, 0, 0.5f, 0.6f).Box("rope:gold", 9, 1.2f, 8, 0, 8, 0, 0.6f);
                rig.Bone("head", "body", 0, 13, 0.6f).Box("cloth:steel", 11, 10, 10, 0, 3.6f, 0, 0.75f, front: Picture(s, "seller_face", 11, 10, HoodFace)).Box("cloth:steel", 4, 6, 4, 0, 8, -3.6f, 0.4f, 0.2f, rx: -46);
                rig.Bone("armR", "body", 5.6f, 11, 1).Box("cloth:night", 3, 7, 3, 0, -2.6f, 0, 0.5f).Ball("skin:gold", 3, 0, -6.4f, 0).Box("glow:teal", 4, 4, 1.4f, 0, -9, 0, 0.1f);
                root.Box("plate:ruin", 9, 5, 7, -11, 2.5f, 2).Box("glow:rose", 2.4f, 2.4f, 2.4f, -12.4f, 6, 2, 0, ry: 30).Box("glow:gold", 2.4f, 2.4f, 2.4f, -9, 6, 3, 0.9f);
                return rig.Clip("move", "shifty");
            case "goal_node": // a dead network node
                root.Box("plate:steel", 17, 8, 13, 0, 4, 0, 0.1f, front: Picture(s, "node_front", 17, 8, NodeFront)).Box("vent:steel", 13, 3, 10, 0, 9, 0).Box("cable:rose", 3, 3, 12, -11, 1.4f, 2, 0.5f, ry: 60).Box("cable:teal", 3, 3, 12, 11, 1.4f, 2, 0.5f, ry: -60)
                    .Box("plate:steel", 1.6f, 14, 1.6f, -5, 16, -2).Box("plate:steel", 1.6f, 14, 1.6f, 5, 16, -2);
                rig.Bone("orb", "root", 0, 23, -2).Ball("glow:rose", 7);
                rig.Bone("ring", "root", 0, 23, -2).Box("plate:gold", 14, 1.2f, 1.6f, 0, 0, 0).Box("plate:gold", 1.6f, 1.2f, 14, 0, 0, 0);
                return rig.Clip("move", "tower");
            case "goal_backup": // a floppy disk
                root.Box("plate:teal", 14, 14, 2.6f, 0, 9, 0, 0.05f, front: Picture(s, "floppy", 14, 14, Floppy), back: Picture(s, "floppy_back", 14, 14, (w, h) => Sheet.On("plate:teal", w, h)));
                return rig.Clip("move", "turn");
            case "goal_guardian": // the sigil over a guardian
                root.Box("glow:rose", 5, 5, 5, 0, 0, 0, 0, ry: 45, rx: 45);
                rig.Bone("ring", "root", 0, 0, 0).Box("skin:gold", 2.4f, 6, 2.4f, 6, 0, 0, 0, 0.1f, rz: -90).Box("skin:gold", 2.4f, 6, 2.4f, -6, 0, 0, 0, 0.1f, rz: 90).Box("skin:gold", 2.4f, 6, 2.4f, 0, 0, 6, 0, 0.1f, rx: 90).Box("skin:gold", 2.4f, 6, 2.4f, 0, 0, -6, 0, 0.1f, rx: -90);
                return rig.Clip("move", "pulse");
        }
        throw new InvalidOperationException(id);
    }

    private static Canvas Zipper(int w, int h)
    {
        Canvas c = Sheet.On("cloth:gold", w, h);
        for (int y = 0; y < h; y++) { c.Fill(w / 2 - 2, y, 4, 1, R("steel")[0]); c.Fill(y % 2 == 0 ? w / 2 - 2 : w / 2, y, 2, 1, R("steel")[4]); }
        return c;
    }

    private static Canvas NodeFront(int w, int h)
    {
        Canvas c = Sheet.On("plate:steel", w, h);
        for (int x = 3; x < w - 5; x += 6) { c.Fill(x, 4, 5, 5, Ink); c.Fill(x + 1, 5, 3, 1, Sheet.Glow(R(x % 4 == 1 ? "gold" : "rose")[3])); }
        return c;
    }

    private static Canvas Floppy(int w, int h)
    {
        Canvas c = Sheet.On("plate:teal", w, h);
        c.Fill(5, 0, w - 10, 8, R("snow")[1]); c.Fill(w - 10, 1, 3, 6, Ink); c.Fill(3, h - 10, w - 6, 10, White);
        for (int y = h - 8; y < h - 1; y += 3) c.Fill(5, y, w - 10, 1, Sheet.Glow(R("teal")[2]));
        return c;
    }

    // ---- Pickups and shots --------------------------------------------------------------------------------------

    public static Rig Item(Sheet s, string id)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        switch (id)
        {
            case "p_xp": p.Box("glow:teal", 3, 3.6f, 3, 0, 1.8f, 0, 0, 0.05f, ry: 45).Box("glow:teal", 3, 3.6f, 3, 0, -1.8f, 0, 0, 0.05f, ry: 45, rx: 180); break;
            case "p_bits": p.Box("skin:gold", 5, 5, 1.8f, 0, 0, 0, 0.8f).Box("glow:gold", 1.2f, 3, 2.4f, 0, 0, 0); break;
            case "p_heal": p.Box("glow:rose", 2.4f, 7, 2.4f).Box("glow:rose", 7, 2.4f, 2.4f); break;
            case "p_magnet": p.Box("skin:rose", 7.4f, 3, 2.8f, 0, 2, 0, 0.3f).Box("skin:rose", 2.6f, 4, 2.8f, -2.4f, -0.6f, 0).Box("skin:rose", 2.6f, 4, 2.8f, 2.4f, -0.6f, 0).Box("glow:snow", 2.6f, 2, 2.8f, -2.4f, -3.4f, 0).Box("glow:snow", 2.6f, 2, 2.8f, 2.4f, -3.4f, 0); break;
            case "p_bomb": p.Ball("skin:steel", 7).Box("plate:steel", 2.4f, 1.6f, 2.4f, 0, 3.6f, 0).Box("glow:fire", 1.8f, 3, 1.8f, 0.6f, 5.4f, 0, 0, 0.2f, rz: -14); break;
            case "p_freeze": for (int i = 0; i < 3; i++) p.Box("glow:ice", 1.6f, 9, 1.6f, rz: i * 60); break;
            case "p_turbo": p.Box("glow:gold", 2.6f, 5, 1.8f, 0.8f, 2, 0, rz: -20).Box("glow:gold", 2.6f, 5, 1.8f, -0.8f, -2, 0, 0, 0.3f, rx: 180, rz: 20); break;
            case "p_overclock": p.Ball("glow:fire", 6).Box("plate:gold", 8, 1.4f, 8, 0, 0, 0, 0.2f).Box("skin:snow", 1.6f, 8.4f, 1.6f); break;
            case "p_proxy": p.Box("skin:teal", 7, 8, 2, 0, 0, 0, 0.3f, 1.3f).Box("glow:teal", 3, 4, 2.6f, 0, 0.6f, 0, 0.3f); break;
            case "p_stonks": p.Box("glow:moss", 2, 3, 2, -3, -2, 0).Box("glow:moss", 2, 5.4f, 2, 0, -0.8f, 0).Box("glow:gold", 2, 8, 2, 3, 0.5f, 0); break;
            case "shot": p.Box("glow:gold", 4, 3.4f, 5, 0, 0, 0, 0.3f).Box("skin:snow", 4.4f, 1, 2, 0, 0, 0.6f); return rig.Clip("move", "pulse");
            case "shot_enemy": p.Ball("glow:rose", 5).Box("skin:rose", 2, 7.4f, 2, rz: 45).Box("skin:rose", 2, 7.4f, 2, rz: -45); return rig.Clip("move", "spinfast");
            case "boomerang": p.Box("glow:gold", 2.6f, 1.8f, 9, 2.6f, 0, 0, 0, ry: 34).Box("glow:gold", 2.6f, 1.8f, 9, -2.6f, 0, 0, 0, ry: -34); return rig.Clip("move", "spinfast");
            case "saw":
                p.Box("plate:steel", 9, 1.4f, 9, 0, 0, 0, 0.7f).Ball("glow:fire", 3);
                for (int i = 0; i < 8; i++) { float t = i * MathF.Tau / 8; p.Box("skin:snow", 2.4f, 3.4f, 1.2f, MathF.Sin(t) * 5.6f, 0, MathF.Cos(t) * 5.6f, 0, 0.1f, rx: 90, ry: t * 180 / MathF.PI); }
                return rig.Clip("move", "spinfast");
            case "bolt": p.Box("glow:ice", 2, 2, 6, 0, 0, 0, 0.3f); return rig;
            case "orb": p.Box("crystal:ice", 3.6f, 5, 3.6f, 0, 2.4f, 0, 0, 0.1f, ry: 45).Box("crystal:ice", 3.6f, 5, 3.6f, 0, -2.4f, 0, 0, 0.1f, rx: 180, ry: 45).Ball("glow:ice", 3); return rig.Clip("move", "spinfast");
            case "drone":
                p.Box("plate:steel", 6, 4, 6, 0, 0, 0, 0.5f, front: Picture(s, "drone_eye", 6, 4, (w, h) => Sheet.GreatEye("plate:steel", w, h, R("teal"), false, 0.4f))).Box("plate:steel", 11, 0.9f, 1.4f, 0, 2, 0);
                foreach (int side in new[] { -1, 1 }) p.Box("glow:teal", 1.4f, 1.4f, 1.4f, side * 5, 1.6f, 0).Box("crystal:snow", 4.4f, 0.4f, 4.4f, side * 5, 3, 0, 0.7f);
                return rig;
            case "mine":
                p.Box("plate:steel", 8, 3, 8, 0, 1.4f, 0, 0.6f, 0.8f).Ball("glow:rose", 3.4f, 0, 3, 0);
                for (int i = 0; i < 4; i++) p.Box("skin:rose", 1.4f, 1.4f, 4, MathF.Sin(i * 1.5708f) * 4.6f, 1, MathF.Cos(i * 1.5708f) * 4.6f, 0.2f, ry: i * 90);
                return rig.Clip("move", "pulse");
            case "meteor": p.Box("lava:steel", 13, 13, 13, 0, 0, 0, 0.7f).Box("glow:fire", 10, 16, 10, 0, 9, 0, 0.5f, 0.1f); return rig;
            case "shard": p.Box("crystal:ice", 3, 9, 3, 0, 0, 0, 0, 0.1f, rx: 180, ry: 45); return rig;
            case "crown":
                p.Box("skin:gold", 7, 2, 7, 0, 0, 0, 0.4f);
                for (int i = 0; i < 4; i++) p.Box("glow:gold", 1.6f, 3.4f, 1.6f, MathF.Sin(i * 1.5708f) * 2.8f, 2, MathF.Cos(i * 1.5708f) * 2.8f, 0, 0.2f);
                return rig.Clip("move", "turn");
            default: throw new InvalidOperationException(id);
        }
        return rig.Clip("move", "turn");
    }

    // ---- The three worlds ---------------------------------------------------------------------------------------

    private static Shape Flat(string tex) => new() { Size = [16, 0, 16], Tex = tex, Flat = true };

    public static Rig Tile(Sheet s, string name, Func<Canvas> paint)
    {
        var rig = new Rig(s);
        rig.Bone("root", null, 0, 0, 0).Shapes.Add(Flat(s.Add("tile_" + name, paint())));
        return rig;
    }

    public static Rig FanBlades(Sheet s)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0.6f, 0).Box("skin:gold", 3, 1.4f, 3, 0, 0, 0, 0.6f);
        for (int i = 0; i < 4; i++) p.Box("plate:ice", 3.4f, 0.6f, 5.6f, MathF.Sin(i * 1.5708f) * 3.6f, 0, MathF.Cos(i * 1.5708f) * 3.6f, 0, ry: i * 90, rz: 20);
        return rig.Clip("move", "spinfast");
    }
}
