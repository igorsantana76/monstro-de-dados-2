using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The pets (decision 162): free around the hero and with a will of their own. They are only drawn: nothing here may be read by the run, and each device
// of a room shows them in its own way. Every number is in content/pets.json.
public sealed partial class GameApp
{
    private enum Mood : byte { Rest, Stroll, Dash, Nap, Sniff, Back }

    /// <summary>What a pet is doing, from one frame to the next.</summary>
    private sealed class PetLook
    {
        public string Id = "";
        public Model3D Body = null!;
        public PetKind Kind = null!;
        public Mood Mood;
        public Vector2 At, Goal, Hero;
        public float Left, Yaw, Clock, Cheer, Moving, Pace, Opacity = 1, HeroPace, Away;
        public int Level, Items;
        public double Tick = -1;
        // How much of each thing it does is seen: they blend, so it never jumps from one to the other.
        public readonly float[] Shown = new float[6];
        public readonly Play[] Plays = new Play[7];
    }

    private static readonly string[] PetClips = ["idle", "walk", "dash", "nap", "sniff", "win"];
    /// <summary>Apart from every other drawing of numbers: what a pet does must not change the rest of the picture.</summary>
    private readonly Random _petWill = new(7);

    private float Will(float from, float to) => from + (to - from) * _petWill.NextSingle();

    private void DrawPet(Simulation sim, PlayerState p, HeroLook look, string id, Vector2 hero)
    {
        bool local = p.Index == sim.Local || InCoop && _coop!.Owns(p.Index);
        if (id == "" || (local ? _profile.HideMyPet : _profile.HideOtherPets)) { look.Pet = null; return; }
        PetRules rules = _content.Pets;
        PetLook pet = look.Pet is { } known && known.Id == id ? known : look.Pet = new PetLook
        {
            Id = id, Body = _stage.Models.Get("pet_" + id), Kind = rules.Kinds.First(k => k.Id == id), At = Beside(sim, hero, rules), Hero = hero, Level = p.TotalLevel, Items = p.Modules.Count,
        };
        // It stands still when the run does, but not in the scenes of the end.
        bool ending = _falling || _feasting || p.Downed;
        float dt = MathF.Min(Once(ref pet.Tick), 0.05f);
        if (dt > 0 && (ending || _stepTime > 0)) MovePet(sim, p, pet, rules, hero, dt, ending);
        if (!Seen(pet.At)) return;

        bool sad = p.Downed || _falling && p.Index == sim.Local;
        float held = AnimationClock.Hold(pet.Clock, AnimationStep), size = rules.Size;
        Model3D body = pet.Body;
        Play[] plays = pet.Plays;
        Array.Clear(plays);
        if (sad) (plays[0], plays[1]) = (new(body.Clip("sad", "idle"), held, MathF.Max(0.01f, 1 - pet.Moving)), new(body.Clip("walk", "idle"), held, pet.Moving));
        else for (int i = 0; i < PetClips.Length; i++) plays[i] = new Play(pet.Shown[i] > 0.01f ? body.Clip(PetClips[i], "walk") : null, held, pet.Shown[i]);
        plays[6] = new Play(body.Clips.GetValueOrDefault("always"), held, 1, true);
        Matrix4x4 world = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(pet.Yaw) * Matrix4x4.CreateTranslation(At(pet.At, _afloat * 2));
        _stage.InColour |= sad && _falling;
        _stage.Add(body, world, plays, new Look(Color.White, 0, 0, pet.Opacity));
        if (_falling) _stage.InColour = false;
    }

