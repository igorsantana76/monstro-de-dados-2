using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// A beaten map is a scene (decision 85): the boss comes apart in light, slowly, and the camera goes round to the hero, who celebrates among rays and
// paper. The run stands still meanwhile (Game.Core/Journey.cs) and goes on when everybody touched "Continuar". Whoever leaves victorious by the
// portal sees the second half of it on the way to the numbers.
public sealed partial class GameApp
{
    private static readonly Color[] Papers = [new(255, 216, 80, 255), new(255, 96, 120, 255), new(96, 200, 255, 255), new(140, 235, 120, 255), new(200, 130, 255, 255), new(255, 255, 255, 255)];

    private bool _feasting, _leaving, _answeredFeast, _cheered;
    private float _feastAge;
    private Vector2? _feastBoss;
    /// <summary>What beating this map opened, in words; empty when it had been beaten before.</summary>
    private string _opened = "";

    /// <summary>For automated checks: seconds into the scene of a beaten map; null when it is not on.</summary>
    public float? Feasting => _feasting ? _feastAge : null;

    /// <summary>Seconds of the scene that belong to the boss.</summary>
    private float BossPart => _feastBoss is null ? 0 : _content.Graphics.FeastBoss;
    /// <summary>From 0 to 1, how far the camera is on its way to the hero.</summary>
    private float FeastNear => Part(_feastAge, BossPart, BossPart + 0.9f);

    private float _feastStart;

    /// <summary>For automated checks: the bosses come and fall at once, and the scene opens this many seconds in.</summary>
    public void BeatBosses(float at = 0)
    {
        if (_sim is not { } sim) return;
        sim.Immortal = true;
        sim.CheatObjective();
        sim.CheatBoss();
        FastForward(0.5f);
        for (int i = 0; i < 600 && !sim.Cheering; i++)
        {
            foreach (Arch.Core.Entity boss in sim.Bosses) if (sim.World.IsAlive(boss)) sim.AddHit(boss, 1e9f, false, false);
            if (sim.Decision is not null) sim.Choose(0);
            sim.Step(default);
        }
        _feastStart = at;
    }

    /// <summary>What the person has now and did not have before. Called before the win is written down.</summary>
    private string Opens(Simulation sim)
    {
        int map = sim.Beaten[^1], difficulty = sim.DifficultyIndex;
        if (_profile.IsCleared(_content.Maps[map].Id, difficulty)) return "";
        bool reached = map + 1 < _content.Maps.Length && _profile.MapReached(_content, map + 1);
        if (difficulty > 0 && map + 1 < _content.Maps.Length && !reached) return _content.Text("opened", _content.Maps[map + 1].Name);
        return difficulty + 1 < _content.Difficulties.Length ? _content.Text("opened", $"{_content.Maps[map].Name} - {_content.Difficulties[difficulty + 1].Name}") : "";
    }

    private void BeginFeast(bool leaving)
    {
        (_feasting, _leaving, _feastAge, _answeredFeast, _cheered) = (true, leaving, _feastStart, false, false);
        _feastStart = 0;
        _feastBoss = leaving || _content.Graphics.FeastBoss <= 0 ? null : _sim!.CheerBoss;
        _fallFrom = CameraNow();
        if (leaving) _opened = "";
        _input.Clear();
        _shake = 0;
        if (_feastBoss is not null) Play("bossfell");
    }

    /// <summary>Towards the boss first, without turning, and then round to the hero's face and slowly on.</summary>
    private void FeastCamera(Graphics g, Simulation sim, Vector2 focus)
    {
        float far = _view.Wide ? g.ChaseDistance : g.ChaseDistanceTall, wide = ChaseLens, near = FeastNear, boss = _feastBoss is null ? 0 : Part(_feastAge, 0, 0.45f);
        Vector2 middle = Vector2.Lerp(focus, _feastBoss ?? focus, 0.75f * boss * (1 - near));
        // A boss that falls far away is still in the picture.
        float back = _feastBoss is { } at ? MathF.Max(far, Vector2.Distance(at, focus) * 0.9f) : far;
        float distance = Mix(Mix(_fallFrom.Distance, back, boss), far * g.FeastZoom, near), pitch = Mix(Mix(_fallFrom.Pitch, 32, boss), 11, near);
        float face = sim.Player.Yaw * 180 / MathF.PI - 24 + 6 * MathF.Max(0, _feastAge - BossPart), turn = MathF.IEEERemainder(face - _fallFrom.Yaw, 360);
        _stage.Chase(At(middle, Mix(_fallFrom.Height, _view.Wide ? 21 : 12, near)), distance, pitch, _fallFrom.Yaw + turn * near, Mix(_fallFrom.Fov, wide, MathF.Max(boss, near)), Sight, _content.View.InkEnd);

        static float Mix(float a, float b, float t) => a + (b - a) * t;
    }

