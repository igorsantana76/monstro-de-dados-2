using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The end of a run lost: everything stops, the camera comes round to the hero's face, the colour drains from all the rest, and the hero falls.
// It is only a drawing. The simulation is over, and in co-op it is over for everybody, so nothing here can change it.
public sealed partial class GameApp
{
    private readonly GameFont _titleFont = new(), _jokeFont = new();
    private readonly Random _words = new(); // for the screen only; the run has its own
    private int _phrase, _joke;
    private bool _falling;
    private float _fallAge;
    private (float Distance, float Height, float Pitch, float Yaw, float Fov) _fallFrom;

    /// <summary>For automated checks: from 0 to 1, how far the last scene has gone, and past 1 while it waits; null when it is not on.</summary>
    public float? Falling => _falling ? _fallAge / _content.Graphics.FallSeconds : null;
    /// <summary>For automated checks: how many of the group are down.</summary>
    public int Fallen => _sim?.Players.Count(p => p.Downed) ?? 0;
    /// <summary>For automated checks: the hero dies in the next step, and the scene opens this many seconds in.</summary>
    public void Kill(float at = 0)
    {
        _sim?.CheatDie();
        _fallStart = at;
    }

    /// <summary>For automated checks: the words of the last scene.</summary>
    public (string Phrase, string Joke) LastWords => (_content.Text($"fallPhrase{_phrase}"), _content.Text($"fallJoke{_joke}"));

    private float _fallStart;

    /// <summary>One of the numbered texts, never the same twice in a row. Ajustes edits them, and a new one only needs the next number.</summary>
    private int AnotherText(string id, int last)
    {
        int count = 0;
        while (_content.Strings.ContainsKey($"{id}{count + 1}")) count++;
        if (count < 2) return count;
        int next = _words.Next(1, last > 0 ? count : count + 1);
        return last > 0 && next >= last ? next + 1 : next;
    }

    /// <summary>The run is over: straight to the numbers, or first the fall of the hero.</summary>
    private void FinishRun(Simulation sim)
    {
        int earlier = _missionGold, finished = _profile.Finish(sim, _content);
        (_earned, _runGold) = (earlier + finished, Profile.RunGold(sim, _content));
        Persist();
        bool fell = sim.Player.Hp <= 0 || sim.Player.Downed;
        (_ending, _feasting) = ("", false);
        if (_content.Graphics.FallSeconds <= 0 || _scene != Scene.Play || !fell && sim.Outcome != Outcome.Won) { ShowResult(sim); return; }
        if (!fell) { BeginFeast(leaving: true); return; }
        (_falling, _fallAge, _fallStart) = (true, _fallStart, 0);
        _fallFrom = CameraNow();
        _input.Clear();
        (_phrase, _joke) = (AnotherText("fallPhrase", _phrase), AnotherText("fallJoke", _joke));
        if (sim.Outcome == Outcome.Lost) _ending = LastWords.Phrase;
        Play("lose");
    }

    /// <summary>What the result says of a run lost with its scene: the same phrase. Empty for any other end.</summary>
    private string _ending = "";

    /// <summary>One of the two scenes is on, the fall or the feast: nothing is played, and only its button answers.</summary>
    private bool Staged => _falling || _feasting;

    /// <summary>Where the camera in use stands, for a scene to set out from there.</summary>
    private (float Distance, float Height, float Pitch, float Yaw, float Fov) CameraNow()
    {
        Graphics g = _content.Graphics;
        return ChaseView
            ? (_view.Wide ? g.ChaseDistance : g.ChaseDistanceTall, g.ChaseHeight, _chasePitch, _chaseYaw, ChaseLens)
            : (SeenWidth(g) * _view.Height / _view.Width / 2 / MathF.Tan(g.CameraFov * MathF.PI / 360), 6, g.CameraPitch, 0, g.CameraFov);
    }

    /// <summary>The way on from a scene, which never ends by itself: a touch anywhere else does nothing, for whoever was still playing.</summary>
    /// <param name="beside">There is another way out, at its left or, upright, above it.</param>
    private bool GoesOn(float since, bool beside = false)
    {
        if (since < _content.Graphics.FallSkip) return false;
        (int w, int height, int y) = SceneButton();
        return _ui.Button(beside && _view.Wide ? _view.Width / 2 + 3 : (_view.Width - w) / 2, y, w, height, _content.Text("resume"), Ui.Gold) || Raylib.IsKeyPressed(KeyboardKey.Enter);
    }

