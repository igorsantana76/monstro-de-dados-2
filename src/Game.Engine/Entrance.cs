using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The bosses come in: from the sky, from under the ground, or in the dark (maps.json, "entrance"). It is only drawn and heard here;
// the wait, the circle to leave and the roar are in the simulation (EntranceSystem).
public sealed partial class GameApp
{
    private static readonly Color Stone = new(96, 88, 104, 255), Night = new(5, 3, 12, 255);
    private const string FallKind = "fall", DigKind = "dig";
    /// <summary>Seconds it takes to clear up after the last landing.</summary>
    private const float ClearSeconds = 2.2f;
    private Entrance? _entranceSeen;
    private int _beats, _landedSeen, _cues, _scrambleTick, _scrambleOf = -1;
    private bool _newBeat;
    private string _scramble = "";
    private string[] _bossNames = [];

    /// <summary>The heart: from one beat a second to almost three. How strong this one still is, and which one it is.</summary>
    private static float Beat(float t, float s, out int count)
    {
        float phase = t * 1.0f + 0.9f * t * t / s;
        count = (int)phase;
        return MathF.Exp(-5 * (phase - count));
    }

    /// <summary>From the call of the bosses until a little after the last one has landed.</summary>
    private bool EntranceOn(Simulation sim, float ahead, out Entrance entrance, out float t)
    {
        entrance = sim.Entrance!;
        t = entrance is null ? 0 : entrance.Age + (sim.AnyDecision ? 0 : ahead);
        return entrance is not null && !Staged && t < entrance.Last + ClearSeconds;
    }

    /// <summary>What is heard, and what happens once: call after the steps of a frame.</summary>
    private void ListenToEntrance(Simulation sim)
    {
        if (sim.Entrance is not { } entrance) return;
        if (_entranceSeen != entrance)
        {
            (_entranceSeen, _beats, _landedSeen, _cues, _scrambleOf) = (entrance, -1, 0, 0, -1);
            _bossNames = [.. entrance.Bosses.Select(c => _content.Enemies[c.Type].Name.ToUpperInvariant())];
            Play(entrance.Kind switch { FallKind => "ult_meteor", DigKind => "rumble", _ => "lightsout" });
        }
        float t = entrance.Age;
        if (entrance.Waiting)
        {
            Coming next = entrance.Bosses[entrance.Landed];
            float left = next.Land - t;
            Beat(MathF.Min(t, entrance.Last), entrance.Seconds, out int beats);
            // Before it breaks through, or in the last dark, even the heart is silent.
            bool quiet = entrance.Landed == 0 && (entrance.Kind == DigKind ? left < 0.85f : entrance.Kind != FallKind && left < 0.5f);
            if (beats != _beats)
            {
                float near = Math.Clamp(t / entrance.Seconds, 0, 1);
                if (!quiet)
                {
                    Play("heart", 0, 0.55f + 0.45f * near);
                    if (entrance.Kind == DigKind) Play("rumble", 0, 0.35f + 0.5f * near);
                }
                if (!_profile.NoShake && !quiet) _shake = MathF.Max(_shake, entrance.Kind == DigKind ? 0.1f + 0.22f * near : 0.05f + 0.13f * near);
                _beats = beats;
                _newBeat = !quiet;
            }
            if (entrance.Kind == FallKind && left < 0.6f && _cues <= entrance.Landed) { _cues = entrance.Landed + 1; Play("plunge"); }
        }
        if (_landedSeen >= entrance.Landed) return;
        for (; _landedSeen < entrance.Landed; _landedSeen++)
        {
            Vector2 at = entrance.Bosses[_landedSeen].At;
            Vibrate("fall");
            Play("boss");
            Play("roar");
            if (!_profile.NoShake) _shake = 0.7f;
            _particles.Burst(At(at, 4), 60, 150, entrance.Kind is FallKind or DigKind ? Stone : Danger, 4.2f, 1.1f);
            _particles.Burst(At(at, 10), 34, 190, entrance.Kind switch { FallKind => Fire, DigKind => Hot, _ => Glitch }, 3, 0.8f);
        }
    }

