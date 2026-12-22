using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Arch.Core;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>The Phase 0 app. The platform entry point owns the loop and calls <see cref="Frame"/>.</summary>
public sealed class GameApp : IDisposable
{
    private const int MaxCatchUpSteps = 5;
    private static readonly Color Background = new(12, 14, 34, 255);
    private static readonly Color TextColor = new(168, 236, 224, 255);
    private static readonly QueryDescription Motes = new QueryDescription().WithAll<Mote>();

    private readonly FixedStep _clock = new(Simulation.StepSeconds, MaxCatchUpSteps);
    private readonly InputReader _input = new();
    private readonly DebugStats _stats = new();
    private readonly Atlas _atlas;
    private readonly SpriteInfo _monster, _floor, _stickBase, _stickKnob;
    private readonly SpriteInfo[] _motes;
    private readonly string _hint;
    private readonly Simulation _simulation;

    private RenderTexture2D _target;
    private PixelViewport _view;
    private Sound? _tap;
    private bool _hasMoved;

    /// <summary>Requires an open raylib window.</summary>
    public GameApp(ulong seed)
    {
        _atlas = new Atlas("assets/sprites/atlas.json");
        _monster = _atlas.Get("ember_walk");
        _floor = _atlas.Get("floor");
        _stickBase = _atlas.Get("stick_base");
        _stickKnob = _atlas.Get("stick_knob");
        _motes = [_atlas.Get("mote_cyan"), _atlas.Get("mote_violet"), _atlas.Get("mote_lime")];
        _hint = LoadString("hint_move");
        UpdateViewport();
        _simulation = new Simulation(seed, new Vector2(_view.Width, _view.Height));
    }

    /// <summary>Browsers only allow sound after a user gesture, so audio opens on demand.</summary>
    public void StartAudio()
    {
        if (_tap is not null) return;
        Raylib.InitAudioDevice();
        _tap = Raylib.LoadSound("assets/audio/tap.wav");
        Raylib.PlaySound(_tap.Value);
    }

    /// <summary>Call when the window or tab loses or regains attention.</summary>
    public void ClearInput()
    {
        _input.Clear();
        _clock.Reset();
    }

    public void Frame(double nowSeconds)
    {
        long started = Stopwatch.GetTimestamp();
        UpdateViewport();
        InputSnapshot input = _input.Read(_view);
        if (_input.Pressed && _tap is { } tap) Raylib.PlaySound(tap);
        _hasMoved |= input.Move != Vector2.Zero;

        int steps = _clock.Advance(nowSeconds);
        for (int i = 0; i < steps; i++) _simulation.Step(input);

        DrawWorld(_clock.Alpha);
        Raylib.BeginDrawing();
        Raylib.ClearBackground(Color.Black);
        // Render textures are stored bottom-up, hence the negative source height.
        Raylib.DrawTexturePro(_target.Texture,
            new Rectangle(0, 0, _view.Width, -_view.Height),
            new Rectangle(_view.OffsetX, _view.OffsetY, _view.Width * _view.Scale, _view.Height * _view.Scale),
            Vector2.Zero, 0, Color.White);
        double cpu = Stopwatch.GetElapsedTime(started).TotalSeconds;
        Raylib.EndDrawing();
        _stats.Frame(nowSeconds, cpu, _simulation.World.Size, _view);
    }

    private void UpdateViewport()
    {
        PixelViewport view = PixelViewport.Fit(Raylib.GetRenderWidth(), Raylib.GetRenderHeight());
        if (view == _view) return;
        bool newSize = view.Width != _view.Width || view.Height != _view.Height;
        _view = view;
        if (!newSize) return;
        if (_target.Id != 0) Raylib.UnloadRenderTexture(_target);
        _target = Raylib.LoadRenderTexture(view.Width, view.Height);
        Raylib.SetTextureFilter(_target.Texture, TextureFilter.Point);
        _simulation?.Resize(new Vector2(view.Width, view.Height));
    }

    private void DrawWorld(float alpha)
    {
        Raylib.BeginTextureMode(_target);
        Raylib.ClearBackground(Background);
        for (int y = 0; y < _view.Height; y += _floor.H)
            for (int x = 0; x < _view.Width; x += _floor.W)
                _atlas.Draw(_floor, FloorVariant(x / _floor.W, y / _floor.H), x, y);

        int moteFrame = (int)(_simulation.StepCount / 12 % _motes[0].Frames);
        foreach (ref Chunk chunk in _simulation.World.Query(in Motes))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Mote> motes = chunk.GetSpan<Mote>();
            for (int i = 0; i < chunk.Count; i++)
                DrawCentered(_motes[motes[i].Variant], moteFrame, previous[i].Value, positions[i].Value, alpha);
        }

        World world = _simulation.World;
        ref Player player = ref world.Get<Player>(_simulation.Player);
        DrawCentered(_monster, (int)(player.WalkTime * 9) % _monster.Frames,
            world.Get<PreviousPosition>(_simulation.Player).Value,
            world.Get<Position>(_simulation.Player).Value, alpha, player.FacingLeft);

        if (_input.StickActive)
        {
            DrawCentered(_stickBase, 0, _input.StickOrigin);
            DrawCentered(_stickKnob, 0, _input.StickOrigin + _input.StickOffset);
        }
        // raylib's built-in 10px bitmap font stands in until Phase 1 brings our own.
        DrawLabel(_stats.Line1, 4, 4);
        DrawLabel(_stats.Line2, 4, 15);
        if (!_hasMoved) DrawLabel(_hint, (_view.Width - Raylib.MeasureText(_hint, 10)) / 2, _view.Height / 2 + 24);
        Raylib.EndTextureMode();
    }

    private static void DrawLabel(string text, int x, int y)
    {
        Raylib.DrawText(text, x + 1, y + 1, 10, Color.Black);
        Raylib.DrawText(text, x, y, 10, TextColor);
    }

    private void DrawCentered(SpriteInfo sprite, int frame, Vector2 from, Vector2 to, float alpha, bool flipX = false) =>
        DrawCentered(sprite, frame, Vector2.Lerp(from, to, alpha), flipX);

    private void DrawCentered(SpriteInfo sprite, int frame, Vector2 center, bool flipX = false) =>
        _atlas.Draw(sprite, frame,
            (int)MathF.Floor(center.X + 0.5f) - sprite.W / 2,
            (int)MathF.Floor(center.Y + 0.5f) - sprite.H / 2, flipX);

    private int FloorVariant(int x, int y)
    {
        uint hash = (uint)(x * 73856093 ^ y * 19349663);
        hash = (hash ^ hash >> 13) * 0x5bd1e995;
        uint roll = (hash >> 16) % 10;
        return roll < (uint)_floor.Frames ? (int)roll : 0;
    }

    private static string LoadString(string key)
    {
        const string path = "content/strings.json";
        Dictionary<string, string>? strings =
            JsonSerializer.Deserialize(File.ReadAllText(path), EngineJson.Default.DictionaryStringString);
        return strings is not null && strings.TryGetValue(key, out string? text)
            ? text : throw new InvalidDataException($"{path}: missing field '{key}'");
    }

    public void Dispose()
    {
        if (_tap is { } tap)
        {
            Raylib.UnloadSound(tap);
            Raylib.CloseAudioDevice();
        }
        Raylib.UnloadRenderTexture(_target);
        _atlas.Dispose();
        _simulation.Dispose();
    }
}
