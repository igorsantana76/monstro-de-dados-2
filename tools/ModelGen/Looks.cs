using SpriteGen;

namespace ModelGen;

/// <summary>The total looks, which each comic ends with: each hero as one archetype told by its outline, in big flat shapes, with eyes made of shapes. One body serves every form.</summary>
internal static partial class Models
{
    private const string InkM = "skin:ink", WhiteM = "skin:snow";

    private static readonly string[] Looks = ["brasito_cangaceiro", "voltik_rock", "nevi_viking", "glub_sumo", "zunzo_ace", "marombyte_gladiator"];

    private static Rig Look(Sheet s, int kind)
    {
        // From the floor to the top of the head as tall as the other body of each hero.
        var rig = new Rig(s, LookSize[kind], fine: true);
        rig.Bone("root", null, 0, 0, 0);
        switch (kind) { case 0: Cangaceiro(rig); break; case 1: Rocker(rig); break; case 2: Viking(rig); break; case 3: Sumo(rig); break; case 4: Ace(rig); break; default: Gladiator(rig); break; }
        string id = new[] { "bra", "vol", "nev", "glu", "zun", "mar" }[kind];
        bool brute = kind == 5;
        rig.Clip("idle", id + "_stance").Clip("walk", id + "_walk").Clip("attack", brute ? "mb_cleave" : "attack").Clip("roll", "roll").Clip("ult", brute ? "mb_leap" : "ult").Clip("win", "win").Clip("lose", "lose").Clip("stance", id + "_stance").Clip("always", "");
        if (brute) rig.Clip("flex", "mar_stance");
        return rig;
    }

    private static readonly float[] LookSize = [1, 1, 1, 1, 1, 1];

    /// <summary>Two eyes cut from boxes: ink socket, white, iris, and a heavy brow that falls towards the nose.</summary>
    private static Part Glare(this Part head, float gap, float y, float z, float w, float h, string iris, string brow, float tilt = 14, float turn = 0)
    {
        foreach (int side in Sides)
            head.Box(InkM, w + 0.6f, h + 0.5f, 0.5f, side * gap, y, z, ry: side * turn, rz: side * tilt * 0.5f).Box(WhiteM, w, h, 0.5f, side * gap, y - 0.1f, z + 0.15f, ry: side * turn, rz: side * tilt * 0.5f)
                .Box(iris, w * 0.42f, h, 0.5f, side * (gap - w * 0.14f), y - 0.1f, z + 0.3f, ry: side * turn, rz: side * tilt * 0.5f)
                .Box(brow, w + 1.3f, h * 0.75f, 1.1f, side * gap, y + h * 0.72f, z + 0.3f, ry: side * turn, rz: side * tilt);
        return head;
    }

    /// <summary>An arm with an elbow. Returns the forearm; the hand is at its end (0, -length, 0).</summary>
    private static Part Limb(Rig rig, int side, float x, float y, string upper, string lower, string hand, float up, float low, float thick, float fist)
    {
        rig.Bone(side < 0 ? "armL" : "armR", "body", side * x, y, 0).Box(upper, thick, up + thick * 0.6f, thick, 0, -up / 2, 0, 0.6f, 1.12f);
        return rig.Bone(side < 0 ? "foreL" : "foreR", side < 0 ? "armL" : "armR", 0, -up, 0).Box(lower, thick * 0.98f, low + 0.6f, thick * 0.98f, 0, -low / 2, 0, 0.5f, 0.9f).Box(hand, fist, fist, fist, 0, -low - fist * 0.3f, 0.1f, 0.5f);
    }

    private static Part Leg(Rig rig, int side, float x, float y, float length, string upper, string boot, string sole, float thick, float foot = 5.4f)
    {
        float half = length / 2;
        return rig.Bone(side < 0 ? "legL" : "legR", "body", side * x, y, 0).Box(upper, thick, half + 1.4f, thick, 0, -half / 2, 0, 0.5f, 1.12f)
            .Box(boot, thick * 1.05f, half + 0.6f, thick * 1.08f, 0, -half * 1.42f, 0, 0.35f, 1.15f).Box(boot, thick * 1.08f, 2, foot, 0, -length + 1.1f, foot * 0.16f, 0.45f, 0.85f).Box(sole, thick * 1.16f, 0.7f, foot + 0.4f, 0, -length + 0.35f, foot * 0.16f, 0.2f);
    }

    private static Part Star(this Part part, string tex, float size, float x, float y, float z, float rx = 0) =>
        part.Box(tex, size, size, 0.6f, x, y, z, rx: rx).Box(tex, size, size, 0.6f, x, y, z + 0.05f, rx: rx, rz: 45);

