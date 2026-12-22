using SpriteGen;

namespace ModelGen;

/// <summary>Every body in the game, facing +Z (towards the camera). One unit is one virtual pixel.</summary>
internal static partial class Models
{
    private const uint Ink = Sheet.Ink, White = Sheet.White;
    private static uint[] R(string ramp) => Ramps.All[ramp];
    private static int Texels(float units) => Math.Max(4, (int)MathF.Round(units * 1.5f));

    private static string Picture(Sheet s, string name, float w, float h, Func<int, int, Canvas> draw) => s.Add(name, draw(Texels(w), Texels(h)));

    // ---- The player's monsters ----------------------------------------------------------------------------------

    /// <summary>Form 0 is the young monster, 1-2 the first evolutions, 3-4 the final ones.</summary>
    public static Rig Monster(Sheet s, int kind, int form)
    {
        string hide = kind switch { 0 => "plum", 1 => "teal", 2 => "snow", 3 => "moss", _ => "steel" };
        string crest = kind switch { 0 => "fire", 1 => "gold", 2 => "ice", 3 => "gold", _ => "rose" };
        if (form == 2) (hide, crest) = (crest, hide);
        if (form == 3) hide = kind switch { 0 => "rose", 1 => "steel", 2 => "ice", 3 => "teal", _ => "plum" };
        if (form == 4) { hide = kind switch { 0 => "gold", 1 => "plum", 2 => "steel", 3 => "rose", _ => "snow" }; crest = kind == 2 ? "ice" : "fire"; }
        string belly = kind == 2 ? "ice" : hide == "gold" ? "snow" : "gold";
        var rig = new Rig(s, form == 0 ? 1 : form < 3 ? 1.16f : 1.32f);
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
        if (form > 2)
        {
            // The final forms keep two companions in orbit.
            string orb = kind == 2 ? "crystal:ice" : "glow:" + (crest == "steel" ? "teal" : crest);
            foreach (int side in new[] { -1, 1 })
                rig.Bone(side < 0 ? "orbL" : "orbR", "root", side * 11.5f, 15, -3).Ball(orb, 3.6f).Box("plate:steel", 4.8f, 1, 4.8f, round: 0.4f);
        }
        return rig.Clip("idle", kind == 4 ? "hover" : "idle").Clip("walk", kind switch { 3 => "hop", 4 => "fly", _ => "walk" })
            .Clip("attack", "attack").Clip("roll", "roll").Clip("ult", "ult").Clip("win", "win").Clip("lose", "lose").Clip("always", kind == 4 ? "flap" : "");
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
        foreach (int side in new[] { -1, 1 }) { int x = w / 2 + side * 2 - (side < 0 ? 1 : 0); c.Fill(x, h / 2, 2, 2, Sheet.Glow(R("gold")[4])); c[x + (side < 0 ? 1 : 0), h / 2] = Ink; }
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
        string ramp = kind switch { 0 => "teal", 1 => "gold", 2 => "ice", 3 => "moss", 4 => "rose", _ => "fire" };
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
            case 0 or 2: // arrows: up to the cloud, down from it
            {
                float up = kind == 0 ? 1 : -1;
                orb.Box(glow, 3, 7, 3, 0, -up * 2.6f, 0).Box(glow, 9, 6, 3.4f, 0, up * 3, 0, 0, 0.1f, rx: up > 0 ? 0 : 180);
                break;
            }
            case 1: orb.Box("skin:gold", 9, 9, 2.4f, 0, 0, 0, 0.8f).Box(glow, 4, 5, 3.4f, 0, 0, 0, 0.2f).Box("plate:steel", 4, 1.8f, 4, 0, -6, 0); break;
            case 3: orb.Ball(glow, 7).Box("skin:moss", 1.6f, 11, 1.6f, 0, 0, 0, 0.4f); break;
            case 4: // skull and a black flag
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
            case "cache": // a bin of temporary files
                root.Box("vent:steel", 8, 8.6f, 8, 0, 4.3f, 0, 0.3f, 1.16f).Box("plate:steel", 10, 1.6f, 10, 0, 9, 0, 0.3f).Box("skin:snow", 5, 5, 0.8f, 1, 11, 0.6f, rz: -14, rx: 8).Box("skin:snow", 4, 4, 0.8f, -2, 10.6f, -1, rz: 18);
                return rig;
            case "copier":
                root.Box("plate:snow", 18, 9, 13, 0, 4.6f, 0, 0.1f).Box("plate:steel", 18.6f, 2.4f, 13.6f, 0, 10, 0, 0.15f).Box("skin:night", 10, 2, 1, 0, 5, 6.4f).Box("plate:steel", 12, 1, 5, 0, 3, 8.4f, rx: 10).Box("glow:moss", 1.4f, 1, 1.4f, 7, 11.4f, 4);
                rig.Bone("light", "root", 0, 11.4f, -0.6f).Box("glow:teal", 1.8f, 0.8f, 9, 0, 0, 0);
                rig.Bone("paper", "root", 0, 4.4f, 7).Box("skin:snow", 8, 0.6f, 6, 0, 0, 1.4f, rx: 10);
                return rig.Clip("move", "scan");
            case "contact": // an anonymous dealer
                rig.Bone("body", "root", 0, 0, 0).Box("cloth:night", 13, 15, 11, 0, 7, 0, 0.5f, 0.6f).Box("rope:gold", 9, 1.2f, 8, 0, 8, 0, 0.6f);
                rig.Bone("head", "body", 0, 13, 0.6f).Box("cloth:steel", 11, 10, 10, 0, 3.6f, 0, 0.75f, front: Picture(s, "contact_face", 11, 10, HoodFace)).Box("cloth:steel", 4, 6, 4, 0, 8, -3.6f, 0.4f, 0.2f, rx: -46);
                rig.Bone("armR", "body", 5.6f, 11, 1).Box("cloth:night", 3, 7, 3, 0, -2.6f, 0, 0.5f).Ball("skin:gold", 3, 0, -6.4f, 0).Box("glow:teal", 4, 4, 1.4f, 0, -9, 0, 0.1f);
                root.Box("plate:ruin", 9, 5, 7, -11, 2.5f, 2).Box("glow:rose", 2.4f, 2.4f, 2.4f, -12.4f, 6, 2, 0, ry: 30).Box("glow:gold", 2.4f, 2.4f, 2.4f, -9, 6, 3, 0.9f);
                return rig.Clip("move", "beckon");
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
            case "portal":
            {
                root.Box("plate:night", 34, 2, 34, 0, 1, 0, 0.6f, 0.94f);
                for (int i = 0; i < 4; i++)
                {
                    float t = i * MathF.PI / 2 + MathF.PI / 4;
                    root.Box("plate:steel", 5, 17, 5, MathF.Sin(t) * 17, 8, MathF.Cos(t) * 17, 0.1f, 0.6f, ry: 45).Box("glow:ice", 3, 5, 3, MathF.Sin(t) * 17, 19, MathF.Cos(t) * 17, 0, 0.1f, ry: 45);
                }
                Part ring = rig.Bone("ring", "root", 0, 2.4f, 0), swirl = rig.Bone("swirl", "root", 0, 3, 0);
                for (int i = 0; i < 12; i++) { float t = i * MathF.Tau / 12; ring.Box("glow:ice", 5, 1.4f, 2.2f, MathF.Sin(t) * 13.6f, 0, MathF.Cos(t) * 13.6f, ry: t * 180 / MathF.PI); }
                for (int arm = 0; arm < 3; arm++)
                    for (int k = 0; k < 5; k++) { float t = arm * MathF.Tau / 3 + k * 0.42f, r = 11.6f - k * 2.2f; swirl.Box("glow:plum", 5.4f - k * 0.6f, 1.2f, 2.6f, MathF.Sin(t) * r, k * 0.7f, MathF.Cos(t) * r, ry: t * 180 / MathF.PI); }
                rig.Bone("core", "root", 0, 9, 0).Box("glow:plum", 6, 6, 6, 0, 0, 0, 0, rx: 45, rz: 35).Box("glow:ice", 3, 9, 3, 0, 0, 0, 0, 1, ry: 45);
                return rig.Clip("move", "portal");
            }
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

    public static Canvas Floor(string world, int variant)
    {
        const int n = 32;
        (string mat, string ramp, string accent) = world switch { "cabos" => ("skin", "board", "teal"), "deserto" => ("skin", "dune", "gold"), _ => ("skin", "frost", "ice") };
        Canvas c = Sheet.On(mat + ":" + ramp, n, n);
        uint[] r = R(ramp);
        for (int i = 0; i < n; i++) // darken the base and cut the slab edges
            for (int j = 0; j < n; j++)
                if (c[i, j] == r[4]) c[i, j] = r[3];
        c.Fill(0, 0, n, 1, r[3]); c.Fill(0, 0, 1, n, r[3]); c.Fill(0, n - 1, n, 1, r[0]); c.Fill(n - 1, 0, 1, n, r[0]);
        switch (variant)
        {
            case 1 when world == "deserto": // a cracked slab
                for (int i = 0; i < 20; i++) { int y = 8 + (i * 7 % 5) + i / 2; c[6 + i, y] = r[0]; c[6 + i, y + 1] = r[3]; }
                break;
            case 1: // traces with a glowing via
                c.Fill(0, 14, 18, 2, r[3]); c.Fill(16, 14, 2, 18, r[3]); c.Fill(14, 12, 6, 6, r[4]); c.Fill(16, 14, 2, 2, Sheet.Glow(R(accent)[3]));
                break;
            case 2 when world == "deserto": // a buried hieroglyph
                c.Fill(8, 8, 16, 16, r[1]); c.Fill(9, 9, 14, 14, r[2]); c.Fill(12, 11, 2, 10, r[0]); c.Fill(12, 11, 7, 2, r[0]); c.Fill(17, 15, 2, 6, r[0]); c.Fill(14, 19, 2, 2, Sheet.Glow(R(accent)[3]));
                break;
            case 2: // a chip with its legs
                for (int i = 9; i < 24; i += 3) { c.Fill(i, 5, 1, 3, R("steel")[4]); c.Fill(i, 24, 1, 3, R("steel")[2]); }
                c.Fill(7, 8, 18, 16, R("night")[1]); c.Fill(7, 8, 18, 1, R("night")[3]); c.Fill(9, 10, 2, 2, Sheet.Glow(R(accent)[3])); c.Fill(13, 13, 8, 1, r[3]); c.Fill(13, 16, 6, 1, r[3]);
                break;
            case 3: // worn patch
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if ((i + j) % 2 == 0 && Math.Abs(i - 16) + Math.Abs(j - 15) < 13) c[i, j] = r[3];
                break;
            case 4 when world != "deserto": // parallel tracks
                for (int k = 0; k < 4; k++) c.Fill(0, 6 + k * 5, n, 1, r[k % 2 == 0 ? 3 : 1]);
                c.Fill(12, 11, 1, 6, Sheet.Glow(R(accent)[2]));
                break;
            case 4: // wind ripples
                for (int y = 4; y < n; y += 6) for (int x = 0; x < n; x++) { int yy = y + (int)(MathF.Sin(x * 0.3927f) * 1.6f); c[x, yy] = r[3]; c[x, yy + 1] = r[1]; }
                break;
        }
        return c;
    }

    public static Canvas Special(string kind)
    {
        const int n = 32;
        switch (kind)
        {
            case "shock":
            {
                Canvas c = Floor("cabos", 0);
                c.Fill(2, 2, 28, 28, R("night")[0]);
                for (int i = 0; i < 28; i++) if (i / 4 % 2 == 0) { c.Fill(2 + i, 2, 1, 2, R("gold")[2]); c.Fill(2 + i, 28, 1, 2, R("gold")[2]); c.Fill(2, 2 + i, 2, 1, R("gold")[2]); c.Fill(28, 2 + i, 2, 1, R("gold")[2]); }
                for (int i = 5; i < 27; i++) { int y = 15 + (i % 8 < 4 ? i % 4 * 2 - 4 : 4 - i % 4 * 2); c.Fill(i, y, 1, 3, Sheet.Glow(R("gold")[3])); c[i, y + 1] = Sheet.Glow(R("gold")[4]); }
                return c;
            }
            case "sand":
            {
                Canvas c = Sheet.On("skin:gold", n, n);
                uint[] r = [0x9C7038FF, 0xB88844FF, 0xD0A252FF, 0xE4BC6CFF, 0xF8D890FF];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float w = MathF.Sin((y + MathF.Sin(x * MathF.Tau / 32) * 2.4f) * MathF.Tau / 8);
                    c[x, y] = r[w > 0.7f ? 4 : w > 0 ? 3 : w > -0.7f || (x + y) % 2 == 0 ? 2 : 1];
                }
                return c;
            }
            case "ice":
            {
                var c = new Canvas(n, n);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) c[x, y] = R("ice")[(x + y) % 64 is > 12 and < 20 ? 3 : 2];
                for (int i = 0; i < 9; i++) { c[5 + i, 20 - i] = White; c[6 + i, 20 - i] = White; if (i < 5) c[18 + i, 27 - i] = White; }
                return c;
            }
            default:
            {
                Canvas c = Sheet.On("plate:steel", n, n);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = MathF.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f));
                    if (d < 14) c[x, y] = d > 12.6f ? R("ice")[2] : R("night")[0];
                }
                return c;
            }
        }
    }

    public static Rig FanBlades(Sheet s)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0.6f, 0).Box("skin:gold", 3, 1.4f, 3, 0, 0, 0, 0.6f);
        for (int i = 0; i < 4; i++) p.Box("plate:ice", 3.4f, 0.6f, 5.6f, MathF.Sin(i * 1.5708f) * 3.6f, 0, MathF.Cos(i * 1.5708f) * 3.6f, 0, ry: i * 90, rz: 20);
        return rig.Clip("move", "spinfast");
    }

    /// <summary>Walls: one tile each. The last variants are tall landmarks.</summary>
    public static Rig Wall(Sheet s, string world, int variant)
    {
        Rig rig = WallShapes(s, world, variant);
        // Over a hundred walls can be in view, so they get few facets.
        foreach (Part part in rig.Parts)
            foreach (Shape shape in part.Shapes) shape.Seg = Math.Min(shape.Seg, shape.Round < 0.6f ? 2 : 3);
        return rig;
    }

    private static Rig WallShapes(Sheet s, string world, int variant)
    {
        var rig = new Rig(s);
        Part p = rig.Bone("root", null, 0, 0, 0);
        switch (world)
        {
            case "cabos":
                if (variant < 3)
                {
                    // Bundled cables with a tie.
                    string[] ramps = ["moss", "teal", "plum"];
                    p.Box("vent:night", 16, 3, 16, 0, 1.5f, 0);
                    for (int i = 0; i < 3; i++) p.Box("cable:" + ramps[(i + variant) % 3 == 2 && variant == 0 ? 0 : (i + variant) % 3], 16, 5.6f, 5.8f, 0, 5, -5.2f + i * 5.2f, 0.42f);
                    for (int i = 0; i < 2; i++) p.Box("cable:" + ramps[variant == 1 ? 1 : 0], 16, 5.4f, 5.6f, 0, 9.6f, -2.6f + i * 5.2f, 0.42f);
                    p.Box("plate:steel", 2.2f, 12.4f, 16.2f, variant * 3 - 3, 6.4f, 0, 0.12f, 0.7f);
                    if (variant == 2) p.Box("glow:teal", 1.4f, 1.4f, 1.4f, 4, 12, 0, 0.3f).Box("glow:gold", 1.4f, 1.4f, 1.4f, -6, 11.4f, 2, 0.3f);
                }
                else
                {
                    // A cable tree: a twisted trunk under a crown of glowing fibres.
                    p.Box("vent:night", 16, 3, 16, 0, 1.5f, 0).Box("cable:moss", 9, 13, 9, 0, 8, 0, 0.5f, 0.7f).Box("cable:ruin", 5, 30, 5, 0.6f, 20, 0, 0.5f, 0.8f, rz: variant == 3 ? 4 : -5, ry: 30)
                        .Box("cable:moss", 3.4f, 14, 3.4f, 4.4f, 10, 2, 0.5f, 0.7f, rz: 14).Box("cable:teal", 3.4f, 12, 3.4f, -4, 8, -3, 0.5f, 0.7f, rz: -16);
                    Part top = rig.Bone("top", "root", 0, 33, 0).Box(variant == 3 ? "goo:moss" : "goo:teal", 22, 13, 21, 0, 3, 0, 0.85f).Box(variant == 3 ? "goo:moss" : "goo:teal", 15, 10, 14, 5, 9, -3, 0.85f).Box("goo:moss", 13, 9, 13, -7, 7, 4, 0.85f);
                    Part tip = rig.Bone("tip", "top", 0, 0, 0);
                    for (int i = 0; i < 6; i++) { float t = i * MathF.Tau / 6 + 0.3f; tip.Box("cable:moss", 1.2f, 8, 1.2f, MathF.Sin(t) * 9.6f, -5, MathF.Cos(t) * 9.4f, 0.3f).Box(i % 2 == 0 ? "glow:teal" : "glow:gold", 2, 2.4f, 2, MathF.Sin(t) * 9.6f, -9.4f, MathF.Cos(t) * 9.4f, 0.6f); }
                    return rig.Clip("move", "sway");
                }
                break;
            case "deserto":
                if (variant == 0) p.Box("stone:dune", 16, 11, 16, 0, 5.5f, 0).Box("stone:ruin", 16.6f, 2.6f, 16.6f, 0, 11.4f, 0);
                else if (variant == 1) p.Box("stone:dune", 16, 8, 16, 0, 4, 0).Box("stone:dune", 8, 6, 9, -3, 10, 2, ry: 12).Box("stone:ruin", 6, 4, 6, 4, 9.4f, -3, ry: -20).Box("glow:gold", 5, 1.2f, 0.6f, 0, 5, 8.1f);
                else if (variant == 2) p.Box("stone:dune", 16, 12, 16, 0, 6, 0, 0, 0.8f).Box("glow:gold", 1.4f, 5, 0.8f, 0, 6, 7.4f, rx: -7).Box("stone:ruin", 9, 3, 9, 0, 13, 0);
                else if (variant == 3) // an obelisk
                    p.Box("stone:dune", 16, 7, 16, 0, 3.5f, 0).Box("stone:ruin", 11, 3, 11, 0, 8, 0).Box("stone:dune", 8, 32, 8, 0, 24, 0, 0, 0.7f).Box("skin:gold", 5.8f, 6, 5.8f, 0, 43, 0, 0, 0.05f).Box("glow:gold", 1.6f, 18, 6.8f, 0, 23, 0.4f);
                else // a silicon palm
                {
                    p.Box("stone:dune", 16, 7, 16, 0, 3.5f, 0).Box("cable:ruin", 4.4f, 30, 4.4f, 1.4f, 20, 0, 0.5f, 0.8f, rz: -5);
                    Part top = rig.Bone("top", "root", 2.8f, 35, 0).Ball("skin:gold", 5, 0, -1, 0);
                    for (int i = 0; i < 7; i++) { float t = i * MathF.Tau / 7; top.Box("skin:moss", 5, 1, 15, MathF.Sin(t) * 8, -1, MathF.Cos(t) * 8, 0, ry: t * 180 / MathF.PI, rx: 22); }
                    return rig.Clip("move", "sway");
                }
                break;
            default:
                if (variant == 0) { p.Box("plate:frost", 16, 5, 16, 0, 2.5f, 0); for (int i = 0; i < 5; i++) p.Box("plate:steel", 1.8f, 8, 16, -6.6f + i * 3.3f, 8.6f, 0); }
                else if (variant == 1) p.Box("crystal:frost", 16, 11, 16, 0, 5.5f, 0, 0.12f).Box("fur:snow", 16, 2.4f, 16, 0, 11.4f, 0, 0.5f);
                else if (variant == 2) p.Box("crystal:frost", 16, 7, 16, 0, 3.5f, 0).Box("crystal:ice", 7, 13, 7, -3, 9, 2, 0, 0.3f, ry: 30, rz: 8).Box("crystal:ice", 6, 10, 6, 4, 8, -3, 0, 0.3f, ry: 10, rz: -10).Box("fur:snow", 7, 2, 7, 4, 7, 4, 0.8f);
                else if (variant == 3) // a frozen spire
                    p.Box("crystal:frost", 16, 8, 16, 0, 4, 0).Box("crystal:ice", 11, 36, 11, 0, 22, 0, 0, 0.12f, ry: 45, rz: 3).Box("crystal:ice", 7, 20, 7, 5, 14, 3, 0, 0.12f, ry: 20, rz: -14).Box("crystal:ice", 7, 18, 7, -5, 13, -2, 0, 0.12f, ry: 60, rz: 15);
                else // a coolant pipe with a snow cap
                    p.Box("plate:frost", 16, 7, 16, 0, 3.5f, 0).Box("cable:steel", 9, 28, 9, 0, 20, 0, 0.45f).Box("plate:ice", 12, 4, 12, 0, 17, 0, 0.4f).Box("plate:ice", 12, 4, 12, 0, 33, 0, 0.4f).Box("fur:snow", 11, 4, 11, 0, 36, 0, 0.8f).Box("glow:ice", 9.4f, 1.4f, 9.4f, 0, 25, 0, 0.45f);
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
            case ("cabos", 0): // fibre grass
            {
                Part top = rig.Bone("top", "root", 0, 0, 0);
                for (int i = 0; i < 5; i++) top.Box("skin:moss", 0.9f, 5 + i % 3, 0.9f, -3 + i * 1.6f, 2.6f, i * 7 % 5 - 2, 0, 0.6f, rz: 10 - i * 5).Box(i % 2 == 0 ? "glow:teal" : "glow:moss", 1.2f, 1.2f, 1.2f, -3.4f + i * 1.8f, 5.6f + i % 3, i * 7 % 5 - 2);
                return rig.Clip("move", "sway");
            }
            case ("cabos", 1): p.Box("skin:night", 4, 5, 4, 0, 2.5f, 0, 0.5f).Box("skin:snow", 4.1f, 0.8f, 4.1f, 0, 4.8f, 0, 0.5f).Box("skin:teal", 3, 3.4f, 3, 4, 1.7f, 2, 0.5f); break;
            case ("cabos", 2): p.Box("cable:plum", 13, 1.8f, 1.8f, 0, 0.9f, 0, 0.4f, ry: 24).Box("cable:moss", 11, 1.6f, 1.6f, 1, 0.8f, 3, 0.4f, ry: -16); break;
            case ("deserto", 0): p.Box("stone:ruin", 5, 3.4f, 5, -2, 1.4f, 0, 0.2f, ry: 20, rz: 8).Box("stone:dune", 3, 2, 3, 3, 0.8f, 3, 0.2f, ry: 50); break;
            case ("deserto", 1): p.Box("skin:snow", 5, 4, 4.4f, 0, 1.6f, 0, 0.7f).Box("skin:night", 1.2f, 1.2f, 0.6f, -1.1f, 2, 2.1f).Box("skin:night", 1.2f, 1.2f, 0.6f, 1.1f, 2, 2.1f).Box("skin:snow", 7, 1, 1, 3, 0.6f, -3, 0.3f, ry: 30); break;
            case ("deserto", 2): // cactus with a lit flower
                p.Box("skin:moss", 3, 8, 3, 0, 4, 0, 0.6f).Box("skin:moss", 4, 1.8f, 1.8f, 2.4f, 4, 0, 0.5f).Box("skin:moss", 1.8f, 3.6f, 1.8f, 4, 5.4f, 0, 0.5f).Box("glow:rose", 2, 1.4f, 2, 0, 8.4f, 0, 0.5f); break;
            case (_, 0): p.Box("crystal:ice", 2.4f, 6, 2.4f, 0, 2.6f, 0, 0, 0.1f, ry: 45, rz: 8).Box("crystal:ice", 2, 4, 2, 2.4f, 1.8f, 1, 0, 0.1f, rz: -16); break;
            case (_, 1): p.Box("fur:snow", 9, 2.2f, 7, 0, 0.6f, 0, 0.9f).Box("fur:snow", 5, 2, 5, 4, 0.5f, 3, 0.9f); break;
            default: p.Box("plate:steel", 6, 2, 6, 0, 1, 0).Box("glow:ice", 2, 1, 2, 0, 2.2f, 0); break;
        }
        return rig;
    }
}
