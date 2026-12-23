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

    private static string Gait(in Frame f) => (f.Lost & Lost.Legs) switch { Lost.None => "move", Lost.Legs => "crawl", _ => "hop" };

    /// <summary>How high it reaches: a crawler is close to the floor.</summary>
    public float Height(in Frame f) => Body.Height * ((f.Lost & Lost.Legs) == Lost.Legs ? 0.55f : (f.Lost & Lost.Head) != 0 ? 0.72f : 1);

    public void Draw(Stage stage, in Frame f, in Matrix4x4 world, float seconds, in Look look)
    {
        string gait = Gait(f);
        uint parts = uint.MaxValue;
        for (int i = 0; i < Limbs.Length; i++) if ((f.Lost & Limbs[i].Part) != 0) parts &= ~_limbs[i];
        if ((f.Lost & Lost.Legs) != Lost.Legs) parts &= ~_stump;
        stage.Add(Body, world, [new Play(Body.Clip(gait), seconds, 1)], look, parts);
        if (f.Level == 0) return;
        parts = 0;
        for (int i = 0; i < Pieces.Length; i++) if ((f.Worn & Pieces[i].Piece) != 0 && (f.Lost & Pieces[i].Under) == 0) parts |= _pieces[i];
        Model3D armor = _armor[f.Level - 1];
        if (parts != 0) stage.Add(armor, world, [new Play(armor.Clip(gait), seconds, 1)], look, parts);
    }
}
