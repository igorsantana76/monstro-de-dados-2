using SpriteGen;

namespace ModelGen;

internal static partial class Models
{
    /// <summary>A shirtless brute, half man (left of the picture) and half machine (right), with a huge axe.</summary>
    private static Rig Marombyte(Sheet s, int form)
    {
        // From the floor to the top of the head: 5% above the average of the other monsters in the same form.
        var rig = new Rig(s, form switch { 0 => 0.805f, 1 or 2 => 0.945f, 3 => 1.108f, _ => 1.145f }, fine: true);
        bool big = form == 1, lean = form == 2, hood = form == 3, titan = form == 4;
        const string skin = "skin:peach", steel = "plate:steel", dark = "plate:carbon", pants = "cloth:night", red = "cloth:blood", leather = "skin:bark", hair = "fur:night", hot = "glow:ember";
        rig.Bone("root", null, 0, 0, 0);
        float wide = lean ? 0.93f : titan ? 1.08f : 1;
        Part body = rig.Bone("body", "root", 0, 9.4f, 0)
            .Box(pants, 6.4f, 3, 4.6f, 0, -0.6f, 0, 0.35f).Box(leather, 6.9f, 1.5f, 5, 0, 1, 0, 0.3f)
            .Box("skin:gold", 2.4f, 2.4f, 0.9f, 0, 1, 2.6f, 0.7f).Box("skin:bronze", 0.4f, 1.6f, 1, 0.2f, 1, 2.8f, rz: 24)
            // The waist, then ribs, then a chest twice as broad.
            .Box(skin, 3.2f, 3.6f, 4, -1.5f, 3.2f, 0, 0.18f, front: Fine(s, "mb_abs_l", 3.2f, 3.6f, (w, h) => Abs(w, h))).Box("vent:steel", 3.2f, 3.6f, 4.1f, 1.6f, 3.2f, 0, 0.12f)
            .Box(skin, 4.6f * wide, 2.6f, 4.8f, -2.2f, 5.6f, 0, 0.3f).Box(dark, 4.6f * wide, 2.6f, 4.9f, 2.3f, 5.6f, 0, 0.16f)
            .Box(skin, 6.4f * wide, 5, 5.6f, -3 * wide, 8.6f, 0.2f, 0.42f, front: Fine(s, "mb_pec_l", 6.4f, 5, Pec)).Box(steel, 6.4f * wide, 5, 5.8f, 3.1f * wide, 8.6f, 0.2f, 0.2f, front: Fine(s, "mb_pec_r", 6.4f, 5, ChestPlate))
            .Box(hot, 0.5f, 7.4f, 0.5f, 0.1f, 7.4f, 2.9f)
            // The slope from the neck to the shoulders.
            .Box(skin, 4.4f, 2.6f, 3.8f, -2.4f, 11.2f, -0.4f, 0.6f, rz: 24).Box(dark, 4.4f, 2.6f, 3.8f, 2.4f, 11.2f, -0.4f, 0.3f, rz: -24)
            .Box(skin, 3, 2.6f, 3, 0, 12, 0, 0.4f);
        if (titan) body.Ball(hot, 4, 0.2f, 8.4f, 2.6f).Box("plate:gold", 5.6f, 5.6f, 1, 0.2f, 8.4f, 2.4f, 0.7f);
        // A small square head.
        Part head = rig.Bone("head", "body", 0, 12.8f, 0.5f)
            .Box(skin, 5, 5.6f, 4.8f, 0, 2.7f, 0, 0.22f, front: Fine(s, "mb_face", 5, 5.6f, BruteFace, 3.2f))
            .Box(steel, 1, 4.6f, 4.4f, 2.4f, 2.7f, -0.1f, 0.2f).Box(hair, 5.2f, 1.6f, 1.2f, 0, 0.5f, 1.9f, 0.25f)
            .Box(hot, 0.9f, 0.7f, 0.5f, 1.35f, 3.3f, 2.5f).Box(dark, 2, 1.2f, 0.7f, 1.4f, 0.4f, 2.4f, 0.1f);
        if (hood) head.Box("cloth:blood", 4.6f, 7.6f, 5.8f, 2, 3.7f, -0.7f, 0.25f, 0.82f).Box("cloth:blood", 3.4f, 1.6f, 7, 1.6f, 6.1f, -0.2f, 0.4f).Box(hot, 1, 0.8f, 0.6f, 1.3f, 3.3f, 2.8f).Box(hair, 2.8f, 1.7f, 5, -1.3f, 5.7f, -0.2f, 0.4f);
        else head.Box(hair, 2.8f, 1.8f, 5, -1.3f, 5.7f, -0.2f, 0.4f).Box("fur:snow", 0.8f, 1.9f, 5.1f, -0.5f, 5.8f, -0.2f, 0.3f).Box(hair, 0.8f, 3, 3, -2.5f, 4, -0.9f, 0.3f)
            .Box(dark, 2.4f, 1, 4.8f, 1.3f, 5.6f, -0.2f, 0.3f);
        foreach (float x in new[] { 0.8f, 1.8f }) head.Box("cable:rust", 0.8f, 4.6f, 0.8f, x, 1.6f, -2.8f, 0.4f, rx: -12);

        // The man's arm: bare and swollen.
        Part armL = rig.Bone("armL", "body", -6.6f * wide, 10, 0).Ball(skin, 5.2f, -0.5f, 0.2f, 0).Box(skin, 4, 5.4f, 4.2f, -0.6f, -2.8f, 0.2f, 0.75f);
        rig.Bone("foreL", "armL", -0.6f, -5, 0).Box(skin, 3.7f, 4.6f, 3.7f, 0, -1.7f, 0, 0.55f, 1.2f).Box(leather, 3.4f, 1.9f, 3.4f, 0, -3.7f, 0, 0.3f).Box(skin, 3.3f, 2.8f, 3.3f, 0, -5.6f, 0.2f, 0.5f);
        if (titan) armL.Box(steel, 7.4f, 4, 7, -0.6f, 1.4f, 0, 0.45f, 0.8f, rz: 14).Box(hot, 5, 0.6f, 7.2f, -0.6f, 0.4f, 0, rz: 14);
        // The machine's arm: pistons, a heavy shoulder and the axe.
        float m = big ? 1.42f : titan ? 1.2f : 1;
        Part armR = rig.Bone("armR", "body", 6.8f * wide, 10, 0).Box(steel, 6.6f * m, 4.4f * m, 6.4f * m, 0.8f, 1, 0, 0.45f, 0.78f, rz: -14).Box(hot, 4.6f * m, 0.6f, 6.6f * m, 0.8f, 0, 0, rz: -14)
            .Box("skin:gold", 1.2f, 2.6f, 1.2f, 1.4f, 3.6f * m, 0, 0, 0.1f, rz: -14).Box(dark, 2.9f * m, 5.4f, 2.9f * m, 0.6f, -2.8f, 0, 0.2f).Box("plate:hull", 0.9f, 5, 0.9f, 2 * m + 0.3f, -2.8f, 1, 0.3f).Box("plate:hull", 0.9f, 5, 0.9f, 2 * m + 0.3f, -2.8f, -1, 0.3f);
        Part foreR = rig.Bone("foreR", "armR", 0.6f, -5.2f, 0).Ball(dark, 3.4f * m).Box(steel, 4 * m, 4.4f, 4 * m, 0, -2.2f, 0, 0.16f, 1.12f).Box(hot, 4.2f * m, 0.5f, 4.2f * m, 0, -2.6f, 0).Box(dark, 3.6f * m, 2.8f, 3.7f * m, 0, -5.4f, 0.2f, 0.25f);

        float edge = big ? 1.3f : hood ? 1.2f : titan ? 1.15f : 1;
        rig.Bone("axe", "foreR", 0, -5.4f, 0.4f).Box("skin:bark", 1.2f, 23, 1.2f, 0, 5, 0, 0.3f).Box("plate:gold", 1.7f, 1.4f, 1.7f, 0, -6, 0, 0.3f);
        // The head turns on the handle, so that it shows its face when it rests.
        Part blade = rig.Bone("blade", "axe", 0, 14, 0).Box(dark, 2.2f, 5, 2.6f, 0, 0, 0, 0.1f).Spike("plate:hull", 1.4f, 4, 0, 2.4f, 0);
        foreach (int side in lean || titan ? Sides : [1])
            for (int i = 0; i < 5; i++)
            {
                // A crescent made of a fan of plates, lit along the cutting edge.
                float a = (i - 2) * 24, r = 5.4f * edge, k = MathF.PI / 180, y = MathF.Sin(a * k), z = MathF.Cos(a * k) * side;
                blade.Box("plate:hull", 1, 4.2f * edge, r, 0, y * r * 0.62f, z * r * 0.62f + side * 0.6f, rx: -a * side).Box(hot, 0.6f, 3.6f * edge, 0.8f, 0, y * r * 1.12f, z * r * 1.12f + side * 0.7f, rx: -a * side);
            }
        if (!lean && !titan) blade.Spike("plate:hull", 2, 4.4f, 0, 0, -1, -90);

        // The torn cape hangs from the machine's shoulder; the executioner wears a whole one.
        Part cape = rig.Bone("tail", "body", hood ? 0 : 3.8f, 11.4f, -3);
        for (int i = 0; i < (hood ? 5 : 3); i++)
        {
            float x = (i - (hood ? 2 : 1)) * 2.5f, len = hood ? 15 - i % 2 * 2.4f : 10.5f - i * 2.2f + i % 2;
            cape.Box(red, 2.7f, len, 0.8f, x, -len / 2, -0.4f - MathF.Abs(x) * 0.05f, rx: 7);
        }
        cape.Box(red, hood ? 13 : 7.6f, 1.8f, 2.4f, 0, 0.3f, 0.4f, 0.5f);
        foreach (int side in Sides)
            rig.Bone(side < 0 ? "legL" : "legR", "body", side * 2, -1, 0).Box(pants, 3.6f, 5, 4, side * 0.2f, -2, 0, 0.4f).Box(side > 0 ? steel : "skin:night", 3.3f, 3.4f, 3.7f, side * 0.3f, -5.4f, 0, 0.25f, 1.1f)
                .Box(side > 0 ? dark : "skin:night", 3.6f, 1.9f, 5.4f, side * 0.3f, -7.4f, 0.8f, 0.35f);
        return rig.Clip("idle", "mb_idle").Clip("walk", "mb_walk").Clip("attack", "mb_cleave").Clip("roll", "roll").Clip("ult", "mb_leap").Clip("win", "mb_flex").Clip("flex", "mb_flex").Clip("lose", "lose").Clip("stance", "mb_flex").Clip("always", "");
    }

