using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// What a hero wears, drawn (decision 162): another colour or a whole other look in place of the body, and over it a hat and a weapon of another metal.
// How to add one: docs/CONTENT_GUIDE.md.
public sealed partial class GameApp
{
    /// <summary>The bodies that make a dressed hero. Over the first go the others, with the same pose, and the bones that they take the place of are left out.</summary>
    private sealed record Dressed(Model3D Body, Model3D[] Over, uint Bones, float Size)
    {
        public float Height => Body.Height * Size;
    }

    private readonly Dictionary<(int Kind, int Form, Outfit Worn), Dressed> _wardrobe = [];

    /// <summary>The body of a hero in one of its forms with what it wears. A whole look is one body for all the forms, as tall as each of them.</summary>
    private Dressed Dress(int kind, int form, Outfit worn)
    {
        // The pet and the effects without a body change nothing here.
        var key = (kind, form, worn with { Pet = "" });
        if (_wardrobe.TryGetValue(key, out Dressed? known)) return known;
        ModelLibrary m = _stage.Models;
        Model3D own = _monsters[kind][form], body = worn.Look != "" ? m.Get(worn.Look) : worn.Color != "" ? m.Get($"{worn.Color}_{form}") : own;
        var over = new List<Model3D>();
        if (worn.Hat != "" && worn.Look == "") over.Add(m.Get($"{worn.Hat}_{form}")); // a whole look has its own head
        if (worn.Effect != "" && m.Find(worn.Look != "" ? worn.Effect + "_look" : $"{worn.Effect}_{form}") is { } tool) over.Add(tool);
        uint bones = uint.MaxValue;
        foreach (Model3D o in over) bones &= ~body.Mask(o.Hides);
        return _wardrobe[key] = new Dressed(body, [.. over], bones, worn.Look != "" && body.Neck > 0 ? own.Neck / body.Neck : 1);
    }

    private void Add(Dressed hero, Matrix4x4 world, ReadOnlySpan<Play> plays, in Look look)
    {
        if (hero.Size != 1) world = Matrix4x4.CreateScale(hero.Size) * world;
        _stage.Add(hero.Body, world, plays, look, hero.Bones);
        foreach (Model3D o in hero.Over) _stage.Add(o, world, plays, look);
    }

    private CosmeticDef? Cosmetic(string id) => id == "" ? null : Array.Find(_content.Cosmetics, c => c.Id == id);

    private Outfit WornBy(int kind) => _profile.Wears(_content, _content.Monsters[kind].Id);

    /// <summary>What a hero of this person wears, as it travels to the others of a room.</summary>
    private string OutfitOf(string hero) => _profile.Wears(_content, hero).Text;

    /// <summary>A hero on a menu, in its first form and dressed by this person unless something else is said.</summary>
    private void ShowHero(int kind, Vector2 feet, float size, string action, float yaw = 0, bool lit = true, Outfit? worn = null, int form = 0) =>
        Show(Dress(kind, form, worn ?? WornBy(kind)), feet, size, action, yaw, lit ? Look.Plain : new Look(new Color(70, 74, 110, 255)));

    private void Show(Dressed hero, Vector2 feet, float size, string action, float yaw, in Look look)
    {
        Matrix4x4 world = Matrix4x4.CreateScale(size * 1.3f * _stage.UnitsPerPixel(ShowDepth)) * Matrix4x4.CreateRotationY(yaw);
        world.Translation = _stage.OnScreen(feet, _stage.FocusDepth - ShowDepth);
        Add(hero, world, [new Play(hero.Body.Clip(action, "idle"), Held, 1), new Play(hero.Body.Clips.GetValueOrDefault("always"), Held, 1, true)], look);
    }

    // ---- In a run ----

    /// <summary>The effect that the own weapon of a player has in another way, or null.</summary>
    private CosmeticDef? EffectOf(Simulation sim, int owner)
    {
        if (owner < 0 || owner >= sim.Players.Length) return null;
        PlayerState p = sim.Players[owner];
        HeroLook look = _looks[Math.Min(owner, _looks.Length - 1)];
        string id = p.Outfit.Effect;
        if (look.Effect?.Id != id) look.Effect = Cosmetic(id);
        return look.Effect;
    }

    /// <summary>The colours that an effect of a player's own weapon is drawn with: its usual ones, or those of what it wears.</summary>
    private (Color Deep, Color Light) Dyed(Simulation sim, int owner, string power, Color deep, Color light)
    {
        if (EffectOf(sim, owner) is not { } effect || sim.Players[owner].Monster.Power != power) return (deep, light);
        Color own = Shade(effect.Color);
        return (own, Mix(own, Color.White, 0.55f));
    }

    /// <summary>The body of the own weapon of a player, when the effect it wears is a thing: a fish, a paper plane, ice of another colour.</summary>
    private Model3D Armed(Simulation sim, int owner, string power, Model3D usual) =>
        EffectOf(sim, owner) is { } effect && sim.Players[owner].Monster.Power == power && _stage.Models.Find("fx_" + effect.Id) is { } body ? body : usual;
}