    /// <summary>The hero dances in front of the rays, under falling paper.</summary>
    private void DrawFeasting(PlayerState p, Dressed hero, Vector2 focus, Color aura)
    {
        float held = AnimationClock.Hold(_feastAge, AnimationStep), near = FeastNear, party = MathF.Max(0, _feastAge - BossPart);
        float hop = MathF.Abs(MathF.Sin(party * 5)) * 2.4f * near;
        Matrix4x4 world = Matrix4x4.CreateRotationY(p.Yaw) * Matrix4x4.CreateTranslation(At(focus, hop));
        Add(hero, world, [new Play(hero.Body.Clip("win", "idle"), held, near), new Play(hero.Body.Clip("idle"), held, 1 - near), new Play(hero.Body.Clips.GetValueOrDefault("always"), held, 1, true)], new Look(Color.White, 0, 0, 1, Surface.Hero));
        _stage.Lamp(At(focus, 24), 100, Ui.Gold, 0.5f + 0.9f * near);
        if (near <= 0) return;
        Graphics g = _content.Graphics;
        Vector3 heart = At(focus, hero.Height * 0.5f), away = Vector3.Normalize(new Vector3(heart.X - _stage.Eye.X, 0, heart.Z - _stage.Eye.Z)), side = Vector3.Normalize(Vector3.Cross(away, Vector3.UnitY));
        if (g.FeastRays > 0 && p.Index == _sim!.Local)
            for (int i = 0; i < 14; i++)
            {
                float turn = i * MathF.Tau / 14 + _feastAge * 0.25f, reach = (i % 2 == 0 ? 70 : 48) * near;
                Vector3 way = side * MathF.Cos(turn) + Vector3.UnitY * MathF.Sin(turn), from = heart + away * 14;
                if (way.Y < -0.25f) continue; // into the ground
                _stage.Rod(from + way * 9, from + way * reach, i % 2 == 0 ? 3.4f : 2, i % 2 == 0 ? Ui.Gold : aura, g.FeastRays * near);
            }
        for (int i = 0; i < g.FeastConfetti; i++)
        {
            float fall = (party * (0.16f + 0.12f * Chance(i, 1, 8)) + Chance(i, 2, 8)) % 1, turn = Chance(i, 3, 8) * MathF.Tau, wide = 6 + 44 * Chance(i, 4, 8), sway = MathF.Sin(party * 3 + i) * 2.5f;
            // They come from above, and the first ones only then.
            if (party * (0.16f + 0.12f * Chance(i, 1, 8)) + Chance(i, 2, 8) < 1 && fall < 1 - party) continue;
            _stage.Cube(At(focus + new Vector2(MathF.Cos(turn) * wide + sway, MathF.Sin(turn) * wide), 72 * (1 - fall) + 0.5f), new Vector3(1.7f, 0.25f, 1.1f), Papers[i % Papers.Length], 1, party * 4 + i, party * 6 + i * 2);
        }
    }

    /// <summary>The light in which a boss goes, with what is left of its body falling apart inside (<see cref="EffectKind.Death"/>).</summary>
    private void DrawBossLight(Vector2 at, float age)
    {
        float t = Math.Clamp(age / BossPart, 0, 1.4f), burst = MathF.Max(0, 1 - MathF.Abs(t - 0.72f) / 0.28f), grown = Part(t, 0.1f, 0.75f);
        for (int i = 0; i < 9; i++)
        {
            float turn = i * MathF.Tau / 9 + i * i, tall = 0.25f + 0.75f * Chance(i, 5, 8), open = Part(t, 0.06f * i, 0.06f * i + 0.2f) * (1 - Part(t, 0.85f, 1.1f));
            Vector3 way = new(MathF.Cos(turn) * (1 - tall * 0.6f), tall, MathF.Sin(turn) * (1 - tall * 0.6f));
            _stage.Rod(At(at, 16), At(at, 16) + way * (30 + 90 * grown), 1.5f + 3 * grown, i % 3 == 0 ? Color.White : Fire, 0.6f * open);
        }
        if (burst > 0) _stage.Ball(At(at, 16), 8 + 46 * grown, Color.White, 0.5f * burst);
        _stage.Ring(At(at, 1), 10 + 100 * Part(t, 0.55f, 1.1f), Ui.Gold, 3, 0, 1 - Part(t, 0.7f, 1.1f));
        _stage.Lamp(At(at, 26), 220, Fire, 1.2f * (1 - Part(t, 0.8f, 1.2f)));
        if (!_profile.NoShake && !_profile.SoftEntrance) _stage.Flash = MathF.Max(_stage.Flash, 0.25f * burst * burst);
    }