    private static string Fine(Sheet s, string name, float w, float h, Func<int, int, Canvas> draw, float density = 2.4f) =>
        s.Add(Ramps.Dye is null ? name : name + "_" + Ramps.Tag, draw(Math.Max(4, (int)MathF.Round(w * density)), Math.Max(4, (int)MathF.Round(h * density))));

    /// <summary>Two faces: a clean one and one scored by two crossing cuts.</summary>
    public static Rig Coin(Sheet s)
    {
        var rig = new Rig(s);
        string Face(string name, bool cut) => s.Add(name, Struck(cut));
        rig.Bone("root", null, 0, 0, 0).Box("skin:gold", 9, 9, 1.6f, 0, 0, 0, 0).Box("skin:gold", 11, 6, 1.6f, 0, 0, 0, 0).Box("skin:gold", 6, 11, 1.6f, 0, 0, 0, 0)
            .Box("skin:gold", 7, 7, 2.2f, 0, 0, 0, 0, front: Face("coin_cut", true), back: Face("coin_clean", false));
        return rig;
    }

    private static Canvas Struck(bool cut)
    {
        const int n = 21;
        Canvas c = Sheet.On(cut ? "skin:steel" : "skin:gold", n, n);
        uint[] r = R(cut ? "steel" : "gold");
        uint line = cut ? Ink : r[0];
        // A square jawed face, seen from the front.
        c.Fill(4, 2, 13, 14, line); c.Fill(6, 15, 9, 4, line); c.Fill(5, 6, 11, 9, r[4]); c.Fill(7, 14, 7, 4, r[3]);
        c.Fill(6, 8, 4, 1, line); c.Fill(11, 8, 4, 1, line); c.Fill(7, 10, 2, 2, line); c.Fill(12, 10, 2, 2, cut ? Sheet.Glow(R("ember")[1]) : line); c.Fill(10, 10, 1, 3, r[1]); c.Fill(8, 15, 5, 1, line);
        if (cut) for (int i = 1; i < n - 1; i++) { c.Fill(i, i, 2, 1, Sheet.Glow(R("ember")[2])); c.Fill(n - 1 - i, i, 2, 1, Sheet.Glow(R("ember")[1])); }
        return c;
    }

