namespace ModelGen;

/// <summary>
/// What the heroes wear and who walks beside them (content/cosmetics.json; docs/CONTENT_GUIDE.md says how to add one).
/// A hat, or a weapon of another metal, is a body with the same bones as its hero and only its own shapes: the game draws both with the same pose,
/// and leaves out of the hero the bones in <see cref="Rig.Hides"/>.
/// </summary>
internal static partial class Models
{
    public static readonly string[] Heroes = ["brasito", "voltik", "nevi", "glub", "zunzo", "marombyte"];
    public const int Forms = 5;

    /// <summary>The colours of each alternative: the ramp of the hero and the one that takes its place, in every form.</summary>
    private static readonly (string Id, int Kind, Dictionary<string, string> Dye)[] Colours =
    [
        ("brasito_blue", 0, new() { ["plum"] = "cobalt", ["fire"] = "cyan", ["gold"] = "ice", ["rose"] = "water" }),
        ("voltik_pink", 1, new() { ["teal"] = "neon", ["gold"] = "blossom", ["steel"] = "royal", ["plum"] = "rose", ["fire"] = "cyan" }),
        ("nevi_lilac", 2, new() { ["snow"] = "lilac", ["ice"] = "royal", ["steel"] = "plum", ["fire"] = "neon" }),
        ("glub_orange", 3, new() { ["moss"] = "coral", ["teal"] = "water", ["gold"] = "bone", ["rose"] = "amber", ["ruin"] = "royal" }),
        ("zunzo_gold", 4, new() { ["steel"] = "gold", ["rose"] = "night", ["gold"] = "hull", ["snow"] = "amber", ["plum"] = "bronze", ["ice"] = "bronze" }),
        ("marombyte_red", 5, new() { ["peach"] = "oni", ["blood"] = "night", ["ember"] = "amber", ["night"] = "ink", ["steel"] = "carbon" }),
    ];

    private static readonly string[] Hats = ["brasito_leather", "voltik_headphones", "nevi_beanie", "glub_straw", "zunzo_cap", "marombyte_bandana"];
    private static readonly string[] Pets = ["lizard", "firefly", "penguin", "frog", "owl", "bull"];

    /// <summary>Everything of content/cosmetics.json that has a body.</summary>
    public static void Cosmetics(Sheet s, IDictionary<string, Rig> models)
    {
        foreach ((string id, int kind, Dictionary<string, string> dye) in Colours)
            for (int form = 0; form < Forms; form++) models[$"{id}_{form}"] = Painted(id, dye, () => Monster(s, kind, form));
        for (int kind = 0; kind < Heroes.Length; kind++)
        {
            models["hat_" + Hats[kind]] = Hat(s, kind);
            for (int form = 0; form < Forms; form++) models[$"{Hats[kind]}_{form}"] = Wearing(s, kind, form);
            models["pet_" + Pets[kind]] = Pet(s, kind);
        }
        for (int kind = 0; kind < Looks.Length; kind++) models[Looks[kind]] = Look(s, kind);
        // The effects that are a thing: a fish, a paper plane, lilac ice and an axe of gold.
        models["fx_glub_fish"] = Fish(s);
        models["fx_zunzo_paper"] = PaperPlane(s);
        models["fx_nevi_lilacice"] = Painted("nevi_lilacice", new() { ["ice"] = "royal", ["snow"] = "lilac", ["teal"] = "royal", ["cyan"] = "royal" }, () => Item(s, "orb"));
        Dictionary<string, string> gold = new() { ["hull"] = "gold", ["carbon"] = "bronze", ["steel"] = "bronze", ["ember"] = "fire", ["granite"] = "gold", ["snow"] = "amber" };
        for (int form = 0; form < Forms; form++) models[$"marombyte_gold_{form}"] = Painted("marombyte_gold", gold, () => Only(Monster(s, 5, form), "axe", "blade"));
        models["marombyte_gold_look"] = Painted("marombyte_gold", gold, () => Only(Look(s, 5), "axe", "blade"));
    }

    private static Rig Painted(string tag, Dictionary<string, string> dye, Func<Rig> body)
    {
        (Ramps.Dye, Ramps.Tag) = (dye, tag);
        try { return body(); }
        finally { (Ramps.Dye, Ramps.Tag) = (null, "young"); }
    }