    /// <summary>The light of the scene while they come.</summary>
    private void EntranceMood(Simulation sim, float ahead)
    {
        if (!EntranceOn(sim, ahead, out Entrance entrance, out float t)) return;
        float s = entrance.Seconds, into = Ease(Math.Clamp(t / 1.2f, 0, 1)), last = entrance.Last, outOf = 1 - Ease(Math.Clamp((t - last) / 1.5f, 0, 1));
        float beat = Beat(MathF.Min(t, last), s, out _), k = into * outOf;
        if (_profile.SoftEntrance) (beat, k) = (0, k * 0.4f);
        Vector3 mood = entrance.Kind switch { FallKind => new(0.78f, 0.5f, 0.62f), DigKind => new(0.8f, 0.6f, 0.52f), _ => new(0.62f, 0.55f, 0.8f) };
        _stage.Mood = Vector3.Lerp(Vector3.One, mood + new Vector3(0.12f, 0, 0) * beat, k);
        if (!_profile.SoftEntrance)
            foreach (Coming c in entrance.Bosses) if (t >= c.Land && t < c.Land + 0.2f) _stage.Flash = MathF.Max(_stage.Flash, 0.4f * (1 - (t - c.Land) / 0.2f));
    }

    private void DrawEntrance(Simulation sim, float ahead)
    {
        if (!EntranceOn(sim, ahead, out Entrance entrance, out float t)) return;
        string kind = entrance.Kind;
        float s = entrance.Seconds, beat = Beat(MathF.Min(t, entrance.Last), s, out _);
        bool newBeat = _newBeat;
        _newBeat = false;
        // The circle to leave: it fills as the time runs out.
        float safe = sim.Combat.BossEntranceSafe;
        foreach (Coming c in entrance.Bosses)
        {
            if (t >= c.Land) continue;
            _stage.Ring(At(c.At, 0.9f), safe, Danger, 2.2f + beat * 1.6f, t * 0.3f, 0.95f);
            _stage.Disc(At(c.At, 0.45f), safe * Math.Clamp(t / c.Land, 0, 1), Danger, 0.16f + 0.12f * beat);
        }

        for (int n = 0; n < entrance.Bosses.Count; n++)
        {
            (int type, Vector2 at, float land) = entrance.Bosses[n];
            Model3D body = _enemies[type];
            float left = land - t, tall = body.Height, own = Math.Clamp(1 - left / s, 0, 1);
            Vector2 look = _looks[sim.Local].Shown - at;
            float yaw = MathF.Atan2(look.X, look.Y);
            if (left > 0)
            {
                if (kind == FallKind) Plunge(at, body, left, own, yaw, t, s, beat, n);
                else if (kind == DigKind) BreakThrough(at, body, left, own, yaw, t, beat, newBeat, n);
                else Stalk(at, body, own, yaw, s, n);
                continue;
            }
            // Landed: the blow, and then the roar.
            float gone = -left;
            if (gone < 0.6f)
            {
                float open = 1 - MathF.Pow(1 - gone / 0.6f, 3);
                _stage.Ring(At(at, 1.5f), 20 + 105 * open, Spark, 5 * (1 - gone / 0.6f) + 1, gone, 1 - gone / 0.6f);
                _stage.Ball(At(at, 2), 14 + 62 * open, kind is FallKind or DigKind ? Fire : Danger, 0.4f * (1 - gone / 0.6f), 0.5f);
                _stage.Lamp(At(at, 30), 260, Fire, 2.2f * (1 - gone / 0.6f));
            }
            if (gone is > 0.35f and < 1.5f)
                for (int i = 0; i < 3; i++)
                {
                    float r = (gone - 0.35f) * 1.6f - i * 0.28f;
                    if (r is > 0 and < 1) _stage.Ring(At(at, tall * 0.62f), 14 + r * 70, Danger, 2.4f * (1 - r), 0, 1 - r);
                }
            if (kind is FallKind or DigKind) Cracks(at, 1, MathF.Max(0, 1 - gone / 2.2f), n, 58);
        }
    }