    private static Canvas Abs(int w, int h)
    {
        Canvas c = Sheet.On("skin:peach", w, h);
        uint[] p = R("peach");
        for (int y = 2; y < h; y += 3) { c.Fill(1, y, w - 2, 1, p[1]); c.Fill(1, y - 2, w - 3, 1, p[4]); }
        c.Fill(w - 1, 0, 1, h, p[0]);
        return c;
    }

    private static Canvas Pec(int w, int h)
    {
        Canvas c = Sheet.On("skin:peach", w, h);
        uint[] p = R("peach");
        c.Fill(2, h - 3, w - 3, 1, p[0]); c.Fill(1, h - 4, 1, 1, p[0]); c.Fill(3, h - 4, w - 5, 1, p[1]); c.Fill(4, 1, w - 7, 2, p[4]);
        c.Fill(w - 1, 1, 1, h - 2, p[0]); c.Fill(4, h - 6, 2, 1, p[0]);
        for (int i = 0; i < 5; i++) c.Fill(7 + i, 2 + i, 1, 1, R("rose")[1]); // a scar
        return c;
    }

    private static Canvas ChestPlate(int w, int h)
    {
        Canvas c = Sheet.On("plate:steel", w, h);
        uint glow = Sheet.Glow(R("ember")[2]);
        c.Fill(2, h - 4, w - 5, 1, glow); c.Fill(w - 4, 3, 1, h - 6, glow); c.Fill(2, 2, w - 8, 3, R("steel")[4]); c.Fill(3, h - 7, 4, 1, Ink);
        return c;
    }

