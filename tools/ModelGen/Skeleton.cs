namespace ModelGen;

// The wandering skeleton and its armour. The game hides the bones a skeleton lost and draws over the rest the pieces it wears,
// so every body is made of these same meshes.
internal static partial class Models
{
    /// <summary>The bones the clips move, in the same places for the body and for the armour.</summary>
    private static (Part Body, Part Head, Part[] Arms, Part[] Legs) Bones(Rig rig) =>
        (rig.Bone("body", "root", 0, 7.6f, 0), rig.Bone("head", "body", 0, 9, 0.6f),
            [rig.Bone("armL", "body", -4, 7.2f, 0), rig.Bone("armR", "body", 4, 7.2f, 0)], [rig.Bone("legL", "body", -1.9f, -0.4f, 0), rig.Bone("legR", "body", 1.9f, -0.4f, 0)]);

    private static Rig Skeleton(Sheet s, Rig rig)
    {
        const string bone = "skin:bone";
        (Part body, Part head, Part[] arms, Part[] legs) = Bones(rig);
        body.Box(bone, 5.6f, 2.2f, 3.2f, 0, 0.4f, 0, 0.4f).Box(bone, 1.7f, 8, 1.7f, 0, 4.6f, -0.7f).Box("skin:night", 5.2f, 4.2f, 3.1f, 0, 5.6f, 0.2f);
        for (int i = 0; i < 3; i++) body.Box(bone, 6.6f - i * 0.8f, 1, 4 - i * 0.4f, 0, 7.2f - i * 1.7f, 0.2f);
        body.Box(bone, 8.4f, 1.2f, 1.8f, 0, 7.9f, -0.2f);
        head.Box(bone, 7, 5.8f, 6.8f, 0, 3.6f, 0, 0.75f, seg: 3).Box(bone, 4.6f, 1.8f, 4.4f, 0, 0.6f, 0.8f, 0.2f).Box("skin:night", 3.4f, 0.7f, 0.8f, 0, 1.2f, 2.9f).Box("skin:night", 0.9f, 1.1f, 0.8f, 0, 2.5f, 3.2f);
        head.Eyes("glow:rose", 1.7f, 3.9f, 3, 1.4f);
        foreach (Part arm in arms) arm.Box(bone, 1.4f, 4.2f, 1.4f, 0, -1.8f, 0).Box(bone, 1.8f, 1.4f, 1.8f, 0, -4, 0).Box(bone, 1.2f, 3.6f, 1.2f, 0, -5.9f, 0.2f).Box(bone, 1.8f, 1.7f, 2.2f, 0, -8, 0.3f, 0.3f);
        foreach (Part leg in legs) leg.Box(bone, 1.6f, 3.8f, 1.6f, 0, -1.6f, 0).Box(bone, 2, 1.5f, 2, 0, -3.6f, 0.2f).Box(bone, 1.4f, 3, 1.4f, 0, -5.2f, 0).Box(bone, 2, 1.1f, 3.6f, 0, -6.7f, 0.8f, 0.2f);
        // What trails behind one that has no legs.
        rig.Bone("stump", "body", 0, -0.6f, 0).Box(bone, 1.6f, 1.3f, 1.6f, 0, -0.8f, 0, 0.2f).Box(bone, 1.4f, 1.3f, 1.4f, 0, -2.5f, 0, 0.2f).Box(bone, 1.1f, 1.3f, 1.1f, 0, -4.1f, 0, 0.2f);
        return rig.Clip("move", "sk_walk").Clip("hop", "sk_hop").Clip("crawl", "sk_crawl");
    }