    /// <summary>The portal calls it from the sky. A shadow grows, wreckage falls, and then all of it at once.</summary>
    private void Plunge(Vector2 at, Model3D body, float left, float u, float yaw, float t, float seconds, float beat, int n)
    {
        float wide = 2 + 7 * u + 2.5f * beat;
        _stage.Rod(At(at, 4), At(at, 420), wide, Danger, 0.55f);
        _stage.Rod(At(at, 4), At(at, 420), wide * 0.45f, Color.White, 0.9f);
        _stage.Lamp(At(at, 30), 150 + 60 * beat, Danger, 0.8f + 1.1f * u);
        for (int i = 0; i < 26; i++)
        {
            float rise = (Chance(i, n, 31) + t * (0.25f + 0.55f * u)) % 1, a = Chance(i, 2, 31) * MathF.Tau + t * (1.2f + 2 * u), r = 34 * (1 - rise * 0.7f);
            _stage.Cube(At(at, 2 + rise * 130) + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r), new Vector3(1 + 2.4f * (1 - rise)), i % 3 == 0 ? Color.White : Glitch, 1, a, a);
        }
        // The shadow of what is coming.
        float shade = MathF.Pow(u, 1.6f);
        _stage.Disc(At(at, 0.7f), 5 + 27 * shade, Night, 0.25f + 0.6f * shade);
        // Wreckage, more and more of it, around the circle and never on the hero.
        for (int i = 0; i < 22; i++)
        {
            float when = 1.2f + i * (seconds - 1.5f) / 22, age = seconds - left - when;
            if (age is < 0 or > 0.9f) continue;
            float a = Chance(i, 7, 33) * MathF.Tau, r = 18 + 46 * Chance(i, 8, 33);
            Vector2 to = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            float drop = Math.Clamp(age / 0.55f, 0, 1), high = 170 * (1 - drop * drop), size = 5 + 6 * Chance(i, 9, 33);
            if (drop < 1)
            {
                _stage.Cube(At(to, high + size / 2), new Vector3(size), Stone, 1, age * 9, age * 7);
                _stage.Rod(At(to, high + size), At(to, high + 34), size * 0.45f, Fire, 0.7f);
            }
            else
            {
                float fade = 1 - (age - 0.55f) / 0.35f;
                _stage.Ring(At(to, 1), 4 + 12 * (1 - fade), Fire, 1.6f, 0, fade);
                if (age - _stepTime < 0.55f) { _particles.Burst(At(to, 2), 8, 70, Fire, 2, 0.4f); if (!_profile.NoShake) _shake = MathF.Max(_shake, 0.1f); }
            }
        }
        if (left < 0.42f)
        {
            float k = left / 0.42f, high = 330 * k * k + 200 * k;
            _stage.Add(body, Matrix4x4.CreateScale(1 - 0.12f * k, 1 + 0.35f * k, 1 - 0.12f * k) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(At(at, high)),
                [new Play(body.Clip("cast", "move"), 0.3f, 1)], Look.Plain);
            for (int i = 0; i < 6; i++)
            {
                float a = i * MathF.Tau / 6;
                Vector3 o = new(MathF.Cos(a) * 15, 0, MathF.Sin(a) * 15);
                _stage.Rod(At(at, high + 20) + o, At(at, high + 150) + o * 0.6f, 2.6f, i % 2 == 0 ? Fire : Spark, 0.8f);
            }
        }
    }

    private void Cracks(Vector2 at, float open, float light, int salt, float reach)
    {
        for (int k = 0; k < 11; k++)
        {
            float a = k * MathF.Tau / 11 + Chance(k, salt, 41) * 0.4f, length = reach * (0.7f + 0.5f * Chance(k, salt, 42)) * open;
            Vector2 last = at;
            const int parts = 6;
            for (int i = 1; i <= parts; i++)
            {
                float r = i * reach * 1.1f / parts;
                float to = MathF.Min(r, length);
                float bend = a + (Chance(k, i, 43) - 0.5f) * 0.62f;
                Vector2 next = at + new Vector2(MathF.Cos(bend), MathF.Sin(bend)) * to, way = next - last;
                float size = MathF.Max(0.6f, 6.5f * open * (1 - (float)i / (parts + 1)));
                if (way.Length() > 0.2f)
                {
                    float turn = MathF.Atan2(way.X, way.Y);
                    _stage.Cube(At((last + next) / 2, 0.5f), new Vector3(size + 2.4f, 0.5f, way.Length() + 1.5f), Night, 1, turn);
                    if (light > 0.02f) _stage.Cube(At((last + next) / 2, 0.8f), new Vector3(size * 0.72f, 0.6f, way.Length() + 1), Mix(Blood, Spark, light * 0.6f), MathF.Min(1, light * 1.4f), turn);
                }
                last = next;
                if (r >= length) break;
            }
        }
    }

    /// <summary>It comes from below. The ground cracks beat by beat, the head looks out and goes back, silence, and then it breaks through.</summary>
    private void BreakThrough(Vector2 at, Model3D body, float left, float u, float yaw, float t, float beat, bool newBeat, int n)
    {
        float tall = body.Height, quiet = left < 0.85f ? Math.Clamp((0.85f - left) / 0.2f, 0, 1) : 0;
        // The cracks grow in jumps, one for each blow from below.
        float jump = MathF.Floor(u * 7) / 7;
        float open = Math.Clamp(jump + 0.14f * Ease(Math.Clamp((u * 7 - MathF.Floor(u * 7)) / 0.25f, 0, 1)), 0, 1);
        Cracks(at, open, (0.35f + 0.65f * beat) * (1 - quiet * 0.75f), n, 62);
        _stage.Lamp(At(at, 10), 110 + 70 * u, Hot, (0.5f + 1.1f * u) * (0.5f + 0.5f * beat) * (1 - quiet * 0.8f));
        if (newBeat && quiet == 0)
            _particles.Burst(At(at, 2), 6 + (int)(18 * u), 50 + 60 * u, Stone, 2.6f, 0.7f);
        // Slabs pushed up around the hole.
        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.Tau / 12 + 0.2f, up = Math.Clamp(open * 1.6f - 0.35f - 0.3f * Chance(i, n, 44), 0, 1), r = 20 + 5 * Chance(i, n, 45);
            if (up <= 0) continue;
            float tremble = (1 - quiet) * beat * 1.8f * u;
            Vector2 p = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            float turn = MathF.Atan2(MathF.Cos(a), MathF.Sin(a));
            _stage.Cube(At(p, up * 5 - 2 + tremble), new Vector3(9, 3.4f, 8 + 5 * Chance(i, n, 46)), Mix(Stone, Night, 0.25f + 0.3f * Chance(i, n, 47)), 1, turn, -0.75f * up);
        }
        _stage.Disc(At(at, 0.95f), 17 * open, Night, 1);
        // First only the head and the eyes, then nothing, then all of it.
        float peek = Part(u, 0.42f, 0.56f) * (1 - Part(u, 0.76f, 0.82f)), rise = left < 0.3f ? 1 - left / 0.3f : 0;
        if (peek <= 0.01f && rise <= 0) return;
        float lift = rise > 0 ? -tall + tall * (1 - MathF.Pow(1 - rise, 2)) + MathF.Sin(rise * MathF.PI) * 34 : -tall * (1 - 0.52f * peek);
        float sway = rise > 0 ? 0 : MathF.Sin(t * 2.4f) * 0.35f;
        _stage.Add(body, Matrix4x4.CreateRotationY(yaw + sway) * Matrix4x4.CreateTranslation(At(at, lift)), [new Play(body.Clip("move"), t * 0.7f, 1)], new Look(rise > 0 ? Color.White : new Color(200, 150, 150, 255)));
    }

    /// <summary>The lights go out. Two eyes in the dark; with every flash of the failing light it is nearer.</summary>
    private void Stalk(Vector2 at, Model3D body, float u, float yaw, float seconds, int n)
    {
        (_, float flash, float far, float side) = StalkAt(u, seconds, n);
        if (flash <= 0.01f) return;
        Vector2 back = _stage.Chasing ? -ChaseBack : -Vector2.UnitY, right = new(-back.Y, back.X), place = at + back * far + right * side;
        _stage.Add(body, Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(At(place)), [new Play(body.Clip("cast", "move"), 0.35f, 1)], new Look(new Color(120, 60, 80, 255)));
        if (!_profile.SoftEntrance) _stage.Lamp(At(place, 40), 160, Danger, 1.6f * flash);
    }

    // How much the eyes show, how strong the flash is, and where it stands: four times, each one nearer.
    private static (float Eyes, float Flash, float Far, float Side) StalkAt(float u, float seconds, int n)
    {
        ReadOnlySpan<float> at = [0.2f, 0.4f, 0.58f, 0.74f], far = [120, 78, 40, 8], side = [-58, 52, -26, 0];
        for (int i = 3; i >= 0; i--)
        {
            float age = (u - at[i]) * seconds;
            if (age < 0) continue;
            if (u > 0.93f) return (0, 0, 0, 0); // the last moment is all dark
            float blink = age < 0.12f ? age / 0.12f : age > 0.95f && i < 3 ? 0 : 1;
            float flash = age > 0.3f ? MathF.Max(0, 1 - (age - 0.3f) / 0.38f) : 0;
            return (blink, flash, far[i], side[i] * (n == 0 ? 1 : -1));
        }
        return (0, 0, 0, 0);
    }

    /// <summary>The panel's part, under the clock and the buttons.</summary>
    private void DrawEntrancePanel(Simulation sim)
    {
        if (!EntranceOn(sim, 0, out Entrance entrance, out float t)) return;
        int w = _view.Width, h = _view.Height;
        float s = entrance.Seconds, last = entrance.Last, beat = Beat(MathF.Min(t, last), s, out _), all = Math.Clamp(t / last, 0, 1);
        // The big letters are made at the call, so that the landing does not wait for them.
        EntranceTitle(w);
        if (entrance.Kind is not (FallKind or DigKind)) Blackout(sim, entrance, t, w, h);
        // The edges close in with the heart.
        if (entrance.Waiting && !_profile.SoftEntrance)
        {
            int deep = (int)((_view.Wide ? 0.1f : 0.08f) * Math.Max(w, h) * (0.5f + 0.5f * all + 0.4f * beat));
            Color red = Blood with { A = (byte)(255 * Math.Clamp((0.12f + 0.35f * all) * (0.35f + 0.65f * beat), 0, 1)) };
            Raylib.DrawRectangleGradientV(0, 0, w, deep, red, Blood with { A = 0 });
            Raylib.DrawRectangleGradientV(0, h - deep, w, deep, Blood with { A = 0 }, red);
            Raylib.DrawRectangleGradientH(0, 0, deep, h, red, Blood with { A = 0 });
            Raylib.DrawRectangleGradientH(w - deep, 0, deep, h, Blood with { A = 0 }, red);
        }
        if (!entrance.Waiting)
        {
            float gone = t - last, shown = Math.Clamp(gone / 0.12f, 0, 1) * (1 - Part(gone, 1.7f, 2.2f));
            // One under the other when two came: side by side they would be tiny on an upright phone.
            float times = EntranceTitle(w), middle = h * (_view.Wide ? 0.76f : 0.72f) - (_bossNames.Length - 1) * 24;
            int tall = (int)(10 * times) + 8, half = (int)(w / 2 * Ease(Math.Clamp(gone / 0.16f, 0, 1)));
            Color band = Color.Black with { A = (byte)(200 * shown) }, ink = Mix(Danger, Color.White, 1 - Math.Clamp(gone / 0.3f, 0, 1)) with { A = (byte)(255 * shown) };
            foreach (string name in _bossNames)
            {
                Raylib.DrawRectangleGradientH(w / 2 - half, (int)middle - 4, half, tall, Color.Black with { A = 0 }, band);
                Raylib.DrawRectangleGradientH(w / 2, (int)middle - 4, half, tall, band, Color.Black with { A = 0 });
                _titleFont.Draw(name, (w - GameFont.Width(name) * times) / 2, middle, ink);
                middle += tall;
            }
        }
    }

    /// <summary>Makes the letters of the big names, all of one size, and gives how large they are.</summary>
    private float EntranceTitle(int width)
    {
        float times = _view.Wide ? _bossNames.Length > 1 ? 1.85f : 2.4f : _bossNames.Length > 1 ? 1.45f : 1.9f;
        foreach (string name in _bossNames) times = MathF.Min(times, (width - 76f) / GameFont.Width(name));
        _titleFont.Fit(_view.Scale, times);
        return times;
    }

    /// <summary>Who is coming and how long it takes, under the clock and the life of the bosses that are already here. Gives where it ends.</summary>
    private int DrawEntranceName(Simulation sim, int y)
    {
        if (sim.AnyDecision || !EntranceOn(sim, 0, out Entrance entrance, out float t) || !entrance.Waiting) return y;
        int w = _view.Width;
        float beat = Beat(MathF.Min(t, entrance.Last), entrance.Seconds, out _), all = Math.Clamp(t / entrance.Last, 0, 1);
        Vector2 hero = _looks[sim.Local].Shown;
        int next = entrance.Landed;
        // The name is found letter by letter.
        float from = next > 0 ? entrance.Bosses[next - 1].Land : 0, known = Math.Clamp((t - from) / (entrance.Bosses[next].Land - from) * 1.15f, 0, 1);
        int tick = (int)(t * 12);
        if (tick != _scrambleTick || next != _scrambleOf)
        {
            (_scrambleTick, _scrambleOf) = (tick, next);
            string name = _content.Enemies[entrance.Bosses[next].Type].Name.ToUpperInvariant();
            _scramble = string.Create(name.Length, (name, tick, known), static (to, from) =>
            {
                for (int i = 0; i < to.Length; i++)
                    to[i] = from.name[i] == ' ' || Chance(i, 5, 51) < from.known ? from.name[i] : "#%&$@?!<>"[(int)(Chance(i, from.tick, 52) * 8.99f)];
            });
        }
        int long_ = Math.Min(150, w - 60);
        Heading(_scramble, w / 2, y, Danger);
        Raylib.DrawRectangle((w - long_) / 2 - 1, y + 14, long_ + 2, 6, Color.Black);
        Raylib.DrawRectangleRec(new Rectangle((w - long_) / 2f, y + 15, long_ * all, 4), beat > 0.5f ? Spark : Danger);
        bool inside = false;
        foreach (Coming c in entrance.Bosses) inside |= t < c.Land && Vector2.Distance(hero, c.At) < sim.Combat.BossEntranceSafe;
        if (!inside || t <= 0.3f) return y + 24;
        Heading(_content.Text("moveAway"), w / 2, y + 25, beat > 0.35f ? Ui.Gold : Danger);
        return y + 41;
    }

    /// <summary>All but a circle around the hero goes dark, and the eyes shine through it.</summary>
    private void Blackout(Simulation sim, Entrance entrance, float t, int w, int h)
    {
        float s = entrance.Seconds, lastLand = entrance.Last;
        float dark, flash = 0;
        // Fails twice, then goes.
        if (t < 0.18f) dark = 0.7f; else if (t < 0.42f) dark = 0.1f; else if (t < 0.6f) dark = 0.8f; else if (t < 0.8f) dark = 0.2f;
        else dark = 0.8f + 0.17f * Math.Clamp(t / s, 0, 1);
        for (int n = 0; n < entrance.Bosses.Count; n++)
        {
            float u = 1 - (entrance.Bosses[n].Land - t) / s;
            if (t < entrance.Bosses[n].Land) flash = MathF.Max(flash, StalkAt(u, s, n).Flash);
        }
        if (t >= entrance.Bosses[0].Land && entrance.Bosses.Count > 1 && t < lastLand) dark = 0.55f;
        dark *= 1 - 0.62f * flash;
        // Without the strong effects there is only a dusk that does not blink, and the eyes in it.
        bool soft = _profile.SoftEntrance;
        if (soft) dark = 0.35f * Math.Clamp(t / 1.2f, 0, 1);
        if (t >= lastLand) return;
        Vector2 hero = Screen(_looks[sim.Local].Shown, 10);
        float inner = Math.Min(w, h) * (_view.Wide ? 0.17f : 0.24f), outer = inner * 2.3f;
        if (!soft && t > s - 0.45f && t < s) { inner *= 0.55f; outer = inner * 1.8f; dark = 0.985f; }
        const int rings = 22;
        for (int i = 0; i < rings; i++)
        {
            float a = inner + (outer - inner) * i / rings, b = inner + (outer - inner) * (i + 1) / rings;
            Raylib.DrawRing(hero, a, b, 0, 360, 48, Night with { A = (byte)(255 * dark * Ease((i + 0.5f) / rings)) });
        }
        Raylib.DrawRing(hero, outer, (w + h) * 1.5f, 0, 360, 48, Night with { A = (byte)(255 * dark) });
        for (int n = 0; n < entrance.Bosses.Count; n++)
        {
            (int type, Vector2 at, float land) = entrance.Bosses[n];
            if (t >= land) continue;
            float u = 1 - (land - t) / s;
            (float eyes, _, float far, float side) = StalkAt(u, s, n);
            if (eyes <= 0) continue;
            Vector2 back = _stage.Chasing ? -ChaseBack : -Vector2.UnitY, right = new(-back.Y, back.X), place = at + back * far + right * side;
            float high = _enemies[type].Height * 0.66f;
            Vector3 mid = At(place, high);
            float unit = Vector2.Distance(_stage.Project(mid), _stage.Project(mid + _stage.Right * 6));
            Vector2 m = _stage.Project(mid);
            for (int k = -1; k <= 1; k += 2)
            {
                Vector2 e = m + new Vector2(k * unit * 1.05f, 0);
                Raylib.DrawCircleGradient(e, unit * 2.2f, Blood with { A = 130 }, Blood with { A = 0 });
                // Slanted, angry.
                Raylib.DrawTriangle(e + new Vector2(k * unit * 0.75f, -unit * 0.5f * eyes), e + new Vector2(-k * unit * 0.6f, unit * 0.12f), e + new Vector2(k * unit * 0.35f, unit * 0.42f), Hot);
                Raylib.DrawTriangle(e + new Vector2(k * unit * 0.35f, unit * 0.42f), e + new Vector2(-k * unit * 0.6f, unit * 0.12f), e + new Vector2(k * unit * 0.75f, -unit * 0.5f * eyes), Hot);
                Raylib.DrawCircleV(e + new Vector2(k * unit * 0.2f, 0), unit * 0.17f, Spark);
            }
        }
    }
}
