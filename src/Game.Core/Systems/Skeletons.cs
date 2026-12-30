namespace Game.Core.Systems;

/// <summary>Rolls the body of each skeleton (what it lost, what it wears, how big it is) and what that does to its numbers.</summary>
public static class Skeletons
{
    public const string Behavior = "skeleton";

    public static Frame Roll(Simulation sim)
    {
        SkeletonRules r = sim.Content.Skeletons;
        Rng rng = sim.SpawnRng;
        Lost lost = Lost.None;
        bool left = rng.NextFloat() < 0.5f;
        int legs = 2 - Pick(rng, r.TwoLegsWeight, r.OneLegWeight, r.CrawlerWeight);
        if (legs == 0) lost |= Lost.Legs;
        if (legs == 1) lost |= left ? Lost.LegL : Lost.LegR;
        left = rng.NextFloat() < 0.5f;
        int arms = 2 - Pick(rng, r.TwoArmsWeight, r.OneArmWeight, r.NoArmsWeight);
        if (arms == 0 && legs > 0) lost |= Lost.Arms;
        else if (arms < 2) lost |= left ? Lost.ArmL : Lost.ArmR; // a crawler keeps one to drag itself
        if (rng.NextFloat() < r.HeadlessChance) lost |= Lost.Head;

        Worn worn = Worn.None;
        int level = 0;
        if (sim.MapClock >= r.ArmorFrom && rng.NextFloat() < r.ArmorChance)
        {
            bool head = (lost & Lost.Head) == 0;
            if (rng.NextFloat() < r.HelmetChance && head) worn |= Worn.Helmet;
            if (rng.NextFloat() < r.VestChance) worn |= Worn.Vest;
            if (rng.NextFloat() < r.PantsChance && legs > 0) worn |= Worn.Pants;
            if (rng.NextFloat() < r.BootsChance && legs > 0) worn |= Worn.Boots;
            Span<int> weights = stackalloc int[3];
            for (int i = 0; i < 3; i++) weights[i] = sim.MapClock >= r.LevelFrom[i] ? r.LevelWeights[i] : 0;
            level = 1 + Pick(rng, weights);
        }
        return new Frame { Lost = lost, Worn = worn, Level = (byte)(worn == Worn.None ? 0 : level), Size = (byte)(1 + Pick(rng, r.SizeWeights)) };
    }

    public static float Hp(SkeletonRules r, in Frame f)
    {
        float armor = 0;
        if ((f.Worn & Worn.Helmet) != 0) armor += r.HelmetHp;
        if ((f.Worn & Worn.Vest) != 0) armor += r.VestHp;
        if ((f.Worn & Worn.Pants) != 0) armor += r.PantsHp;
        if ((f.Worn & Worn.Boots) != 0) armor += r.BootsHp;
        return (1 + (f.Level == 0 ? 0 : armor * r.LevelHp[f.Level - 1])) * (f.Size == 0 ? 1 : r.SizeHp[f.Size - 1]);
    }

    public static float Speed(SkeletonRules r, in Frame f) =>
        (f.Lost & Lost.Legs) switch { Lost.None => 1, Lost.Legs => r.CrawlerSpeed, _ => r.OneLegSpeed };

    /// <summary>Times the size of its kind, for the body and its reach. 1 for whoever is not a skeleton.</summary>
    public static float Scale(SkeletonRules r, in Frame f) => f.Size == 0 ? 1 : r.SizeScale[f.Size - 1];

    /// <summary>An index drawn by weight; the first when all are zero.</summary>
    private static int Pick(Rng rng, params ReadOnlySpan<int> weights)
    {
        int total = 0;
        foreach (int w in weights) total += w;
        int roll = rng.Range(0, Math.Max(1, total));
        for (int i = 0; i < weights.Length; i++) if ((roll -= weights[i]) < 0) return i;
        return 0;
    }
}