    // ---- Brasito: the dragon outlaw of the backlands, under a half-moon hat ----------------------------------------
    private static void Cangaceiro(Rig rig)
    {
        const string hide = "skin:plum", leather = "skin:rust", dark = "skin:bark", gold = "skin:gold", scarf = "skin:scarlet", ember = "glow:fire", horn = "skin:dune";
        Part body = rig.Bone("body", "root", 0, 10, 0)
            .Box(dark, 6.2f, 3.2f, 4.8f, 0, 0, 0, 0.4f).Box(hide, 6, 4, 4.8f, 0, 2.6f, 0, 0.5f).Box(leather, 9.4f, 6.4f, 6, 0, 6.4f, 0, 0.42f, 1.12f)
            .Box("skin:amber", 4.6f, 7.4f, 1.2f, 0, 4.8f, 2.7f, 0.4f, 1.1f)
            .Box(dark, 1.9f, 11, 6.7f, 0, 5.6f, 0, 0.12f, rz: 42).Box(dark, 1.9f, 11, 6.8f, 0, 5.6f, 0, 0.12f, rz: -42)
            .Box(gold, 7, 1.6f, 5.6f, 0, 1, 0, 0.25f).Star(gold, 2, 0, 5.6f, 3.7f)
            .Box(scarf, 7.6f, 2.8f, 6.8f, 0, 9.8f, 0.3f, 0.7f).Spike(scarf, 4.6f, 4.4f, 0, 9.8f, 3.4f, 176, taper: 0.1f, depth: 1);
        foreach (int side in Sides) for (int i = 0; i < 3; i++) body.Box(gold, 1, 1, 0.6f, side * (1.5f + i * 1.3f), 7.3f + i * 1.45f, 3.55f, 0.4f);
        Part head = rig.Bone("head", "body", 0, 11, 0.8f)
            .Box(hide, 6.8f, 6, 6.4f, 0, 2.6f, 0, 0.42f).Box(hide, 5, 3.2f, 6.6f, 0, 1.9f, 5, 0.42f, 0.86f).Box("skin:amber", 4.4f, 1.4f, 5.8f, 0, -0.1f, 4.6f, 0.4f)
            .Box(InkM, 0.8f, 0.7f, 0.6f, -1.2f, 3, 8.1f).Box(InkM, 0.8f, 0.7f, 0.6f, 1.2f, 3, 8.1f)
            .Glare(1.95f, 3.7f, 3.3f, 2.2f, 1.7f, ember, hide, 18);
        foreach (int side in Sides)
        {
            head.Spike(WhiteM, 0.9f, 1.6f, side * 1.8f, 0.8f, 7.2f, 180).Spike(horn, 1.9f, 7, side * 3.2f, 2.8f, -1.4f, -58, -side * 34, round: 0.2f);
        }
        // The hat: a half moon folded up in front, with a crown behind it.
        Part hat = rig.Bone("crest", "head", 0, 5.4f, 0).Box(dark, 7.6f, 4.6f, 6.6f, 0, 1.4f, -0.6f, 0.6f, 0.85f);
        for (int i = 0; i < 9; i++)
        {
            float a = (i - 4) * 19.5f;
            hat.Spike(leather, 3.8f, 9.2f, 0, -0.4f, 2.4f, -7, -a, taper: 1.25f, depth: 1.1f).Spike(gold, 4.1f, 1, MathF.Sin(a * MathF.PI / 180) * 8.6f, -0.4f + MathF.Cos(a * MathF.PI / 180) * 8.6f, 1.5f, -7, -a, taper: 1.05f, depth: 1.5f);
        }
        hat.Box(scarf, 8.4f, 1.5f, 7, 0, 0, 0, 0.3f).Star(gold, 2.8f, 0, 4.6f, 2.6f, -7).Star(gold, 1.9f, -4.4f, 3.2f, 2.8f, -7).Star(gold, 1.9f, 4.4f, 3.2f, 2.8f, -7);
        for (int side = -1; side <= 1; side += 2)
        {
            Part fore = Limb(rig, side, 6.2f, 8.4f, leather, hide, hide, 4.4f, 4, 3, 3.5f).Box(dark, 3.5f, 1.6f, 3.5f, 0, -2.6f, 0, 0.3f);
            if (side > 0) // the machete: broad, curved and burning along the edge
                rig.Bone("axe", "foreR", 0, -5, 0.2f).Box(dark, 1.3f, 1.4f, 4.6f, 0, 0, 0, 0.3f).Box(gold, 2.4f, 2.6f, 1, 0, 0, 2.6f, 0.3f)
                    .Box("skin:hull", 0.8f, 3, 6.6f, 0, 0.3f, 6, 0).Box("skin:hull", 0.8f, 3.8f, 5.4f, 0, 0.9f, 11, 0, rx: -12).Spike("skin:hull", 0.8f, 5, 0, 1.4f, 12.8f, 72, taper: 0.1f, depth: 4.6f)
                    .Box(ember, 1, 1, 6.6f, 0, -1.4f, 6.2f).Box(ember, 1, 1, 5.6f, 0, -1.1f, 11.2f, rx: -12).Box(ember, 1, 1, 4, 0, 0.3f, 15.4f, rx: -32);
            Leg(rig, side, 2.2f, -1, 9.2f, dark, leather, InkM, 3.6f).Box(gold, 4.2f, 0.9f, 4.4f, 0, -4.9f, 0, 0.3f);
        }
        rig.Bone("tail", "body", 0, 0, -2.4f).Spike(hide, 3.2f, 7, 0, 0, 0, -112, taper: 0.8f, round: 0.5f);
        rig.Bone("tail2", "tail", 0, -2.4f, -6.2f).Spike(hide, 2.6f, 6, 0, 0, 0, -66, taper: 0.6f, round: 0.5f).Spike(ember, 3.4f, 6.4f, 0, 2.2f, -5, -22, taper: 0.05f, depth: 2).Spike(ember, 2.2f, 4.4f, 0, 2, -5, -62, taper: 0.05f, depth: 1.6f);
    }

