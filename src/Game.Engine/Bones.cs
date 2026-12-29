using System.Numerics;
using Game.Core;

namespace Game.Engine;

/// <summary>Skeletons: one body drawn without the bones it lost, and over it the pieces of armour it wears.</summary>
public sealed class Bones(ModelLibrary models)
{
    private static readonly (Lost Part, string Bone)[] Limbs = [(Lost.ArmL, "armL"), (Lost.ArmR, "armR"), (Lost.LegL, "legL"), (Lost.LegR, "legR"), (Lost.Head, "head")];
    private static readonly (Worn Piece, Lost Under, string Bone)[] Pieces =
    [
        (Worn.Helmet, Lost.Head, "helmet"), (Worn.Vest, Lost.None, "vest"), (Worn.Pants, Lost.LegL, "pantsL"), (Worn.Pants, Lost.LegR, "pantsR"),
        (Worn.Boots, Lost.LegL, "bootsL"), (Worn.Boots, Lost.LegR, "bootsR"),
    ];
    private readonly Model3D[] _armor = [models.Get("armor_1"), models.Get("armor_2"), models.Get("armor_3")];
    private readonly uint[] _limbs = [.. Limbs.Select(l => models.Get("e_skeleton").Mask(l.Bone))], _pieces = [.. Pieces.Select(p => models.Get("armor_1").Mask(p.Bone))];
    private readonly uint _stump = models.Get("e_skeleton").Mask("stump");
    public Model3D Body { get; } = models.Get("e_skeleton");

    public static Motion Gait(in Frame f) => (f.Lost & Lost.Legs) switch { Lost.None => Motion.Move, Lost.Legs => Motion.Crawl, _ => Motion.Hop };

    /// <summary>How high it reaches: a crawler is close to the floor.</summary>
    public float Height(in Frame f) => Body.Height * ((f.Lost & Lost.Legs) == Lost.Legs ? 0.55f : (f.Lost & Lost.Head) != 0 ? 0.72f : 1);

    public void Draw(Stage stage, in Frame f, in Matrix4x4 world, float seconds, in Look look)
    {
        Motion gait = Gait(f);
        (uint parts, Model3D? armor, uint worn) = Wearing(f);
        stage.Add(Body, world, [new Play(Body.Clip(gait), seconds, 1)], look, parts);
        if (armor is not null) stage.Add(armor, world, [new Play(armor.Clip(gait), seconds, 1)], look, worn);
    }

    /// <summary>One of a crowd, which dresses it later.</summary>
    public void Draw(Stage stage, in Frame f, ICrowd crowd, int member)
    {
        (uint parts, Model3D? armor, uint worn) = Wearing(f);
        stage.Add(Body, crowd, member, parts);
        if (armor is not null) stage.Add(armor, crowd, member, worn);
    }

    /// <summary>The bones it still has, and its armour with the pieces of it that show.</summary>
    private (uint Parts, Model3D? Armor, uint Worn) Wearing(in Frame f)
    {
        uint parts = uint.MaxValue, worn = 0;
        for (int i = 0; i < Limbs.Length; i++) if ((f.Lost & Limbs[i].Part) != 0) parts &= ~_limbs[i];
        if ((f.Lost & Lost.Legs) != Lost.Legs) parts &= ~_stump;
        if (f.Level == 0) return (parts, null, 0);
        for (int i = 0; i < Pieces.Length; i++) if ((f.Worn & Pieces[i].Piece) != 0 && (f.Lost & Pieces[i].Under) == 0) worn |= _pieces[i];
        return (parts, worn != 0 ? _armor[f.Level - 1] : null, worn);
    }
}
