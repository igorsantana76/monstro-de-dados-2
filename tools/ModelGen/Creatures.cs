using SpriteGen;

namespace ModelGen;

/// <summary>
/// The living things. Each one recalls a different creature of fantasy, so it can be told apart by its outline alone:
/// dragon, nine-tailed fox, unicorn, kappa and a winged humanoid to play with; eleven beasts, a minotaur and six giants to fight.
/// </summary>
internal static partial class Models
{
    private static readonly int[] Sides = [-1, 1];

    /// <summary>A long shape that starts at a point and grows along its own height: horns, feathers, tails, antlers.</summary>
    private static Part Spike(this Part part, string tex, float width, float length, float x, float y, float z, float rx = 0, float rz = 0, float ry = 0,
        float taper = 0.12f, float round = 0, float depth = 0)
    {
        const float k = MathF.PI / 180;
        float dx = -MathF.Sin(rz * k), dy = MathF.Cos(rz * k) * MathF.Cos(rx * k), dz = MathF.Cos(rz * k) * MathF.Sin(rx * k);
        (dx, dz) = (dx * MathF.Cos(ry * k) + dz * MathF.Sin(ry * k), dz * MathF.Cos(ry * k) - dx * MathF.Sin(ry * k));
        return part.Box(tex, width, length, depth > 0 ? depth : width, x + dx * length / 2, y + dy * length / 2, z + dz * length / 2, round, taper, rx, ry, rz);
    }

    private static Part Eyes(this Part head, string glow, float x, float y, float z, float size, float tilt = 0)
    {
        foreach (int side in Sides)
            head.Box("skin:night", size * 1.5f, size * 1.5f, size, side * x, y, z, rz: side * tilt).Box(glow, size, size, size, side * x, y, z + size * 0.25f, rz: side * tilt);
        return head;
    }