    /// <summary>In the scene of a beaten map: leaving with the win, in place of going on.</summary>
    private bool LeavesWon(float since)
    {
        if (since < _content.Graphics.FallSkip) return false;
        (int w, int height, int y) = SceneButton();
        return _ui.Button(_view.Wide ? _view.Width / 2 - 3 - w : (_view.Width - w) / 2, _view.Wide ? y : y - height - 5, w, height, _content.Text("quitWon"));
    }

    private (int Width, int Height, int Y) SceneButton()
    {
        int height = _view.Wide ? 24 : 30;
        return (Math.Min(_view.Width / (_view.Wide ? 2 : 1) - (_view.Wide ? 12 : 40), _view.Wide ? 140 : 180), height, _view.Height - height - (_view.Wide ? 6 : 14));
    }

    private void ShowResult(Simulation sim)
    {
        // With a scene, its sound has already been heard.
        if (!Staged) Play(sim.Outcome == Outcome.Won ? "win" : "lose");
        _falling = _feasting = _leaving = false;
        _scene = Scene.Result;
    }

    private static float Part(float at, float from, float to) => Ease(Math.Clamp((at - from) / (to - from), 0, 1));

    /// <summary>
    /// One film for every view: down in front of the hero, a little to the side, closer and closer, and then slowly on. The camera in use glides into it
    /// in the first third, by the shorter way round, and from there on there is no telling which view the run had.
    /// </summary>
    private void FallCamera(Graphics g, Simulation sim, Vector2 focus)
    {
        float t = _fallAge / g.FallSeconds, near = Part(t, 0.05f, 0.62f), into = Part(t, 0.02f, 0.34f);
        float face = sim.Player.Yaw * 180 / MathF.PI + 32, turn = MathF.IEEERemainder(face - _fallFrom.Yaw, 360);
        // The killer stays in the picture beside the hero.
        Vector2 shown = sim.KillerAt is { } killer ? Vector2.Lerp(focus, killer, 0.4f) : focus;
        float apart = sim.KillerAt is { } at2 ? Vector2.Distance(focus, at2) : 0;
        float far = MathF.Max(_view.Wide ? g.ChaseDistance : g.ChaseDistanceTall, apart * 0.55f), wide = ChaseLens;
        // The film itself...
        float distance = Mix(far * 0.85f, far * g.FallZoom, near), pitch = Mix(30, 17, near), height = Mix(g.ChaseHeight, _view.Wide ? 9 : 12, near), side = MathF.CopySign(60, turn) * (near - 1) + t * 7;
        // ...and the way into it.
        _stage.Chase(At(shown, Mix(_fallFrom.Height, height, into)), Mix(_fallFrom.Distance, distance, into), Mix(_fallFrom.Pitch, pitch, into),
            _fallFrom.Yaw + (turn + side) * into, Mix(_fallFrom.Fov, wide, into), Sight, _content.View.InkEnd);

        static float Mix(float a, float b, float t) => a + (b - a) * t;
    }

    /// <summary>One frame of the scene, in place of the run.</summary>
    private void DrawFall(Simulation sim)
    {
        Graphics g = _content.Graphics;
        _fallAge += _delta;
        DrawWorld(sim, 1);
        // Names, numbers and bars belong to the run, and that has ended.
        Rlgl.DrawRenderBatchActive();
        Raylib.ClearBackground(Color.Blank);

        // The grey leaves the hero as a circle, slowly at first, and reaches the horizon and then the sky.
        float grey = Math.Clamp(_fallAge / MathF.Max(0.1f, g.FallGray), 0, 1);
        _stage.Drain = new Vector3(MathF.Pow(2600, grey), Part(grey, 0.5f, 1), 1 - 0.34f * grey);
        _stage.Mood = Vector3.Lerp(_stage.Mood, Vector3.One, grey);
        _stage.Flash = MathF.Max(0, 0.7f - _fallAge * 4);

        int w = _view.Width, h = _view.Height;
        float t = _fallAge / g.FallSeconds, bar = Part(t, 0, 0.16f) * h * (_view.Wide ? 0.1f : 0.12f);
        Raylib.DrawRectangleRec(new Rectangle(0, 0, w, bar), Color.Black);
        Raylib.DrawRectangleRec(new Rectangle(0, h - bar, w, bar + 1), Color.Black);

        float shown = Part(t, 0.45f, 0.58f);
        if (shown > 0 && sim.Outcome == Outcome.Lost)
        {
            (string text, string joke) = LastWords;
            float times = MathF.Min(_view.Wide ? 2.6f : 2, (w - 14f) / GameFont.Width(text)), wide = GameFont.Width(text) * times;
            float middle = h * (_view.Wide ? 0.66f : 0.73f), grown = w * 0.5f * Part(t, 0.45f, 0.7f);
            _titleFont.Fit(_view.Scale, times);
            Raylib.DrawRectangleGradientH((int)(w / 2f - grown), (int)middle - 4, (int)grown, (int)(10 * times) + 8, Color.Blank, Color.Black with { A = 190 });
            Raylib.DrawRectangleGradientH(w / 2, (int)middle - 4, (int)grown, (int)(10 * times) + 8, Color.Black with { A = 190 }, Color.Blank);
            _titleFont.Draw(text, (w - wide) / 2, middle, Danger with { A = (byte)(255 * shown) });
            // Under the black band above and clear of the camera of the phone.
            const float small = 0.85f;
            var lines = GameFont.Wrap(joke, (int)((w - 16) / small));
            _jokeFont.Fit(_view.Scale, small);
            float line = bar + (_view.Wide ? 5 : 8);
            foreach (string words in lines) { _jokeFont.Draw(words, (w - GameFont.Width(words) * small) / 2, line, new Color((byte)205, (byte)210, (byte)228, (byte)(255 * Part(t, 0.5f, 0.6f)))); line += 10 * small; }
        }

        if (GoesOn(_fallAge)) { Play("tap"); ShowResult(sim); }
    }

