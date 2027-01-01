using static IconGen.Art;
using static IconGen.Forms;

namespace IconGen;

/// <summary>Every icon that is drawn by hand. The name is the group and the id of the content it stands for.</summary>
internal static class Icons
{
    private const uint White = 0xFFFFFFFF, Ink = 0x140C24FF, Lit = 0xFFF8B8FF, Aqua = 0x80FFF0FF;

    // Pieces used by several icons.
    private static Art Sword(this Art a, uint[] blade, float turn = 45) => a
        .Part(blade, Turned(12, 12, turn, Poly(12, 0.5f, 14.4f, 3.5f, 14.2f, 16, 9.8f, 16, 9.6f, 3.5f)), 2.4f)
        .Flat(blade[5], Turned(12, 12, turn, Box(11.4f, 9, 0.5f, 6)))
        .Part(Gold, Turned(12, 12, turn, Box(12, 16.5f, 4.6f, 1.2f, 0.6f)), 1.5f)
        .Part(Wood, Turned(12, 12, turn, Box(12, 20, 1.2f, 2.6f)), 1.5f).Part(Gold, Turned(12, 12, turn, Ball(12, 22.6f, 1.4f)), 1.5f);
    private static Art Coin(this Art a, float x, float y, float r, uint[] ramp) => a
        .Part(ramp, Ball(x, y, r), 1.6f).Glow(ramp, Cut(Ball(x, y, r - 1.6f), Box(x, y, 0.8f, r - 2.6f)), 9).Flat(ramp[1], Box(x, y, 0.7f, r - 2.6f));
    private static Art Crystal(this Art a, float x, float y, float r) => a
        .Part(Purple, Poly(x, y - r, x + r * 0.72f, y - r * 0.2f, x + r * 0.3f, y + r, x - r * 0.3f, y + r, x - r * 0.72f, y - r * 0.2f), 2)
        .Flat(Purple[5], Poly(x - r * 0.1f, y - r * 0.7f, x - r * 0.45f, y - r * 0.1f, x - r * 0.15f, y + r * 0.5f));
    private static Art Boot(this Art a, uint[] ramp, uint[] trim) => a
        .Part(ramp, Join(Box(9.6f, 10, 4.2f, 7, 1), Oval(14.4f, 17, 6.4f, 4.4f), Box(12, 18.4f, 6.6f, 2, 0.6f)), 3)
        .Part(trim, Box(9.6f, 4, 5.4f, 1.8f, 0.9f), 1.5f).Part(Steel, Box(12.8f, 20.6f, 7.4f, 1, 0.5f), 1.2f).Dots(ramp[5], 12, 10, 13, 12, 14, 14);
    private static Art Clover(this Art a, float x, float y, float s, uint[] ramp) => a
        .Part(ramp, Path(s * 0.12f, x, y, x + s * 0.4f, y + s * 1.05f), 1)
        .Part(ramp, Turned(x, y, 45, Join(Heart(x, y - s * 0.5f, s * 0.52f), Turned(x, y, 90, Heart(x, y - s * 0.5f, s * 0.52f)), Turned(x, y, 180, Heart(x, y - s * 0.5f, s * 0.52f)),
            Turned(x, y, 270, Heart(x, y - s * 0.5f, s * 0.52f)))), 3).Flat(ramp[1], Turned(x, y, 45, Join(Box(x, y, s * 0.75f, 0.3f), Box(x, y, 0.3f, s * 0.75f))));
    private static Art Target(this Art a, float x, float y, float r, uint[] ramp) => a
        .Part(ramp, Arc(x, y, r * 0.72f, 1.1f), 1.4f)
        .Part(ramp, Join(Box(x, y - r * 0.8f, 0.9f, r * 0.24f), Box(x, y + r * 0.8f, 0.9f, r * 0.24f), Box(x - r * 0.8f, y, r * 0.24f, 0.9f), Box(x + r * 0.8f, y, r * 0.24f, 0.9f)), 1.4f)
        .Part(Fire, Ball(x, y, 1.8f), 2);
    private static Art Skull(this Art a, uint[] ramp, uint eyes, float x = 12, float y = 11, float s = 1) => a
        .Part(ramp, Join(Ball(x, y - s, 7.6f * s), Box(x, y + 6 * s, 4.4f * s, 3.6f * s, s)), 4)
        .Flat(ramp[0], Join(Oval(x - 3.2f * s, y + 0.4f * s, 2.3f * s, 2.6f * s), Oval(x + 3.2f * s, y + 0.4f * s, 2.3f * s, 2.6f * s), Poly(x, y + 2.6f * s, x + 1.2f * s, y + 5 * s, x - 1.2f * s, y + 5 * s),
            Box(x - 1.7f * s, y + 8.4f * s, 0.5f * s, 1.6f * s), Box(x + 1.7f * s, y + 8.4f * s, 0.5f * s, 1.6f * s)))
        .Flat(eyes, Join(Ball(x - 3 * s, y + 0.8f * s, 1.1f * s), Ball(x + 3 * s, y + 0.8f * s, 1.1f * s)));
    private static Art Rise(this Art a) => a.Part(Green, Arrow(18.6f, 18.4f, 4.6f), 2); // the mark of a tower bonus
    private static Art Trophy(this Art a, uint[] ramp, float x = 12, float y = 12, float s = 1) => a
        .Part(ramp, Join(Arc(x - 6 * s, y - 5 * s, 3 * s, 0.8f * s), Arc(x + 6 * s, y - 5 * s, 3 * s, 0.8f * s)), 1.5f)
        .Part(ramp, Join(Box(x, y + 5 * s, 1.4f * s, 3.5f * s), Box(x, y + 9 * s, 5 * s, 1.6f * s, 0.5f * s)), 2)
        .Part(ramp, Poly(x - 6.4f * s, y - 10 * s, x + 6.4f * s, y - 10 * s, x + 5.4f * s, y - 1.5f * s, x + 2 * s, y + 3 * s, x - 2 * s, y + 3 * s, x - 5.4f * s, y - 1.5f * s), 4)
        .Glow(ramp, Oval(x, y - 9.4f * s, 5 * s, 0.9f * s), 9).Flat(ramp[5], Box(x - 3.4f * s, y - 4.6f * s, 0.7f * s, 2.8f * s));
    private static Art Bricks(this Art a, uint[] ramp, float x, float y, float hw, float hh)
    {
        a.Part(ramp, Box(x, y, hw, hh), 2);
        for (float j = y - hh + 3; j < y + hh; j += 3.5f)
        {
            a.Flat(ramp[0], Box(x, j, hw, 0.5f));
            for (float i = x - hw + ((int)(j / 3.5f) % 2 == 0 ? 2 : 4.5f); i < x + hw; i += 5) a.Flat(ramp[0], Box(i, j + 1.6f, 0.5f, 1.6f));
        }
        return a;
    }
    private static Art Page(this Art a, uint[] ramp) => a.Part(ramp, Poly(4, 2, 15, 2, 20, 7, 20, 22, 4, 22), 2).Part(ramp, Poly(15, 2, 20, 7, 15, 7), 2);
    private static Art Folder(this Art a, uint[] ramp) => a.Part(ramp, Join(Box(7, 5.6f, 4.6f, 2.6f, 1), Box(12, 12, 10, 7.4f, 1)), 2).Part(ramp, Box(12, 14, 10, 6.4f, 1), 2.4f);
    private static Art Dumbbell(this Art a, uint[] ramp) => a.Part(Steel, Line(5, 19, 19, 5, 1.2f), 1.6f)
        .Part(ramp, Join(Box(7, 17, 2, 5.6f, 1, -45), Box(17, 7, 2, 5.6f, 1, -45)), 2.4f).Part(ramp, Join(Box(4.2f, 19.8f, 1.5f, 3.6f, 0.8f, -45), Box(19.8f, 4.2f, 1.5f, 3.6f, 0.8f, -45)), 2);
    private static Art Flake(this Art a, uint[] ramp, float x, float y, float r)
    {
        Form arm = Join(Line(x, y, x, y - r, 1), Line(x, y - r * 0.55f, x - r * 0.33f, y - r * 0.9f, 0.8f), Line(x, y - r * 0.55f, x + r * 0.33f, y - r * 0.9f, 0.8f));
        return a.Part(ramp, Join([.. Enumerable.Range(0, 6).Select(i => Turned(x, y, i * 60, arm))]), 1.6f).Part(ramp, Ball(x, y, 2), 2);
    }
    private static Art Burst(this Art a, uint[] ramp, float r, int points = 8) => a.Part(ramp, Star(12, 12, r, r * 0.55f, points), 4);
    private static Art Slot(this Art a, uint[] ramp) => a.Part(Steel, Box(12, 12, 10.4f, 10.4f, 2.4f), 1.8f).Part(Dark, Box(12, 12, 7.4f, 7.4f, 1.4f), 1)
        .Flat(ramp[4], Join(Box(12, 1.8f, 2, 0.8f), Box(12, 22.2f, 2, 0.8f), Box(1.8f, 12, 0.8f, 2), Box(22.2f, 12, 0.8f, 2)));
    private static Art New(this Art a) => a.Part(Green, Plus(18.6f, 18.6f, 4.2f, 1.5f), 1.8f);
    private static Art Portrait(this Art a, Func<string, SpriteGen.Canvas> bodies, string body) => a.Over(bodies(body));