    /// <summary>A pair of feathered wings, open to the sides and leaning back so they are seen from above.</summary>
    private static void Feathers(Rig rig, string tex, string tip, float size, float x, float y, float z, int count = 4, float lean = -34)
    {
        foreach (int side in Sides)
        {
            Part wing = rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * x, y, z).Spike(tex, 2.2f * size, 7 * size, 0, 0, 0, lean, -side * 58, 0, 0.7f, 0.6f, 1.6f * size);
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f), along = 2 + t * 4.4f;
                wing.Spike(i == count - 1 ? tip : tex, 3.5f * size, (6 + t * 4.4f) * size, side * along * 0.85f * size, along * 0.44f * size, -along * 0.3f * size, lean, -side * (152 - t * 60), 0, 0.45f, 0, 0.8f * size);
            }
        }
    }

    /// <summary>A pair of skin wings with two fingers.</summary>
    private static void Leather(Rig rig, string bone, string skin, float size, float x, float y, float z, float lean = -30)
    {
        foreach (int side in Sides)
            rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * x, y, z)
                .Spike(bone, 1.3f * size, 7.6f * size, 0, 0, 0, lean, -side * 42, 0, 0.6f)
                .Spike(skin, 6 * size, 7.6f * size, side * 1.6f * size, 1.4f * size, -0.6f * size, lean, -side * 128, 0, 0.3f, 0, 0.7f * size)
                .Spike(skin, 6 * size, 9 * size, side * 3.6f * size, 3.6f * size, -1.8f * size, lean, -side * 98, 0, 0.25f, 0, 0.7f * size)
                .Spike(bone, 1.1f * size, 7.4f * size, side * 4.6f * size, 4.6f * size, -2.4f * size, lean, -side * 93, 0, 0.3f);
    }

    // ---- The player's monsters ----------------------------------------------------------------------------------

    /// <summary>A fire dragon: horns, a long snout, skin wings and a tail that ends in flame.</summary>
    private static void Brasito(Sheet s, Rig rig, string hide, string crest, string belly, int form, int mood, string id)
    {
        string skin = "scale:" + hide, soft = "skin:" + hide, flame = "glow:" + (crest is "fire" or "rose" ? crest : "fire"), horn = "skin:" + (form > 0 ? "snow" : belly);
        rig.Bone("root", null, 0, 0, 0);
        Part body = rig.Bone("body", "root", 0, 4.4f, 0)
            .Box(skin, 8.8f, 8.4f, 8, 0, 3.2f, 0, 0.75f, 0.8f).Box("stripe:" + belly, 5.6f, 6, 3, 0, 2.8f, 3, 0.8f);
        for (int i = 0; i < 3; i++) body.Spike(flame, 2.6f, 4 - i * 0.5f, 0, 6.4f - i * 2.2f, -3 - i * 0.5f, -52 - i * 14, depth: 1.6f);
        Part head = rig.Bone("head", "body", 0, 6.8f, 0.6f)
            .Box(soft, 11.4f, 9.4f, 9.6f, 0, 4, 0, 0.66f, front: Picture(s, id, 11.4f, 9.4f, (w, h) => Sheet.HeroFace(soft, w, h, R("fire"), mood, false)))
            .Box(soft, 6.6f, 4, 6.4f, 0, 1.6f, 5.6f, 0.6f, 0.86f, front: Picture(s, id + "_snout", 6.6f, 4, (w, h) => Snout(soft, w, h)))
            .Box("skin:" + belly, 5.6f, 1.6f, 5.4f, 0, -0.6f, 5.2f, 0.5f);
        foreach (int side in Sides)
        {
            head.Spike(horn, 2.4f, form > 0 ? 8.4f : 5.6f, side * 3.6f, 7.4f, -1.6f, -56, -side * 18).Spike(soft, 3.4f, 4.6f, side * 5, 3.4f, -1.4f, -40, -side * 74, depth: 1);
            if (form > 2) head.Spike(horn, 1.8f, 5, side * 5, 5.4f, -1.4f, -40, -side * 52);
        }
        rig.Bone("crest", "head", 0, 8, 0).Spike(flame, 2.6f, 4.6f, 0, 0, 0, -34, depth: 2).Spike(flame, 2.4f, 4, 0, -1, -2.8f, -62, depth: 2);
        Arms(rig, soft, "glow:" + (form > 0 ? "fire" : "gold"), 5, 5.2f, form > 0);
        Legs(rig, soft, "skin:" + belly, 2.8f, 3.8f);
        Leather(rig, horn, "skin:" + (crest == hide ? "gold" : crest), form == 0 ? 0.85f : form == 3 ? 1.4f : 1.1f, 2.6f, 5.8f, -3);
        rig.Bone("tail", "body", 0, 1.6f, -3.4f).Box(skin, 4.2f, 4, 6.4f, 0, 0, -2.4f, 0.7f);
        rig.Bone("tail2", "tail", 0, 0, -5).Box(skin, 2.8f, 2.8f, 6, 0, 0.8f, -2, 0.7f, rx: 22).Spike(flame, 5, 6.4f, 0, 1.6f, -4, -44, taper: 0.1f, round: 0.4f, depth: 2.2f).Spike("glow:gold", 2.4f, 4, 0, 1.8f, -4.2f, -40, depth: 2.6f);
        if (form == 4)
            for (int i = 0; i < 8; i++) // Solarix wears the sun
                body.Spike(flame, 1.9f, 5, 0, 8, -5.4f, 0, i * 45, taper: 0.15f).Spike("glow:gold", 1.2f, 7.4f, 0, 8, -5.8f, 0, i * 45 + 22, taper: 0.1f);
    }

    /// <summary>A storm fox. It gains tails as it grows, up to nine.</summary>
    private static void Voltik(Sheet s, Rig rig, string hide, string crest, string belly, int form, int mood, string id)
    {
        string fur = "fur:" + hide, bright = crest is "gold" or "fire" ? crest : "gold", trim = "skin:" + crest, tip = "glow:" + bright;
        rig.Bone("root", null, 0, 0, 0);
        rig.Bone("body", "root", 0, 4.6f, 0).Box(fur, 7, 8, 6.4f, 0, 3, 0, 0.75f, 0.8f).Box("fur:snow", 5.4f, 4.6f, 3, 0, 4.8f, 2.4f, 0.8f, rx: 10).Spike("fur:snow", 3.4f, 4, 0, 5, 3, 160, depth: 2);
        Part head = rig.Bone("head", "body", 0, 6.4f, 0.4f)
            .Box(fur, 11, 8.6f, 9, 0, 3.6f, 0, 0.7f, front: Picture(s, id, 11, 8.6f, (w, h) => Sheet.HeroFace(fur, w, h, R("teal"), mood, false, Sheet.Glow(R(bright)[3]))))
            .Spike("fur:snow", 4.4f, 5.6f, 0, 1.4f, 3.2f, 92, taper: 0.45f, round: 0.5f, depth: 3).Box("skin:night", 1.6f, 1.3f, 1.2f, 0, 1.8f, 8.6f, 0.6f);
        foreach (int side in Sides)
        {
            head.Spike("fur:snow", 3.6f, 4.4f, side * 4.4f, 2.4f, 0.8f, 0, -side * 112, taper: 0.15f, depth: 2.6f); // cheek tufts
            rig.Bone(side < 0 ? "earL" : "earR", "head", side * 3.4f, 6.8f, -0.4f).Spike(fur, 4.8f, 7.6f, 0, 0, 0, -8, -side * 16, depth: 2.4f).Spike(tip, 2.6f, 5, side * 0.2f, 0.6f, 1, -8, -side * 16, depth: 1);
            if (form > 0) head.Box(tip, 0.8f, 3, 0.8f, side * 1.4f, 7, 3.6f, rz: side * 30, rx: -40);
        }
        Arms(rig, fur, "skin:night", 4.1f, 5, form > 0, tip);
        Legs(rig, fur, "skin:night", 2.4f, 4);
        int tails = form == 0 ? 3 : form < 3 ? 5 : 9;
        rig.Bone("tail", "body", 0, 1.4f, -3);
        foreach (string bone in new[] { "tail", "tail2" })
        {
            Part tail = bone == "tail" ? rig.Parts[^1] : rig.Bone("tail2", "tail", 0, 0, 0);
            for (int i = 0; i < tails; i++)
            {
                if (i % 2 == 0 != (bone == "tail")) continue;
                float a = tails == 1 ? 0 : (i / (tails - 1f) * 2 - 1) * (form == 0 ? 42 : form < 3 ? 62 : 86), length = 9.4f - MathF.Abs(a) * 0.02f;
                tail.Spike(fur, 3.4f, length, 0, 0, -0.6f, -42, a, taper: 1.3f, round: 0.8f, depth: 3.2f);
                const float k = MathF.PI / 180;
                tail.Spike(tip, 4, 4.8f, -MathF.Sin(a * k) * (length - 1), MathF.Cos(a * k) * 0.74f * (length - 1), -0.6f - MathF.Cos(a * k) * 0.67f * (length - 1), -42, a, taper: 0.1f, round: 0.4f, depth: 3);
            }
        }
        if (form == 3) rig.Parts[2].Box(trim, 12, 1.6f, 9.6f, 0, 6, 0, 0.5f);
        if (form == 4) Shoulders(rig, "plate:steel", "glow:fire");
    }

    /// <summary>A unicorn of the snow, with a crystal horn and a frozen mane.</summary>
    private static void Nevi(Sheet s, Rig rig, string hide, string crest, int form, int mood, string id)
    {
        string coat = "skin:" + hide, gem = "crystal:" + (crest == "snow" ? "ice" : crest), hair = "fur:" + (hide == "ice" ? "snow" : "ice"), hoof = "crystal:" + (hide == "ice" ? "snow" : "ice");
        rig.Bone("root", null, 0, 0, 0);
        rig.Bone("body", "root", 0, 4.6f, 0).Box(coat, 8.6f, 8.4f, 9, 0, 3.2f, -0.4f, 0.8f).Box(hair, 7, 3.4f, 4, 0, 5.4f, 2.8f, 0.8f);
        Part head = rig.Bone("head", "body", 0, 7.4f, 1)
            .Box(coat, 9.8f, 9.4f, 9, 0, 4, 0, 0.7f, front: Picture(s, id, 9.8f, 9.4f, (w, h) => Sheet.HeroFace(coat, w, h, R("ice"), mood, false)))
            .Box(coat, 6.2f, 4.6f, 6, 0, 1, 5, 0.75f, front: Picture(s, id + "_muzzle", 6.2f, 4.6f, (w, h) => Muzzle(coat, w, h)));
        foreach (int side in Sides) rig.Bone(side < 0 ? "earL" : "earR", "head", side * 3.4f, 7.8f, -1).Spike(coat, 2.8f, 4.6f, 0, 0, 0, -6, -side * 20, depth: 1.8f);
        Part crown = rig.Bone("crest", "head", 0, 7.4f, 2.6f).Spike("glow:" + (hide == "ice" ? "snow" : "ice"), 2.6f, form == 0 ? 8.6f : form < 3 ? 10.6f : 12.6f, 0, 0, 0, 34, taper: 0.06f, round: 0, depth: 2.6f).Box("skin:gold", 3.2f, 1.2f, 3.2f, 0, 0.8f, 0.4f, 0.4f, rx: 34);
        if (form > 2) foreach (int side in Sides) crown.Spike(gem, 1.8f, 6, side * 2.4f, -0.4f, -0.6f, 20, -side * 26);
        for (int i = 0; i < 5; i++) // the mane falls down the neck and to one side
            head.Box(hair, 3.6f, 4.6f, 3.8f, i % 2 * 1.6f - 0.8f, 8 - i * 2.4f, -1.6f - (i < 2 ? i * 1.8f : 3), 0.7f, 0.8f, rx: -20 - i * 12);
        head.Box(hair, 3, 4, 2.4f, -1.6f, 7.6f, 3.4f, 0.6f, 0.7f, rz: 24);
        Arms(rig, coat, hoof, 4.5f, 5, form > 0, gem);
        Legs(rig, coat, hoof, 2.8f, 4);
        rig.Bone("tail", "body", 0, 4, -4.6f).Spike(hair, 3, 5, 0, 0, 0, -100, taper: 1.3f, round: 0.7f);
        rig.Bone("tail2", "tail", 0, -0.8f, -4.4f).Spike(hair, 4, 7.4f, 0, 0.6f, 0.6f, -152, taper: 0.3f, round: 0.6f);
        if (form > 0) for (int i = 0; i < 3; i++) rig.Parts[1].Spike(gem, 2, 4.6f, (i - 1) * 2.6f, 7, -3.4f, -50, -(i - 1) * 22);
        if (form == 3) Feathers(rig, "crystal:snow", "crystal:ice", 1.05f, 3, 6, -2.6f);
        if (form == 4) Shoulders(rig, "plate:ice", gem);
    }

    /// <summary>A kappa: a shell on the back, a beak and a dish of water on the head.</summary>
    private static void Glub(Sheet s, Rig rig, string hide, string crest, string belly, int form, int mood, string id)
    {
        string skin = "goo:" + hide, shell = "scale:" + (hide == "moss" ? "ruin" : "moss"), pale = "skin:" + belly, trim = "skin:" + crest;
        rig.Bone("root", null, 0, 0, 0);
        Part body = rig.Bone("body", "root", 0, 3.4f, 0)
            .Box(skin, 10, 7.6f, 8.4f, 0, 2.6f, 0.6f, 0.8f).Box("stripe:" + belly, 7.4f, 6, 2.4f, 0, 2.4f, 3.8f, 0.7f)
            .Box(shell, 13.4f, 12, 7, 0, 4, -4.4f, 0.95f, rx: -14).Box(trim, 14, 12.6f, 2, 0, 3.8f, -2.4f, 0.9f, rx: -14);
        // The face sits on a wide head, over the beak.
        rig.Bone("head", "body", 0, 5.6f, 1).Box(skin, 12, 8.4f, 9.4f, 0, 3.8f, 0.2f, 0.75f, front: Picture(s, id, 12, 8.4f, (w, h) => Sheet.HeroFace(skin, w, h, R("gold"), mood, false)))
            .Box("skin:gold", 6.4f, 2.4f, 5, 0, 2.4f, 5.4f, 0.6f, 0.8f).Box("skin:fire", 5, 1.2f, 3.8f, 0, 1, 5, 0.5f);
        Part hat = rig.Bone("crest", "head", 0, 7.4f, -0.4f).Box("skin:snow", 8.6f, 2, 8, 0, 0.6f, 0, 0.7f, 1.25f).Box("glow:teal", 7.4f, 0.8f, 6.8f, 0, 1.7f, 0, 0.6f);
        for (int i = 0; i < 9; i++) hat.Spike("fur:night", 2.4f, 3.8f, MathF.Sin(i * 0.698f) * 4, 0.2f, MathF.Cos(i * 0.698f) * 3.8f, 116, ry: i * 40, taper: 0.2f, depth: 1.4f); // the fringe
        foreach (int side in Sides)
        {
            rig.Bone(side < 0 ? "armL" : "armR", "body", side * 5.4f, 4.4f, 1.6f).Box(skin, 2.6f, 5, 2.6f, side * 0.6f, -2, 0.4f, 0.7f, rz: side * 12).Box(pale, 3.8f, 1.4f, 3.4f, side * 1.1f, -4.6f, 1.2f, 0.5f);
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * 3.6f, 0.4f, 0).Box(skin, 4, 4.4f, 4.6f, side * 0.6f, -1, 0, 0.8f).Box(pale, 5, 1.4f, 6.4f, side * 1, -3, 1.6f, 0.5f);
        }
        if (form > 0) for (int i = 0; i < (form > 2 ? 7 : 4); i++) body.Spike(i % 2 == 0 ? trim : "glow:teal", 2.4f, 4.4f, (i % 3 - 1) * 3.6f, 8.4f - i / 3 * 3.4f, -7, -62 - i / 3 * 22, -(i % 3 - 1) * 20);
        if (form > 2) foreach (int side in Sides) hat.Spike("glow:teal", 1.8f, 6, side * 3.4f, 1.4f, -1, -20, -side * 24);
        if (form == 3) hat.Box("glow:ice", 3.2f, 3.2f, 3.2f, 0, 5.4f, 0, 1);
        if (form == 4) Shoulders(rig, "plate:gold", "glow:rose");
    }

    /// <summary>The winged humanoid: a slim sky guardian with hair, armour, a lance and feathered wings.</summary>
    private static void Zunzo(Sheet s, Rig rig, string hide, string crest, int form, int mood, string id)
    {
        string plate = "plate:" + hide, cloth = "cloth:" + (crest == "steel" ? "teal" : crest), trim = "skin:gold", skin = "skin:peach", hair = "fur:" + (form is 0 or 1 ? "rose" : form == 3 ? "gold" : "snow"),
            glow = "glow:" + (crest == "steel" ? "teal" : crest);
        rig.Bone("root", null, 0, 0, 0);
        Part body = rig.Bone("body", "root", 0, 7.6f, 0)
            .Box(plate, 6.4f, 5.4f, 4.4f, 0, 4.2f, 0, 0.45f, 1.18f).Box(cloth, 4.6f, 3, 3.6f, 0, 1.2f, 0, 0.4f).Box(trim, 5.4f, 1, 4.4f, 0, 0.2f, 0, 0.4f)
            .Box(cloth, 6.6f, 3.6f, 5.2f, 0, -1.4f, 0, 0.4f, 0.7f).Box(glow, 1.8f, 1.8f, 1, 0, 4.8f, 2.4f, 0, rz: 45).Box(skin, 2.4f, 2, 2.4f, 0, 7.4f, 0, 0.5f);
        Part head = rig.Bone("head", "body", 0, 8, 0.2f)
            .Box(skin, 7.4f, 7.2f, 6.8f, 0, 3.2f, 0, 0.55f, front: Picture(s, id, 7.4f, 7.2f, (w, h) => Sheet.HeroFace(skin, w, h, R(form > 2 ? "ice" : "teal"), mood, true)))
            .Box(hair, 8, 3, 7, 0, 6.6f, -1, 0.75f).Box(hair, 8, 7, 3.6f, 0, 3, -2.8f, 0.6f).Box(hair, 3.4f, 1.8f, 1.4f, -1.8f, 6.4f, 2.7f, 0.4f, rz: 18).Box(trim, 8.2f, 0.9f, 7.2f, 0, 6, -0.4f, 0.6f).Box(glow, 1.3f, 1.6f, 1, 0, 6.4f, 3.4f, 0.3f);
        rig.Bone("tail", "head", 0, 4, -4).Spike(hair, 3, form > 0 ? 11 : 8, 0, 0, 0, -158, taper: 0.3f, round: 0.5f, depth: 2.4f); // a long braid
        foreach (int side in Sides)
        {
            head.Spike("skin:snow", 1.8f, form > 0 ? 5 : 3.6f, side * 4, 4.6f, 0, -30, -side * 32, taper: 0.2f, depth: 0.8f);
            body.Box(plate, 3.4f, 2.6f, 3.8f, side * 4.2f, 6.2f, 0, 0.6f, rz: -side * 12);
            Part arm = rig.Bone(side < 0 ? "armL" : "armR", "body", side * 4.2f, 5.8f, 0).Box(skin, 1.9f, 3.4f, 1.9f, side * 0.3f, -1.6f, 0, 0.4f).Box(plate, 2.4f, 3, 2.4f, side * 0.4f, -4, 0.2f, 0.4f).Ball(skin, 1.9f, side * 0.4f, -6, 0.3f);
            if (side > 0) arm.Box("skin:gold", 0.9f, 14 + form, 0.9f, 0.6f, -5, 1, rx: 14).Spike(glow, 2.4f, 5, 0.6f, 1.8f + form * 0.5f, 2.7f + form * 0.12f, 14, depth: 1);
            else if (form > 0) arm.Box(plate, 1.4f, 6.4f, 5, -1.6f, -3.8f, 0.6f, 0.3f).Box(glow, 1, 2.4f, 2, -2.2f, -3.6f, 0.6f, 0.3f);
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * 1.6f, -1.6f, 0).Box(skin, 2.2f, 3, 2.2f, 0, -1.2f, 0, 0.4f).Box(plate, 2.6f, 3.8f, 2.6f, 0, -4, 0, 0.4f, 1.2f).Box(trim, 2.6f, 1.2f, 3.8f, 0, -6, 0.6f, 0.4f);
        }
        Feathers(rig, form == 4 ? "skin:gold" : "skin:snow", form is 1 or 3 ? glow : "skin:" + (form == 2 ? "steel" : "ice"), form == 0 ? 1.1f : form < 3 ? 1.3f : 1.5f, 1.6f, 5.6f, -2.2f, form < 3 ? 4 : 5);
        if (form > 2) for (int i = 0; i < 8; i++) head.Box("glow:gold", 3.4f, 0.8f, 0.8f, MathF.Sin(i * 0.785f) * 4, 10, MathF.Cos(i * 0.785f) * 4, ry: i * 45);
    }

    private static Canvas Muzzle(string skin, int w, int h)
    {
        Canvas c = Sheet.On(skin, w, h);
        c.Fill(2, 2, 1, 2, Ink); c.Fill(w - 3, 2, 1, 2, Ink);
        c.Fill(w / 2 - 2, h - 2, 4, 1, Ink);
        return c;
    }

    // ---- Enemies ------------------------------------------------------------------------------------------------

    public static Rig Enemy(Sheet s, string id)
    {
        var rig = new Rig(s, light: id.StartsWith("e_", StringComparison.Ordinal), fine: id.StartsWith("boss", StringComparison.Ordinal));
        rig.Bone("root", null, 0, 0, 0);
        switch (id)
        {
            case "e_chaser": // hellhound: low, black and burning along the back
            {
                Part body = rig.Bone("body", "root", 0, 6, 0).Box("fur:night", 6.4f, 6, 11, 0, 0.4f, -0.8f, 0.6f).Box("fur:steel", 7.2f, 6.6f, 5, 0, 1, 2.6f, 0.7f);
                for (int i = 0; i < 4; i++) body.Spike("glow:fire", 2, 4.4f - i * 0.5f, 0, 3.6f - i * 0.4f, 3 - i * 2.7f, -44);
                Part head = rig.Bone("head", "body", 0, 3, 5).Box("fur:night", 6.2f, 5.4f, 5.4f, 0, 0.6f, 1, 0.5f).Box("fur:steel", 3.6f, 2.4f, 5, 0, 0, 5, 0.3f).Box("skin:fire", 3, 0.8f, 4, 0, -1.5f, 4.6f).Box("fur:night", 3.2f, 1.2f, 4.6f, 0, -2.4f, 4.4f, 0.2f, rx: 12);
                head.Eyes("glow:fire", 1.8f, 1.8f, 3.6f, 1.2f, 24);
                foreach (int side in Sides) head.Spike("fur:night", 2.4f, 4.6f, side * 2.2f, 2.4f, 0, -14, -side * 16, depth: 1.4f).Box("skin:snow", 0.7f, 1.4f, 0.7f, side * 1.2f, -1.4f, 7);
                Quad(rig, "fur:night", "skin:fire", 2.4f, 3.8f, 5.6f);
                rig.Bone("tail", "body", 0, 2, -6).Spike("fur:night", 2, 5, 0, 0, 0, -56, taper: 0.8f, round: 0.4f).Spike("glow:fire", 2.6f, 4, 0, 2.6f, -4, -40);
                return rig.Clip("move", "run");
            }
            case "e_swarm": // vampire bat
            {
                Part body = rig.Bone("body", "root", 0, 0, 0).Ball("fur:plum", 6, 0, 0, 0, Picture(s, id, 6, 6, (w, h) => Sheet.AngryFace("fur:plum", w, h, R("rose"), 0, 2))).Box("skin:snow", 0.7f, 1.8f, 0.7f, -1, -2, 2.8f, 0, 1).Box("skin:snow", 0.7f, 1.8f, 0.7f, 1, -2, 2.8f, 0, 1);
                foreach (int side in Sides)
                {
                    body.Spike("fur:plum", 3, 5, side * 1.7f, 1.6f, 0, 0, -side * 22, depth: 1.2f);
                    rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * 2, 0.8f, -0.6f).Box("skin:plum", 6, 0.6f, 7, side * 3, 0, -0.6f, ry: side * 10).Box("skin:rose", 5, 0.6f, 5.4f, side * 7.4f, 0.2f, -1.4f, ry: side * 34).Box("skin:night", 9, 0.9f, 0.9f, side * 4.4f, 0.2f, 1.4f, ry: side * 14);
                }
                return rig.Clip("move", "buzz").Clip("always", "flutter");
            }
            case "e_exploder": // phoenix about to burst
            {
                Part body = rig.Bone("body", "root", 0, 6.4f, 0).Box("lava:fire", 8.6f, 9, 9, 0, 0, 0, 0.9f).Box("skin:gold", 6, 5, 3, 0, -0.6f, 3.4f, 0.8f).Box("skin:fire", 6.6f, 6, 6, 0, 5.4f, 1.4f, 0.8f).Spike("skin:gold", 2.6f, 4, 0, 5, 3.6f, 100, taper: 0.15f);
                body.Eyes("glow:gold", 1.9f, 6.4f, 4, 1.4f, 20);
                foreach (int side in Sides) for (int i = 0; i < 2; i++) body.Spike(i == 0 ? "skin:fire" : "glow:gold", 3.4f, 8 - i * 2, side * 3.6f, 2 - i * 1.6f, -0.6f, -34, -side * (70 + i * 34), depth: 1.2f, taper: 0.3f);
                for (int i = -1; i <= 1; i++) body.Spike(i == 0 ? "glow:gold" : "glow:fire", 2.8f, 9, i * 1.6f, 0, -3.6f, -62, -i * 24, depth: 1, taper: 0.5f); // tail feathers
                rig.Bone("spark", "body", 0, 7.8f, 1).Spike("glow:fire", 2, 5, 0, 0, 0, -24).Spike("glow:gold", 1.6f, 4, 0, 0, -1, -54).Spike("glow:gold", 1.6f, 4, 0, 0, 1, 4);
                Feet(rig, "skin:gold", 2.4f, -4.2f, 3);
                return rig.Clip("move", "waddle").Clip("windup", "fuse");
            }
            case "e_splitter": // amphisbaena: a serpent with a head at each end
            {
                rig.Bone("body", "root", 0, 3, 0).Box("scale:teal", 11, 5, 6, 0, 0, -1, 0.9f).Box("scale:teal", 8, 4.4f, 5, 0, 3, -2.4f, 0.9f).Box("skin:gold", 9, 1.6f, 6.4f, 0, -1.8f, -0.4f, 0.8f);
                foreach (int side in Sides)
                {
                    Part neck = rig.Bone(side < 0 ? "cellL" : "cellR", "body", side * 4.8f, 0.6f, 0.6f).Spike("scale:teal", 3.8f, 8, 0, 0, 0, 14, -side * 26, taper: 0.8f, round: 0.7f)
                        .Box("scale:teal", 5.4f, 4, 6.4f, side * 3.2f, 8, 3, 0.6f, 0.8f).Box("skin:gold", 4, 1, 5.4f, side * 3.2f, 5.8f, 3.6f, 0.4f).Box("skin:fire", 0.7f, 0.5f, 3.4f, side * 3.2f, 6.4f, 7.6f);
                    foreach (int e in Sides) neck.Box("glow:rose", 1.2f, 1.4f, 1.2f, side * 3.2f + e * 2, 9, 5, 0.2f);
                    neck.Spike("skin:rose", 1.6f, 3.4f, side * 3.2f, 9, 1.4f, -40);
                }
                return rig.Clip("move", "squish");
            }
            case "e_shooter": // manticore: a lion with a dart-throwing tail
            {
                rig.Bone("body", "root", 0, 6, 0).Box("fur:dune", 6.6f, 6, 10, 0, 0.4f, -1, 0.6f);
                Part head = rig.Bone("head", "body", 0, 3, 4.4f).Ball("fur:ruin", 10, 0, 0.6f, -0.6f).Box("fur:dune", 6, 5.6f, 5, 0, 0.8f, 2.6f, 0.6f).Box("fur:snow", 3.4f, 2.4f, 2.4f, 0, -0.8f, 5, 0.6f).Box("skin:night", 1.4f, 1, 0.8f, 0, 0.4f, 6, 0.4f);
                head.Eyes("glow:gold", 1.7f, 2, 5, 1.1f, 16);
                for (int i = 0; i < 6; i++) head.Spike("skin:fire", 3, 7.4f, 0, 0.6f, -0.6f, 0, i * 45 - 112, taper: 0.1f).Parts4(i);
                Quad(rig, "fur:dune", "fur:snow", 2.4f, 3.6f, 5.6f);
                Part tail = rig.Bone("tail", "body", 0, 2, -5.6f); // the sting arches over the back
                tail.Box("plate:rose", 2.8f, 2.8f, 3.6f, 0, 0.6f, -1.4f, 0.6f, rx: 30).Box("plate:rose", 2.6f, 3.8f, 2.6f, 0, 3.8f, -3.2f, 0.6f).Box("plate:rose", 2.6f, 3.6f, 2.6f, 0, 7.2f, -2.8f, 0.6f, rx: 26).Ball("skin:rose", 4, 0, 10, -1).Spike("glow:rose", 2, 5, 0, 10, 0, 112);
                foreach (int side in Sides) tail.Spike("glow:rose", 1.2f, 3.4f, side * 1.2f, 10.4f, -0.6f, 40, -side * 60);
                return rig.Clip("move", "trot");
            }
            case "e_popup": // horned hare that jumps out of the ground
            {
                rig.Bone("body", "root", 0, 4, 0).Box("fur:snow", 7.4f, 7.4f, 7, 0, 2.6f, -0.6f, 0.85f).Ball("fur:snow", 3.6f, 0, 1.4f, -4.6f);
                Part head = rig.Bone("head", "body", 0, 6, 1.4f).Box("fur:snow", 7, 6.2f, 6.4f, 0, 2, 0, 0.75f, front: Picture(s, id, 7, 6.2f, (w, h) => Sheet.AngryFace("fur:snow", w, h, R("rose"), 0, 2))).Box("skin:gold", 2, 1.8f, 1, 0, -0.8f, 3.2f);
                foreach (int side in Sides)
                {
                    head.Spike("fur:snow", 2.6f, 8, side * 1.8f, 4, -1, -22, -side * 10, taper: 0.6f, round: 0.4f, depth: 1.4f).Spike("skin:rose", 1.4f, 6, side * 1.8f, 4.6f, -0.2f, -22, -side * 10, taper: 0.5f, depth: 0.8f)
                        .Spike("skin:ruin", 1.3f, 6, side * 2.6f, 4, 1, 4, -side * 48, taper: 0.4f).Spike("skin:ruin", 1.1f, 3.6f, side * 4.8f, 6.2f, 1.2f, 10, side * 8, taper: 0.2f).Spike("skin:ruin", 1.1f, 3, side * 6.4f, 7.6f, 1.2f, 10, -side * 16, taper: 0.2f);
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 3.4f, 4, 1.4f).Box("fur:snow", 2, 4, 2, 0, -1.6f, 0, 0.6f);
                }
                Feet(rig, "fur:snow", 2.4f, 0.4f, 4.6f);
                return rig.Clip("move", "nag").Clip("spawn", "nag");
            }
            case "e_tank": // war boar in plate
            {
                Part body = rig.Bone("body", "root", 0, 8.4f, 0).Box("fur:ruin", 13, 12, 17, 0, 1, -1.6f, 0.65f).Box("plate:steel", 14, 9, 7, 0, 3.6f, -5, 0.4f).Box("plate:steel", 14.4f, 9.4f, 7, 0, 4, 1.8f, 0.4f);
                for (int i = 0; i < 4; i++) body.Spike("skin:gold", 2.4f, 4.4f, 0, 8, 4 - i * 3.8f, -24);
                Part head = rig.Bone("head", "body", 0, 0, 8).Box("fur:ruin", 9.6f, 9, 7, 0, 0.6f, 1, 0.55f).Box("skin:rose", 5.6f, 4.6f, 3.6f, 0, -1.4f, 5.6f, 0.4f, front: Picture(s, id, 5.6f, 4.6f, (w, h) => Muzzle("skin:rose", w, h))).Box("plate:steel", 7, 2, 6, 0, 5, 1.4f, 0.3f);
                head.Eyes("glow:gold", 2.8f, 2.2f, 4.4f, 1.5f, 20);
                foreach (int side in Sides) head.Spike("skin:snow", 2.2f, 5.4f, side * 3.6f, -2.4f, 4.6f, 40, -side * 40).Spike("fur:ruin", 3, 4, side * 4, 4, -0.6f, 0, -side * 40, depth: 1.4f);
                Quad(rig, "fur:ruin", "skin:night", 4.4f, 5.4f, 7.6f, 1.6f);
                rig.Bone("tail", "body", 0, 3, -10).Spike("rope:ruin", 1.2f, 4, 0, 0, 0, -110, taper: 0.7f);
                return rig.Clip("move", "plod");
            }
            case "e_bigtank": // the miniboss: a minotaur
            {
                Part body = rig.Bone("body", "root", 0, 11, 0).Box("fur:rose", 21, 14, 13, 0, 13, 0, 0.6f, 1.12f).Box("skin:ruin", 15, 9, 10, 0, 4, 0.4f, 0.5f).Box("cloth:night", 16, 7, 11.4f, 0, -1, 0, 0.3f, 0.8f).Box("skin:gold", 5, 4, 1.4f, 0, 2, 5.8f, 0.3f)
                    .Box("plate:steel", 9, 6, 10, -11, 18, 0, 0.5f, rz: 14).Box("plate:steel", 9, 6, 10, 11, 18, 0, 0.5f, rz: -14);
                Part head = rig.Bone("head", "body", 0, 20, 3).Box("fur:rose", 11, 10, 10, 0, 3, 0, 0.55f).Box("fur:ruin", 7.4f, 5.6f, 5.4f, 0, 0.4f, 6, 0.5f, front: Picture(s, id, 7.4f, 5.6f, (w, h) => Muzzle("fur:ruin", w, h))).Box("glow:gold", 2.6f, 2.6f, 0.8f, 0, -2.4f, 8.8f, 0.5f);
                head.Eyes("glow:fire", 3, 4.4f, 4.8f, 1.9f, 22);
                foreach (int side in Sides)
                {
                    head.Spike("skin:snow", 4, 9, side * 4, 6, -0.4f, 10, -side * 84, taper: 0.7f).Spike("skin:snow", 2.9f, 9, side * 12.2f, 6.8f, 1, 24, -side * 6);
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 14, 16, 0).Box("fur:rose", 6, 9, 6, 0, -4, 0, 0.6f).Box("skin:ruin", 5.4f, 8, 5.4f, 0, -11, 1, 0.5f).Box("plate:steel", 7, 4, 7, 0, -12, 1, 0.4f).Ball("skin:ruin", 7, 0, -16.6f, 1.6f);
                    rig.Bone(side < 0 ? "legL" : "legR", "body", side * 5, -2, 0).Box("fur:rose", 7, 8, 7.4f, 0, -2.4f, 0, 0.6f).Box("skin:night", 6.4f, 4, 8, 0, -7.4f, 0.8f, 0.3f);
                }
                return rig.Clip("move", "stomp").Clip("windup", "paw").Clip("charge", "stomp");
            }
            case "e_charger": // spirit stag: antlers first
            {
                Part body = rig.Bone("body", "root", 0, 8.4f, 0).Box("fur:moss", 7, 7, 12, 0, 0.6f, -1, 0.65f).Box("fur:snow", 5.4f, 4, 4, 0, 0.6f, 4.4f, 0.8f);
                for (int i = 0; i < 3; i++) body.Box("glow:teal", 1.2f, 0.8f, 1.6f, (i % 2 * 2 - 1) * 1.6f, 4, 1.6f - i * 3, 0.5f);
                Part head = rig.Bone("head", "body", 0, 3.6f, 5).Spike("fur:moss", 4.4f, 5, 0, -2, -1.4f, 34, taper: 0.8f, round: 0.5f).Box("fur:moss", 5, 5, 5.4f, 0, 3, 2.4f, 0.6f).Box("fur:snow", 3.2f, 2.8f, 4, 0, 2, 6, 0.5f).Box("skin:night", 1.6f, 1.2f, 1, 0, 2.8f, 8, 0.4f);
                head.Eyes("glow:teal", 1.8f, 4, 4.8f, 1.1f);
                foreach (int side in Sides)
                    head.Spike("glow:teal", 1.4f, 9, side * 1.4f, 5, 1.4f, -10, -side * 46, taper: 0.5f).Spike("glow:teal", 1.2f, 6, side * 4, 7.4f, 1, 24, -side * 4, taper: 0.3f).Spike("glow:teal", 1.2f, 6, side * 7, 10.4f, 0.4f, 16, -side * 10, taper: 0.3f)
                        .Spike("glow:teal", 1, 4.6f, side * 7.2f, 10.6f, 0.2f, -20, -side * 84, taper: 0.3f).Spike("fur:moss", 2, 3.6f, side * 2.2f, 4.4f, 0.6f, 0, -side * 96, depth: 1);
                Quad(rig, "fur:moss", "skin:night", 2.4f, 4, 8);
                rig.Bone("tail", "body", 0, 3, -6.6f).Spike("fur:snow", 2.4f, 3.4f, 0, 0, 0, -40, taper: 0.4f, round: 0.5f);
                return rig.Clip("move", "trot").Clip("windup", "paw").Clip("charge", "gallop");
            }
            case "e_thief": // tanuki with a sack and a leaf for a hat
            {
                rig.Bone("body", "root", 0, 4, 0).Box("fur:ruin", 8, 8, 7.4f, 0, 2.8f, 0, 0.85f).Box("fur:dune", 5.8f, 6, 2.4f, 0, 2.4f, 3, 0.8f).Box("rope:gold", 8.2f, 1, 7.6f, 0, 5.2f, 0, 0.7f, rz: 18);
                Part head = rig.Bone("head", "body", 0, 6.6f, 0.8f).Box("fur:ruin", 8.6f, 6.6f, 7, 0, 2.2f, 0, 0.75f).Box("fur:night", 8, 2.4f, 2, 0, 2.6f, 3, 0.5f).Box("fur:dune", 3.6f, 2.6f, 3.4f, 0, 0.8f, 4.2f, 0.6f).Box("skin:night", 1.4f, 1.2f, 1, 0, 1.6f, 6, 0.5f);
                foreach (int side in Sides) head.Box("glow:gold", 1.3f, 1.3f, 0.8f, side * 1.9f, 2.7f, 4, 0.3f).Ball("fur:ruin", 3, side * 3.2f, 5.4f, -0.4f).Ball("fur:night", 1.8f, side * 3.2f, 5.4f, 0.6f);
                head.Box("skin:moss", 4.6f, 0.7f, 5.4f, 0.4f, 5.8f, 0.4f, 0.3f, ry: 30, rx: 8).Box("skin:moss", 0.8f, 2, 0.8f, 0.4f, 6.6f, -1.6f, rx: -30);
                rig.Bone("sack", "body", 0, 4.4f, -3).Box("cloth:gold", 7.6f, 7.4f, 7, 0, 0.8f, -2.8f, 0.9f, 0.8f).Box("rope:rose", 3, 1.4f, 3, 0, 4.8f, -2.4f, 0.6f);
                rig.Bone("tail", "body", 0, 0, -3).Box("fur:ruin", 4, 4, 5, 0, -0.6f, -3, 0.8f).Box("fur:night", 4.2f, 4.2f, 2, 0, -0.6f, -5, 0.8f).Box("fur:dune", 3.6f, 3.6f, 3, 0, -0.6f, -6.8f, 0.8f);
                foreach (int side in Sides) rig.Bone(side < 0 ? "armL" : "armR", "body", side * 3.8f, 5, 0.6f).Box("fur:night", 2.4f, 5, 2.4f, side * 0.3f, -2, 0, 0.6f);
                Feet(rig, "fur:night", 2.1f, 0, 3.8f);
                return rig.Clip("move", "sneak").Clip("windup", "sneak");
            }
            case "e_rage": // lava hedgehog, rolling with fury
            {
                Part body = rig.Bone("body", "root", 0, 6, 0).Ball("lava:rose", 9.4f).Box("fur:dune", 6, 5.6f, 4, 0, -0.4f, 3.6f, 0.75f).Spike("fur:dune", 3, 3.4f, 0, -0.8f, 4.6f, 92, taper: 0.4f, round: 0.5f).Ball("skin:night", 1.5f, 0, -0.6f, 8);
                body.Eyes("glow:gold", 1.6f, 1.2f, 5.2f, 1.2f, 26);
                foreach (int side in Sides) body.Box("fur:dune", 2.4f, 1.8f, 3.4f, side * 2.4f, -5, 1, 0.5f).Ball("fur:dune", 2.2f, side * 2.8f, 3, 3.2f);
                Part spikes = rig.Bone("spikes", "body", 0, 0, 0);
                for (int i = 0; i < 16; i++)
                {
                    float yaw = i * 137.5f % 360, lift = 74 - i * 6.4f, k = MathF.PI / 180;
                    if (lift < 40 && MathF.Cos(yaw * k) > 0.4f) continue; // the face stays clear
                    spikes.Spike(i % 3 == 0 ? "glow:fire" : "skin:rose", 2.2f, 5.6f, MathF.Sin(yaw * k) * MathF.Cos(lift * k) * 3.6f, MathF.Sin(lift * k) * 3.6f, MathF.Cos(yaw * k) * MathF.Cos(lift * k) * 3.6f, 90 - lift, ry: yaw);
                }
                return rig.Clip("move", "bristle");
            }
            case "e_zombie": // undead crocodile wrapped in bandages
            {
                Part body = rig.Bone("body", "root", 0, 5, 0).Box("scale:rot", 8.4f, 9.6f, 7.4f, 0, 4, 0, 0.6f, 0.86f).Box("cloth:snow", 8.8f, 1.8f, 7.8f, 0, 2.6f, 0, 0.6f, rz: 12).Box("cloth:snow", 8.4f, 1.6f, 7.4f, 0, 6, 0, 0.6f, rz: -16).Box("skin:snow", 0.8f, 3.6f, 0.8f, 2, 4.4f, 3.6f);
                for (int i = 0; i < 3; i++) body.Spike("skin:moss", 2.2f, 3.2f, 0, 7.4f - i * 2.6f, -3, -60);
                Part head = rig.Bone("head", "body", 0, 9, 1).Box("scale:rot", 7, 4.6f, 6.6f, 0, 1.4f, 0.6f, 0.5f).Box("scale:rot", 5, 2.4f, 8.6f, 0, 1.4f, 6.4f, 0.4f).Box("cloth:snow", 7.4f, 1.6f, 7, 0, 2, 0.4f, 0.5f, rz: 14).Box("skin:snow", 4.6f, 1, 7.6f, 0, 0, 6.6f);
                rig.Bone("jaw", "head", 0, -0.8f, 1).Box("scale:rot", 4.8f, 1.6f, 9, 0, -0.8f, 5, 0.3f, rx: 10);
                head.Box("glow:rot", 2, 2, 1.6f, -2, 4, 2.6f, 0.6f).Box("glow:rose", 1.6f, 1.6f, 1.6f, 2, 3.8f, 2.6f, 0.6f);
                foreach (int side in Sides) rig.Bone(side < 0 ? "armL" : "armR", "body", side * 4.8f, 7, 1).Box("scale:rot", 2.6f, 6, 2.6f, 0, -2.6f, 0, 0.5f).Box("cloth:snow", 3, 1.6f, 3, 0, -3.6f, 0, 0.4f).Box("skin:snow", 2.4f, 1.6f, 2.4f, 0, -6, 0, 0.2f, 1.2f);
                Feet(rig, "scale:rot", 2.6f, 0.4f, 4.8f);
                rig.Bone("tail", "body", 0, 0.6f, -3).Spike("scale:rot", 4.6f, 9, 0, 0, 0, -104, taper: 0.2f, round: 0.4f);
                return rig.Clip("move", "shamble").Clip("down", "down");
            }
            default: return Boss(s, rig, id);
        }
    }

    // Two darker mane tufts between the bright ones.
    private static Part Parts4(this Part head, int i) => i is 0 or 5 ? head.Spike("skin:rose", 3, 7, 0, 0.6f, -2, -30, i * 45 - 112) : head;

    private static void Feet(Rig rig, string skin, float x, float y, float size)
    {
        foreach (int side in Sides)
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * x, y, 0).Box(skin, size * 0.6f, size, size * 0.6f, 0, -size * 0.36f, 0, 0.3f)
                .Box(skin, size * 0.86f, size * 0.36f, size * 1.2f, 0, -size * 0.72f, size * 0.16f, 0.35f);
    }

    private static void Quad(Rig rig, string skin, string hoof, float x, float z, float length, float thick = 1, string bones = "leg")
    {
        Part a = rig.Bone(bones + "A", "body", 0, -1, 0), b = rig.Bone(bones + "B", "body", 0, -1, 0);
        foreach (int side in Sides)
            foreach (int end in Sides)
                (side == end ? a : b).Box(skin, 2.3f * thick, length - 1, 2.5f * thick, side * x, -length / 2 + 1, end * z - 1, thick > 1 ? 0.4f : 0.3f, seg: thick > 1 ? 0 : 1)
                    .Box(hoof, 2.6f * thick, 1.6f * thick, 3.2f * thick, side * x, -length + 0.8f * thick, end * z - 0.7f);
    }

    // ---- Bosses -------------------------------------------------------------------------------------------------

    private static Rig Boss(Sheet s, Rig rig, string id)
    {
        switch (id)
        {
            case "boss": // Kraken Raiz: arms made of cables
            {
                Part body = rig.Bone("body", "root", 0, 14, 0).Box("goo:moss", 32, 22, 30, 0, 2, 0, 0.9f).Box("cable:moss", 34, 5, 32, 0, -4, 0, 0.8f);
                rig.Bone("top", "body", 0, 10, -3).Spike("goo:moss", 27, 34, 0, -4, 0, -26, taper: 0.45f, round: 0.8f).Spike("skin:moss", 16, 15, -6, 16, -10, -30, 58, taper: 0.2f, depth: 3).Spike("skin:moss", 16, 15, 6, 16, -10, -30, -58, taper: 0.2f, depth: 3)
                    .Ball("glow:fire", 5, -6, 11, 6).Ball("glow:fire", 4, 6, 14, 3).Ball("glow:gold", 3, 1, 18, 1);
                foreach (int side in Sides)
                {
                    body.Ball("goo:moss", 14, side * 9, 6, 10, Picture(s, id, 14, 14, (w, h) => Sheet.GreatEye("goo:moss", w, h, R("fire"), true, 0.4f, false)));
                    // Two long hunting arms with glowing clubs.
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 14, 2, 4).Spike("cable:moss", 6, 16, 0, 0, 0, 10, -side * 56, taper: 0.8f, round: 0.5f).Spike("cable:moss", 5, 16, side * 12.6f, 8.4f, 1.6f, 14, -side * 12, taper: 0.8f, round: 0.5f)
                        .Box("glow:fire", 9, 11, 5, side * 16.4f, 26, 6, 0.7f, 0.6f, rx: 14).Ball("skin:rose", 3, side * 16, 24, 9);
                }
                body.Spike("skin:gold", 7, 9, 0, -2, 13, 120, taper: 0.1f).Spike("skin:gold", 6, 6, 0, -7, 12, 70, taper: 0.1f);
                Tentacles(rig, "cable:moss", "skin:rose", 8, 15);
                return rig.Clip("move", "creep").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam");
            }
            case "boss_thorn": // Hidra Espinhosa: three heads on thorny necks
            {
                Part body = rig.Bone("body", "root", 0, 13, 0).Box("scale:rose", 27, 20, 32, 0, 1, -3, 0.8f).Box("skin:gold", 19, 15, 8, 0, 0, 10.5f, 0.8f);
                Part spikes = rig.Bone("spikes", "body", 0, 9, -4);
                for (int i = 0; i < 9; i++) spikes.Spike("skin:snow", 4, 10, (i % 3 - 1) * 8, -MathF.Abs(i % 3 - 1) * 2, 6 - i / 3 * 8, -30, -(i % 3 - 1) * 34, taper: 0.06f);
                for (int i = -1; i <= 1; i++)
                {
                    string part = i < 0 ? "hydraL" : i > 0 ? "hydraR" : "hydraM";
                    float high = i == 0 ? 25 : 18, lean = -i * 30;
                    Part neck = rig.Bone(part, "body", i * 8, 6, 8).Spike("scale:rose", 9, high, 0, 0, 0, 8, lean, taper: 0.75f, round: 0.7f);
                    float x = MathF.Sin(-lean * MathF.PI / 180) * high, y = MathF.Cos(lean * MathF.PI / 180) * high, z = 5;
                    neck.Box("scale:rose", 12, 9, 13, x, y + 2, z, 0.55f, 0.84f).Box("scale:rose", 8.4f, 4.4f, 10, x, y + 1.6f, z + 9.4f, 0.4f).Box("skin:gold", 7.6f, 2.4f, 10, x, y - 3.6f, z + 7, 0.3f, rx: 14).Box("glow:rose", 6, 1.6f, 8, x, y - 1.4f, z + 7.6f);
                    foreach (int side in Sides)
                    {
                        neck.Box("skin:night", 3.6f, 3.4f, 2, x + side * 3.4f, y + 4.6f, z + 5.8f, rz: side * 20).Box("glow:gold", 2.6f, 2.2f, 2, x + side * 3.4f, y + 4.6f, z + 6.4f, rz: side * 20)
                            .Spike("skin:snow", 3, 9, x + side * 4, y + 5, z - 3, -52, -side * 18).Box("skin:snow", 1.4f, 3, 1.4f, x + side * 2.8f, y - 1.2f, z + 13);
                        neck.Spike("skin:snow", 2.4f, 6, x * 0.5f + side * 3, y * 0.5f, 2, -30, -side * 74);
                    }
                    neck.Spike("skin:rose", 5, 8, x, y + 5, z - 4, -60, taper: 0.1f, depth: 2);
                }
                Quad(rig, "scale:rose", "skin:gold", 10, 9.6f, 11.4f, 3, "paw");
                rig.Bone("tail", "body", 0, 0, -17).Spike("scale:rose", 11, 20, 0, 0, 2, -96, taper: 0.5f, round: 0.6f).Spike("skin:snow", 6, 11, 0, -1, -16, -70, taper: 0.06f).Spike("skin:snow", 4, 8, -3, -1, -14, -80, 50).Spike("skin:snow", 4, 8, 3, -1, -14, -80, -50);
                return rig.Clip("move", "march").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam");
            }
            case "boss_pharaoh": // Esfinge Obsoleta: a lion of stone with a king's face
            {
                rig.Bone("body", "root", 0, 15, 0).Box("stone:dune", 23, 19, 34, 0, 0, -5, 0.5f).Box("stone:dune", 25, 21, 14, 0, 2, 7, 0.55f, front: Picture(s, id + "_chest", 25, 21, PharaohChest)).Box("stripe:gold", 27, 5, 17, 0, 11, 6, 0.4f);
                rig.Bone("head", "body", 0, 12, 10).Box("plate:steel", 18, 17, 14, 0, 8, 0, 0.25f, front: Picture(s, id, 18, 17, PharaohFace))
                    .Box("stripe:gold", 26, 9, 16, 0, 15, -2, 0.5f, 0.76f).Box("stripe:gold", 6, 21, 11, -11.6f, 4, -2, 0.3f, 1, rz: -10).Box("stripe:gold", 6, 21, 11, 11.6f, 4, -2, 0.3f, 1, rz: 10)
                    .Box("skin:gold", 4, 9, 4, 0, -2.6f, 6.6f, 0.2f, 1.3f).Spike("glow:fire", 4, 8, 0, 18, 6, 10, taper: 0.4f);
                Quad(rig, "stone:dune", "skin:gold", 8.6f, 11, 14, 2.8f, "paw");
                Feathers(rig, "stripe:gold", "skin:ice", 3, 9, 7, -2, 5, -26);
                rig.Bone("tail", "body", 0, 4, -21).Spike("stone:dune", 4, 15, 0, 0, 0, -56, taper: 0.8f, round: 0.5f).Ball("glow:gold", 8, 0, 9, -13);
                return rig.Clip("move", "march").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam");
            }
            case "boss_worm": // Verme de Silício: a sand wyrm with a crown of horns
            {
                Part coil = rig.Bone("coil", "root", 0, 0, -8).Box("scale:dune", 24, 13, 24, 0, 3, 0, 0.9f).Box("stone:dune", 34, 4, 32, 0, 0, 0, 0.8f);
                for (int i = 0; i < 6; i++) coil.Box("stone:ruin", 6, 6, 6, MathF.Sin(i) * 16, 1, MathF.Cos(i) * 15, 0.3f, ry: i * 50, rx: 20);
                string parent = "coil";
                float[] width = [19, 18, 17, 16];
                for (int i = 0; i < 4; i++)
                {
                    string name = "neck" + (i + 1);
                    Part neck = rig.Bone(name, parent, 0, i == 0 ? 7 : 7.4f, i == 0 ? -4 : i * 1.6f).Box("scale:dune", width[i], 11, width[i], 0, 3, 0, 0.75f, rx: i * 8)
                        .Box("glow:gold", width[i] + 0.8f, 1.6f, width[i] + 0.8f, 0, 6.6f, 0.6f, 0.8f, rx: i * 8).Spike("skin:ruin", 4, 10, 0, 5, -width[i] / 2 + 1, -58);
                    foreach (int side in Sides) neck.Spike("skin:ruin", 3, 8, side * width[i] * 0.42f, 4, 0, -20, -side * 66);
                    parent = name;
                }
                Part head = rig.Bone("head", parent, 0, 9, 4).Box("scale:dune", 22, 17, 21, 0, 3, 4, 0.7f, front: Picture(s, id, 22, 17, WormMouth)).Box("glow:gold", 4, 4, 3, -7, 9, 11, 0.9f).Box("glow:gold", 4, 4, 3, 7, 9, 11, 0.9f)
                    .Box("glow:fire", 3, 3, 2, -3, 11.4f, 9.6f, 0.9f).Box("glow:fire", 3, 3, 2, 3, 11.4f, 9.6f, 0.9f);
                for (int i = -2; i <= 2; i++) head.Spike("skin:snow", 4, 15 - MathF.Abs(i) * 2, i * 4.6f, 9 - MathF.Abs(i) * 1.6f, -1, -48, -i * 24, taper: 0.06f);
                foreach (int side in Sides)
                    rig.Bone(side < 0 ? "jawL" : "jawR", "head", side * 8, 1, 12).Box("skin:snow", 4, 4, 12, 0, 0, 5, 0.1f, 0.5f, ry: -side * 14).Box("skin:snow", 3, 3, 6, -side * 2, 0, 11, 0, 0.3f, ry: -side * 40);
                return rig.Clip("move", "slither").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam");
            }
            case "boss_zero": // Behemoth Zero: a mammoth of ice
            {
                Part body = rig.Bone("body", "root", 0, 19, 0).Box("fur:ice", 32, 27, 36, 0, 3, -4, 0.75f).Box("fur:frost", 34, 14, 38, 0, -5, -4, 0.6f, 1.1f);
                for (int i = 0; i < 7; i++) body.Spike("crystal:ice", 7, 15 - i % 3 * 3, (i % 3 - 1) * 8, 14, 4 - i * 3.4f, -20, -(i % 3 - 1) * 24, 0, 0.08f);
                Part head = rig.Bone("head", "body", 0, 7, 15).Box("fur:ice", 23, 22, 18, 0, 4, 2, 0.75f).Box("fur:snow", 14, 9, 14, 0, 15, 1, 0.8f);
                head.Eyes("glow:ice", 6.4f, 6, 10.4f, 3.6f, 20);
                foreach (int side in Sides)
                {
                    head.Spike("crystal:snow", 5, 15, side * 7, -5, 9, 104, -side * 18, taper: 0.8f).Spike("crystal:snow", 4.2f, 15, side * 11.4f, -8, 22, 26, side * 10, taper: 0.08f);
                    rig.Bone(side < 0 ? "earL" : "earR", "head", side * 10, 8, -2).Box("fur:frost", 12, 16, 3, side * 5, -3, 0, 0.6f, 1.2f, ry: side * 28);
                }
                rig.Bone("trunk", "head", 0, -1, 10).Spike("skin:ice", 8, 13, 0, 0, 0, 146, taper: 0.8f, round: 0.6f);
                rig.Bone("trunk2", "trunk", 0, -10.4f, 6.4f).Spike("skin:ice", 6.4f, 11, 0, 0, 0, 164, taper: 0.7f, round: 0.6f).Box("glow:ice", 5.4f, 2, 5.4f, 0, -10.6f, 3, 0.4f);
                Quad(rig, "fur:frost", "crystal:snow", 11, 11, 17.4f, 4, "paw");
                Part ring = rig.Bone("ring", "root", 0, 4, 0);
                for (int i = 0; i < 7; i++) { float t = i * MathF.Tau / 7; ring.Box("crystal:ice", 4, 11, 4, MathF.Sin(t) * 33, 2 + i % 2 * 4, MathF.Cos(t) * 33, 0, 0.12f, ry: i * 40, rz: 14); }
                return rig.Clip("move", "march").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam").Clip("always", "halo");
            }
            default: // Super Roca: a giant bird with a turbine for a tail
            {
                rig.Bone("body", "root", 0, 16, 0).Box("fur:steel", 24, 26, 25, 0, 4, 0, 0.85f).Box("fur:snow", 18, 19, 9, 0, 3, 9.4f, 0.85f).Box("plate:ice", 25, 5, 26, 0, 13, 0, 0.7f);
                Part head = rig.Bone("head", "body", 0, 16, 5).Box("fur:snow", 18, 16, 17, 0, 6, 0, 0.8f).Spike("skin:gold", 8, 11, 0, 4, 6, 98, taper: 0.3f, round: 0.2f).Spike("skin:gold", 5, 7, 0, 4, 15.6f, 172, taper: 0.1f);
                head.Eyes("glow:gold", 5, 7.6f, 7.4f, 3, 24);
                foreach (int side in Sides) head.Box("fur:steel", 7, 2, 4, side * 5, 10.4f, 7, 0.4f, rz: side * 24);
                for (int i = -2; i <= 2; i++) head.Spike(i % 2 == 0 ? "crystal:ice" : "fur:steel", 4, 12 - MathF.Abs(i) * 1.6f, i * 3, 12, -3, -46, -i * 16, taper: 0.15f, depth: 2);
                Feathers(rig, "fur:steel", "crystal:ice", 3.5f, 9, 9, -2, 5, -30);
                Part fan = rig.Bone("tail", "body", 0, 4, -13).Box("plate:steel", 13, 13, 10, 0, 1, -2, 0.7f);
                fan = rig.Bone("fan", "tail", 0, 3, -8);
                for (int i = 0; i < 7; i++) fan.Spike("crystal:ice", 8, 21, 0, 0, 0, 0, i * 360 / 7f, taper: 1.3f, depth: 1.6f);
                fan.Ball("glow:ice", 8);
                foreach (int side in Sides)
                {
                    Part leg = rig.Bone(side < 0 ? "legL" : "legR", "body", side * 6.6f, -6, 1).Box("fur:steel", 8, 9, 9, 0, -1, 0, 0.7f).Box("skin:gold", 3.6f, 6, 3.6f, 0, -6.6f, 0, 0.3f);
                    for (int i = -1; i <= 1; i++) leg.Spike("skin:gold", 3, 9, 0, -8.6f, 0, 94, ry: i * 30, taper: 0.2f);
                }
                return rig.Clip("move", "march").Clip("cast", "bosscast").Clip("charge", "bosscharge").Clip("slam", "bossslam").Clip("always", "fan");
            }
        }
    }

    /// <summary>Arms spread over the floor, in two sets that step in turn.</summary>
    private static void Tentacles(Rig rig, string skin, string sucker, int count, float reach)
    {
        Part a = rig.Bone("legA", "root", 0, 6, 0), b = rig.Bone("legB", "root", 0, 6, 0);
        for (int i = 0; i < count; i++)
        {
            float t = i * MathF.Tau / count + MathF.PI / count, deg = t * 180 / MathF.PI, sin = MathF.Sin(t), cos = MathF.Cos(t);
            (i % 2 == 0 ? a : b).Box(skin, 7, 7, 17, sin * reach, 1, cos * reach, 0.5f, ry: deg, rx: 22).Box(skin, 5, 5, 13, sin * (reach + 12), -3.4f, cos * (reach + 12), 0.5f, ry: deg + 14)
                .Spike(skin, 4, 11, sin * (reach + 18), -4, cos * (reach + 18), 40, ry: deg + 24, taper: 0.3f, round: 0.4f).Ball(sucker, 2.6f, sin * (reach + 6), 1.6f, cos * (reach + 6)).Ball(sucker, 2.2f, sin * (reach + 14), -0.8f, cos * (reach + 14));
        }
    }
}
