using SpriteGen;

namespace ModelGen;

/// <summary>Every body in the game, facing +Z (towards the camera). One unit is one virtual pixel.</summary>
internal static class Models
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
            .Clip("attack", "attack").Clip("roll", "roll").Clip("ult", "ult").Clip("win", "win").Clip("lose", "lose").Clip("always", kind == 4 ? "flutter" : "");
    }

    /// <summary>A little fire dragon with a mane of flame.</summary>
    private static void Brasito(Sheet s, Rig rig, string hide, string crest, string belly, int form, int mood, string id)
    {
        string skin = "scale:" + hide, soft = "skin:" + hide, flame = "glow:" + (crest is "fire" or "rose" ? crest : "fire");
        rig.Bone("root", null, 0, 0, 0);
        rig.Bone("body", "root", 0, 4.4f, 0)
            .Box(skin, 8.6f, 8, 7.6f, 0, 3.2f, 0, round: 0.75f, taper: 0.84f)
            .Box("skin:" + belly, 5.8f, 5.6f, 3, 0, 2.8f, 2.9f, round: 0.8f);
        Part head = rig.Bone("head", "body", 0, 6.6f, 0.4f)
            .Box(soft, 13, 10.6f, 10.6f, 0, 4.4f, 0, round: 0.66f, front: Picture(s, id, 13, 10.6f, (w, h) => Sheet.CuteFace(soft, w, h, R("fire"), mood, false)))
            .Box("skin:" + belly, 6.4f, 3.6f, 3.6f, 0, 1.7f, 5, round: 0.7f, front: Picture(s, id + "_snout", 6.4f, 3.6f, (w, h) => Snout("skin:" + belly, w, h)));
        foreach (int side in new[] { -1, 1 })
            head.Box("skin:" + (form > 0 ? "snow" : belly), 2.2f, form > 0 ? 6 : 3.4f, 2.2f, side * 5, 9.4f, -1, taper: 0.2f, rz: -side * (form > 2 ? 34 : 20), rx: -14);
        Part mane = rig.Bone("crest", "head", 0, 8.6f, -1.6f)
            .Box(flame, 3.6f, 7, 3.4f, 0, 2.6f, 0, 0.3f, 0.12f, rx: -20)
            .Box(flame, 3, 5.4f, 3, -2.9f, 1.6f, -0.6f, 0.3f, 0.12f, rx: -24, rz: 16)
            .Box(flame, 3, 5.4f, 3, 2.9f, 1.6f, -0.6f, 0.3f, 0.12f, rx: -24, rz: -16)
            .Box(flame, 3, 5, 3, 0, 0, -2.8f, 0.3f, 0.12f, rx: -58);
        if (form > 0) mane.Box(flame, 2.6f, 5, 2.6f, 0, -3.4f, -4, 0.3f, 0.12f, rx: -86);
        Arms(rig, soft, "glow:" + (form > 0 ? "fire" : "gold"), 5, 5.4f, form > 0);
        Legs(rig, soft, "skin:" + belly, 2.7f, 3.8f);
        rig.Bone("tail", "body", 0, 1.4f, -3.4f).Box(soft, 3.6f, 3.4f, 5.4f, 0, 0, -2.2f, 0.7f);
        rig.Bone("tail2", "tail", 0, 0.4f, -4.4f).Box(soft, 2.6f, 2.6f, 4.4f, 0, 0.8f, -1.4f, 0.7f, rx: 26)
            .Box(flame, 4, 6, 4, 0, 3.4f, -3.6f, 0.5f, 0.15f, rx: -10).Box("glow:gold", 2.4f, 3.6f, 2.4f, 0, 2.8f, -3.2f, 0.5f, 0.2f);
        if (form == 3) Wings(rig, "skin:fire", 0.95f);
        if (form == 4)
            for (int i = 0; i < 8; i++) // Solarix wears the sun
            {
                float a = i * MathF.Tau / 8;
                rig.Parts[1].Box(flame, 1.8f, 4.6f, 1.6f, MathF.Sin(a) * 7.8f, 8 + MathF.Cos(a) * 7.8f, -5.4f, 0.2f, 0.15f, rz: -a * 180 / MathF.PI);
            }
    }

    /// <summary>A quick electric rabbit-fox.</summary>
    private static void Voltik(Sheet s, Rig rig, string hide, string crest, string belly, int form, int mood, string id)
    {
        string fur = "fur:" + hide, bright = crest is "gold" or "fire" ? crest : "gold", trim = "skin:" + crest;
        rig.Bone("root", null, 0, 0, 0);
        rig.Bone("body", "root", 0, 4.6f, 0).Box(fur, 7.4f, 7.8f, 6.6f, 0, 3, 0, 0.75f, 0.8f).Box("fur:" + belly, 4.8f, 5, 2.6f, 0, 3, 2.6f, 0.8f);
        rig.Bone("head", "body", 0, 6.2f, 0.4f)
            .Box(fur, 12, 9.8f, 9.8f, 0, 4, 0, 0.72f, front: Picture(s, id, 12, 9.8f, (w, h) => Sheet.CuteFace(fur, w, h, R("teal"), mood, true, Sheet.Glow(R(bright)[3]))))
            .Box("fur:snow", 3.6f, 2, 2, 0, 1.6f, 4.6f, 0.8f).Box("skin:night", 1.4f, 1, 1, 0, 2.4f, 5.4f, 0.6f);
        foreach (int side in new[] { -1, 1 })
        {
            rig.Bone(side < 0 ? "earL" : "earR", "head", side * 3.6f, 8, -0.6f)
                .Box(fur, 3.2f, 6.4f, 2, side * 0.8f, 2.6f, 0, 0.35f, 0.86f, rz: -side * 14, front: Picture(s, "ear_" + bright + "_" + hide, 3.2f, 6.4f, (w, h) => Ear(fur, bright, w, h)))
                .Box("glow:" + bright, 2.8f, 5, 1.8f, side * 3.2f, 7, -0.4f, 0.1f, 0.1f, rz: -side * 34)
                .Box(trim, 3, 1.6f, 2.2f, side * 1.9f, 5.2f, -0.2f, 0.2f, rz: -side * 20);
            if (form > 0) rig.Parts[1].Box("glow:" + bright, 1.8f, 5, 1.8f, side * 4.4f, 6.4f, -1.8f, 0.1f, 0.1f, rz: -side * 56);
        }
        Arms(rig, fur, trim, 4.3f, 5, form > 0);
        Legs(rig, fur, trim, 2.4f, 4);
        // The tail is a lightning bolt.
        rig.Bone("tail", "body", 0, 1.8f, -3).Box("glow:" + bright, 1.8f, 1.8f, 5, 0, 1, -2, 0.1f, rx: 30);
        Part bolt = rig.Bone("tail2", "tail", 0, 2.2f, -4)
            .Box("glow:" + bright, 2, 5.4f, 1.8f, 0, 1.6f, 0.4f, 0.1f, rx: 24).Box("glow:" + bright, 2.2f, 2, 5, 0, 4.4f, -1, 0.1f, rx: 20)
            .Box("glow:" + bright, 2.6f, 6, 2.2f, 0, 7.4f, -2.2f, 0.1f, 0.15f, rx: -8);
        if (form > 2) bolt.Box("glow:" + bright, 2.2f, 5, 2, 0, 5, -4.4f, 0.1f, 0.1f, rx: -60);
        if (form == 3) Wings(rig, "plate:gold", 0.8f);
        if (form == 4) Shoulders(rig, "plate:steel", "glow:fire");
    }

    /// <summary>A snow cub crowned with crystals.</summary>
    private static void Nevi(Sheet s, Rig rig, string hide, string crest, int form, int mood, string id)
    {
        string fur = "fur:" + hide, gem = "crystal:" + (crest == "snow" ? "ice" : crest), cuff = "fur:" + (hide == "snow" ? "ice" : "snow");
        rig.Bone("root", null, 0, 0, 0);
        Part body = rig.Bone("body", "root", 0, 4, 0).Box(fur, 10.4f, 8.6f, 9.4f, 0, 3.4f, 0, 0.92f).Box(cuff, 9.6f, 3, 9, 0, 6.6f, 0, 0.75f).Ball(cuff, 4, 0, 2, -5);
        rig.Bone("head", "body", 0, 6.8f, 0.3f)
            .Box(fur, 13, 11, 11.4f, 0, 4.6f, 0, 0.8f, front: Picture(s, id, 13, 11, (w, h) => Sheet.CuteFace(fur, w, h, R("ice"), mood, true)))
            .Ball(fur, 4.6f, -5.4f, 9, -0.6f).Ball(fur, 4.6f, 5.4f, 9, -0.6f).Ball(cuff, 2.6f, -5.4f, 9, 1.4f).Ball(cuff, 2.6f, 5.4f, 9, 1.4f);
        Part crown = rig.Bone("crest", "head", 0, 9.4f, -0.8f)
            .Box(gem, 3.2f, 7.6f, 3.2f, 0, 2.6f, 0, 0, 0.15f, ry: 45).Box(gem, 2.4f, 5, 2.4f, -2.6f, 1.4f, 0.2f, 0, 0.15f, ry: 30, rz: 22)
            .Box(gem, 2.4f, 5, 2.4f, 2.6f, 1.4f, 0.2f, 0, 0.15f, ry: 60, rz: -22);
        if (form > 0) crown.Box(gem, 2.4f, 6, 2.4f, 0, 1.2f, -3, 0, 0.15f, ry: 45, rx: -36);
        if (form > 0)
            for (int i = 0; i < (form > 2 ? 5 : 3); i++) // crystals down the back
                body.Box(gem, 2.2f, 5.4f, 2.2f, (i % 2 * 2 - 1) * (i == 0 ? 0 : 2.6f), 7 - i * 1.3f, -4, 0, 0.12f, rx: -58, rz: (i % 2 * 2 - 1) * -16);
        Arms(rig, fur, cuff, 5.5f, 5, form > 0, gem);
        Legs(rig, fur, cuff, 3, 3.4f);
        if (form == 3) Wings(rig, gem, 0.85f);
        if (form == 4) Shoulders(rig, "plate:ice", gem);
    }

    /// <summary>A hopping frog with a leaf-gold cap.</summary>
    private static void Glub(Sheet s, Rig rig, string hide, string crest, string belly, int form, int mood, string id)
    {
        string skin = "goo:" + hide, cap = "skin:" + crest, pale = "skin:" + belly;
        rig.Bone("root", null, 0, 0, 0);
        Part body = rig.Bone("body", "root", 0, 3.2f, 0)
            .Box(skin, 14, 9.6f, 11.4f, 0, 4.4f, 0, 0.78f, 0.9f, front: Picture(s, id, 14, 9.6f, (w, h) => FrogFace(skin, pale, w, h, mood)));
        foreach (int side in new[] { -1, 1 })
        {
            string eye = Picture(s, $"{id}_eye", 5.4f, 5.4f, (w, h) => FrogEye(skin, w, h, mood));
            body.Ball(skin, 5.6f, side * 4.2f, 9.6f, 1.6f, eye).Box(pale, 2.4f, 2.4f, 2.4f, side * 7.4f, 5, 1, 1);
        }
        Part hat = rig.Bone("crest", "body", 0, 9, -1.4f).Box(cap, 9.6f, 2.2f, 8.4f, 0, 0.8f, -0.8f, 0.7f, 0.8f).Box("skin:moss", 1, 3.4f, 1, 0, 3, -1, 0.3f, rx: -12)
            .Box("glow:" + (crest == "gold" ? "gold" : "fire"), 2.6f, 2.6f, 2.6f, 0, 5, -1.4f, 1);
        if (form > 0)
            for (int i = -1; i <= 1; i++) hat.Box(cap, 2, 4, 1.4f, i * 2.8f, 2.4f, -3, 0.2f, 0.2f, rx: -30, rz: -i * 20);
        foreach (int side in new[] { -1, 1 })
        {
            rig.Bone(side < 0 ? "armL" : "armR", "body", side * 5.6f, 2.6f, 3).Box(skin, 2.4f, 4.6f, 2.4f, side * 0.4f, -2, 0.4f, 0.7f, rz: side * 12).Box(pale, 3.4f, 1.2f, 3, side * 0.9f, -4.4f, 1.2f, 0.5f);
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * 6.2f, 1.6f, -2.4f).Box(skin, 4.4f, 5.6f, 7, side * 0.8f, -0.4f, 0, 0.8f, rx: -18).Box(pale, 4.4f, 1.3f, 6, side * 1.6f, -3.6f, 2, 0.5f);
        }
        if (form > 0) foreach (int side in new[] { -1, 1 }) body.Box("glow:" + (crest == "gold" ? "gold" : "teal"), 3, 1.4f, 3, side * 5.4f, 7.4f, -3.6f, 1).Box("glow:teal", 2.2f, 1.2f, 2.2f, side * 3, 8.6f, -4.6f, 1);
        if (form == 3) Wings(rig, "skin:teal", 0.75f);
        if (form == 4) Shoulders(rig, "plate:gold", "glow:rose");
    }

    /// <summary>A flying bee-drone.</summary>
    private static void Zunzo(Sheet s, Rig rig, string hide, string crest, int form, int mood, string id)
    {
        string shell = "plate:" + hide, soft = "skin:" + hide, trim = "skin:" + crest, glow = "glow:" + (crest == "steel" ? "teal" : crest);
        rig.Bone("root", null, 0, 0, 0);
        rig.Bone("body", "root", 0, 6, 0).Box(shell, 7.8f, 7, 7, 0, 1, 0, 0.7f).Box("fur:gold", 8.6f, 3, 7.8f, 0, 3.8f, 0, 0.8f);
        rig.Bone("head", "body", 0, 4.6f, 1.6f)
            .Box(soft, 11.6f, 9.6f, 9.4f, 0, 3.6f, 0, 0.72f, front: Picture(s, id, 11.6f, 9.6f, (w, h) => Sheet.CuteFace(soft, w, h, R(crest == "steel" ? "teal" : crest), mood, true)))
            .Box(trim, 10.4f, 1.6f, 9.8f, 0, 7, -0.2f, 0.6f);
        foreach (int side in new[] { -1, 1 })
        {
            rig.Bone(side < 0 ? "earL" : "earR", "head", side * 2.6f, 8, 1).Box("plate:steel", 0.9f, 5, 0.9f, side * 0.8f, 2.2f, 0.4f, rz: -side * 16, rx: 10).Ball(glow, 2.6f, side * 1.6f, 5, 0.9f);
            string wing = Picture(s, "wing_" + (form > 2 ? "ice" : "snow"), 10, 5, (w, h) => InsectWing(form > 2 ? "ice" : "snow", w, h));
            rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * 2.4f, 5, -2.6f)
                .Box("crystal:snow", 11, 0.5f, 5, side * 6, 0.6f, -0.6f, top: wing, rz: side * 10).Box("crystal:snow", 7.6f, 0.5f, 3.8f, side * 4.4f, -0.8f, -3.2f, top: wing, ry: side * 24, rz: side * 4);
            rig.Bone(side < 0 ? "armL" : "armR", "body", side * 3.8f, 0.6f, 2).Box("plate:steel", 1.6f, 4.4f, 1.6f, 0, -1.6f, 0.6f, 0.4f, rx: -24).Ball(trim, 2.4f, 0, -3.6f, 1.6f);
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * 2, -1.6f, -1).Box("plate:steel", 1.4f, 3.6f, 1.4f, 0, -1.4f, 0, 0.4f).Ball(trim, 2, 0, -3.2f, 0.4f);
        }
        Part tail = rig.Bone("tail", "body", 0, 0, -3).Box("stripe:gold", 6.4f, 6, 7, 0, -0.6f, -3, 0.75f, rx: -14).Box(trim, 6.6f, 6.2f, 1.6f, 0, -0.4f, -2.2f, 0.7f, rx: -14)
            .Box(glow, 2, 4.4f, 2, 0, -2.4f, -7, 0.2f, 0.1f, rx: -118);
        if (form > 0) tail.Box(trim, 5.8f, 5.4f, 1.6f, 0, -1.4f, -4.8f, 0.7f, rx: -14);
        if (form > 0) foreach (int side in new[] { -1, 1 }) rig.Parts[1].Box(trim, 3, 3, 4, side * 4.8f, 3.4f, 0, 0.6f).Box(glow, 1.4f, 1.4f, 2, side * 4.8f, 3.4f, 2.2f, 0.4f);
        if (form > 2) rig.Parts[2].Box(glow, 1.8f, 5.6f, 1.8f, 0, 9.6f, 1.4f, 0.1f, 0.12f, rx: 14);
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

    private static void Wings(Rig rig, string tex, float size)
    {
        foreach (int side in new[] { -1, 1 })
            rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * 2.4f, 6, -3.6f)
                .Box("plate:steel", 9 * size, 1.2f, 1.2f, side * 4 * size, 2, 0, 0.3f, rz: side * 34)
                .Box(tex, 4 * size, 8 * size, 0.8f, side * 4 * size, -0.4f, -0.2f, 0, 0.4f, rx: 180, rz: side * 8)
                .Box(tex, 4 * size, 9 * size, 0.8f, side * 7.4f * size, 1.2f, -0.2f, 0, 0.3f, rx: 180, rz: side * 24);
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

    private static Canvas Ear(string skin, string inner, int w, int h)
    {
        Canvas c = Sheet.On(skin, w, h);
        c.Fill(1, 1, w - 2, h - 3, R(inner)[1]);
        c.Fill(2, 2, Math.Max(1, w - 4), h - 6, R(inner)[2]);
        return c;
    }

    private static Canvas FrogFace(string skin, string belly, int w, int h, int mood)
    {
        Canvas c = Sheet.On(skin, w, h), pale = Sheet.On(belly, w, h);
        for (int y = h * 45 / 100; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w / 2f) / (w * 0.42f), dy = (y - h) / (h * 0.52f);
                if (dx * dx + dy * dy < 1) c[x, y] = pale[x, y];
            }
        int m = h * 42 / 100;
        for (int x = w * 14 / 100; x < w * 86 / 100; x++)
        {
            float t = MathF.Abs(x - w / 2f) / (w * 0.36f);
            c[x, m + 2 - (int)(t * t * 2.6f)] = Ink;
        }
        if (mood > 0) foreach (int side in new[] { -1, 1 }) { c.Fill(w / 2 + side * w / 4, m + 2, 2, 2, White); c[w / 2 + side * w / 4, m + 4] = White; }
        c[w / 2 - 2, m - 3] = Ink; c[w / 2 + 1, m - 3] = Ink;
        return c;
    }

    private static Canvas FrogEye(string skin, int w, int h, int mood)
    {
        Canvas c = Sheet.On(skin, w, h);
        c.Fill(1, 1, w - 2, h - 2, Ink);
        c.Fill(2, 2, w - 4, h - 4, White);
        c.Fill(w / 2 - 1, 2, 3, h - 3, Ink);
        c.Fill(w / 2, 3, 1, 2, White);
        if (mood > 0) c.Fill(1, 1, w - 2, mood + 1, R("moss")[1]);
        return c;
    }

    private static Canvas InsectWing(string ramp, int w, int h)
    {
        Canvas c = Sheet.On("crystal:" + ramp, w, h);
        for (int x = 0; x < w; x++) { c[x, 0] = R(ramp)[2]; c[x, h - 1] = R(ramp)[1]; c[x, h / 2 + (x % 5 == 0 ? 1 : 0)] = R(ramp)[1]; }
        for (int x = 3; x < w; x += 4) c.Fill(x, 1, 1, h - 2, R(ramp)[2]);
        return c;
    }

    // ---- Enemies ------------------------------------------------------------------------------------------------

    public static Rig Enemy(Sheet s, string id)
    {
        var rig = new Rig(s);
        rig.Bone("root", null, 0, 0, 0);
        switch (id)
        {
            case "e_chaser": // glitched beetle
            {
                rig.Bone("body", "root", 0, 4, 0).Box("scale:rot", 10.4f, 6, 11, 0, 1.4f, -1, 0.75f, 0.86f).Box("glow:teal", 0.8f, 6.2f, 9, 0, 1.6f, -1.2f, 0.6f)
                    .Box("glow:teal", 1.6f, 1, 1.6f, -2.8f, 4, -2, 0.6f).Box("glow:teal", 1.6f, 1, 1.6f, 2.8f, 4, -2.6f, 0.6f);
                rig.Bone("head", "body", 0, 0.8f, 4.4f).Box("skin:rot", 7, 5, 4.6f, 0, 0.2f, 1.2f, 0.6f, front: Picture(s, id, 7, 5, (w, h) => Sheet.AngryFace("skin:rot", w, h, R("fire"))))
                    .Box("plate:steel", 0.8f, 4.4f, 0.8f, -2, 3.4f, 1, 0, 0.3f, rx: 24, rz: 18).Box("plate:steel", 0.8f, 4.4f, 0.8f, 2, 3.4f, 1, 0, 0.3f, rx: 24, rz: -18);
                rig.Bone("jawL", "head", -1.8f, -1.6f, 3).Box("skin:gold", 1.4f, 1.2f, 3.4f, 0, 0, 1.2f, 0, 0.6f, ry: 22);
                rig.Bone("jawR", "head", 1.8f, -1.6f, 3).Box("skin:gold", 1.4f, 1.2f, 3.4f, 0, 0, 1.2f, 0, 0.6f, ry: -22);
                Insect(rig, "skin:rot", 5, 3.4f, 4.6f);
                return rig.Clip("move", "scuttle");
            }
            case "e_swarm": // bit-fly
            {
                rig.Bone("body", "root", 0, 0, 0).Box("fur:rose", 5.8f, 5.4f, 5.8f, 0, 0, 0, 0.9f, front: Picture(s, id, 5.8f, 5.4f, (w, h) => Sheet.AngryFace("fur:rose", w, h, R("gold"), 0, 2)))
                    .Box("stripe:rose", 4, 4, 4.6f, 0, -0.6f, -3.6f, 0.8f).Box("skin:snow", 0.9f, 2.6f, 0.9f, 0, -1.2f, -6.6f, 0, 0.1f, rx: -110);
                string wing = Picture(s, "wing_snow", 10, 5, (w, h) => InsectWing("snow", w, h));
                foreach (int side in new[] { -1, 1 }) rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * 1.4f, 2.2f, -1).Box("crystal:snow", 6.4f, 0.4f, 3.4f, side * 3.4f, 0.4f, -0.8f, top: wing, ry: side * 16);
                return rig.Clip("move", "buzz").Clip("always", "flutter");
            }
            case "e_exploder": // walking bomb
            {
                rig.Bone("body", "root", 0, 6.6f, 0).Box("lava:steel", 11, 11, 11, 0, 0, 0, 0.98f, front: Picture(s, id, 11, 11, (w, h) => Sheet.AngryFace("lava:steel", w, h, R("fire"), 2)))
                    .Box("plate:steel", 4, 2, 4, 0, 5.4f, 0, 0.5f).Box("rope:gold", 1, 3, 1, 0, 7.2f, 0, 0.3f, rz: 14);
                rig.Bone("spark", "body", -0.4f, 9.2f, 0).Box("glow:fire", 2.6f, 2.6f, 2.6f, 0, 0, 0, 0, ry: 45, rx: 35).Box("glow:gold", 1.4f, 4, 1.4f, 0, 0, 0, 0, 0.3f);
                Feet(rig, "plate:steel", 3, -5.2f, 3.4f);
                return rig.Clip("move", "waddle").Clip("windup", "fuse");
            }
            case "e_splitter": // two cells still holding hands
            {
                rig.Bone("body", "root", 0, 5, 0).Ball("goo:moss", 5, 0, 0, 0);
                foreach (int side in new[] { -1, 1 })
                    rig.Bone(side < 0 ? "cellL" : "cellR", "body", side * 4, 0, 0)
                        .Box("goo:moss", 9, 9.6f, 9, 0, 0, 0, 0.95f, front: Picture(s, id + (side < 0 ? "l" : "r"), 9, 9.6f, (w, h) => Sheet.GreatEye("goo:moss", w, h, R("gold"), false, 0.25f)))
                        .Ball("glow:gold", 3, side * 1.6f, 3.6f, -2).Ball("glow:rose", 2, side * 2.4f, -1, -3.6f).Ball("goo:moss", 3, side * 3.6f, -3.4f, 2);
                return rig.Clip("move", "squish");
            }
            case "e_shooter": // floating turret eye
                rig.Bone("body", "root", 0, 7, 0).Box("plate:steel", 11.4f, 11, 11, 0, 0, 0, 0.88f, front: Picture(s, id, 11.4f, 11, (w, h) => Sheet.GreatEye("plate:steel", w, h, R("rose"), false, 0.42f)))
                    .Box("plate:steel", 8.4f, 1.6f, 3, 0, 5, 3, 0.4f, rx: 24).Box("skin:rose", 2.2f, 2.6f, 2.2f, 0, 6.4f, -1, 0.4f).Ball("glow:rose", 2, 0, 8.4f, -1);
                rig.Bone("fins", "body", 0, 0, -1).Box("skin:rose", 4, 2, 4, -6.8f, 0, 0, 0, 0.5f, rz: 90).Box("skin:rose", 4, 2, 4, 6.8f, 0, 0, 0, 0.5f, rz: -90);
                rig.Bone("ring", "root", 0, 0.6f, 0).Box("glow:rose", 5, 1, 5, 0, 0, 0, 0.9f).Box("plate:steel", 7, 1.2f, 1.6f, 0, 0.6f, 0).Box("plate:steel", 1.6f, 1.2f, 7, 0, 0.6f, 0);
                return rig.Clip("move", "float");
            case "e_popup": // a window that will not close
                rig.Bone("body", "root", 0, 4, 0).Box("skin:snow", 14, 12, 2.4f, 0, 6, 0, front: Picture(s, id, 14, 12, PopupWindow), back: Picture(s, id + "_back", 14, 12, (w, h) => Sheet.On("plate:frost", w, h)));
                rig.Bone("armL", "body", -7, 5, 0).Box("skin:snow", 1.4f, 4.4f, 1.4f, 0, -2, 0, 0.3f).Ball("skin:snow", 2.6f, 0, -4.4f, 0);
                rig.Bone("armR", "body", 7, 5, 0).Box("skin:snow", 1.4f, 4.4f, 1.4f, 0, -2, 0, 0.3f).Ball("skin:snow", 2.6f, 0, -4.4f, 0);
                Feet(rig, "skin:snow", 3.4f, 0.4f, 4.2f);
                return rig.Clip("move", "nag").Clip("spawn", "nag");
            case "e_tank": // armoured server
                rig.Bone("body", "root", 0, 4.4f, 0).Box("plate:steel", 15, 15.4f, 11, 0, 7, 0, 0.12f, 0.94f, front: Picture(s, id, 15, 15.4f, (w, h) => ServerFace("plate:steel", w, h, "gold", false)), back: Picture(s, "vents", 15, 15.4f, (w, h) => Sheet.On("vent:steel", w, h)))
                    .Box("plate:steel", 10, 2.4f, 8, 0, 15.4f, 0, 0.3f, 0.8f).Box("vent:steel", 2, 9, 8, -8.2f, 7.6f, 0).Box("vent:steel", 2, 9, 8, 8.2f, 7.6f, 0).Box("glow:gold", 1.4f, 2.4f, 1.4f, 3, 17.4f, -1, 0.4f);
                Feet(rig, "plate:steel", 4.2f, 0.4f, 6);
                return rig.Clip("move", "stomp");
            case "e_bigtank": // the miniboss: a red server with fists
                rig.Bone("body", "root", 0, 7, 0).Box("plate:rose", 24, 23, 17, 0, 10.4f, 0, 0.14f, 0.92f, front: Picture(s, id, 24, 23, (w, h) => ServerFace("plate:rose", w, h, "fire", true)), back: Picture(s, "vents_rose", 24, 23, (w, h) => Sheet.On("vent:rose", w, h)))
                    .Box("plate:steel", 18, 4, 13, 0, 22.8f, 0, 0.3f, 0.8f).Box("skin:snow", 3.4f, 9, 3.4f, -9.6f, 24, 1, 0, 0.12f, rz: 30).Box("skin:snow", 3.4f, 9, 3.4f, 9.6f, 24, 1, 0, 0.12f, rz: -30)
                    .Box("plate:steel", 7, 5, 9, -13, 18, 0, 0.4f, rz: 14).Box("plate:steel", 7, 5, 9, 13, 18, 0, 0.4f, rz: -14).Box("glow:fire", 2, 5, 2, 0, 26, -3, 0.3f, 0.3f);
                foreach (int side in new[] { -1, 1 })
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 14, 16, 0).Box("cable:steel", 4, 10, 4, 0, -5, 0, 0.5f).Box("plate:rose", 7.4f, 7, 7.6f, 0, -12, 1, 0.35f).Box("skin:snow", 7.8f, 1.4f, 2, 0, -13, 4.6f, 0.2f);
                Feet(rig, "plate:steel", 6.4f, 0.6f, 9.6f);
                return rig.Clip("move", "stomp").Clip("windup", "paw").Clip("charge", "stomp");
            case "e_charger": // cargo mule
                rig.Bone("body", "root", 0, 7, 0).Box("fur:gold", 8.4f, 7.4f, 13, 0, 1, -1, 0.65f);
                rig.Bone("head", "body", 0, 3.4f, 5.4f).Box("fur:gold", 7, 6.4f, 7, 0, 1, 1.4f, 0.6f, front: Picture(s, id, 7, 6.4f, (w, h) => Sheet.AngryFace("fur:gold", w, h, R("rose"))))
                    .Box("skin:snow", 5, 3, 3, 0, -1, 5, 0.6f).Box("skin:snow", 1.8f, 7, 1.8f, -3, 4.4f, 3, 0, 0.1f, rx: 48, rz: 14).Box("skin:snow", 1.8f, 7, 1.8f, 3, 4.4f, 3, 0, 0.1f, rx: 48, rz: -14);
                rig.Bone("cargo", "body", 0, 4.4f, -2).Box("stone:ruin", 9.4f, 5, 6, 0, 2.2f, 0, top: null).Box("glow:teal", 1.4f, 1.4f, 6.2f, 0, 2.4f, 0).Box("plate:steel", 5.4f, 3, 4.4f, 0.6f, 6, 0.2f);
                Quad(rig, "fur:gold", "skin:ruin", 2.9f, 4, 6.4f);
                rig.Bone("tail", "body", 0, 2.6f, -7).Box("rope:ruin", 1.4f, 1.4f, 5, 0, -0.6f, -2, 0.4f, rx: -30);
                return rig.Clip("move", "trot").Clip("windup", "paw").Clip("charge", "gallop");
            case "e_thief": // hooded sneak with a sack
                rig.Bone("body", "root", 0, 4, 0).Box("cloth:night", 7.6f, 8, 6.4f, 0, 2.8f, 0, 0.55f, 0.66f).Box("rope:gold", 6.6f, 1, 5.8f, 0, 2.4f, 0, 0.6f);
                rig.Bone("head", "body", 0, 6.2f, 0.4f).Box("cloth:steel", 8.4f, 7.6f, 7.8f, 0, 2.6f, 0, 0.75f, front: Picture(s, id, 8.4f, 7.6f, HoodFace)).Box("cloth:steel", 3, 4, 3, 0, 5, -3, 0.4f, 0.2f, rx: -52);
                rig.Bone("sack", "body", 0, 4.4f, -3).Box("cloth:ruin", 7.6f, 7.4f, 7, 0, 0.4f, -2.6f, 0.9f, 0.8f).Box("rope:gold", 3, 1.4f, 3, 0, 4.4f, -2.2f, 0.6f).Box("glow:gold", 2, 2, 0.8f, 1.4f, 5, -1.6f, 0.4f);
                foreach (int side in new[] { -1, 1 }) rig.Bone(side < 0 ? "armL" : "armR", "body", side * 3.6f, 5, 0.6f).Box("cloth:steel", 2.2f, 4.6f, 2.2f, side * 0.3f, -1.8f, 0, 0.6f).Ball("skin:gold", 2.2f, side * 0.3f, -4.2f, 0.2f);
                Feet(rig, "cloth:steel", 1.9f, 0, 3.8f);
                return rig.Clip("move", "sneak").Clip("windup", "sneak");
            case "e_rage": // mad antivirus
            {
                rig.Bone("body", "root", 0, 6.4f, 0).Box("goo:rose", 9.6f, 9.6f, 9.6f, 0, 0, 0, 0.95f, front: Picture(s, id, 9.6f, 9.6f, (w, h) => Sheet.AngryFace("goo:rose", w, h, R("gold"), 3)));
                Part spikes = rig.Bone("spikes", "body", 0, 0, 0);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 40, lift = i % 3 == 0 ? 34 : i % 3 == 1 ? 0 : -30, r = 5.6f;
                    float cx = MathF.Sin(a * MathF.PI / 180) * MathF.Cos(lift * MathF.PI / 180) * r, cz = MathF.Cos(a * MathF.PI / 180) * MathF.Cos(lift * MathF.PI / 180) * r;
                    spikes.Box("skin:fire", 2, 4.4f, 2, cx, MathF.Sin(lift * MathF.PI / 180) * r, cz, 0, 0.12f, rx: 90 - lift, ry: a);
                }
                spikes.Box("skin:fire", 2.2f, 4.6f, 2.2f, 0, 6, 0, 0, 0.12f);
                return rig.Clip("move", "spinball");
            }
            case "e_zombie": // server that will not stay dead
                rig.Bone("body", "root", 0, 4.6f, 0).Box("plate:moss", 9.6f, 11, 7, 0, 5, 0, 0.12f, front: Picture(s, id, 9.6f, 11, (w, h) => ZombieFace(w, h)), back: Picture(s, "vents_moss", 9.6f, 11, (w, h) => Sheet.On("vent:moss", w, h)))
                    .Box("cable:steel", 1.4f, 4, 1.4f, -3, 11.6f, 0, 0.3f, rz: 28).Box("rope:rose", 1.2f, 4, 1.2f, 4.4f, 4, 3, 0.3f, rz: 30).Box("goo:moss", 4, 1.4f, 5, 2.4f, 10.6f, 0, 0.7f);
                foreach (int side in new[] { -1, 1 }) rig.Bone(side < 0 ? "armL" : "armR", "body", side * 5.6f, 8, 1).Box("cable:moss", 2.4f, 6, 2.4f, 0, -2.6f, 0, 0.5f).Box("skin:rot", 3, 2.6f, 3, 0, -6, 0, 0.5f);
                Feet(rig, "plate:moss", 2.6f, 0.6f, 4.8f);
                return rig.Clip("move", "shamble").Clip("down", "down");
            default: return Boss(s, rig, id);
        }
    }

    private static void Insect(Rig rig, string skin, float x, float z, float reach)
    {
        Part a = rig.Bone("legA", "root", 0, 2.6f, 0), b = rig.Bone("legB", "root", 0, 2.6f, 0);
        for (int i = -1; i <= 1; i++)
            foreach (int side in new[] { -1, 1 })
                ((i + 1) % 2 == (side + 1) / 2 ? a : b).Box(skin, reach, 1.4f, 1.4f, side * x, 0.8f, i * z - 0.6f, 0.3f, ry: side * i * 16, rz: side * 14)
                    .Box(skin, 1.3f, 3.6f, 1.3f, side * (x + reach / 2 - 0.4f), -0.9f, i * (z + 0.6f) - 0.6f, 0.2f, 1, rz: side * 12);
    }

    private static void Feet(Rig rig, string skin, float x, float y, float size)
    {
        foreach (int side in new[] { -1, 1 })
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * x, y, 0).Box(skin, size * 0.6f, size, size * 0.6f, 0, -size * 0.36f, 0, 0.3f)
                .Box(skin, size * 0.86f, size * 0.36f, size * 1.2f, 0, -size * 0.72f, size * 0.16f, 0.35f);
    }

    private static void Quad(Rig rig, string skin, string hoof, float x, float z, float length)
    {
        Part a = rig.Bone("legA", "body", 0, -1, 0), b = rig.Bone("legB", "body", 0, -1, 0);
        foreach (int side in new[] { -1, 1 })
            foreach (int end in new[] { -1, 1 })
                (side == end ? a : b).Box(skin, 2.6f, length - 1, 2.8f, side * x, -length / 2 + 1, end * z - 1, 0.5f).Box(hoof, 3, 1.8f, 3.4f, side * x, -length + 1, end * z - 0.7f, 0.3f);
    }

    private static Canvas PopupWindow(int w, int h)
    {
        Canvas c = Sheet.On("skin:snow", w, h);
        c.Fill(0, 0, w, 5, Sheet.Glow(R("ice")[1])); c.Fill(1, 1, 5, 2, Sheet.Glow(R("ice")[3]));
        c.Fill(w - 5, 1, 4, 3, Sheet.Glow(R("rose")[2])); c[w - 4, 1] = White; c[w - 2, 1] = White; c[w - 3, 2] = White; c[w - 4, 3] = White; c[w - 2, 3] = White;
        foreach (int side in new[] { -1, 1 })
        {
            int x = w / 2 + side * 4 - 1;
            c.Fill(x, 8, 3, 4, Ink); c[x + 1, 9] = Sheet.Glow(R("rose")[4]);
            for (int i = 0; i < 4; i++) c[w / 2 + side * (2 + i), 8 - i / 2 - 1 + 0] = Ink;
        }
        c.Fill(w / 2 - 4, h - 5, 9, 3, Sheet.Glow(R("moss")[3])); c.Fill(w / 2 - 2, h - 4, 5, 1, White);
        for (int x = 0; x < w; x++) c[x, h - 1] = R("snow")[0];
        for (int y = 5; y < h; y++) { c[0, y] = R("snow")[0]; c[w - 1, y] = R("snow")[0]; }
        return c;
    }

    private static Canvas ServerFace(string skin, int w, int h, string light, bool teeth)
    {
        Canvas c = Sheet.On(skin, w, h);
        int visor = h * 20 / 100, tall = Math.Max(6, h * 26 / 100);
        c.Fill(2, visor, w - 4, tall, Ink);
        foreach (int side in new[] { -1, 1 })
            for (int i = 0; i < w / 5; i++)
                for (int j = 0; j < tall - 2; j++)
                {
                    int x = w / 2 + side * (2 + i) - (side < 0 ? 1 : 0);
                    if (j >= (w / 5 - i) * (tall - 3) / (w / 5) * 6 / 10) c[x, visor + 1 + j] = Sheet.Glow(R(light)[j < tall / 2 ? 4 : 3]);
                }
        for (int y = visor + tall + 3; y < h - 4; y += 4)
        {
            c.Fill(3, y, w - 6, 2, Ink);
            if (teeth) for (int x = 4; x < w - 5; x += 4) c.Fill(x, y, 2, 2, White);
            else { c.Fill(4, y, 2, 1, Sheet.Glow(R("moss")[4])); c.Fill(w - 8, y, 3, 1, Sheet.Glow(R(light)[3])); }
        }
        return c;
    }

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

    private static Canvas ZombieFace(int w, int h)
    {
        Canvas c = Sheet.On("plate:moss", w, h);
        c.Fill(2, 3, w - 4, 6, Ink);
        c.Fill(3, 4, 3, 4, Sheet.Glow(R("rot")[4])); c.Fill(w - 6, 5, 3, 2, Sheet.Glow(R("rose")[3]));
        for (int i = 0; i < 7; i++) c[w / 2 + (i % 3) - 1, 1 + i] = R("snow")[3]; // the crack
        c.Fill(3, h - 6, w - 6, 3, Ink); c.Fill(4, h - 6, 2, 1, White); c.Fill(w - 7, h - 4, 2, 1, White);
        return c;
    }

    // ---- Bosses -------------------------------------------------------------------------------------------------

    private static Rig Boss(Sheet s, Rig rig, string id)
    {
        switch (id)
        {
            case "boss": // Raiz Mestra: a tree of cables around one eye
            case "boss_thorn":
            {
                bool thorn = id != "boss";
                string bark = thorn ? "cable:rose" : "cable:moss", flesh = thorn ? "goo:rose" : "goo:moss", tip = thorn ? "glow:rose" : "glow:fire";
                rig.Bone("body", "root", 0, 18, 0).Box(flesh, 34, 32, 32, 0, 2, 0, 0.9f, 0.9f, front: Picture(s, id, 34, 32, (w, h) => Sheet.GreatEye(flesh, w, h, R(thorn ? "rose" : "fire"), true, 0.26f, true)))
                    .Box(bark, 36, 5, 34, 0, -8, 0, 0.8f).Box(bark, 5, 30, 34, -10, 4, -1, 0.8f, rz: 10).Box(bark, 5, 30, 34, 10, 4, -1, 0.8f, rz: -10);
                foreach (int side in new[] { -1, 1 })
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 14, 8, 0).Box(bark, 6, 16, 6, side * 5, 5, 0, 0.5f, rz: -side * 40).Box(bark, 5, 14, 5, side * 12, 15, 2, 0.5f, 0.8f, rz: -side * 16)
                        .Box(tip, 6, 9, 6, side * 14, 24, 3, 0.8f, 0.4f).Box(bark, 3, 9, 3, side * 13, 9, 3, 0.4f, 0.3f, rz: -side * 80);
                Part top = rig.Bone("top", "body", 0, 15, -2);
                for (int i = -1; i <= 1; i++) top.Box(bark, 5, 15, 5, i * 8, 6, -MathF.Abs(i) * 2, 0.5f, 0.7f, rz: -i * 24).Box(tip, 5.4f, 7, 5.4f, i * 11.4f, 14, -MathF.Abs(i) * 2, 0.8f, 0.4f);
                Part a = rig.Bone("legA", "root", 0, 6, 0), b = rig.Bone("legB", "root", 0, 6, 0);
                for (int i = 0; i < 8; i++)
                {
                    float t = i * MathF.Tau / 8 + 0.39f, deg = t * 180 / MathF.PI;
                    (i % 2 == 0 ? a : b).Box(bark, 5.4f, 5.4f, 17, MathF.Sin(t) * 17, 1, MathF.Cos(t) * 17, 0.5f, ry: deg, rx: 24).Box(bark, 4, 4, 9, MathF.Sin(t) * 26, -4, MathF.Cos(t) * 26, 0.5f, ry: deg, rx: 4);
                }
                if (thorn)
                {
                    Part spikes = rig.Bone("spikes", "body", 0, 2, 0);
                    for (int i = 0; i < 14; i++)
                    {
                        float yaw = i * 137.5f, lift = -20 + i % 5 * 20, r = 17, k = MathF.PI / 180;
                        if (MathF.Abs((yaw + 180) % 360 - 180) < 46 && lift < 30) continue; // not over the eye
                        spikes.Box("skin:snow", 4.4f, 12, 4.4f, MathF.Sin(yaw * k) * MathF.Cos(lift * k) * r, MathF.Sin(lift * k) * r, MathF.Cos(yaw * k) * MathF.Cos(lift * k) * r, 0, 0.08f, rx: 90 - lift, ry: yaw);
                    }
                }
                return rig.Clip("move", "creep").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam");
            }
            case "boss_pharaoh": // an obsolete server on its throne
            {
                rig.Bone("body", "root", 0, 10, 0).Box("stone:dune", 26, 24, 18, 0, 11, 0, 0.12f, 0.88f, front: Picture(s, id + "_chest", 26, 24, PharaohChest))
                    .Box("stripe:gold", 28, 4, 20, 0, 21, 0, 0.2f).Box("plate:ice", 8, 14, 2, 0, 5, 9.6f);
                rig.Bone("head", "body", 0, 24, 1).Box("plate:steel", 19, 17, 15, 0, 8, 0, 0.25f, front: Picture(s, id, 19, 17, PharaohFace))
                    .Box("stripe:gold", 27, 9, 17, 0, 15, -2, 0.5f, 0.76f).Box("stripe:gold", 6, 22, 12, -12, 4, -2, 0.3f, 1, rz: -10).Box("stripe:gold", 6, 22, 12, 12, 4, -2, 0.3f, 1, rz: 10)
                    .Box("skin:gold", 4, 9, 4, 0, -2.6f, 7, 0.2f, 1.3f).Box("glow:fire", 3, 6, 3, 0, 20, 8, 0.4f, 0.4f);
                foreach (int side in new[] { -1, 1 })
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 17, 19, 0).Box("stripe:gold", 9, 6, 10, 0, 1, 0, 0.5f).Box("stone:dune", 6, 13, 6, side, -6, 1, 0.4f).Box("plate:gold", 7.4f, 5, 7.4f, side, -13, 2, 0.4f)
                        .Box(side > 0 ? "stripe:ice" : "skin:gold", 2, 26, 2, side, -9, 6, 0.3f).Box("glow:gold", 5, 5, 5, side, 5, 6, side > 0 ? 1 : 0, ry: 45);
                Feet(rig, "stone:dune", 7, 0, 14);
                return rig.Clip("move", "march").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam");
            }
            case "boss_worm": // silicon worm rising out of the sand
            {
                Part coil = rig.Bone("coil", "root", 0, 0, -8).Box("scale:dune", 24, 13, 24, 0, 3, 0, 0.9f).Box("stone:dune", 34, 4, 32, 0, 0, 0, 0.8f);
                for (int i = 0; i < 6; i++) coil.Box("stone:ruin", 6, 6, 6, MathF.Sin(i) * 16, 1, MathF.Cos(i) * 15, 0.3f, ry: i * 50, rx: 20);
                string parent = "coil";
                float[] width = [19, 18, 17, 16];
                for (int i = 0; i < 4; i++)
                {
                    string name = "neck" + (i + 1);
                    rig.Bone(name, parent, 0, i == 0 ? 7 : 7.4f, i == 0 ? -4 : i * 1.6f).Box("scale:dune", width[i], 11, width[i], 0, 3, 0, 0.75f, rx: i * 8)
                        .Box("glow:gold", width[i] + 0.8f, 1.6f, width[i] + 0.8f, 0, 6.6f, 0.6f, 0.8f, rx: i * 8).Box("skin:ruin", 3, 8, 3, 0, 5, -width[i] / 2, 0, 0.1f, rx: -58);
                    parent = name;
                }
                rig.Bone("head", parent, 0, 9, 4).Box("scale:dune", 22, 17, 21, 0, 3, 4, 0.7f, front: Picture(s, id, 22, 17, WormMouth)).Box("glow:gold", 4, 4, 3, -7, 9, 11, 0.9f).Box("glow:gold", 4, 4, 3, 7, 9, 11, 0.9f)
                    .Box("glow:fire", 3, 3, 2, -3, 11.4f, 9.6f, 0.9f).Box("glow:fire", 3, 3, 2, 3, 11.4f, 9.6f, 0.9f).Box("skin:snow", 4, 12, 4, 0, 13, 0, 0, 0.1f, rx: -40);
                rig.Bone("jawL", "head", -8, 1, 12).Box("skin:snow", 4, 4, 12, 0, 0, 5, 0.1f, 0.5f, ry: 14).Box("skin:snow", 3, 3, 6, 2, 0, 11, 0, 0.3f, ry: 40);
                rig.Bone("jawR", "head", 8, 1, 12).Box("skin:snow", 4, 4, 12, 0, 0, 5, 0.1f, 0.5f, ry: -14).Box("skin:snow", 3, 3, 6, -2, 0, 11, 0, 0.3f, ry: -40);
                return rig.Clip("move", "slither").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam");
            }
            case "boss_zero": // a frozen processor
            {
                Part body = rig.Bone("body", "root", 0, 18, 0).Box("crystal:ice", 32, 32, 14, 0, 2, 0, 0.1f, front: Picture(s, id, 32, 32, ZeroFace)).Box("plate:frost", 36, 36, 6, 0, 2, -1);
                for (int i = 0; i < 6; i++)
                {
                    float at = -14 + i * 5.6f;
                    body.Box("skin:gold", 2, 5, 2, at, 21.6f, -1).Box("skin:gold", 2, 5, 2, at, -17.6f, -1).Box("skin:gold", 5, 2, 2, -19.6f, 2 + at, -1).Box("skin:gold", 5, 2, 2, 19.6f, 2 + at, -1);
                }
                body.Box("crystal:ice", 6, 16, 6, -9, 24, 0, 0, 0.1f, ry: 45, rz: 14).Box("crystal:ice", 7, 20, 7, 0, 26, 0, 0, 0.1f, ry: 45).Box("crystal:ice", 6, 16, 6, 9, 24, 0, 0, 0.1f, ry: 45, rz: -14);
                foreach (int side in new[] { -1, 1 })
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 25, 6, 2).Box("crystal:ice", 8, 9, 8, 0, 0, 0, 0.2f, ry: 45).Box("crystal:frost", 9, 11, 9, side, -11, 3, 0.25f).Box("crystal:ice", 3, 8, 3, side * 3, -18, 4, 0, 0.1f, rx: 180);
                Part ring = rig.Bone("ring", "root", 0, 4, 0);
                for (int i = 0; i < 7; i++) { float t = i * MathF.Tau / 7; ring.Box("crystal:ice", 4, 11, 4, MathF.Sin(t) * 26, 2 + i % 2 * 4, MathF.Cos(t) * 26, 0, 0.12f, ry: i * 40, rz: 14); }
                return rig.Clip("move", "drift").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam");
            }
            default: // Super Cooler: a fan with legs
            {
                Part body = rig.Bone("body", "root", 0, 12, 0).Box("plate:steel", 40, 38, 9, 0, 18, -3.4f, 0.1f).Box("skin:night", 34, 32, 2, 0, 18, 1);
                foreach (int side in new[] { -1, 1 })
                    body.Box("plate:steel", 4, 38, 13, side * 18.4f, 18, 0, 0.1f).Box("plate:steel", 40, 4, 13, 0, 18 + side * 17.4f, 0, 0.1f).Box("glow:ice", 2, 30, 1, side * 18.4f, 18, 6.6f).Box("vent:steel", 14, 26, 3, side * 9, 18, -9)
                        .Box("skin:gold", 4, 4, 14, side * 18, 35, 0, 0.5f).Box("skin:gold", 4, 4, 14, side * 18, 1, 0, 0.5f);
                Part fan = rig.Bone("fan", "body", 0, 18, 4);
                for (int i = 0; i < 7; i++)
                {
                    float t = i * MathF.Tau / 7;
                    fan.Box("crystal:ice", 7, 13, 1.4f, MathF.Sin(t) * 9.6f, MathF.Cos(t) * 9.6f, 0, 0.1f, 1.25f, ry: 24, rz: -t * 180 / MathF.PI);
                }
                rig.Bone("hub", "body", 0, 18, 6.6f).Box("plate:steel", 13, 13, 5, 0, 0, 0, 0.6f, front: Picture(s, id, 13, 13, (w, h) => Sheet.GreatEye("plate:steel", w, h, R("ice"), true, 0.44f)))
                    .Box("plate:steel", 12, 3, 4, 0, 6.4f, 1.4f, 0.3f, rz: 0);
                foreach (int side in new[] { -1, 1 })
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 21, 24, 0).Box("cable:steel", 5, 14, 5, side * 1.6f, -6, 0, 0.5f).Box("plate:ice", 9, 9, 9, side * 2, -16, 2, 0.35f);
                Feet(rig, "plate:steel", 10, 1, 15);
                return rig.Clip("move", "march").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam").Clip("always", "fan");
            }
        }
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

    private static Canvas ZeroFace(int w, int h)
    {
        Canvas c = Sheet.On("crystal:ice", w, h);
        for (int i = 0; i < w; i += 6) { c.Fill(i, 1, 3, 1, R("gold")[3]); c.Fill(i, h - 2, 3, 1, R("gold")[3]); }
        c.Fill(8, 8, w - 16, h - 16, R("ice")[1]); c.Fill(9, 9, w - 18, h - 18, R("night")[1]);
        foreach (int side in new[] { -1, 1 })
            for (int i = 0; i < 9; i++) for (int j = 0; j < 7; j++)
                if (j > (8 - i) / 2) c[w / 2 + side * (3 + i) - (side < 0 ? 1 : 0), 15 + j] = Sheet.Glow(R("ice")[j > 4 ? 3 : 4]);
        int m = h - 18;
        for (int x = 13; x < w - 13; x++) c.Fill(x, m + (x / 3 % 2 == 0 ? 0 : 2), 1, 2, Sheet.Glow(R("ice")[4]));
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