    private void MovePet(Simulation sim, PlayerState p, PetLook pet, PetRules rules, Vector2 hero, float dt, bool ending)
    {
        pet.Clock += dt;
        pet.Cheer = MathF.Max(0, pet.Cheer - dt);
        // A new level, something new in the bag, a win.
        if (p.TotalLevel > pet.Level || p.Modules.Count > pet.Items) pet.Cheer = rules.Cheer;
        (pet.Level, pet.Items) = (p.TotalLevel, p.Modules.Count);
        if (_feasting && !p.Downed && pet.Mood != Mood.Back) pet.Cheer = 0.3f;
        float pace = Vector2.Distance(hero, pet.Hero) / dt;
        pet.HeroPace += (MathF.Min(pace, 400) - pet.HeroPace) * (1 - MathF.Exp(-dt * 6));
        pet.Hero = hero;

        float away = Vector2.Distance(pet.At, hero);
        if (away > rules.Lost)
        {
            // Left behind, or the hero went to another map: it comes up again beside them.
            _particles.Burst(At(pet.At, 6), 8, 40, Ui.Bright, 1.6f, 0.4f);
            pet.At = Beside(sim, hero, rules);
            _particles.Burst(At(pet.At, 6), 12, 50, Ui.Bright, 1.8f, 0.5f);
            (pet.Mood, pet.Left) = (Mood.Rest, 0.4f);
        }
        else if (pet.Mood != Mood.Back && (away > rules.Leash || ending && away > rules.Near + 12)) (pet.Mood, pet.Away) = (Mood.Back, Will(0, MathF.Tau));
        if (ending && pet.Mood is not Mood.Back) (pet.Mood, pet.Left) = (Mood.Rest, 1);

        pet.Left -= dt;
        switch (pet.Mood)
        {
            case Mood.Back:
                // Not onto the hero, but to a place around.
                pet.Goal = hero + Turned(pet.Away) * (ending ? rules.Near + 5 : rules.Radius * 0.5f);
                if (Vector2.Distance(pet.At, pet.Goal) < 6 || away < rules.Radius * 0.55f && !ending) Settle(pet, rules);
                break;
            case Mood.Stroll or Mood.Dash:
                if (Vector2.Distance(pet.At, pet.Goal) < 2 || pet.Left <= 0) Settle(pet, rules);
                break;
            default:
                if (pet.Left > 0) break;
                // Somewhere else in the circle around the hero, a little ahead of who walks.
                pet.Goal = Spot(sim, hero, rules, pet.Kind.Flies != 0);
                pet.Mood = _petWill.NextSingle() < pet.Kind.Dash ? Mood.Dash : Mood.Stroll;
                pet.Left = 6;
                break;
        }

        bool goes = pet.Mood is Mood.Stroll or Mood.Dash or Mood.Back && pet.Cheer <= 0;
        // Who follows is always a little faster than who leads.
        float most = pet.Mood switch { Mood.Back => MathF.Max(pet.Kind.Run, pet.HeroPace * 1.3f), Mood.Dash => pet.Kind.Run, _ => MathF.Max(pet.Kind.Walk, pet.HeroPace * 0.8f) };
        pet.Pace += ((goes ? most : 0) - pet.Pace) * (1 - MathF.Exp(-dt * 8));
        Vector2 way = pet.Goal - pet.At;
        float far = way.Length();
        if (goes && far > 0.01f)
        {
            Vector2 step = way / far * MathF.Min(far, pet.Pace * dt), to = pet.At + step;
            if (pet.Kind.Flies == 0 && sim.Map.Blocked(to, 4))
            {
                // Along the wall; where there is no way at all, it gives up, and if it is going back it hops over.
                if (!sim.Map.Blocked(pet.At + new Vector2(step.X, 0), 4)) to = pet.At + new Vector2(step.X, 0);
                else if (!sim.Map.Blocked(pet.At + new Vector2(0, step.Y), 4)) to = pet.At + new Vector2(0, step.Y);
                else if (pet.Mood != Mood.Back) { to = pet.At; Settle(pet, rules); }
            }
            pet.At = to;
        }
        // Out of the way of the hero.
        Vector2 off = pet.At - hero;
        if (off.Length() < rules.Near) pet.At += (off.LengthSquared() > 0.01f ? Vector2.Normalize(off) : Vector2.UnitX) * MathF.Min(rules.Near - off.Length(), 90 * dt);

        float wish = ending || pet.Cheer > 0 ? MathF.Atan2(hero.X - pet.At.X, hero.Y - pet.At.Y) : goes && far > 1 ? MathF.Atan2(way.X, way.Y) : pet.Yaw;
        pet.Yaw = Angles.Lerp(pet.Yaw, wish, 1 - MathF.Exp(-dt * rules.Turn));
        pet.Moving += ((goes && pet.Pace > 4 ? 1 : 0) - pet.Moving) * (1 - MathF.Exp(-dt * 10));
        int shown = pet.Cheer > 0 ? 5 : goes ? pet.Mood == Mood.Stroll ? 1 : 2 : pet.Mood switch { Mood.Nap => 3, Mood.Sniff => 4, _ => 0 };
        for (int i = 0; i < pet.Shown.Length; i++) pet.Shown[i] += ((i == shown ? 1 : 0) - pet.Shown[i]) * (1 - MathF.Exp(-dt * 10));
        bool crowded = rules.Crowd <= 0 || sim.Grid.Count >= rules.Crowd && Near(sim, hero, rules);
        pet.Opacity += ((crowded && !ending ? rules.CrowdOpacity : 1) - pet.Opacity) * (1 - MathF.Exp(-dt * 4));
    }

    /// <summary>Whether enough enemies are around.</summary>
    private static bool Near(Simulation sim, Vector2 hero, PetRules rules)
    {
        float reach = rules.CrowdRadius * rules.CrowdRadius;
        int near = 0;
        for (int i = 0; i < sim.Grid.Count && near < rules.Crowd; i++)
            if (Vector2.DistanceSquared(sim.Grid[i].Position, hero) < reach) near++;
        return near >= rules.Crowd;
    }

    /// <summary>It got where it was going: now it looks around, sleeps or searches the floor.</summary>
    private void Settle(PetLook pet, PetRules rules)
    {
        float chance = _petWill.NextSingle();
        // No sleeping while the hero walks away.
        bool calm = pet.HeroPace < 8;
        pet.Mood = calm && chance < pet.Kind.Nap ? Mood.Nap : chance > 1 - pet.Kind.Sniff ? Mood.Sniff : Mood.Rest;
        pet.Left = pet.Mood == Mood.Rest ? Will(rules.RestMin, rules.RestMax) * (calm ? 1 : 0.4f) : Will(rules.HabitMin, rules.HabitMax) * (calm ? 1 : 0.4f);
    }

    private static Vector2 Turned(float angle) => new(MathF.Sin(angle), MathF.Cos(angle));

    private Vector2 Spot(Simulation sim, Vector2 hero, PetRules rules, bool flies)
    {
        Vector2 spot = hero;
        for (int i = 0; i < 6; i++)
        {
            spot = hero + Turned(Will(0, MathF.Tau)) * Will(rules.Near + 4, rules.Radius);
            if (flies || !sim.Map.Blocked(spot, 5)) break;
        }
        return spot;
    }

    private Vector2 Beside(Simulation sim, Vector2 hero, PetRules rules)
    {
        for (int i = 0; i < 8; i++)
            if (hero + Turned(Will(0, MathF.Tau)) * (rules.Near + 6) is var at && !sim.Map.Blocked(at, 4)) return at;
        return hero;
    }
}