    /// <summary>The hero staggers, drops to the floor and comes apart in data, the only thing left with colour.</summary>
    private void DrawFalling(PlayerState p, Dressed hero, Vector2 focus, Color aura)
    {
        float t = _fallAge / _content.Graphics.FallSeconds, held = AnimationClock.Hold(_fallAge, AnimationStep);
        float drop = Math.Clamp((t - 0.2f) / 0.2f, 0, 1), bounce = t > 0.4f ? MathF.Max(0, MathF.Sin((t - 0.4f) * 34)) * MathF.Exp(-(t - 0.4f) * 26) : 0;
        float lean = 0.16f * MathF.Sin(MathF.Min(t / 0.2f, 1) * MathF.PI * 0.5f) + (1.42f - 0.16f) * drop * drop - bounce * 0.2f;
        // Backwards onto the floor, so the face stays in sight.
        Matrix4x4 world = Matrix4x4.CreateRotationX(-lean) * Matrix4x4.CreateRotationY(p.Yaw) * Matrix4x4.CreateTranslation(At(focus, 3 * drop + bounce * 5));
        _stage.InColour = true;
        Add(hero, world, [new Play(hero.Body.Clip("lose", "idle"), held, 1)], new Look(Color.White, MathF.Max(0, 0.9f - _fallAge * 3), 0, 1, Surface.Hero));
        // Pieces of data rise from the body and go out.
        float loose = Part(t, 0.4f, 0.6f);
        if (loose > 0)
            for (int i = 0; i < 44; i++)
            {
                float life = (_fallAge * (0.24f + 0.2f * Chance(i, 1, 5)) + Chance(i, 2, 5)) % 1, turn = Chance(i, 3, 5) * MathF.Tau + life * 1.6f;
                float side = hero.Height * (0.12f + 0.5f * Chance(i, 4, 5)) * (1 - life * 0.4f), size = (1.7f - 1.5f * life) * loose;
                _stage.Cube(At(focus + new Vector2(MathF.Sin(turn), MathF.Cos(turn)) * side, 3 + life * 46), new Vector3(size), i % 3 == 0 ? Color.White : aura, 1, turn * 3, turn * 2);
            }
        _stage.InColour = false;
        // The fall raises dust, once.
        if (drop >= 1 && t - _delta / _content.Graphics.FallSeconds < 0.4f)
        {
            _particles.Burst(At(focus, 2), 26, 70, Ash, 2.4f);
            if (!_profile.NoShake) _shake = 0.35f;
        }
        _stage.Lamp(At(focus, 24), 90, Color.White, 0.5f + 0.7f * Part(t, 0.1f, 0.5f));
    }

    /// <summary>In the last scene, whoever stands between the camera and the hero is almost not there.</summary>
    private float FallOpacity(Vector2 at, float radius)
    {
        Vector2 focus = _looks[_sim!.Local].Shown, eye = new(_stage.Eye.X, _stage.Eye.Z), way = focus - eye;
        float along = Math.Clamp(Vector2.Dot(at - eye, way) / MathF.Max(1, way.LengthSquared()), 0, 1), near = Vector2.Distance(at, eye + way * along) - radius;
        float hidden = 1 - Math.Clamp((near - 2) / 10, 0, 1);
        if (along >= 1) hidden *= 0.5f; // behind the hero, it is only in the way when it stands on the same spot
        return 1 - hidden * (_feasting ? FeastNear : Part(_fallAge / _content.Graphics.FallSeconds, 0.02f, 0.3f));
    }
}