    /// <summary>One frame of the scene, in place of the panel of the run.</summary>
    private void DrawFeast(Simulation sim)
    {
        if (!_feasting) BeginFeast(leaving: false);
        float before = _feastAge, boss = BossPart;
        _feastAge += _delta;
        if (_feastBoss is { } fell)
        {
            if (before < boss * 0.62f && _feastAge >= boss * 0.62f)
            {
                Play("blast");
                _particles.Burst(At(fell, 18), 90, 190, Ui.Gold, 3.4f, 1.6f);
                if (!_profile.NoShake) _shake = 0.5f;
            }
        }
        if (!_cheered && _feastAge >= boss) { _cheered = true; Play("win"); }
        _shake = MathF.Max(0, _shake - _delta);
        DrawWorld(sim, 1);
        if (_feastBoss is { } there && _feastAge < boss * 1.4f) DrawBossLight(there, _feastAge);
        // Names, numbers and bars belong to the run.
        Rlgl.DrawRenderBatchActive();
        Raylib.ClearBackground(Color.Blank);

        int w = _view.Width, h = _view.Height, mid = w / 2;
        float shown = Part(_feastAge, boss + 0.15f, boss + 0.55f);
        if (shown > 0)
        {
            string title = _content.Text("win");
            float grow = 1 + 0.5f * (1 - shown), times = MathF.Min(2.2f, (w - 14f) / GameFont.Width(title)), top = h * (_view.Wide ? 0.035f : 0.1f);
            _titleFont.Fit(_view.Scale, times);
            var lines = new List<(string Text, Color Color)> { ($"{sim.Area.Name} - {sim.Difficulty.Name}", Ui.Soft), ($"{_content.Text("time")} {Clock(sim.TotalTime)}   {_content.Text("kills")} {sim.Player.Kills}", Ui.Bright) };
            if (_opened != "") foreach (string line in GameFont.Wrap(_opened, w - 24)) lines.Add((line, Ui.Gold));
            int tall = (int)(10 * times) + 10 + lines.Count * 11;
            Color band = Color.Black with { A = (byte)(175 * shown) }, none = Color.Black with { A = 0 };
            Raylib.DrawRectangleGradientH(0, (int)top - 5, mid, tall + 6, none, band);
            Raylib.DrawRectangleGradientH(mid, (int)top - 5, w - mid, tall + 6, band, none);
            _titleFont.Draw(title, (w - GameFont.Width(title) * times) / 2, top - (grow - 1) * 20, Ui.Gold with { A = (byte)(255 * shown) });
            float y = top + 10 * times + 5;
            foreach ((string text, Color color) in lines) { _font.Draw(text, (w - GameFont.Width(text)) / 2f, y, color with { A = (byte)(255 * shown) }); y += 11; }
        }

        if (_answeredFeast)
        {
            // Somebody else is still looking.
            string left = $"{_content.Text("waitCheer")} {Math.Max(0, (int)MathF.Ceiling(sim.Content.Coop.CheerSeconds - sim.CheerAge))} s";
            int wide = GameFont.Width(left) + 14;
            Ui.Box(mid - wide / 2, h - 34, wide, 18, Ui.Panel, Ui.Border);
            _font.Center(left, mid, h - 29, Ui.Bright);
            return;
        }
        // Going on is first: it is what a controller starts on.
        bool on = GoesOn(_feastAge - boss, beside: !_leaving);
        if (!_leaving && LeavesWon(_feastAge - boss)) { LeaveRun(sim); return; }
        if (!on) return;
        Play("tap");
        if (_leaving) { ShowResult(sim); return; }
        Do(sim, CommandKind.GoOn);
        _answeredFeast = InCoop;
        _input.Clear();
        _clock.Reset();
    }
}