    /// <summary>The same bones with the shapes of these alone, which the hero then goes without.</summary>
    private static Rig Only(Rig rig, params string[] bones)
    {
        foreach (Part p in rig.Parts) if (!bones.Contains(p.Name)) p.Shapes.Clear();
        rig.Hides = bones;
        return rig;
    }

    /// <summary>A hat alone, for its icon and its picture.</summary>
    private static Rig Hat(Sheet s, int kind)
    {
        var rig = new Rig(s, 1);
        HatShapes(rig.Bone("root", null, 0, 0, 0), kind);
        return rig;
    }

    /// <summary>The hat on the head of a form: the same bones, and nothing else to draw.</summary>
    private static Rig Wearing(Sheet s, int kind, int form)
    {
        Rig rig = kind == 4 ? Only(Monster(s, kind, form), "halo") : Only(Monster(s, kind, form));
        if (kind is 0 or 3) rig.Hides = ["crest"]; // what would come through: the flames of one, the dish of water of the other
        if (kind == 4) foreach (Shape ring in rig.Parts.Single(p => p.Name == "halo").Shapes) ring.At[1] += 3.6f; // it floats over the cap
        Part hat = rig.Bone("hat", "head", 0, 0, 0);
        float size = kind == 5 ? form switch { 0 => 0.805f, 1 or 2 => 0.945f, 3 => 1.108f, _ => 1.145f } : (form == 0 ? 1 : form < 3 ? 1.16f : 1.32f) * (kind == 4 ? 0.8f : kind == 3 ? 0.68f : 0.66f);
        (hat.Scale, hat.Fine) = (size, false);
        HatShapes(hat, kind);
        return rig;
    }

    /// <summary>A goldfish that flies in circles, for the boomerang.</summary>
    private static Rig Fish(Sheet s)
    {
        var rig = new Rig(s, 1);
        Part root = rig.Bone("root", null, 0, 0, 0).Box("skin:fire", 5, 6.4f, 14, 0, 0, 1, 0.8f).Box("skin:amber", 5.2f, 3, 11, 0, -1.4f, 1.6f, 0.8f).Spike("skin:gold", 1.2f, 5, 0, 2, 1, -30, depth: 6);
        foreach (int side in Sides) root.Box("skin:snow", 1, 2.6f, 2.6f, side * 2.3f, 0.9f, 5.2f, 0.8f).Box("skin:night", 1, 1.4f, 1.4f, side * 2.6f, 0.9f, 5.6f, 0.6f).Spike("skin:gold", 3, 5, side * 2, -0.6f, 2, -30, -side * 96, taper: 1.3f, depth: 0.9f);
        foreach (int side in Sides) root.Spike("skin:gold", 1.2f, 8, 0, 0, -4.6f, -90 + side * 34, taper: 1.5f, depth: 4);
        return rig.Clip("move", "spinfast");
    }

    /// <summary>A folded sheet of paper, for the drones.</summary>
    private static Rig PaperPlane(Sheet s)
    {
        var rig = new Rig(s, 1);
        Part root = rig.Bone("root", null, 0, 0, 0);
        foreach (int side in Sides)
            root.Spike("skin:snow", 7.4f, 13, side * 2.7f, 0.9f, -5.6f, 90, ry: -side * 11, taper: 0.04f, depth: 0.6f).Spike("skin:hull", 1, 12, side * 0.3f, -0.6f, -5, 90, taper: 0.1f, depth: 2.6f);
        root.Box("skin:rose", 1.1f, 0.8f, 3, 0, 1.3f, -3);
        return rig.Clip("move", "adriftplane");
    }