    /// <summary>Level 1 is worn bronze, 2 closed iron, 3 gold with horns: each has a shape of its own, not only a colour.</summary>
    public static Rig Armor(Sheet s, int level)
    {
        var rig = new Rig(s, light: true);
        rig.Bone("root", null, 0, 0, 0);
        Bones(rig);
        (string plate, string trim) = level switch { 1 => ("skin:bronze", "rope:ruin"), 2 => ("skin:steel", "skin:hull"), _ => ("skin:gold", "skin:blood") };
        Part helmet = rig.Bone("helmet", "head", 0, 0, 0).Box(plate, 8, 3.4f, 7.8f, 0, 6, -0.2f, 0.6f, 0.86f).Box(trim, 8.4f, 1, 8.2f, 0, 4.9f, -0.1f, 0.4f);
        if (level == 2)
        {
            helmet.Box(plate, 0.9f, 4.4f, 1, 0, 3.6f, 3.8f).Box(trim, 1.2f, 1.6f, 6.6f, 0, 8, -0.4f, 0.3f).Box(plate, 7.8f, 4.4f, 3, 0, 3, -2.6f, 0.4f);
            foreach (int side in Sides) helmet.Box(plate, 1, 4.2f, 4, side * 3.7f, 2.6f, 1.2f, 0.2f);
        }
        if (level == 3)
        {
            helmet.Box(plate, 0.9f, 4.4f, 1, 0, 3.6f, 3.8f).Box(plate, 8, 4.6f, 3, 0, 2.8f, -2.6f, 0.4f);
            foreach (int side in Sides) helmet.Box(plate, 1, 4.6f, 4.4f, side * 3.8f, 2.4f, 1.2f, 0.2f).Spike("skin:snow", 2, 5.4f, side * 3.4f, 6, 0, 0, -side * 58, taper: 0.5f).Spike("skin:snow", 1.4f, 3.6f, side * 7.6f, 8.6f, 0, 0, -side * 4);
            for (int i = 0; i < 4; i++) helmet.Box(trim, 1.4f, 4.4f - i * 0.5f, 2.2f, 0, 9 - i * 0.9f, 1.6f - i * 1.9f, 0.3f, rx: -i * 22);
        }
        Part vest = rig.Bone("vest", "body", 0, 0, 0).Box(plate, 7.8f, 6, 5.4f, 0, 5.6f, 0.2f, 0.35f, 1.12f).Box(trim, 7.2f, 1.2f, 5.2f, 0, 2.6f, 0.1f, 0.3f);
        if (level == 1) vest.Box(trim, 1.4f, 7.4f, 5.8f, 0, 5.6f, 0.2f, rz: 34);
        if (level > 1) foreach (int side in Sides) vest.Box(level == 2 ? trim : plate, 3.8f, 2.6f, 4.6f, side * 4.6f, 8, 0, 0.6f, rz: -side * 16);
        if (level == 3)
        {
            vest.Box("glow:rose", 2, 2, 1, 0, 6, 3, rz: 45);
            foreach (int side in Sides) vest.Spike(trim, 1.8f, 3.6f, side * 5, 8.8f, 0, 0, -side * 30);
        }
        foreach (int side in Sides)
        {
            string end = side < 0 ? "L" : "R";
            Part pants = rig.Bone("pants" + end, "leg" + end, 0, 0, 0).Box(plate, 3, 4, 3.4f, 0, -1.4f, 0, 0.3f, 1.14f);
            if (level > 1) pants.Box(trim, 2.4f, 2, 1.4f, 0, -3.5f, 1.5f, 0.4f);
            Part boots = rig.Bone("boots" + end, "leg" + end, 0, 0, 0).Box(plate, 2.8f, 3.2f, 3, 0, -5.4f, 0, 0.3f, 1.12f).Box(plate, 3, 1.7f, 4.8f, 0, -6.6f, 0.9f, 0.35f);
            if (level > 1) boots.Box(trim, 3.3f, 0.9f, 3.5f, 0, -4.1f, 0, 0.3f);
            if (level == 3) boots.Spike(trim, 1.5f, 2.8f, 0, -6.4f, 3, 72);
        }
        return rig.Clip("move", "sk_walk").Clip("hop", "sk_hop").Clip("crawl", "sk_crawl");
    }
}