    public static void Draw(SortedDictionary<string, Art> icons, Func<string, SpriteGen.Canvas> bodies)
    {
        Art New_(string name) => icons[name] = new Art();

        // Weapons (powers.json).
        New_("power_fire_arc").Part(Red, Poly(2, 20, 3, 9, 10, 2, 20, 2, 13, 6, 9, 11, 8, 20), 3).Part(Fire, Join(Flame(18, 7, 5), Flame(13.5f, 12.5f, 6), Flame(9, 18, 5)), 4)
            .Glow(Gold, Join(Flame(13.3f, 14, 3), Flame(18, 8.6f, 2.4f), Flame(9, 19.4f, 2.4f)), 3);
        New_("power_chain").Part(Gold, Path(1.5f, 4, 19, 8, 8.6f, 12.4f, 14.6f, 19.6f, 5), 2)
            .Part(Blue, Join(Ball(4, 19.6f, 3.2f), Ball(20, 4.4f, 3.2f)), 3).Flat(Aqua, Join(Star(17, 17, 3, 0.8f, 4), Star(4, 5, 2.4f, 0.7f, 4)));
        New_("power_ice_orbit").Glow(Blue, Arc(12, 12, 8, 0.6f), 1).Part(Ice, Star(12, 12, 4.6f, 2.6f, 4), 3)
            .Part(Ice, Ball(12, 4, 3.3f)).Part(Ice, Ball(19.4f, 15.6f, 3.3f)).Part(Ice, Ball(4.6f, 15.6f, 3.3f)).Dots(White, 10, 2, 11, 2, 18, 14, 17, 14, 3, 14, 4, 14);
        New_("power_homing").Glow(Fire, Turned(12, 12, 45, Flame(12, 20, 3.4f)), 3).Part(Red, Turned(12, 12, 45, Join(Poly(5.5f, 17, 9, 10, 9, 17), Poly(18.5f, 17, 15, 10, 15, 17))), 2)
            .Part(Bone, Turned(12, 12, 45, Join(Box(12, 11, 3.2f, 6.5f), Poly(8.8f, 5, 12, -1.5f, 15.2f, 5))), 3).Flat(Red[3], Turned(12, 12, 45, Poly(9.4f, 4, 12, -1.5f, 14.6f, 4)))
            .Part(Blue, Turned(12, 12, 45, Ball(12, 9.5f, 1.7f)), 2);
        New_("power_glitch_zone").Part(Purple, Oval(12, 14, 10.4f, 7), 3).Flat(Purple[1], Oval(12, 14.4f, 7.6f, 4.6f))
            .Flat(Pink[3], Join(Box(8, 12, 4, 1), Box(15.5f, 15, 3.5f, 1), Box(11, 17, 2, 1))).Flat(Aqua, Join(Box(15, 12.5f, 2, 0.6f), Box(8.5f, 15, 2.6f, 0.6f)))
            .Part(Pink, Join(Box(7, 6, 1.6f, 2.6f), Box(12.5f, 4.5f, 1.6f, 3.4f), Box(18, 7, 1.4f, 2)), 1.5f).Flat(Aqua, Join(Box(9, 4, 0.5f, 1), Box(15, 6.5f, 0.6f, 1)));
        New_("power_beam").Glow(Blue, Poly(8, 12, 21, -1, 25, 3, 12, 16), 4).Glow(Ice, Poly(8.6f, 13, 21.8f, 0, 24, 2.2f, 11, 15.4f), 2).Flat(White, Line(10, 14, 23, 1, 0.8f))
            .Part(Steel, Box(7, 17, 5.4f, 3.4f, 1, -45), 3).Part(Teal, Ball(10.4f, 13.6f, 2.8f), 2.6f).Part(Dark, Box(4, 20, 2, 2.4f, 0.5f, -45), 2);
        New_("power_boomerang").Part(Gold, Path(2.7f, 4, 19.5f, 7.5f, 5.5f, 20.5f, 4), 2.8f).Flat(Teal[4], Join(Ball(4, 19.4f, 1.3f), Ball(20.2f, 4.1f, 1.3f), Ball(7.7f, 6, 1.5f)))
            .Glow(Teal, Arc(12, 12, 9.4f, 0.7f, 20, 70), 1).Glow(Teal, Arc(12, 12, 6, 0.6f, 25, 75), 1);
        New_("power_saw").Part(Steel, Star(12, 12, 11.4f, 8.2f, 12, -100), 3).Glow(Steel, Ball(12, 12, 7), 4).Part(Red, Ball(12, 12, 3.4f), 2.4f).Flat(Ink, Ball(12, 12, 1.2f));
        New_("power_firewall").Bricks(Red, 12, 16.4f, 9.6f, 5.6f).Part(Fire, Join(Flame(5.6f, 7.4f, 4.4f), Flame(18.4f, 7.4f, 4.4f)), 3).Part(Fire, Flame(12, 6.6f, 5.6f), 4).Glow(Gold, Flame(12, 8.4f, 2.8f), 3);
        New_("power_trail").Part(Purple, Oval(5.6f, 18.6f, 4.6f, 3.6f), 2.6f).Part(Purple, Oval(12.4f, 12, 5, 4), 3).Part(Pink, Oval(18, 5.4f, 5, 4.2f), 3)
            .Dots(Aqua, 4, 17, 11, 10, 12, 10, 17, 3).Glow(Pink, Join(Ball(3, 11, 1.2f), Ball(10, 5, 1.3f), Ball(20, 13, 1.3f), Ball(13, 20, 1.2f)), 2);
        New_("power_rain").Part(Steel, Join(Ball(7.4f, 6.6f, 4), Ball(13, 5.4f, 4.8f), Ball(18, 7.2f, 3.8f), Box(12.6f, 8.8f, 8.6f, 2.2f, 2)), 4)
            .Part(Pink, Box(5.6f, 15.6f, 1.7f, 1.7f), 2).Part(Blue, Box(11.4f, 19.4f, 1.9f, 1.9f), 2).Part(Gold, Box(17.4f, 16, 1.8f, 1.8f), 2).Part(Green, Box(12.2f, 13.6f, 1.2f, 1.2f), 2);
        New_("power_cache_hole").Part(Purple, Ball(12, 12, 10.6f), 3).Glow(Pink, Arc(12, 12, 8, 1, 190, 330), 1.5f).Glow(Blue, Arc(12, 12, 8, 1, 10, 150), 1.5f)
            .Glow(Purple, Arc(12, 12, 5.8f, 0.9f, 100, 280), 1).Flat(Ink, Ball(12, 12, 4.4f)).Dots(White, 5, 7, 18, 6, 19, 16, 7, 18);
        New_("power_mines").Part(Steel, Join([.. Enumerable.Range(0, 8).Select(i => Turned(12, 13, i * 45, Box(12, 4, 1.3f, 2, 0.4f)))]), 1.6f).Part(Dark, Ball(12, 13, 7.4f), 5)
            .Part(Red, Ball(12, 13, 2.8f), 2.6f).Dots(White, 8, 8, 9, 8, 8, 9).Dots(Red[5], 11, 11);
        New_("power_virus").Part(Green, Join([.. Enumerable.Range(0, 8).Select(i => Turned(12, 12, i * 45 + 20, Join(Line(12, 12, 12, 3, 0.8f), Ball(12, 2.6f, 1.7f))))]), 2).Part(Green, Ball(12, 12, 6.4f), 5)
            .Flat(Ink, Join(Oval(9.8f, 11.4f, 1.3f, 1.9f), Oval(14.4f, 11.4f, 1.3f, 1.9f), Box(12, 15.4f, 2, 0.6f))).Dots(Red[4], 9, 11, 14, 11);
        New_("power_drone").Part(Steel, Join(Line(5, 7, 12, 12, 1), Line(19, 7, 12, 12, 1)), 1.4f).Part(Ice, Join(Oval(5, 5.4f, 4.4f, 1.4f), Oval(19, 5.4f, 4.4f, 1.4f)), 1.4f)
            .Part(Steel, Box(12, 14, 6.4f, 5, 3), 4).Part(Dark, Ball(12, 14, 3.4f), 2).Part(Teal, Ball(12, 14, 2.1f), 2.6f).Dots(White, 11, 12).Part(Steel, Join(Box(7.6f, 20.4f, 1, 1.6f), Box(16.4f, 20.4f, 1, 1.6f)), 1);
        New_("power_compress").Part(Steel, Box(12, 3.4f, 10, 2.4f, 0.8f), 2).Part(Steel, Box(12, 20.6f, 10, 2.4f, 0.8f), 2).Part(Gold, Box(12, 12, 6.4f, 3.4f, 0.6f), 2.4f).Flat(Gold[1], Box(12, 12, 0.6f, 3))
            .Part(Red, Join(Poly(1.4f, 8, 5, 8, 3.2f, 11), Poly(19, 8, 22.6f, 8, 20.8f, 11), Poly(1.4f, 16, 5, 16, 3.2f, 13), Poly(19, 16, 22.6f, 16, 20.8f, 13)), 2);

        New_("power_axe").Glow(Red, Arc(12, 12, 10.6f, 0.8f, 100, 250), 2).Part(Wood, Line(4, 21.4f, 15.4f, 6, 1.3f), 2)
            .Part(Steel, Poly(11, 2.4f, 16.6f, 0.8f, 22.6f, 5.4f, 23, 12.4f, 18.8f, 16, 17.8f, 11.4f, 14, 9.4f, 10.4f, 8), 3).Flat(Red[4], Path(0.8f, 17, 1.6f, 22, 5.8f, 22.2f, 12, 19, 15))
            .Part(Gold, Ball(14.2f, 7.4f, 1.8f), 1.6f).Flat(Red[3], Join(Ball(5, 6, 1.2f), Ball(8, 9.6f, 0.9f)));

        // Protocols (protocols.json).
        New_("protocol_potency").Sword(Red);
        New_("protocol_precision").Target(12, 12, 11, Teal);
        New_("protocol_clock").Part(Gold, Ball(12, 12, 10.6f), 2.2f).Part(Paper, Ball(12, 12, 7.8f), 2).Flat(Ink, Join(Line(12, 12, 12, 6.6f, 0.9f), Line(12, 12, 15.6f, 14, 0.9f)))
            .Dots(Ink, 11, 5, 12, 5, 5, 12, 18, 12, 11, 18, 12, 18).Flat(Red[3], Ball(12, 12, 1.3f));
        New_("protocol_multitask").Part(Purple, Box(8.4f, 8, 6.6f, 5, 1), 2).Part(Blue, Box(12.4f, 12, 6.6f, 5, 1), 2).Part(Teal, Box(15.6f, 16.4f, 6.6f, 5, 1), 2).Flat(Ink, Box(15.6f, 17.4f, 5, 2.8f)).Dots(Teal[5], 11, 12, 13, 12)
            .Flat(Aqua, Join(Line(12, 16, 13.6f, 17.4f, 0.6f), Line(13.6f, 17.4f, 12, 19, 0.6f), Box(17, 19, 1.6f, 0.5f)));
        New_("protocol_resolution").Part(Dark, Box(12, 12, 5, 5, 0.6f), 2).Glow(Teal, Box(12, 12, 3.4f, 3.4f), 3)
            .Part(Gold, Join(Arrow(4.6f, 4.6f, 3.6f, -45), Arrow(19.4f, 4.6f, 3.6f, 45), Arrow(4.6f, 19.4f, 3.6f, 225), Arrow(19.4f, 19.4f, 3.6f, 135)), 2);
        New_("protocol_persistence").Part(Ice, Poly(6, 4, 18, 4, 17, 8, 13, 12, 17, 16, 18, 20, 6, 20, 7, 16, 11, 12, 7, 8), 3).Flat(Gold[3], Join(Poly(8, 7.6f, 16, 7.6f, 12, 11.6f), Poly(7.6f, 19, 16.4f, 19, 12, 15), Box(12, 13, 0.5f, 3)))
            .Part(Wood, Join(Box(12, 3, 7.6f, 1.6f, 0.6f), Box(12, 21, 7.6f, 1.6f, 0.6f)), 1.6f);
        New_("protocol_broadband").Part(Blue, Poly(1.4f, 5, 5, 5, 11, 12, 5, 19, 1.4f, 19, 7, 12), 2.4f).Part(Teal, Poly(7.6f, 5, 11.4f, 5, 17.4f, 12, 11.4f, 19, 7.6f, 19, 13.4f, 12), 2.4f)
            .Part(Gold, Poly(14, 5, 17.6f, 5, 23, 12, 17.6f, 19, 14, 19, 19.4f, 12), 2.4f);
        New_("protocol_repulsion").Glow(Blue, Join(Arc(9, 12, 13, 0.9f, -42, 42), Arc(9, 12, 9.6f, 0.9f, -46, 46)), 1.4f)
            .Part(Paper, Join(Box(7, 14, 4.4f, 5, 2), Line(4.2f, 11, 4.2f, 5, 1.3f), Line(7, 10, 7, 3.4f, 1.3f), Line(9.8f, 11, 9.8f, 4.6f, 1.3f), Line(10, 15, 13.4f, 11.4f, 1.4f)), 2.2f).Part(Red, Box(7, 20.2f, 4.4f, 1.8f, 0.6f), 1.8f);
        New_("protocol_memory").Part(Gold, Join([.. Enumerable.Range(0, 4).Select(i => Box(5.4f + i * 4.4f, 12, 0.8f, 10.8f))]), 1).Part(Teal, Box(12, 12, 9.8f, 8, 1), 2).Part(Red, Heart(12, 12, 5.6f), 3).Dots(White, 9, 9, 10, 9);
        New_("protocol_redundancy").Part(Purple, Shield(8.6f, 10, 8.4f), 3).Part(Blue, Shield(14.6f, 13.4f, 8.8f), 3.4f).Glow(Ice, Shield(14.6f, 13, 4.6f), 3);
        New_("protocol_repair").Part(Steel, Join(Line(8, 16, 17, 7, 2), Cut(Ball(17.6f, 6.4f, 4.8f), Box(20, 4, 3.4f, 1.6f, 0, -45)), Ball(6, 18, 3.4f)), 2.4f).Flat(Ink, Ball(6, 18, 1.2f)).New();
        New_("protocol_crypto").Part(Steel, Arc(12, 9, 5.4f, 1.6f, 180, 360), 2).Part(Steel, Join(Box(6.6f, 10.4f, 1.6f, 2), Box(17.4f, 10.4f, 1.6f, 2)), 2).Part(Gold, Box(12, 16, 8.8f, 6, 1.4f), 3)
            .Flat(Ink, Join(Ball(12, 15, 1.9f), Box(12, 17.8f, 0.8f, 2)));
        New_("protocol_anonymity").Part(Dark, Join(Oval(12, 7.4f, 10.6f, 2.4f), Box(12, 4.4f, 5.6f, 3.4f, 1.6f)), 3).Flat(Purple[3], Box(12, 6.4f, 5.4f, 0.8f))
            .Part(Purple, Join(Oval(7.4f, 14, 5, 3.6f), Oval(16.6f, 14, 5, 3.6f), Box(12, 13.4f, 3, 1.6f)), 3).Flat(White, Join(Oval(7.6f, 14, 2.4f, 1.5f), Oval(16.4f, 14, 2.4f, 1.5f))).Dots(Ink, 8, 13, 8, 14, 15, 13, 15, 14);
        New_("protocol_drain").Part(Red, Drop(9.6f, 10, 9), 4).Dots(Red[5], 6, 11, 6, 12, 7, 10).Part(Bone, Join(Poly(12, 13, 16, 13, 14, 20), Poly(17.4f, 13, 21.4f, 13, 19.4f, 20)), 2);
        New_("protocol_retaliation").Part(Bone, Star(12, 13, 11.4f, 6, 10), 2.4f).Part(Green, Ball(12, 13, 6.4f), 4).Flat(Green[1], Join(Box(12, 13, 0.5f, 5), Box(12, 13, 5, 0.5f))).Dots(Green[5], 9, 9, 10, 9);
        New_("protocol_learning").Part(Blue, Box(12, 13, 10.6f, 8, 1), 2).Part(Paper, Join(Poly(2.6f, 5, 9, 4, 12, 6, 12, 19.4f, 9, 17.6f, 2.6f, 18.4f), Poly(21.4f, 5, 15, 4, 12, 6, 12, 19.4f, 15, 17.6f, 21.4f, 18.4f)), 2)
            .Flat(Paper[1], Join(Box(12, 12.6f, 0.5f, 6.6f), Box(7, 8.4f, 2.6f, 0.5f), Box(7, 11.4f, 2.6f, 0.5f), Box(7, 14.4f, 2.6f, 0.5f), Box(17, 8.4f, 2.6f, 0.5f), Box(17, 11.4f, 2.6f, 0.5f), Box(17, 14.4f, 2.6f, 0.5f)));
        New_("protocol_tigrinho").Part(Gold, Ball(12, 12, 10.4f), 2).Part(Paper, Ball(12, 12, 8.2f), 2).Clover(12, 12, 6.6f, Green);
        New_("protocol_monetize").Crystal(7.4f, 14.6f, 7.4f).Crystal(16, 10.6f, 9);
        New_("protocol_dividends").Part(Green, Join(Box(5, 18.6f, 2, 3), Box(10.6f, 16.4f, 2, 5.2f), Box(16.2f, 13.8f, 2, 7.8f)), 1.8f).Part(Gold, Path(1.1f, 2.6f, 12, 8, 8, 12, 9.6f, 19, 3.6f), 1.4f)
            .Part(Gold, Poly(15.4f, 1.4f, 22, 1.4f, 21.4f, 8), 2);
        New_("protocol_latency").Boot(Red, Gold).Part(Bone, Join(Oval(5, 7, 4.4f, 1.7f), Oval(5.4f, 10, 3.6f, 1.6f), Oval(6, 13, 2.6f, 1.4f)), 1.6f);
        New_("protocol_signal").Glow(Teal, Join(Arc(12, 9, 9.6f, 0.9f, 140, 220), Arc(12, 9, 6, 0.9f, 140, 220), Arc(12, 9, 9.6f, 0.9f, -40, 40), Arc(12, 9, 6, 0.9f, -40, 40)), 1.4f)
            .Part(Steel, Poly(11, 9, 13, 9, 16.6f, 22, 14, 22, 12, 15, 10, 22, 7.4f, 22), 2).Part(Red, Ball(12, 8.6f, 2.7f), 2.6f);
        New_("protocol_random").Part(Red, Box(12, 12, 9.4f, 9.4f, 2.4f, 12), 4).Flat(White, Turned(12, 12, 12, Join(Ball(7.4f, 7.4f, 1.6f), Ball(16.6f, 7.4f, 1.6f), Ball(12, 12, 1.6f), Ball(7.4f, 16.6f, 1.6f), Ball(16.6f, 16.6f, 1.6f))));

        // Items (modules.json).
        New_("module_ram").Part(Gold, Join([.. Enumerable.Range(0, 7).Select(i => Box(3.6f + i * 2.8f, 17.4f, 0.8f, 2.4f))]), 1).Part(Green, Box(12, 11, 11, 5.6f, 0.6f), 2)
            .Part(Dark, Join(Box(5.4f, 11, 1.8f, 3), Box(12, 11, 1.8f, 3), Box(18.6f, 11, 1.8f, 3)), 1.4f).Dots(Steel[5], 4, 9, 11, 9, 17, 9);
        New_("module_battery").Part(Steel, Box(12, 3, 2.6f, 1.8f, 0.4f), 1.6f).Part(Dark, Box(12, 14, 6, 8.6f, 1.2f), 4).Part(Gold, Box(12, 7.4f, 6, 2.6f, 0.8f), 3).Part(Gold, Bolt(12, 15.4f, 4.8f), 2);
        New_("module_cooler").Part(Dark, Box(12, 12, 10.6f, 10.6f, 2), 1.6f).Flat(Ink, Ball(12, 12, 8.8f))
            .Part(Blue, Join([.. Enumerable.Range(0, 5).Select(i => Turned(12, 12, i * 72, Oval(14, 7.2f, 2.6f, 4)))]), 2).Part(Steel, Ball(12, 12, 2.6f), 2.4f).Dots(Steel[4], 3, 3, 20, 3, 3, 20, 20, 20);
        New_("module_lucky").Part(Gold, Box(12, 12, 6.6f, 6.6f), 2.4f).Clover(12, 11.2f, 4.6f, Green).Flat(White, Join(Star(4, 5, 3, 0.8f, 4), Star(20.4f, 18.6f, 3, 0.8f, 4))).Flat(Lit, Star(20, 4, 2.4f, 0.7f, 4));
        New_("module_coffee").Glow(Steel, Join(Path(0.7f, 8, 6.6f, 9.4f, 4.6f, 8, 2.4f), Path(0.7f, 13, 6.6f, 14.4f, 4.6f, 13, 2.4f)), 1).Part(Bone, Arc(17, 14, 3.4f, 1, -90, 90), 1.4f)
            .Part(Bone, Poly(3, 9, 18, 9, 17, 19, 14.6f, 21.6f, 6.4f, 21.6f, 4, 19), 4).Flat(Wood[1], Oval(10.5f, 10, 6.4f, 1.2f)).Flat(Blue[3], Join(Path(0.6f, 8.6f, 14, 6.6f, 16, 8.6f, 18), Path(0.6f, 12.4f, 14, 14.4f, 16, 12.4f, 18)));
        New_("module_cookie").Part(Wood, Cut(Ball(12, 12, 10.4f), Join(Ball(20.6f, 4.4f, 4), Ball(16, 2.4f, 2))), 4).Part(Wood, Cut(Ball(12, 12, 1), Ball(12, 12, 9)), 1)
            .Flat(Wood[0], Join(Ball(7.4f, 8.4f, 1.6f), Ball(13, 9.6f, 1.4f), Ball(8, 15, 1.7f), Ball(14, 16.4f, 1.6f), Ball(18, 12.6f, 1.3f))).Dots(Wood[5], 6, 7, 12, 8, 7, 13, 13, 15);
        New_("module_cable").Part(Dark, Path(1.8f, 2, 21, 4, 14, 9, 12, 12, 8), 2).Part(Bronze, Path(0.8f, 12, 8, 15, 4), 1).Part(Bronze, Path(0.8f, 12.4f, 8.6f, 17, 7), 1).Part(Bronze, Path(0.8f, 12.4f, 9, 15.6f, 10.6f), 1)
            .Part(Gold, Bolt(18.4f, 15.4f, 6), 2).Flat(White, Star(18, 4, 3.4f, 0.8f, 4));
        New_("module_key").Part(Gold, Cut(Ball(7.4f, 8, 5.8f), Ball(7.4f, 8, 2.2f)), 2.4f).Part(Gold, Join(Line(11.4f, 12, 20, 20.6f, 1.4f), Line(16.4f, 17, 19, 14.4f, 1.2f), Line(19.6f, 20, 22, 17.6f, 1.2f)), 1.6f).Dots(White, 4, 5, 5, 4);
        New_("module_frozen").Folder(Blue).Flake(Ice, 12, 14, 6);
        New_("module_junk").Part(Steel, Poly(5, 7.6f, 19, 7.6f, 17.6f, 22, 6.4f, 22), 3.6f).Flat(Steel[1], Join(Box(9.4f, 15, 0.5f, 5), Box(12, 15, 0.5f, 5), Box(14.6f, 15, 0.5f, 5))).Part(Steel, Box(12, 6.6f, 8.6f, 1.5f, 0.6f), 1.6f)
            .Part(Green, Box(8, 3, 2.6f, 2.6f, 0, 20), 1.6f).Part(Fire, Flame(15.4f, 3.6f, 3.2f), 2.6f);
        New_("module_dual").Part(Gold, Join([.. Enumerable.Range(0, 5).SelectMany(i => new[] { Box(12, 4 + i * 4, 11, 0.7f), Box(4 + i * 4, 12, 0.7f, 11) })]), 1).Part(Dark, Box(12, 12, 9, 9, 1), 2)
            .Part(Teal, Box(8.4f, 12, 2.6f, 5, 0.4f), 2).Part(Pink, Box(15.6f, 12, 2.6f, 5, 0.4f), 2);
        New_("module_capture").Part(Steel, Box(2.8f, 12, 1.2f, 10, 0.4f), 1.4f).Part(Green, Box(13, 10.6f, 9.4f, 6.4f, 0.6f), 2).Part(Gold, Box(12, 19, 6, 1.4f), 1.4f).Part(Dark, Ball(14.6f, 10.6f, 4.4f), 2).Part(Red, Ball(14.6f, 10.6f, 2.4f), 2.4f)
            .Dots(White, 13, 9).Dots(Gold[4], 6, 6, 6, 8, 6, 14, 20, 6, 20, 14);
        New_("module_fatal").Part(Steel, Box(12, 12, 11, 9.4f, 1), 1.6f).Flat(Blue[2], Box(12, 5, 9.4f, 1.6f)).Flat(Steel[4], Box(12, 13.6f, 9.4f, 6.4f)).Part(Red, Ball(12, 13.8f, 5.6f), 3)
            .Flat(White, Turned(12, 13.8f, 45, Plus(12, 13.8f, 3.6f, 0.9f)));
        New_("module_restore").Part(Green, Arc(12, 12, 8.4f, 1.7f, -60, 230), 2).Part(Green, Poly(2, 7.4f, 11, 7.4f, 6, 0.8f), 2).Part(Red, Heart(12, 12.4f, 4.6f), 3).Dots(White, 10, 10);
        New_("module_kernel").Part(Green, Ball(12, 12, 10.4f), 3).Glow(Green, Ball(12, 12, 8), 9).Part(Gold, Gear(12, 12, 4.4f, 6, 1.5f), 2).Flat(Ink, Ball(12, 12, 1.8f)).Flat(Lit, Join(Box(12, 3.4f, 0.6f, 1.6f), Box(12, 20.6f, 0.6f, 1.6f), Box(3.4f, 12, 1.6f, 0.6f), Box(20.6f, 12, 1.6f, 0.6f)));
        New_("module_loop").Part(Purple, Arc(6.8f, 12, 4.4f, 1.7f), 2).Part(Teal, Arc(17.2f, 12, 4.4f, 1.7f), 2).Part(Purple, Line(10, 15, 14, 9, 1.6f), 2).Dots(White, 4, 7, 15, 7);
        New_("module_turbo").Part(Steel, Ball(12, 12.6f, 8.8f), 2.4f).Part(Gold, Box(12, 3.6f, 4.4f, 2, 0.8f), 1.6f)
            .Flat(Ink, Ball(12, 12.6f, 6.6f)).Flat(Lit, Join(Box(12, 9.8f, 0.9f, 3.4f), Box(14, 12.6f, 3.4f, 0.9f)))
            .Part(Gold, Line(16.6f, 4.8f, 20.6f, 1.8f, 1.1f), 1.4f).Part(Gold, Join(Line(20.6f, 1.8f, 17.4f, 1.8f, 1.1f), Line(20.6f, 1.8f, 20.6f, 5, 1.1f)), 1.4f);

        New_("module_paste").Part(Blue, Box(9, 9, 6, 7.4f, 1), 2).Part(Paper, Box(14.6f, 14.4f, 6, 7.4f, 1), 2).Flat(Ink, Join(Box(14.6f, 14.4f, 3.4f, 0.7f), Box(14.6f, 14.4f, 0.7f, 3.4f)));

        // Bonuses of the upload tower (statue.json).
        New_("stat_damage").Sword(Steel).Rise();
        New_("stat_attackSpeed").Sword(Gold, 45).Sword(Ice, -45).Rise();
        New_("stat_area").Part(Fire, Arc(12, 12, 9.6f, 1.1f), 1.4f).Part(Fire, Arc(12, 12, 5.4f, 1.1f), 1.4f).Part(Gold, Ball(12, 12, 1.9f), 2).Rise();
        New_("stat_moveSpeed").Boot(Teal, Bone).Rise();
        New_("stat_maxHp").Part(Red, Heart(11.4f, 11.4f, 9.8f), 5).Dots(White, 6, 6, 7, 5, 5, 7).Rise();
        New_("stat_crit").Burst(Gold, 11, 9).Part(Red, Star(12, 12, 6, 3, 4), 3).Rise();
        New_("stat_armor").Part(Steel, Shield(12, 12, 10.6f), 3).Part(Blue, Shield(12, 11.8f, 6.8f), 3).Rise();
        New_("stat_luck").Clover(11.4f, 9.6f, 8.6f, Teal).Rise();
        New_("stat_pickup").Part(Red, Join(Arc(12, 11, 6.8f, 2.6f, 180, 360), Box(5.2f, 13, 2.6f, 3), Box(18.8f, 13, 2.6f, 3)), 2.6f).Part(Bone, Join(Box(5.2f, 18, 2.6f, 2), Box(18.8f, 18, 2.6f, 2)), 2).Rise();

        New_("stat_xp").Part(Teal, Poly(12, 1.6f, 19.6f, 12, 12, 22.4f, 4.4f, 12), 5).Flat(White, Poly(11, 6, 8, 12, 10, 12)).Rise();
        New_("stat_bits").Crystal(11.4f, 11.4f, 10).Rise();
        New_("stat_duration").Part(Wood, Join(Box(12, 3, 7, 1.5f, 0.5f), Box(12, 21, 7, 1.5f, 0.5f)), 1.6f).Part(Ice, Join(Poly(6.4f, 4.6f, 17.6f, 4.6f, 12, 12), Poly(6.4f, 19.4f, 17.6f, 19.4f, 12, 12)), 2).Flat(Gold[4], Join(Poly(8.8f, 8, 15.2f, 8, 12, 12), Poly(8, 19, 16, 19, 12, 15))).Rise();
        New_("stat_difficulty").Skull(Red, Gold[4], 11, 10.6f, 0.95f).Part(Red, Arrow(18.6f, 18.4f, 4.6f), 2);
        New_("stat_count").Part(Purple, Ball(7, 15.6f, 4.8f), 2).Part(Blue, Ball(12, 7.4f, 4.8f), 2).Part(Teal, Ball(17, 15.6f, 4.8f), 2).Rise();

        // Shop (shop.json).
        New_("shop_slot_power").Slot(Fire).Part(Gold, Bolt(11.4f, 11.6f, 6), 2).New();
        New_("shop_slot_protocol").Slot(Teal).Part(Paper, Box(11.4f, 11.6f, 4, 5.4f, 0.6f), 2).Flat(Paper[1], Join(Box(11.4f, 9, 2.4f, 0.5f), Box(11.4f, 11.4f, 2.4f, 0.5f))).New();
        New_("shop_reroll").Part(Blue, Join(Arc(12, 12, 7.6f, 1.6f, 200, 320), Arc(12, 12, 7.6f, 1.6f, 20, 140)), 2).Part(Blue, Poly(14.4f, 9.6f, 22.4f, 11, 21, 3.4f), 2).Part(Blue, Poly(9.6f, 14.4f, 1.6f, 13, 3, 20.6f), 2);
        New_("shop_skip").Part(Gold, Join(Poly(2, 4, 10.6f, 12, 2, 20), Poly(10, 4, 18.6f, 12, 10, 20)), 3).Part(Gold, Box(20.4f, 12, 1.6f, 8, 0.4f), 2);
        New_("shop_ban").Part(Paper, Box(12, 12, 5.4f, 7.4f, 1), 2).Part(Red, Join(Arc(12, 12, 9.2f, 1.7f), Line(6, 6, 18, 18, 1.5f)), 2);
        New_("shop_perm_damage").Dumbbell(Red);
        New_("shop_perm_hp").Part(Pink, Heart(12, 12.4f, 10.4f), 5).Flat(White, Plus(12, 11.4f, 4.6f, 1.5f));
        New_("shop_perm_speed").Part(Ice, Poly(3, 21, 5, 12, 12, 4, 22, 1.6f, 20, 10, 13, 17, 6, 19), 4).Flat(Blue[2], Line(3, 21, 18, 5, 0.5f)).Flat(Blue[1], Join(Line(9, 14.6f, 15, 14.6f, 0.4f), Line(13, 10.4f, 19, 10.4f, 0.4f), Line(8, 15.6f, 7.6f, 10, 0.4f), Line(12.4f, 11, 12.4f, 5, 0.4f)));
        New_("shop_perm_luck").Part(Bronze, Join(Arc(12, 10.4f, 7.2f, 2.4f, 150, 390), Line(5, 14, 6.4f, 20.6f, 1.8f), Line(19, 14, 17.6f, 20.6f, 1.8f)), 2.6f).Dots(Bronze[0], 4, 11, 5, 6, 9, 3, 14, 3, 18, 6, 19, 11, 5, 16, 18, 16);

        // Special attacks (ults.json).
        New_("ult_brasito").Part(Wood, Poly(2, 22, 8.4f, 11, 15.6f, 11, 22, 22), 4).Part(Fire, Join(Poly(8, 11, 16, 11, 14, 15, 12.6f, 13, 11, 18, 10, 13)), 2).Part(Fire, Flame(12, 6.6f, 5.4f), 3).Glow(Gold, Flame(12, 8, 2.8f), 2)
            .Part(Red, Join(Ball(4.4f, 6, 2.2f), Ball(19.6f, 5, 2.4f)), 2).Dots(Gold[4], 3, 4, 20, 3);
        New_("ult_voltik").Part(Purple, Join(Ball(6.6f, 7.4f, 4.4f), Ball(12.4f, 5.6f, 5), Ball(18, 7.6f, 4.2f), Box(12, 9.6f, 8.6f, 2.4f, 2)), 4).Part(Gold, Bolt(12, 16, 6.8f), 2).Part(Gold, Join(Bolt(5, 16.4f, 3.8f), Bolt(19.4f, 16.4f, 3.8f)), 1.6f);
        New_("ult_nevi").Glow(Blue, Ball(12, 12, 10.6f), 9).Flake(Ice, 12, 12, 9.6f);
        New_("ult_glub").Part(Teal, Star(12, 12, 11.6f, 6.4f, 8, -80), 3).Part(Blue, Ball(12, 12, 6.8f), 3).Glow(Ice, Arc(12, 12, 4.8f, 0.8f, 180, 320), 1).Flat(Ink, Ball(12, 12, 3.2f)).Dots(White, 11, 11);
        New_("ult_zunzo").Part(Bone, Mirror(Join(Oval(4.6f, 7, 4, 2), Oval(5.4f, 10.4f, 3.6f, 1.9f), Oval(6.6f, 13.4f, 2.8f, 1.7f))), 2).Part(Gold, Arc(12, 3.4f, 3.2f, 0.8f), 1).Part(Steel, Box(12, 12, 4.4f, 4.4f, 2), 3).Part(Teal, Ball(12, 12, 2.2f), 2)
            .Part(Steel, Mirror(Ball(5, 19, 2.6f)), 2).Flat(Teal[4], Mirror(Ball(5, 19, 1.1f))).Part(Steel, Ball(12, 20.4f, 2.4f), 2).Flat(Teal[4], Ball(12, 20.4f, 1));
        New_("ult_marombyte").Glow(Red, Poly(9.4f, 0, 14.6f, 0, 13.6f, 17, 10.4f, 17), 3).Part(Wood, Box(12, 7, 1.2f, 7), 1.6f)
            .Part(Steel, Poly(10, 8, 14, 8, 21, 11, 22, 17.4f, 16.6f, 18.4f, 12, 20.6f, 7.4f, 18.4f, 2, 17.4f, 3, 11), 3).Flat(Red[4], Path(0.8f, 2.6f, 17, 7.4f, 18, 12, 20, 16.6f, 18, 21.4f, 17))
            .Part(Fire, Join(Poly(3, 23, 5, 19.6f, 7, 23), Poly(17, 23, 19, 19.6f, 21, 23)), 2);
        // The two faces of the coin.
        New_("coin_human").Part(Gold, Ball(12, 12, 10), 2).Flat(Gold[4], Ball(12, 12, 7.4f)).Part(Green, Heart(12, 12.6f, 5.6f), 3);
        New_("coin_machine").Part(Gold, Ball(12, 12, 10), 2).Flat(Gold[1], Ball(12, 12, 7.4f)).Part(Red, Star(12, 12, 6.2f, 4.2f, 8), 2).Flat(Ink, Ball(12, 12, 2)).Flat(Ink, Join(Line(5, 5, 10, 11, 0.6f), Line(8, 4, 19, 17, 0.6f)));
        New_("roll").Part(Teal, Arc(12, 12, 8, 1.7f, -30, 250), 2).Part(Teal, Poly(13.8f, 9.4f, 22.6f, 9.8f, 19.4f, 1.6f), 2).Part(Ice, Ball(11.6f, 12.4f, 3.4f), 3);

        // What the people of each map offer (npcs.json): the person's id and the place of the offer in the list.
        New_("offer_musgo_0").Boot(Green, Wood).Glow(Ice, Join(Line(1, 9, 4.6f, 9, 0.6f), Line(0.6f, 13, 4, 13, 0.6f), Line(1.4f, 17, 4, 17, 0.6f)), 1);
        New_("offer_musgo_1").Part(Paper, Poly(2, 5, 8.6f, 3, 15.4f, 5, 22, 3, 22, 19, 15.4f, 21, 8.6f, 19, 2, 21), 2).Flat(Paper[2], Join(Box(8.8f, 11, 0.5f, 8), Box(15.2f, 13, 0.5f, 8)))
            .Dots(Wood[2], 4, 16, 6, 15, 8, 13, 10, 12, 12, 12).Flat(Red[3], Turned(17.6f, 9.6f, 45, Plus(17.6f, 9.6f, 3, 0.8f)));
        New_("offer_musgo_2").Part(Bronze, Arc(12, 7, 5.4f, 0.8f, 150, 390), 1.2f).Part(Green, Join(Oval(12, 14.6f, 5.6f, 7), Poly(7, 12, 12, 4, 17, 12)), 4).Flat(Green[1], Join(Line(12, 7, 12, 22, 0.5f), Line(12, 13, 8.4f, 10.6f, 0.4f), Line(12, 13, 15.6f, 10.6f, 0.4f), Line(12, 17, 8.6f, 14.6f, 0.4f), Line(12, 17, 15.4f, 14.6f, 0.4f))).Part(Gold, Ball(12, 6, 1.7f), 1.4f);
        New_("offer_brasa_0").Glow(Steel, Join(Path(0.7f, 8.6f, 5.4f, 9.8f, 3.6f, 8.6f, 1.6f), Path(0.7f, 14.6f, 5.4f, 15.8f, 3.6f, 14.6f, 1.6f)), 1).Part(Dark, Join(Box(12, 13.6f, 8.6f, 6, 3.4f), Box(12, 9, 9.8f, 1.6f, 0.8f)), 4)
            .Glow(Fire, Oval(12, 8.8f, 8, 1.2f), 2).Part(Fire, Join(Flame(7, 21, 2.6f), Flame(12, 21, 2.8f), Flame(17, 21, 2.6f)), 2).Dots(Green[4], 9, 8, 14, 8).Dots(Gold[5], 11, 8);
        New_("offer_brasa_1").Part(Wood, Line(2.4f, 21.6f, 21.6f, 2.4f, 0.8f), 1).Part(Red, Box(7.4f, 16.6f, 2.9f, 2.9f, 0.8f, 45), 2).Part(Green, Box(11.4f, 12.6f, 1.5f, 3.2f, 0.6f, 45), 2).Part(Bronze, Box(14.6f, 9.4f, 2.6f, 2.9f, 0.8f, 45), 2)
            .Part(Red, Ball(18.4f, 5.6f, 2.6f), 2).Dots(White, 17, 4).Glow(Fire, Flame(5, 7, 3.6f), 3);
        New_("offer_brasa_2").Glow(Steel, Join(Path(0.7f, 9, 6, 10, 4, 8.8f, 1.6f), Path(0.7f, 14, 6, 15, 4, 13.8f, 1.6f)), 1).Part(Bone, Arc(18.4f, 13.6f, 3.6f, 1.1f, -90, 90), 1.4f).Part(Bone, Poly(4, 8, 19, 8, 17.4f, 21.6f, 5.6f, 21.6f), 4).Flat(Wood[0], Oval(11.5f, 8.8f, 6.8f, 1.5f)).Part(Fire, Flame(11.5f, 15.4f, 3.4f), 2);
        New_("offer_pitia_0").Sword(Pink, 0).Part(Bone, Oval(12, 16.4f, 6.4f, 3.4f), 2).Part(Purple, Ball(12, 16.4f, 2.3f), 2).Flat(Ink, Ball(12, 16.4f, 1)).Dots(White, 11, 15);
        New_("offer_pitia_1").Part(Gold, Poly(5, 22, 7, 17.6f, 17, 17.6f, 19, 22), 2).Part(Purple, Ball(12, 10.6f, 8.8f), 5).Flat(Lit, Star(12.4f, 11, 4.4f, 1.6f, 4)).Dots(White, 7, 6, 8, 5, 7, 7);
        New_("offer_pitia_2").Part(Purple, Arc(12, 12, 10, 1.1f), 1.4f).Part(Pink, Arc(12, 12, 6.6f, 1.1f), 1.4f).Part(Teal, Ball(12, 12, 3.4f), 3).Dots(White, 11, 11);
        New_("offer_ajax_0").Part(Bronze, Ball(12, 12, 10.6f), 2.4f).Glow(Bronze, Ball(12, 12, 7.6f), 5).Part(Red, Star(12, 12, 6.6f, 2.8f, 8), 2).Part(Gold, Ball(12, 12, 2.2f), 2);
        New_("offer_ajax_1").Part(Bronze, Line(2, 22, 13, 11, 1.1f), 1.4f).Part(Blue, Turned(16, 8, 45, Poly(16, -1.4f, 19.4f, 7, 17.4f, 14, 14.6f, 14, 12.6f, 7)), 2.6f).Flat(White, Line(13, 11, 21, 3, 0.6f)).Part(Gold, Box(12, 12, 3, 0.9f, 0.4f, 45), 1.2f);
        New_("offer_ajax_2").Dumbbell(Bronze).Part(Red, Heart(12, 12.4f, 4.8f), 3).Dots(White, 10, 10);
        New_("offer_k7_0").Part(Steel, Gear(8, 9, 5.4f, 7, 1.8f), 3).Flat(Ink, Ball(8, 9, 2)).Part(Bronze, Line(2.6f, 21.6f, 11, 15, 1.2f), 1.6f).Crystal(17, 14.6f, 7.4f);
        New_("offer_k7_1").Part(Dark, Box(12, 13, 7, 9, 1.2f), 2.4f).Part(Steel, Box(12, 3, 3, 1.4f, 0.4f), 1.4f).Flat(Green[3], Box(12, 15.4f, 4.6f, 5)).Part(Gold, Bolt(12, 13, 6.4f), 2).Part(Green, Join(Oval(19.6f, 21.6f, 4, 1.6f), Ball(19.6f, 17.4f, 1.4f)), 1.6f);
        New_("offer_k7_2").Part(Steel, Gear(12, 12, 8.6f, 8, 2.4f), 3).Part(Fire, Ball(12, 12, 4.4f), 2).Flat(Ink, Ball(12, 12, 2.4f)).Flat(Gold[4], Join(Line(17, 2, 15, 7, 0.6f), Line(22, 6, 18, 8.6f, 0.6f), Line(3, 20, 6.4f, 17, 0.6f)));
        New_("offer_nara_0").Part(Fire, Mirror(Flame(6.8f, 20, 3.4f)), 2.4f).Part(Bone, Mirror(Box(6.8f, 10, 3.8f, 7, 3)), 3).Part(Steel, Box(12, 9, 2, 3.4f, 0.4f), 2).Flat(Red[3], Mirror(Box(6.8f, 12, 3.4f, 0.9f)));
        New_("offer_nara_1").Part(Ice, Box(12, 14, 5.6f, 8.6f, 3), 4).Part(Steel, Join(Box(12, 4, 2.2f, 1.8f, 0.4f), Box(15.6f, 3, 2.6f, 0.9f, 0.4f)), 1.6f).Flat(White, Join(Ball(10, 13, 1.7f), Ball(14, 13, 1.7f), Ball(12, 18, 1))).Flat(Ice[1], Join(Ball(10, 13, 0.8f), Ball(14, 13, 0.8f)));
        New_("offer_nara_2").Part(Bone, Ball(12, 12, 10.4f), 4).Part(Blue, Oval(12, 12, 7.6f, 6.4f), 4).Flat(White, Join(Line(12, 6, 10.6f, 11, 0.5f), Line(10.6f, 11, 14, 13, 0.5f), Line(14, 13, 12.4f, 18, 0.5f), Line(10.6f, 11, 5.4f, 12.6f, 0.5f), Line(14, 13, 19, 10.6f, 0.5f))).Part(Red, Box(20.4f, 5, 1.6f, 1.6f, 0.4f), 1.2f);

        // What only the shady seller has (deals.json).
        New_("deal_masterKey").Part(Gold, Join(Arc(7.6f, 7.6f, 4.4f, 1.8f), Line(11, 11, 21, 21, 1.5f), Line(17, 17, 20, 14, 1.3f), Line(20, 20, 23, 17, 1.3f)), 2.4f).Dots(White, 5, 4, 4, 5);
        New_("deal_loadedDie").Part(Red, Box(12, 12, 8.6f, 8.6f, 2.2f, 14), 4).Flat(White, Turned(12, 12, 14, Join(Ball(8, 8, 1.7f), Ball(16, 8, 1.7f), Ball(8, 16, 1.7f), Ball(16, 16, 1.7f)))).Glow(Gold, Ball(12, 12, 2.2f), 2);
        New_("deal_brokenMirror").Part(Gold, Join(Oval(12, 9.4f, 8, 9), Box(12, 20, 1.5f, 3.4f, 0.6f)), 3).Part(Ice, Oval(12, 9.4f, 5.8f, 6.8f), 4).Flat(Ink, Join(Line(9, 3, 12, 9, 0.5f), Line(12, 9, 8, 15, 0.5f), Line(12, 9, 17.6f, 11, 0.5f))).Dots(White, 14, 5, 15, 6);
        New_("deal_ghostSteps").Glow(Fire, Star(8, 16, 7.6f, 3.6f, 9), 4).Part(Ice, Join(Oval(16, 9, 3, 4.4f), Ball(16, 15.6f, 2)), 2.4f).Part(Ice, Join(Oval(8, 6, 2.6f, 3.8f), Ball(8, 12, 1.8f)), 2.4f).Dots(White, 15, 6, 7, 4);
        New_("deal_forbiddenMagnet").Part(Purple, Join(Arc(12, 11, 6.8f, 2.8f, 180, 360), Box(5.2f, 13, 2.8f, 3), Box(18.8f, 13, 2.8f, 3)), 2.6f).Part(Bone, Join(Box(5.2f, 18, 2.8f, 2), Box(18.8f, 18, 2.8f, 2)), 2).Flat(Red[4], Join(Ball(12, 14, 1.6f), Ball(9, 20.4f, 1), Ball(15, 20.4f, 1)));
        New_("deal_bloodPact").Page(Paper).Flat(Paper[1], Join(Box(11, 9, 5, 0.6f), Box(11, 12, 5, 0.6f), Box(9.4f, 15, 3.4f, 0.6f))).Part(Red, Join(Ball(17, 17.6f, 3.8f), Poly(13.8f, 15.8f, 17, 9.8f, 20.2f, 15.8f)), 3).Dots(White, 16, 16);
        New_("deal_closedBox").Part(Wood, Box(12, 15, 9.4f, 6.6f, 0.8f), 3).Part(Wood, Box(12, 7, 10.4f, 2.8f, 0.8f), 2).Part(Purple, Box(12, 13, 1.6f, 8.6f), 1.4f).Flat(Gold[4], Join(Arc(12, 13, 2.6f, 0.9f, 180, 420), Ball(12, 19, 1.1f), Box(12, 15.8f, 0.8f, 1)));
        // Cards that belong to a tower or to the run.
        New_("card_curse").Glow(Purple, Ball(12, 12, 11), 6).Skull(Bone, Purple[4], 12, 11.4f, 1);
        New_("card_heal").Part(Paper, Box(12, 12, 11, 4.4f, 4, -45), 2.6f).Glow(Bronze, Box(12, 12, 3.4f, 4.2f, 0.4f, -45), 3).Dots(Bronze[0], 11, 10, 13, 12, 11, 13, 9, 12, 12, 8).Dots(Red[3], 4, 4, 3, 5, 5, 5, 4, 6, 4, 5);
        New_("card_bits").Crystal(6.4f, 16, 6).Crystal(17.6f, 16, 6).Crystal(12, 9.6f, 8);
        New_("card_mine").Part(Wood, Line(4, 21, 17, 7, 1.4f), 1.6f).Part(Steel, Arc(9.6f, 14.6f, 11, 1.7f, 272, 358), 2).Part(Gold, Poly(15, 21.6f, 17, 16.6f, 20.4f, 16, 22.6f, 19, 21.6f, 21.6f), 2);
        New_("card_zip").Folder(Gold).Flat(Ink, Box(12, 13, 1.6f, 9)).Dots(Steel[4], 11, 5, 12, 6, 11, 7, 12, 8, 11, 9, 12, 10, 11, 11, 12, 12).Part(Steel, Box(12, 15.4f, 1.9f, 2.7f, 0.8f), 1.6f).Flat(Ink, Box(12, 16.4f, 0.7f, 0.9f));
        New_("card_boss").Part(Bone, Mirror(Poly(5.4f, 9, 0.8f, 6, 1.4f, 0.8f, 5, 4, 9, 5)), 2).Skull(Red, Gold[4], 12, 11.6f, 0.95f);
        New_("card_leave").Part(Steel, Turned(12, 12, 45, Plus(12, 12, 10, 2.6f)), 2.6f);
        New_("card_win").Part(Wood, Box(9, 12, 7.4f, 10.6f, 0.6f), 2).Flat(Lit, Box(9, 12.6f, 5, 8.8f)).Part(Green, Arrow(15, 12.6f, 6.4f, 90), 2.4f);
        New_("card_stay").Part(Fire, Join(Flame(12, 10.6f, 10.4f), Box(12, 18, 7, 4, 3)), 4).Skull(Bone, Red[3], 12, 13.6f, 0.68f);
        New_("card_pirate").Part(Wood, Box(3.4f, 12, 1.2f, 11, 0.4f), 1.4f).Part(Dark, Poly(5, 2.4f, 13, 4, 22.4f, 2.4f, 20.6f, 9.4f, 22.4f, 17, 13, 18.4f, 5, 17), 3).Skull(Bone, Red[4], 13.4f, 8.6f, 0.62f);
        New_("card_quarantine").Part(Gold, Poly(12, 1.6f, 23, 21.6f, 1, 21.6f), 2.4f).Flat(Ink, Join(Ball(12, 11.6f, 2.8f), Ball(8.6f, 17.4f, 2.8f), Ball(15.4f, 17.4f, 2.8f))).Flat(Gold[3], Join(Ball(12, 11, 1.5f), Ball(8, 17.8f, 1.5f), Ball(16, 17.8f, 1.5f), Ball(12, 15.4f, 1.3f)));

        // Maps, difficulties and objectives.
        New_("map_cabos").Part(Blue, Ball(12, 12, 11), 9).Flat(Gold[4], Ball(16, 7.6f, 2.8f)).Flat(White, Join(Oval(7.4f, 6.4f, 3, 1.1f), Oval(9, 5.6f, 1.8f, 1.2f))).Glow(Teal, Both(Ball(12, 12, 11), Poly(0, 17, 7, 9, 12, 14, 17, 11, 24, 17, 24, 24, 0, 24)), 6)
            .Glow(Green, Both(Ball(12, 12, 11), Oval(9, 21, 14, 6)), 5).Part(Steel, Poly(14, 19, 14.6f, 11.6f, 17, 11, 18, 19), 2).Flat(Aqua, Box(16, 14.6f, 0.6f, 1.6f));
        New_("map_deserto").Part(Purple, Ball(12, 12, 11), 9).Glow(Pink, Ball(12, 11.4f, 5.4f), 6).Part(Bone, Join(Box(12, 18.6f, 8.6f, 1.2f), Box(6.4f, 13.6f, 1.2f, 3.6f), Box(10.2f, 13.6f, 1.2f, 3.6f), Box(13.8f, 13.6f, 1.2f, 3.6f), Box(17.6f, 13.6f, 1.2f, 3.6f)), 1.4f)
            .Part(Bone, Poly(3.4f, 9.6f, 12, 4.4f, 20.6f, 9.6f), 2).Flat(Pink[3], Box(12, 9.4f, 7, 0.5f)).Flat(Teal[4], Box(12, 19, 7.6f, 0.5f));
        New_("map_nucleo").Part(Night, Ball(12, 12, 11), 9).Dots(White, 5, 7, 8, 4, 18, 6, 19, 15, 6, 17, 15, 20, 10, 3).Part(Bronze, Ball(12, 12, 5.6f), 5).Flat(Bronze[1], Join(Ball(10, 11, 1.2f), Ball(14, 14, 1.4f)))
            .Part(Ice, Turned(12, 12, -24, Cut(Oval(12, 12.4f, 10, 3), Join(Oval(12, 12, 7.6f, 1.6f), Both(Ball(12, 12, 5.6f), Box(12, 8, 8, 4.4f))))), 1.4f);
        New_("difficulty_d1").Part(Green, Shield(12, 12, 10.6f), 3).Flat(White, Path(1.3f, 7.4f, 12, 10.8f, 15.4f, 16.8f, 8));
        New_("difficulty_d2").Sword(Fire, 45).Sword(Steel, -45);
        New_("difficulty_d3").Part(Fire, Join(Flame(5.4f, 9, 6), Flame(12, 7, 6.6f), Flame(18.6f, 9, 6)), 3).Skull(Bone, Red[3], 12, 13, 0.92f);
        New_("objective_charge").Part(Steel, Poly(6, 22, 7.4f, 5, 12, 1.6f, 16.6f, 5, 18, 22), 3).Part(Gold, Bolt(12, 12, 6.6f), 2).Glow(Teal, Join(Arc(12, 10, 10, 0.7f, -40, 20), Arc(12, 10, 10, 0.7f, 160, 220)), 1);
        New_("objective_collect").Part(Bronze, Mirror(Arc(7, 8.6f, 3.4f, 0.9f)), 1.4f).Part(Bronze, Join(Oval(12, 13, 6.4f, 7), Box(12, 4.6f, 2.4f, 3), Box(12, 2.6f, 3.8f, 1.2f, 0.5f), Box(12, 20.8f, 3.6f, 1.4f, 0.4f)), 4)
            .Flat(Teal[3], Join(Box(12, 10.4f, 5.8f, 0.6f), Box(12, 15.4f, 5.8f, 0.6f))).Flat(Lit, Star(12, 13, 2, 0.9f, 4));
        New_("objective_hunt").Part(Dark, Mirror(Poly(7, 7, 1.6f, 1.6f, 9, 4)), 2).Part(Purple, Poly(5, 6, 12, 3, 19, 6, 19, 14, 12, 21.6f, 5, 14), 4).Flat(Red[4], Mirror(Poly(6.6f, 10, 11, 12, 10.4f, 13.6f, 7, 12.8f))).Glow(Red, Arc(12, 12, 10.4f, 0.8f, 20, 70), 1).Glow(Red, Arc(12, 12, 10.4f, 0.8f, 110, 160), 1);

        // Missions (missions.json).
        New_("mission_kills500").Part(Steel, Arc(12, 9, 7, 0.8f, 180, 360), 1).Part(Blue, Poly(3.6f, 9, 20.4f, 9, 18, 22, 6, 22), 4).Flat(Ice[3], Oval(12, 9.6f, 7.4f, 1.6f)).Part(Ice, Join(Ball(8.6f, 8, 2.4f), Ball(13, 7, 2.8f), Ball(16.6f, 8.6f, 1.8f)), 2);
        New_("mission_kills1500").Part(Wood, Line(21, 2.6f, 11, 12.6f, 1.2f), 1.4f).Part(Gold, Poly(7.4f, 10.6f, 13, 16, 9.4f, 22.4f, 5, 21, 1.6f, 16.4f), 3).Flat(Gold[1], Join(Line(8, 14, 4.4f, 18, 0.4f), Line(10, 16, 7, 20.6f, 0.4f))).Part(Red, Line(8, 10.6f, 13.2f, 15.8f, 1.2f), 1.4f);
        New_("mission_kills5000").Part(Teal, Shield(12, 12, 10.8f), 3).Part(Green, Join(Oval(12, 13, 3.4f, 4.4f), Ball(12, 8, 2.2f)), 2).Flat(Ink, Join(Line(8.6f, 11, 6.6f, 9.6f, 0.5f), Line(8.4f, 13.4f, 6, 13.4f, 0.5f), Line(15.4f, 11, 17.4f, 9.6f, 0.5f), Line(15.6f, 13.4f, 18, 13.4f, 0.5f), Box(12, 13, 0.5f, 4)))
            .Flat(Red[3], Line(5.4f, 5.4f, 18.4f, 18.4f, 1.1f));
        New_("mission_level25").Part(Gold, Star(12, 11.6f, 11.6f, 5.6f, 5), 4).Flat(Gold[0], Join(Poly(8.2f, 13, 12, 9, 15.8f, 13, 15.8f, 15, 12, 11.4f, 8.2f, 15)));
        New_("mission_win1").Trophy(Bronze);
        New_("mission_win2").Trophy(Steel).Flat(Red[3], Star(12, 7.4f, 3.4f, 1.6f, 5));
        New_("mission_win3").Trophy(Gold).Skull(Bone, Red[3], 12, 6.6f, 0.42f);
        foreach (string id in new[] { "brasito", "voltik", "nevi", "marombyte" }) New_("mission_win_" + id).Portrait(bodies, id + "_0").Trophy(Gold, 18.6f, 18, 0.52f);
        New_("mission_map2").Over(icons["map_deserto"].Canvas).Trophy(Gold, 18.6f, 18, 0.52f);
        New_("mission_map3").Over(icons["map_nucleo"].Canvas).Trophy(Gold, 18.6f, 18, 0.52f);

        // For content that has no icon of its own yet.
        New_("unknown").Part(Steel, Box(12, 12, 10, 10, 2), 2).Part(Gold, Join(Arc(12, 8.6f, 3.4f, 1.2f, 180, 420), Box(12, 13.4f, 1.2f, 1.6f), Ball(12, 18, 1.4f)), 2);
    }
}