    private static void HatShapes(Part hat, int kind)
    {
        switch (kind)
        {
            case 0: // leather hat of the backlands: a round crown, a short brim turned up, a star
                hat.Box("skin:bark", 16.5f, 1.3f, 15.5f, 0, 7.5f, -0.4f, 0.9f).Box("skin:rust", 10.6f, 6.4f, 10, 0, 9.6f, -0.6f, 0.75f, 0.9f).Box("skin:gold", 10.9f, 1.3f, 10.3f, 0, 8.5f, -0.6f, 0.75f);
                foreach (int side in Sides) hat.Box("skin:bark", 1.4f, 3, 11, side * 7.6f, 8.5f, -0.4f, 0.6f, rz: -side * 18);
                hat.Box("glow:gold", 2.4f, 2.4f, 0.9f, 0, 10.6f, 4.4f, rx: -12).Box("glow:gold", 2.4f, 2.4f, 0.9f, 0, 10.6f, 4.5f, rx: -12, rz: 45);
                break;
            case 1: // headphones
                for (int i = 0; i < 7; i++)
                {
                    float a = (i - 3) * 27, k = MathF.PI / 180;
                    hat.Box("plate:carbon", 4, 1.5f, 2.8f, MathF.Sin(a * k) * 6.4f, 3.6f + MathF.Cos(a * k) * 5.6f, 1.8f, 0.4f, rz: -a);
                }
                foreach (int side in Sides) hat.Box("plate:carbon", 2.6f, 6.6f, 6.6f, side * 6, 3.4f, 1.4f, 0.6f).Box("glow:neon", 1.4f, 4.6f, 4.6f, side * 7.1f, 3.4f, 1.4f, 0.9f).Box("plate:hull", 1.2f, 2.2f, 2.2f, side * 7.6f, 3.4f, 1.4f, 0.9f);
                break;
            case 2: // woollen hat behind the horn
                hat.Box("cloth:royal", 11.6f, 7.6f, 10.6f, 0, 8, -1.2f, 0.85f, 0.85f).Box("fur:snow", 12, 2.8f, 11, 0, 6.4f, -1, 0.6f).Ball("fur:snow", 4.4f, 0, 12.6f, -1.6f).Box("skin:snow", 11.4f, 1.1f, 10.2f, 0, 9.2f, -1.2f, 0.8f);
                break;
            case 3: // straw hat: a wide cone
                hat.Box("skin:amber", 20, 1.3f, 19, 0, 6.6f, -0.2f, 0.95f).Box("skin:gold", 16, 2.8f, 15.2f, 0, 7.8f, -0.2f, 0.6f, 0.62f).Box("skin:gold", 10.4f, 3, 10, 0, 9.8f, -0.2f, 0.6f, 0.5f).Ball("skin:amber", 2.8f, 0, 11.5f, -0.2f)
                    .Box("cloth:blood", 13.2f, 1.1f, 12.6f, 0, 8.5f, -0.2f, 0.7f);
                break;
            case 4: // pilot's cap
                hat.Box("cloth:night", 9.2f, 2.8f, 8.6f, 0, 7, -0.6f, 0.35f).Box("cloth:night", 11.4f, 2.4f, 10.8f, 0, 8.9f, -0.8f, 0.6f, rx: -5).Box("skin:gold", 9.5f, 0.9f, 8.9f, 0, 6.3f, -0.6f, 0.4f).Box("plate:carbon", 7.8f, 0.8f, 4, 0, 5.9f, 4.6f, 0.6f, rx: 16)
                    .Box("glow:gold", 1.7f, 1.7f, 0.9f, 0, 7.5f, 3.9f, rz: 45).Box("skin:gold", 5.6f, 0.9f, 0.8f, 0, 7.5f, 3.8f, 0.3f);
                break;
            default: // bandana tied behind
                hat.Box("cloth:blood", 5.7f, 2.7f, 5.5f, 0, 5.5f, 0, 0.5f, 0.9f).Box("cloth:blood", 5.9f, 1.3f, 5.7f, 0, 4.5f, 0, 0.25f).Ball("cloth:blood", 1.8f, 0, 4.5f, -3.1f)
                    .Box("cloth:blood", 1.5f, 4.4f, 0.6f, -0.9f, 2.5f, -3.7f, 0.2f, rz: -14, rx: 12).Box("cloth:blood", 1.5f, 3.6f, 0.6f, 1, 2.8f, -3.8f, 0.2f, rz: 18, rx: 16);
                foreach (float x in new[] { -1.9f, 0, 1.9f }) hat.Box("skin:snow", 0.8f, 0.8f, 0.5f, x, 5.6f, 2.6f, rz: 45);
                break;
        }
    }