    // ---- Voltik: the rock star fox, with a guitar cut like a lightning bolt ---------------------------------------
    private static void Rocker(Rig rig)
    {
        const string fur = "skin:teal", pale = "skin:snow", jacket = "skin:ink", neon = "glow:gold", pants = "skin:royal", gold = "skin:gold";
        Part body = rig.Bone("body", "root", 0, 11, 0)
            .Box(pants, 5.2f, 3, 4, 0, 0, 0, 0.4f).Box(pale, 4.6f, 7.6f, 3.8f, 0, 4.4f, 0.3f, 0.45f, 1.2f).Box(jacket, 7.6f, 6.6f, 4.8f, 0, 5.6f, -0.7f, 0.35f, 1.15f)
            .Box(gold, 5.8f, 1.2f, 4.6f, 0, 1.1f, 0, 0.25f);
        foreach (int side in Sides)
            body.Box(jacket, 2.6f, 6.6f, 5.6f, side * 3, 5.4f, 0, 0.3f, 1.1f, rz: -side * 6).Spike(jacket, 3.4f, 4.4f, side * 2.6f, 7.8f, -0.6f, -8, -side * 26, taper: 0.5f, depth: 1.2f)
                .Box(jacket, 3.6f, 2.4f, 4.6f, side * 4.5f, 8, -0.4f, 0.4f, rz: -side * 16).Spike(gold, 0.9f, 1.8f, side * 4.2f, 8.9f, 0.6f, 0, -side * 16).Spike(gold, 0.9f, 1.8f, side * 5.6f, 8.5f, 0.6f, 0, -side * 30);
        Part head = rig.Bone("head", "body", 0, 9.8f, 0.4f)
            .Box(fur, 7, 5.8f, 6, 0, 2.7f, 0, 0.45f).Box(pale, 3.6f, 2.3f, 5, 0, 1.3f, 4.2f, 0.45f, 0.75f).Box(InkM, 1.4f, 1, 1, 0, 2.4f, 6.6f, 0.4f).Box(InkM, 2.4f, 0.4f, 0.5f, 0.5f, 0.7f, 6.6f, rz: 14);
        // Dark glasses in one slanted piece, with a glint of light.
        foreach (int side in Sides)
            head.Box(InkM, 3.4f, 2, 1, side * 1.75f, 3.7f, 3, 0.15f, rz: side * 12).Box(neon, 1.7f, 0.5f, 0.6f, side * 1.75f - 0.3f, 4, 3.4f, rz: 34)
                .Spike(pale, 2.8f, 4, side * 2.8f, 2, 0.6f, 10, -side * 112, taper: 0.1f, depth: 1.6f);
        foreach (int side in Sides)
            rig.Bone(side < 0 ? "earL" : "earR", "head", side * 2.7f, 4.8f, -0.4f).Spike(fur, 3.2f, 6.4f, 0, 0, 0, -8, -side * 20, taper: 0.08f, depth: 1.6f).Spike(InkM, 1.8f, 4.4f, side * 0.1f, 0.2f, 0.7f, -8, -side * 20, taper: 0.08f, depth: 0.8f);
        // A mane of spikes, swept back.
        Part mane = rig.Bone("crest", "head", 0, 5, -0.6f);
        for (int i = 0; i < 5; i++) mane.Spike(neon, 3, 6.4f - MathF.Abs(i - 1.6f) * 0.7f, 0.2f, -0.6f, 2 - i * 1.5f, 12 - i * 27, i % 2 == 0 ? 7 : -7, taper: 0.05f, depth: 2.4f);
        mane.Spike(neon, 2, 4.6f, -1.2f, -0.2f, 2.4f, 56, 30, taper: 0.05f, depth: 1.2f);
        foreach (int side in Sides)
        {
            Limb(rig, side, 5, 7.6f, jacket, jacket, fur, 4, 3.6f, 2.4f, 2.7f).Box(gold, 2.9f, 0.9f, 2.9f, 0, -3, 0, 0.2f);
            Leg(rig, side, 1.8f, -1, 10.2f, pants, InkM, gold, 2.8f, 5);
        }
        // The guitar hangs in front of the hips.
        rig.Bone("guitar", "body", 0.4f, 2.2f, 4.4f).Box(neon, 6.4f, 3.2f, 1.4f, 2.4f, -1.8f, 0, 0, rz: 38).Box(neon, 6.4f, 3, 1.4f, 1, 1, 0.1f, 0, rz: -8).Spike(neon, 3, 6.4f, 4.2f, -3, 0, 0, -152, taper: 0.05f, depth: 1.4f)
            .Spike("skin:scarlet", 1.3f, 15, 0.6f, 0.8f, 0.8f, 0, 68, taper: 0.9f, depth: 1).Spike(gold, 3, 3.6f, -12.6f, 6.1f, 0.8f, 0, 60, taper: 0.4f, depth: 1.2f).Box(InkM, 3, 0.9f, 0.6f, 1.6f, 0.3f, 1, rz: -22).Box(InkM, 1, 2.2f, 0.6f, 3.2f, -1.2f, 0.9f, rz: -22);
        body.Box("skin:scarlet", 1.1f, 10, 5.8f, -0.6f, 5, 0.1f, rz: -40);
        // Three tails, each one a bolt.
        for (int i = 0; i < 3; i++)
        {
            float lean = (i - 1) * 64;
            Part tail = i == 0 ? rig.Bone("tail", "body", 0, 0.4f, -2.2f) : i == 1 ? rig.Bone("tail2", "body", 0, 0.8f, -2.4f) : rig.Bone("tail3", "body", 0, 0.4f, -2.2f);
            float k = MathF.PI / 180, x = 0, y = 0;
            for (int j = 0; j < 3; j++)
            {
                float a = -lean + (j % 2 == 0 ? 26 : -34), len = 9.4f - j * 0.4f;
                tail.Spike(j == 2 ? neon : fur, 3.6f - j * 0.4f, len, x, y, -1.4f - j * 1.2f, -14, a, taper: j == 2 ? 0.02f : 0.75f, depth: 1.6f);
                x += -MathF.Sin(a * k) * (len - 1.2f); y += MathF.Cos(a * k) * (len - 1.2f);
            }
        }
    }