    private static Canvas BruteFace(int w, int h)
    {
        Canvas c = Sheet.On("skin:peach", w, h);
        uint[] p = R("peach"), t = R("steel");
        int mid = w / 2;
        c.Fill(mid, 0, w - mid, h, t[2]); c.Fill(mid + 1, 1, w - mid - 2, 3, t[3]); c.Fill(mid, 0, 1, h, Ink);
        int eye = h * 42 / 100;
        c.Fill(1, eye - 3, mid - 2, 2, Ink); c.Fill(mid - 2, eye - 1, 1, 1, Ink); // one long frown
        c.Fill(2, eye, 4, 2, White); c.Fill(4, eye, 2, 2, Ink); c.Fill(2, eye + 2, 4, 1, p[1]);
        c.Fill(mid + 2, eye - 2, 5, 5, Ink); c.Fill(mid + 3, eye - 1, 3, 3, Sheet.Glow(R("ember")[1])); c.Fill(mid + 4, eye, 1, 1, Sheet.Glow(R("ember")[3]));
        c.Fill(mid - 2, eye + 1, 2, 4, p[1]);
        for (int i = 0; i < 6; i++) c.Fill(1 + i / 3, eye - 5 + i * 2, 1, 2, R("rose")[1]);
        int mouth = h * 74 / 100;
        for (int y = mouth - 2; y < h; y++) for (int x = 0; x < mid; x++) if ((x + y) % 2 == 0 || y > mouth + 1) c[x, y] = R("night")[y > mouth ? 1 : 3];
        c.Fill(2, mouth, mid - 2, 1, Ink);
        c.Fill(mid + 1, mouth - 1, w - mid - 2, 3, Ink); for (int x = mid + 1; x < w - 1; x += 2) c.Fill(x, mouth - 1, 1, 3, t[4]);
        return c;
    }
}