    /// <summary>A companion, in the order of <see cref="Pets"/>. About 9 units tall, a third of a hero, always on legs or wings of its own.</summary>
    private static Rig Pet(Sheet s, int kind)
    {
        var rig = new Rig(s, 1);
        rig.Bone("root", null, 0, 0, 0);
        switch (kind)
        {
            case 0: // ember lizard: long and low
            {
                rig.Bone("body", "root", 0, 2.6f, 0).Box("scale:fire", 4, 3, 8, 0, 0.6f, 0, 0.7f).Box("skin:gold", 3.2f, 1.6f, 7, 0, -0.4f, 0.2f, 0.7f).Spike("glow:ember", 1.2f, 2.4f, 0, 1.8f, 2, -30, depth: 1.6f).Spike("glow:ember", 1.2f, 2.6f, 0, 1.8f, 0, -30, depth: 1.6f).Spike("glow:ember", 1.2f, 2.2f, 0, 1.6f, -2, -30, depth: 1.6f);
                rig.Bone("head", "body", 0, 1.4f, 3.6f).Box("scale:fire", 5, 3.8f, 5.4f, 0, 0.8f, 1.8f, 0.6f).Box("skin:gold", 4.2f, 1, 4.6f, 0, -0.9f, 2, 0.5f).Ball("skin:rust", 2, -1.9f, 2.4f, 2.4f).Ball("skin:rust", 2, 1.9f, 2.4f, 2.4f).Eyes("glow:gold", 2, 2.4f, 3, 0.8f);
                Legs4("skin:rust", 1.9f, 2.5f, 2.6f);
                rig.Bone("tail", "body", 0, 0.8f, -3.6f).Box("scale:fire", 2.4f, 2.2f, 5, 0, 0, -2, 0.6f);
                rig.Bone("tail2", "tail", 0, 0, -4).Box("scale:rust", 1.7f, 1.7f, 4, 0, 0.5f, -1.4f, 0.6f, rx: 20).Spike("glow:fire", 3, 4.4f, 0, 1, -3, -30, round: 0.4f, depth: 2).Spike("glow:gold", 1.5f, 2.8f, 0, 1.2f, -3, -26, depth: 2.3f);
                return rig.Clip("idle", "pet_rest").Clip("walk", "trot").Clip("dash", "gallop").Clip("win", "pet_cheer").Clip("nap", "pet_nap").Clip("sniff", "pet_sniff").Clip("sad", "pet_sad").Clip("always", "");
            }
            case 1: // neon firefly
            {
                rig.Bone("body", "root", 0, 7, 0).Box("plate:night", 3.6f, 3.6f, 4, 0, 0.6f, 0.6f, 0.8f).Box("glow:neon", 4.6f, 4.6f, 5.4f, 0, -0.6f, -3.2f, 0.95f, rx: 22).Box("plate:night", 4.8f, 1, 1.1f, 0, 0, -2.2f, 0.5f);
                Part head = rig.Bone("head", "body", 0, 1.4f, 2.4f).Ball("skin:royal", 4.4f, 0, 0.6f, 0.8f).Eyes("glow:cyan", 1.3f, 0.9f, 2.5f, 1.3f);
                foreach (int side in Sides) head.Spike("skin:night", 0.7f, 3.6f, side * 1, 2.4f, 0.8f, 24, -side * 26).Ball("glow:neon", 1.2f, side * 2.5f, 5.3f, 2.3f);
                foreach (int side in Sides) rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * 1.2f, 2.2f, 0).Spike("crystal:cyan", 3.2f, 7, 0, 0, 0, -30, -side * 62, taper: 1.3f, round: 0.5f, depth: 0.5f);
                foreach (int side in Sides) rig.Bone(side < 0 ? "legL" : "legR", "body", side * 1.2f, -1, 0.8f).Box("skin:night", 0.7f, 2.2f, 0.7f, 0, -1, 0);
                return rig.Clip("idle", "hover").Clip("walk", "fly").Clip("win", "pet_loop").Clip("nap", "pet_nap").Clip("sniff", "pet_sniff").Clip("sad", "pet_sad").Clip("always", "flutter");
            }
            case 2: // penguin in a scarf
            {
                rig.Bone("body", "root", 0, 1.6f, 0).Box("skin:night", 6, 6.6f, 5.4f, 0, 2.8f, 0, 0.8f, 0.85f).Box("skin:snow", 4.6f, 5.4f, 2, 0, 2.4f, 2.1f, 0.8f).Spike("skin:night", 2.4f, 2.4f, 0, 0.6f, -2.2f, -110, depth: 1).Box("cloth:rose", 5.6f, 1.5f, 5.2f, 0, 5.5f, 0.1f, 0.7f).Box("cloth:rose", 1.5f, 3.6f, 0.8f, 1.6f, 4, 2.9f, 0.3f, rz: 10);
                rig.Bone("head", "body", 0, 5.8f, 0).Box("skin:night", 5.4f, 4.6f, 5, 0, 2, 0, 0.85f).Box("skin:snow", 4.4f, 3, 1.4f, 0, 1.7f, 2.1f, 0.8f).Box("skin:fire", 1.9f, 1, 2.2f, 0, 1.2f, 3.2f, 0.5f, 0.7f).Box("skin:night", 0.9f, 1.2f, 0.6f, -1.2f, 2.2f, 2.8f, 0.5f).Box("skin:night", 0.9f, 1.2f, 0.6f, 1.2f, 2.2f, 2.8f, 0.5f);
                foreach (int side in Sides)
                {
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 2.9f, 4.6f, 0).Box("skin:night", 1, 4.4f, 2.6f, side * 0.2f, -1.9f, 0, 0.7f);
                    rig.Bone(side < 0 ? "legL" : "legR", "body", side * 1.5f, 0, 0).Box("skin:fire", 2.3f, 1.2f, 3.4f, 0, -1, 0.9f, 0.5f);
                }
                return rig.Clip("idle", "pet_rest").Clip("walk", "waddle").Clip("dash", "pet_slide").Clip("win", "pet_cheer").Clip("nap", "pet_nap").Clip("sniff", "pet_sniff").Clip("sad", "pet_sad").Clip("always", "");
            }
            case 3: // little frog with a leaf
            {
                rig.Bone("body", "root", 0, 2, 0).Box("goo:leaf", 6.4f, 4.6f, 6.2f, 0, 1.2f, 0, 0.85f).Box("skin:bone", 5, 3, 2, 0, 0.6f, 2.4f, 0.8f);
                Part head = rig.Bone("head", "body", 0, 2.8f, 0.6f).Box("goo:leaf", 7, 3.8f, 5.6f, 0, 1, 0, 0.8f).Box("skin:moss", 5.2f, 0.5f, 0.6f, 0, 0.3f, 2.7f, 0.4f);
                foreach (int side in Sides) head.Ball("goo:leaf", 2.9f, side * 2.1f, 3, 0.8f).Box("skin:snow", 2, 2, 1, side * 2.1f, 3.1f, 1.9f, 0.9f).Box("skin:night", 1.1f, 1.3f, 0.6f, side * 2.1f, 3.1f, 2.3f, 0.6f).Box("skin:rose", 1, 0.6f, 0.4f, side * 2.7f, 1, 2.5f, 0.5f);
                rig.Bone("crest", "head", 0, 3, -1.2f).Spike("leaf:leaf", 3, 4.4f, 0, 0, 0, -50, taper: 0.4f, round: 0.3f, depth: 0.5f);
                foreach (int side in Sides)
                {
                    rig.Bone(side < 0 ? "legL" : "legR", "body", side * 3, 0, -0.8f).Box("goo:leaf", 2.2f, 3, 4, side * 0.4f, -0.2f, 0, 0.8f).Box("skin:gold", 2.8f, 0.9f, 3.8f, side * 0.7f, -1.5f, 1.4f, 0.5f);
                    rig.Bone(side < 0 ? "armL" : "armR", "body", side * 2.4f, 0.6f, 2.4f).Box("goo:leaf", 1.4f, 2.6f, 1.4f, 0, -1.1f, 0.2f, 0.6f);
                }
                return rig.Clip("idle", "pet_rest").Clip("walk", "hop").Clip("win", "pet_cheer").Clip("nap", "pet_nap").Clip("sniff", "pet_sniff").Clip("sad", "pet_sad").Clip("always", "");
            }
            case 4: // robot owl
            {
                rig.Bone("body", "root", 0, 6, 0).Box("plate:hull", 5.6f, 6.2f, 4.8f, 0, 0, 0, 0.6f, 0.95f).Box("vent:carbon", 3.8f, 3.6f, 1.2f, 0, -0.4f, 2.1f, 0.3f).Box("glow:cyan", 1.4f, 1.4f, 0.8f, 0, 0.2f, 2.6f, rz: 45);
                Part head = rig.Bone("head", "body", 0, 3, 0.2f).Box("plate:hull", 6.6f, 4.8f, 5.2f, 0, 1.6f, 0, 0.5f).Spike("skin:gold", 1.5f, 1.8f, 0, 1.4f, 2.5f, 120, depth: 1.2f);
                foreach (int side in Sides) head.Box("plate:carbon", 3, 3, 1, side * 1.6f, 1.9f, 2.5f, 0.9f).Box("glow:amber", 2, 2, 0.8f, side * 1.6f, 1.9f, 2.9f, 0.9f).Box("skin:night", 0.8f, 0.8f, 0.5f, side * 1.5f, 1.9f, 3.3f, 0.5f).Spike("plate:steel", 1.9f, 3, side * 2.4f, 3.4f, 0, 0, -side * 24, depth: 1.4f);
                foreach (int side in Sides)
                {
                    Part wing = rig.Bone(side < 0 ? "wingL" : "wingR", "body", side * 2.6f, 1.8f, -0.4f);
                    for (int i = 0; i < 3; i++) wing.Spike(i == 2 ? "glow:cyan" : "plate:steel", 2.1f, 5.6f - i * 0.5f, side * i * 0.9f, 0.6f - i * 0.9f, -i * 0.4f, -14, -side * (76 + i * 20), taper: 0.5f, depth: 0.7f);
                    rig.Bone(side < 0 ? "legL" : "legR", "body", side * 1.3f, -2.8f, 0.4f).Box("skin:gold", 1.5f, 1.4f, 2, 0, -0.6f, 0.3f, 0.4f);
                }
                return rig.Clip("idle", "hover").Clip("walk", "fly").Clip("win", "pet_loop").Clip("nap", "pet_nap").Clip("sniff", "pet_sniff").Clip("sad", "pet_sad").Clip("always", "flap");
            }
            default: // pocket bull, half machine like its owner
            {
                rig.Bone("body", "root", 0, 4, 0).Box("fur:bark", 5.6f, 5.2f, 8, 0, 0.8f, 0, 0.6f).Box("plate:steel", 3, 5.4f, 5, 1.5f, 1, -1, 0.3f).Box("glow:ember", 0.5f, 0.6f, 5.2f, 3.05f, 1.4f, -1).Ball("fur:night", 4.4f, 0, 2.6f, 2.2f);
                Part head = rig.Bone("head", "body", 0, 2, 4).Box("fur:bark", 5, 4.6f, 4.4f, 0, 0.4f, 1, 0.5f).Box("skin:peach", 3.8f, 2.4f, 2, 0, -0.8f, 3.3f, 0.5f).Box("skin:gold", 1.7f, 1.7f, 0.5f, 0, -2, 4.2f, 0.8f).Box("skin:snow", 1, 1, 0.5f, -1.3f, 1.2f, 3.1f).Box("skin:night", 0.6f, 0.8f, 0.5f, -1.1f, 1.1f, 3.3f).Box("glow:ember", 1.1f, 1.1f, 0.6f, 1.3f, 1.2f, 3.1f).Box("fur:night", 2.6f, 1.6f, 2.4f, 0, 2.8f, 1.4f, 0.6f);
                foreach (int side in Sides) head.Box("skin:bone", 2.6f, 1.5f, 1.5f, side * 3, 2.1f, 0.8f, 0.5f).Spike(side > 0 ? "plate:hull" : "skin:bone", 1.4f, 3.4f, side * 4, 2, 0.8f, 10, -side * 8, taper: 0.1f);
                Legs4("fur:bark", 1.9f, 2.6f, 4.2f);
                rig.Bone("tail", "body", 0, 2, -4).Spike("skin:bark", 0.9f, 4.4f, 0, 0, 0, -150).Ball("fur:night", 1.7f, 0, -3.6f, -2);
                return rig.Clip("idle", "pet_rest").Clip("walk", "gallop").Clip("win", "pet_cheer").Clip("nap", "pet_nap").Clip("sniff", "pet_sniff").Clip("sad", "pet_sad").Clip("always", "");
            }
        }

        // Two bones of two legs each: crossed pairs step together.
        void Legs4(string tex, float x, float z, float length)
        {
            Part a = rig.Bone("legA", "body", 0, 0, 0), b = rig.Bone("legB", "body", 0, 0, 0);
            foreach (int side in Sides) foreach (int end in Sides)
                (side == end ? a : b).Box(tex, 1.8f, length, 1.9f, side * x, -length / 2 + 0.1f, end * z, 0.5f);
        }
    }

    public static void PetClips(Dictionary<string, Clip> all)
    {
        all["pet_rest"] = new Clip(3.2f, true).Breathe("body", 0.05f, 2).Turn("head", (0, 0, 0, 0), (0.2f, 0, 0, 0), (0.3f, 0, 34, 6), (0.45f, 0, 34, 6), (0.55f, 0, -30, -6), (0.72f, 0, -30, -6), (0.82f, 0, 0, 0), (1, 0, 0, 0))
            .Swing("tail", 'y', 22).Swing("tail2", 'y', 26, 0.2f).Swing("armL", 'z', 6, 0, -10).Swing("armR", 'z', 6, 0.5f, 10);
        all["pet_cheer"] = new Clip(0.6f, true).Move("root", (0, 0, 0, 0), (0.3f, 0, 5, 0), (0.6f, 0, 0, 0), (1, 0, 0, 0)).Turn("root", (0, 0, 0, 0), (0.6f, 0, 360, 0), (1, 0, 360, 0))
            .Swing("armL", 'z', 24, 0, -90).Swing("armR", 'z', 24, 0.5f, 90).Swing("tail", 'y', 40).Swing("head", 'x', 8, 0, -10);
        all["adriftplane"] = new Clip(1.4f, true).Swing("root", 'z', 9).Bob("root", 0.8f);
        // The habits of each one: sleeping, looking for something on the floor, and one that is its own.
        all["pet_nap"] = new Clip(3.6f, true).Breathe("body", 0.09f).Turn("head", (0, 20, 0, 8), (0.5f, 24, 0, 8), (1, 20, 0, 8)).Turn("body", (0, 0, 0, 0), (1, 0, 0, 0)).Swing("wingL", 'z', 2, 0, 50).Swing("wingR", 'z', 2, 0, -50);
        all["pet_sniff"] = new Clip(1.1f, true).Turn("body", (0, 12, 0, 0), (1, 12, 0, 0)).Swing("head", 'x', 9, 0, 26).Swing("tail", 'y', 30).Swing("wingL", 'z', 12).Swing("wingR", 'z', 12, 0.5f);
        all["pet_sad"] = new Clip(3, true).Breathe("body", 0.03f).Turn("head", (0, 34, -8, 0), (0.5f, 34, 8, 0), (1, 34, -8, 0)).Swing("wingL", 'z', 3, 0, 40).Swing("wingR", 'z', 3, 0, -40);
        all["pet_slide"] = new Clip(0.5f, true).Turn("body", (0, 78, 0, 0), (1, 78, 0, 0)).Turn("head", (0, -56, 0, 0), (1, -56, 0, 0)).Swing("armL", 'z', 8, 0, -50).Swing("armR", 'z', 8, 0, 50);
        all["pet_loop"] = new Clip(0.9f, true).Turn("root", (0, 0, 0, 0), (0.7f, -360, 0, 0), (1, -360, 0, 0)).Move("root", (0, 0, 5, 0), (0.35f, 0, 14, 0), (0.7f, 0, 5, 0), (1, 0, 5, 0));
    }
}