    // ---- Nevi: the viking war horse, behind a round shield and an ice horn ----------------------------------------
    private static void Viking(Rig rig)
    {
        const string coat = "skin:snow", iron = "skin:frost", ice = "crystal:ice", mane = "skin:night", pelt = "fur:dune", leather = "skin:rust", blue = "skin:scarlet", gold = "skin:gold";
        Part body = rig.Bone("body", "root", 0, 9.4f, 0)
            .Box(leather, 8, 3.6f, 5.8f, 0, 0, 0, 0.4f).Box(iron, 10.4f, 8.4f, 7, 0, 5.4f, 0, 0.42f, 1.12f).Box(gold, 8.6f, 1.7f, 6.4f, 0, 1.6f, 0, 0.25f).Box(coat, 2.6f, 2.6f, 1, 0, 1.6f, 3.2f, 0.6f)
            .Box(blue, 6, 6, 1.2f, 0, -2.6f, 3, 0.1f, 0.8f).Box(blue, 6, 6, 1.2f, 0, -2.6f, -3, 0.1f, 0.8f);
        for (int i = 0; i < 3; i++) body.Box("skin:hull", 7.6f - i * 1.2f, 0.7f, 0.6f, 0, 7 - i * 1.9f, 3.7f, 0.2f);
        // The pelt over the shoulders.
        for (int i = 0; i < 12; i++) { float a = i * MathF.Tau / 12; body.Spike(pelt, 4.4f, 5.6f, MathF.Sin(a) * 4.6f, 11, MathF.Cos(a) * 3.2f, 128, ry: a * 180 / MathF.PI, taper: 0.15f, depth: 2.4f); }
        body.Box(pelt, 11.6f, 3.4f, 7.8f, 0, 10.2f, 0, 0.7f);
        Part head = rig.Bone("head", "body", 0, 11.4f, 1)
            .Box(coat, 5.6f, 7, 5.8f, 0, 2.6f, -0.2f, 0.42f).Box(coat, 3.9f, 3.8f, 8, 0, 0.5f, 4.2f, 0.42f, 0.9f, rx: 32).Box("skin:hull", 4.4f, 3.2f, 2.6f, 0, -1.6f, 7.3f, 0.55f, rx: 32)
            .Box(InkM, 0.9f, 1, 0.6f, -1.2f, -1.1f, 8.6f, rx: 30).Box(InkM, 0.9f, 1, 0.6f, 1.2f, -1.1f, 8.6f, rx: 30)
            .Glare(1.75f, 4, 2.7f, 2.1f, 1.7f, "glow:ice", mane, 18)
            .Box(iron, 6.8f, 4, 6.8f, 0, 7.6f, -0.6f, 0.6f, 0.8f).Box(gold, 7.2f, 1.4f, 7.2f, 0, 6.5f, -0.5f, 0.3f)
            .Spike("glow:ice", 2.6f, 10.4f, 0, 6.8f, 2.6f, 26, taper: 0.02f);
        foreach (int side in Sides)
        {
            rig.Bone(side < 0 ? "earL" : "earR", "head", side * 2.6f, 6, -1.4f).Spike(coat, 1.9f, 4, 0, 0, 0, -10, -side * 26, taper: 0.1f, depth: 1.2f);
            // Two braids with a gold ring at the end.
            for (int j = 0; j < 4; j++) head.Box(mane, 2.4f - j * 0.15f, 2.4f, 2.4f, side * (3.3f + j * 0.25f), 3 - j * 2.1f, 1.2f + j * 0.7f, 0.6f);
            head.Box(gold, 2.2f, 1, 2.2f, side * 4.2f, -5.1f, 3.8f, 0.3f).Spike(mane, 1.9f, 2.4f, side * 4.2f, -5.4f, 3.8f, 180, taper: 0.2f);
        }
        rig.Bone("crest", "head", 0, 4, -3).Spike(mane, 3.4f, 9, 0, 1, 0, -158, taper: 0.4f, round: 0.3f, depth: 2.6f);
        Part left = Limb(rig, -1, 7, 8.4f, coat, leather, coat, 4.2f, 3.8f, 3.6f, 3.6f), right = Limb(rig, 1, 7, 8.4f, coat, leather, coat, 4.2f, 3.8f, 3.6f, 3.6f);
        _ = (left, right);
        // The round shield, in quarters.
        Part shield = rig.Bone("shield", "foreL", -2.6f, -2.8f, 0);
        shield.Box(blue, 2.2f, 14.6f, 14.6f, 0, 0, 0, 1).Box(WhiteM, 2, 12.4f, 2.6f, -0.3f, 0, 0, 0.3f).Box(WhiteM, 2, 2.6f, 12.4f, -0.3f, 0, 0, 0.3f);
        for (int i = 0; i < 12; i++) shield.Box(gold, 1.6f, 1.5f, 4.2f, 0, MathF.Cos(i * MathF.PI / 6) * 7.2f, MathF.Sin(i * MathF.PI / 6) * 7.2f, 0.2f, rx: i * 30);
        shield.Box("skin:hull", 2.4f, 4, 4, -0.8f, 0, 0, 0.8f);
        // The hammer of ice.
        rig.Bone("axe", "foreR", 0, -4.8f, 0.2f).Box(leather, 1.2f, 1.2f, 13, 0, 0, 3, 0.3f).Box(ice, 5, 10, 5.6f, 0, 0, 10, 0.12f).Box("skin:hull", 5.4f, 2.4f, 6, 0, 0, 10, 0.1f).Spike(ice, 3, 3.4f, 0, 0, 12, 90, taper: 0.05f);
        foreach (int side in Sides) Leg(rig, side, 2.7f, -1, 8.4f, coat, pelt, mane, 4.4f, 5.6f);
        rig.Bone("tail", "body", 0, 1, -3).Spike(mane, 3, 9, 0, 0, 0, -150, taper: 0.5f, round: 0.4f);
    }

    // ---- Glub: the sumo kappa, with a black hole in the bowl on its head -------------------------------------------
    private static void Sumo(Rig rig)
    {
        const string skin = "skin:moss", pale = "skin:meadow", belt = "skin:royal", rope = "rope:snow", shell = "scale:ruin", gold = "skin:gold", hair = "skin:ink", hole = "glow:plum";
        Part body = rig.Bone("body", "root", 0, 7.4f, 0)
            .Box(skin, 14.6f, 11, 12, 0, 4.6f, 0.6f, 0.85f).Box(pale, 10.8f, 8.6f, 3, 0, 4, 5.6f, 0.8f).Box(skin, 13.4f, 6, 9, 0, 9.6f, 0, 0.7f, 0.9f)
            .Box(pale, 5.2f, 3.4f, 2, -2.8f, 9.4f, 4.4f, 0.6f, rz: 6).Box(pale, 5.2f, 3.4f, 2, 2.8f, 9.4f, 4.4f, 0.6f, rz: -6)
            .Box(belt, 14.4f, 3.4f, 12.4f, 0, -0.4f, 0.3f, 0.55f).Box(belt, 5, 6, 2, 0, -2.6f, 5.8f, 0.2f, 0.8f)
            .Box(rope, 15.4f, 2.4f, 13.2f, 0, 1.6f, 0.4f, 0.75f).Box(rope, 4, 4, 2.6f, 0, 1.8f, 7.2f, 0.7f)
            .Box(shell, 12, 11, 4, 0, 6.6f, -5.6f, 0.8f, rx: -8).Box(gold, 13, 12, 1.6f, 0, 6.4f, -4.4f, 0.85f, rx: -8);
        // Zigzag papers on the rope.
        foreach (float x in new[] { -4.4f, 4.4f }) body.Box("glow:snow", 1.8f, 1.8f, 0.6f, x, 0, 7.3f, rz: 14).Box("glow:snow", 1.8f, 1.8f, 0.6f, x + 0.9f, -1.5f, 7.3f, rz: -14).Box("glow:snow", 1.8f, 1.8f, 0.6f, x, -3, 7.3f, rz: 14);
        Part head = rig.Bone("head", "body", 0, 12.2f, 1)
            .Box(skin, 8.6f, 6, 7.4f, 0, 2.2f, 0, 0.6f).Box(gold, 5.6f, 1.6f, 4, 0, 1.7f, 4.3f, 0.5f, 0.8f).Box("skin:amber", 4.8f, 1, 3.2f, 0, 0.6f, 4, 0.5f)
            .Glare(2.3f, 3.5f, 3.4f, 2.2f, 1.5f, "glow:gold", hair, 18);
        // The bowl, with the hole that swallows data turning inside it, and a wrestler's knot of hair.
        Part bowl = rig.Bone("crest", "head", 0, 4.8f, -0.2f).Box(hair, 9, 2.4f, 8, 0, 0, -0.2f, 0.6f).Box("skin:snow", 7.4f, 1.8f, 7.4f, 0, 1.5f, 0, 0.7f, 1.3f).Box(hole, 7.4f, 0.8f, 7.4f, 0, 2.2f, 0, 0.8f).Box(InkM, 4.6f, 1, 4.6f, 0, 2.4f, 0, 0.8f);
        for (int i = 0; i < 10; i++) { float a = i * 0.62f, r = 3.4f - i * 0.28f; bowl.Box(hole, 1.9f - i * 0.1f, 0.8f, 1, MathF.Sin(a) * r, 2.7f + i * 0.12f, MathF.Cos(a) * r, 0.3f, ry: a * 180 / MathF.PI); }
        bowl.Box(hair, 2.6f, 2.6f, 3.4f, 0, 1, -4.8f, 0.6f).Spike(hair, 2.2f, 3.4f, 0, 1.8f, -5.6f, -28, taper: 0.7f, round: 0.4f);
        foreach (int side in Sides) bowl.Spike(hair, 2.4f, 4.4f, side * 4, 0.2f, 0.6f, 0, -side * 158, taper: 0.2f, depth: 2.6f);
        foreach (int side in Sides)
        {
            Limb(rig, side, 7, 9.4f, skin, skin, pale, 4.4f, 3.8f, 5, 5).Box(rope, 4.8f, 1.2f, 4.8f, 0, -3, 0, 0.5f);
            Part leg = rig.Bone(side < 0 ? "legL" : "legR", "body", side * 4.2f, -0.4f, 0).Box(skin, 6.8f, 6, 7, 0, -2.2f, 0, 0.75f, 1.1f).Box(skin, 5, 3, 5, 0, -4.8f, 0, 0.5f).Box(pale, 5.8f, 1.9f, 7.4f, 0, -6.1f, 1.3f, 0.5f);
            _ = leg;
        }
    }

    // ---- Zunzo: the flying ace, a harpy eagle in jacket, goggles and scarf ------------------------------------------
    private static void Ace(Rig rig)
    {
        const string plume = "skin:hull", dark = "skin:carbon", jacket = "skin:rust", wool = "skin:sandstone", scarf = "skin:rose", gold = "skin:gold", white = "skin:snow", glass = "glow:cyan";
        Part body = rig.Bone("body", "root", 0, 11, 0)
            .Box(dark, 5.2f, 3, 4.2f, 0, 0, 0, 0.4f).Box(jacket, 7.4f, 7.6f, 5.2f, 0, 4.8f, 0, 0.42f, 1.18f).Box(wool, 7.4f, 1.8f, 5.6f, 0, 1.4f, 0, 0.5f).Box(wool, 1.4f, 6.4f, 0.8f, 0, 5, 2.6f, 0.2f)
            .Box(wool, 8.6f, 2.8f, 6.8f, 0, 8.6f, -0.2f, 0.7f).Box(gold, 2, 1.1f, 0.8f, -2.2f, 6.6f, 2.8f, 0.3f).Spike(gold, 1, 1.8f, -2.2f, 6.6f, 2.9f, 0, 90, depth: 0.6f).Spike(gold, 1, 1.8f, -2.2f, 6.6f, 2.9f, 0, -90, depth: 0.6f)
            .Box(scarf, 6.6f, 2.2f, 6.2f, 0, 9.8f, 0.2f, 0.7f);
        Part head = rig.Bone("head", "body", 0, 10.4f, 0.4f)
            .Box(white, 6.6f, 6, 6.2f, 0, 2.7f, 0, 0.55f).Box(gold, 2.8f, 2.4f, 3, 0, 2.3f, 3.6f, 0.35f).Spike(InkM, 2.4f, 3.4f, 0, 2.8f, 4.6f, 148, taper: 0.1f, depth: 2.2f)
            .Box(jacket, 7, 3.6f, 6.6f, 0, 5, -0.5f, 0.5f, 0.85f).Box(jacket, 7.1f, 4.4f, 2.8f, 0, 2.6f, -2, 0.4f);
        // Goggles over the eyes, slanted like a frown.
        foreach (int side in Sides)
            head.Box(gold, 3.5f, 2.9f, 1.4f, side * 1.85f, 3.9f, 2.9f, 0.5f, rz: side * 14).Box(InkM, 2.7f, 2.1f, 0.8f, side * 1.85f, 3.9f, 3.5f, 0.4f, rz: side * 14).Box(glass, 2.2f, 1.1f, 0.6f, side * 1.85f, 3.6f, 3.8f, 0.2f, rz: side * 14)
                .Box(InkM, 0.8f, 1.2f, 5, side * 3.4f, 4, -0.2f);
        // The harpy eagle's double crest.
        Part crest = rig.Bone("crest", "head", 0, 5.8f, -1.4f);
        foreach (int side in Sides) crest.Spike(dark, 3, 7.4f, side * 1.4f, 0, 0, -26, -side * 26, taper: 0.35f, depth: 1).Spike(dark, 2.4f, 5.6f, side * 2.4f, -0.8f, 0, -34, -side * 52, taper: 0.35f, depth: 1);
        crest.Spike(plume, 2.6f, 6, 0, 0, -0.6f, -38, taper: 0.4f, depth: 1);
        // The long scarf, blown to one side.
        Part tail = rig.Bone("tail", "body", 1.6f, 9.8f, -2.6f).Box(scarf, 2.8f, 0.9f, 6.6f, 0.6f, 0.4f, -3, 0.1f, rx: 8, ry: -14);
        _ = tail;
        rig.Bone("tail2", "tail", 1.6f, 1, -6).Box(scarf, 3, 0.9f, 7, 0.6f, -0.2f, -3, 0.1f, rx: -10, ry: -18).Box(white, 3.1f, 1, 1.4f, 1.6f, -0.8f, -5.6f, 0.1f, rx: -10, ry: -18);
        foreach (int side in Sides)
        {
            Limb(rig, side, 5.2f, 8, jacket, jacket, "skin:tan", 4, 3.6f, 2.7f, 2.9f).Box(wool, 3.3f, 1.3f, 3.3f, 0, -3, 0, 0.5f);
            Leg(rig, side, 1.8f, -1, 10.2f, dark, "skin:bark", gold, 2.8f, 4.8f);
            // Wings of few, broad feathers: grey, then dark, with white tips.
            Part wing = rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * 2, 7.6f, -2.8f).Spike(plume, 4, 12, 0, 0, 0, -16, -side * 62, taper: 0.8f, round: 0.4f, depth: 2);
            for (int i = 0; i < 5; i++)
            {
                float along = 3 + i * 2.3f, len = 7.6f + i * 1.7f, a = -side * (164 - i * 19);
                float x = side * along * 0.86f, y = along * 0.46f, z = -along * 0.26f;
                wing.Spike(i > 2 ? dark : plume, 3.6f, len, x, y, z - 0.3f, -12, a, taper: 0.7f, depth: 0.9f);
                float k = MathF.PI / 180;
                wing.Spike(white, 2.7f, 2.6f, x - MathF.Sin(a * k) * (len - 0.4f), y + MathF.Cos(a * k) * MathF.Cos(12 * k) * (len - 0.4f), z - 0.3f - MathF.Cos(a * k) * MathF.Sin(12 * k) * (len - 0.4f), -12, a, taper: 0.1f, depth: 1);
            }
        }
    }

    // ---- Marombyte: the gladiator, half flesh and half machine -------------------------------------------------------
    private static void Gladiator(Rig rig)
    {
        const string skin = "skin:peach", iron = "skin:carbon", pale = "skin:hull", bronze = "skin:bronze", red = "skin:scarlet", hot = "glow:ember", leather = "skin:bark";
        Part body = rig.Bone("body", "root", 0, 11, 0)
            .Box(leather, 6.6f, 3, 5, 0, -0.4f, 0, 0.35f)
            // Two halves, few and large shapes: waist, ribs, chest.
            .Box(skin, 3.4f, 4.4f, 4.6f, -1.6f, 3, 0, 0.35f).Box(iron, 3.4f, 4.4f, 4.7f, 1.6f, 3, 0, 0.2f)
            .Box(skin, 7.4f, 6.4f, 6.4f, -3.6f, 8, 0, 0.5f, 1.05f).Box(iron, 7.4f, 6.4f, 6.4f, 3.6f, 8, 0, 0.32f, 1.05f)
            .Box(skin, 5.8f, 3.6f, 2, -3.4f, 8.4f, 3, 0.6f, rz: 7).Box(pale, 5.8f, 3.8f, 1.8f, 3.4f, 8.4f, 3, 0.3f, rz: -7).Box(hot, 2.2f, 2.2f, 0.8f, 3.4f, 8.4f, 3.9f, 0, rz: 45)
            .Box(skin, 5, 3, 4.4f, -2.8f, 11.4f, -0.4f, 0.6f, rz: 22).Box(iron, 5, 3, 4.4f, 2.8f, 11.4f, -0.4f, 0.4f, rz: -22);
        for (int i = 0; i < 2; i++) body.Box(skin, 2.3f, 1.7f, 0.9f, -1.5f, 4.2f - i * 2, 2.4f, 0.5f).Box(pale, 2.3f, 1.7f, 0.9f, 1.5f, 4.2f - i * 2, 2.4f, 0.2f);
        // The champion's belt.
        body.Box(red, 7.8f, 2.4f, 5.8f, 0, 0.4f, 0, 0.3f).Box(bronze, 5.4f, 3.6f, 1.2f, 0, 0.4f, 3, 0.5f).Star("skin:gold", 1.6f, 0, 0.4f, 3.8f);
        for (int i = 0; i < 5; i++) body.Box(i % 2 == 0 ? red : leather, 1.9f, 4.4f, 1, (i - 2) * 1.75f, -2.9f, 2.4f - MathF.Abs(i - 2) * 0.2f, 0.1f).Box(bronze, 1.5f, 1, 0.5f, (i - 2) * 1.75f, -4.6f, 3 - MathF.Abs(i - 2) * 0.2f, 0.2f);
        // A great jaw under an open helmet.
        Part head = rig.Bone("head", "body", 0, 12.2f, 0.6f)
            .Box(skin, 5.4f, 6, 5, 0, 2.8f, 0, 0.3f).Box(skin, 5.8f, 2.8f, 5, 0, 0.6f, 0.8f, 0.35f).Box(skin, 1.3f, 1.2f, 0.8f, -0.8f, 0, 3.2f, 0.4f)
            .Box(iron, 2.9f, 6, 5.3f, 1.5f, 2.8f, 0, 0.2f).Box(pale, 3, 2.8f, 5.2f, 1.5f, 0.6f, 0.8f, 0.2f)
            .Box(skin, 1.2f, 2, 1.2f, -0.5f, 2.7f, 2.8f, 0.3f).Box(InkM, 2, 0.5f, 0.5f, -1.2f, 1.4f, 3.3f, rz: -6);
        for (int i = 0; i < 3; i++) head.Box(InkM, 0.5f, 1.5f, 0.5f, 0.6f + i * 0.9f, 1, 3.3f);
        head.Box(InkM, 2.2f, 1.3f, 0.5f, -1.45f, 3.7f, 2.5f, rz: -8).Box(WhiteM, 1.7f, 0.9f, 0.5f, -1.45f, 3.6f, 2.7f, rz: -8).Box(InkM, 0.7f, 0.9f, 0.5f, -1.2f, 3.6f, 2.85f).Box(InkM, 2.2f, 1.7f, 0.5f, 1.45f, 3.7f, 2.6f).Box(hot, 1.3f, 1, 0.6f, 1.45f, 3.7f, 2.8f)
            .Box(bronze, 6.6f, 3.4f, 6.4f, 0, 6, -0.2f, 0.5f, 0.85f).Box(bronze, 7, 1.4f, 6.8f, 0, 4.9f, 0, 0.3f).Box(bronze, 6.6f, 5, 3.4f, 0, 3, -1.7f, 0.3f);
        foreach (int side in Sides) head.Spike(bronze, 1.4f, 4.6f, side * 2.9f, 4.6f, 1.2f, 170, taper: 0.5f, depth: 3).Box(InkM, 2.6f, 0.9f, 1, side * 1.5f, 4.7f, 3, rz: side * 12);
        // The crest runs from front to back, and higher than anything else.
        Part crest = rig.Bone("crest", "head", 0, 7, 0);
        for (int i = 0; i < 6; i++) crest.Spike(red, 2, 5.6f - MathF.Abs(i - 1.5f) * 0.3f, 0, -0.4f, 1.6f - i * 0.9f, 30 - i * 27, taper: 1.3f, depth: 2.2f);

        // The man's arm: bare, with a band of leather. The machine's: one heavy block after another.
        rig.Bone("armL", "body", -8, 9.8f, 0).Ball(skin, 6, -0.4f, 0, 0).Box(skin, 4.8f, 6, 4.9f, -0.5f, -3, 0.2f, 0.75f);
        rig.Bone("foreL", "armL", -0.5f, -5.6f, 0).Box(skin, 4.4f, 5, 4.4f, 0, -2, 0, 0.6f, 1.15f).Box(leather, 3.9f, 2.4f, 3.9f, 0, -4, 0, 0.3f).Box(skin, 3.8f, 3.4f, 3.8f, 0, -6.3f, 0.2f, 0.45f);
        rig.Bone("armR", "body", 8, 9.8f, 0).Box(bronze, 8.8f, 5.4f, 8.4f, 0.8f, 1, 0, 0.6f, 0.8f, rz: -14).Box(red, 9.2f, 1.2f, 8.8f, 0.6f, -0.8f, 0, 0.4f, rz: -14).Box(iron, 4.4f, 5.4f, 4.4f, 0.5f, -3, 0, 0.2f);
        rig.Bone("foreR", "armR", 0.5f, -5.6f, 0).Box(pale, 5.6f, 5.4f, 5.6f, 0, -2.4f, 0, 0.22f, 1.12f).Box(hot, 5.8f, 0.8f, 5.8f, 0, -3, 0, 0.1f).Box(iron, 4.8f, 3.6f, 4.8f, 0, -6.4f, 0.2f, 0.25f);
        // One broad crescent on a short handle.
        rig.Bone("axe", "foreR", 0, -6.4f, 0.4f).Box(leather, 1.4f, 20, 1.4f, 0, 4, 0, 0.3f).Box(bronze, 2, 1.6f, 2, 0, -6, 0, 0.3f);
        Part blade = rig.Bone("blade", "axe", 0, 11.6f, 0).Box(bronze, 2.2f, 3.4f, 5, 0, 0, 1.4f).Box(bronze, 2.6f, 5, 2.8f, 0, 0, 0, 0.2f).Spike(pale, 1.8f, 4.4f, 0, 0, -1, -90);
        for (int i = 0; i < 5; i++)
        {
            float a = (i - 2) * 29, k = MathF.PI / 180, r = 6.6f, y = MathF.Sin(a * k), z = MathF.Cos(a * k), broad = 4.6f - MathF.Abs(i - 2) * 0.7f;
            blade.Box("skin:granite", 1.2f, 3.9f, broad, 0, y * (r - broad / 2), z * (r - broad / 2) + 0.4f, rx: -a).Box(WhiteM, 0.9f, 3.9f, 1.1f, 0, y * r, z * r + 0.6f, rx: -a);
        }
        foreach (int side in Sides)
            Leg(rig, side, 2.3f, -1.4f, 9.6f, side < 0 ? skin : iron, side < 0 ? leather : pale, InkM, 3.9f, 5.8f).Box(bronze, 4.6f, 3.4f, 1.4f, 0, -5.8f, 2.1f, 0.4f);
    }

    /// <summary>One pose per hero for the first screen and for standing still.</summary>
    public static void HeroClips(Dictionary<string, Clip> all)
    {
        static Clip Pose(float breath, params (string Bone, float X, float Y, float Z)[] at)
        {
            Clip clip = new Clip(2.4f, true).Breathe("body", breath);
            int i = 0;
            foreach ((string bone, float x, float y, float z) in at) clip.Swing(bone, 'x', 1.6f, i++ * 0.13f, x).Swing(bone, 'y', 0, 0, y).Swing(bone, 'z', 1.6f, i * 0.17f, z);
            return clip.Swing("tail", 'y', 12).Swing("tail2", 'y', 14, 0.2f);
        }
        all["bra_stance"] = Pose(0.03f, ("body", 6, -16, 0), ("head", 2, 14, 0), ("armL", -10, 0, -30), ("foreL", -74, 34, 0), ("armR", 6, 0, 22), ("foreR", -64, 66, 0), ("axe", -6, 0, 0), ("legL", -16, 0, -12), ("legR", 14, 0, 14));
        all["vol_stance"] = Pose(0.03f, ("body", -6, -14, 5), ("head", -4, 20, 8), ("armL", -36, 0, -52), ("foreL", -44, -8, -18), ("armR", 24, 0, 28), ("foreR", -84, -56, 0), ("legL", -10, 0, -18), ("legR", 6, 0, 16));
        all["nev_stance"] = Pose(0.03f, ("body", 6, -18, 0), ("head", 6, 16, 0), ("armL", -34, 0, -22), ("foreL", -34, 62, 0), ("armR", 8, 0, 22), ("foreR", -60, 64, 0), ("axe", -18, 0, 0), ("legL", -14, 0, -10), ("legR", 12, 0, 12));
        all["glu_stance"] = Pose(0.045f, ("body", 10, -10, 0), ("head", -4, 10, 0), ("armL", -30, 0, -58), ("foreL", -62, 0, 34), ("armR", -10, 0, 62), ("foreR", -70, 0, -30), ("legL", -10, -22, -26), ("legR", -6, 22, 26));
        all["zun_stance"] = Pose(0.03f, ("body", 2, -16, 0), ("head", 0, 18, 0), ("armL", 14, 0, -46), ("foreL", -30, 0, 92), ("armR", 8, 0, 18), ("foreR", -20, 0, 0), ("legL", -10, 0, -9), ("legR", 8, 0, 11), ("wingL", 0, 10, 4), ("wingR", 0, -10, -4));
        all["mar_stance"] = Pose(0.03f, ("body", 4, -14, 0), ("head", 2, 12, 0), ("armL", 0, 0, -84), ("foreL", 0, 0, -112), ("armR", 6, 0, 34), ("foreR", -64, 0, 0), ("axe", 66, 0, -56), ("blade", 0, 62, 0), ("legL", -10, 0, -12), ("legR", 8, 0, 12));
        foreach (string id in new[] { "bra", "vol", "nev", "glu", "zun", "mar" })
        {
            Clip walk = new(0.46f, true), from = all["walk"], pose = all[id + "_stance"];
            foreach ((string bone, Clip.Track track) in from.Tracks) walk.Tracks[bone] = track;
            foreach ((string bone, Clip.Track track) in pose.Tracks)
                if (bone is "foreL" or "foreR" or "axe" or "blade" or "wingL" or "wingR" || bone == "armR" && id is "bra" or "nev" or "mar" || id is "vol" && bone.StartsWith("arm")) walk.Tracks[bone] = track;
            all[id + "_walk"] = walk;
        }
    }
}
