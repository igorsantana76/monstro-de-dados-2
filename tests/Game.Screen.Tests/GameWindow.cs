using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.ExceptionServices;
using Game.Core.Net;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

[CollectionDefinition("window")]
public sealed class WindowCollection : ICollectionFixture<GameWindow>;

/// <summary>One hidden window for all tests. OpenGL belongs to one thread, so every call goes through that thread.</summary>
public sealed class GameWindow : IDisposable
{
    private readonly BlockingCollection<Action> _work = [];
    private readonly Thread _thread;

    public GameWindow()
    {
        _thread = new Thread(() => { foreach (Action action in _work.GetConsumingEnumerable()) action(); }) { IsBackground = true };
        _thread.Start();
        Do(() =>
        {
            Directory.SetCurrentDirectory(AppContext.BaseDirectory);
            Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
            Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
            Raylib.InitWindow(64, 64, "tests");
            if (!Raylib.IsWindowReady()) throw new InvalidOperationException("these tests need a screen; on a server run them with xvfb-run");
        });
    }

    private void Do(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        using var done = new ManualResetEventSlim();
        _work.Add(() =>
        {
            try { action(); } catch (Exception e) { failure = ExceptionDispatchInfo.Capture(e); }
            done.Set();
        });
        done.Wait();
        failure?.Throw();
    }

    /// <summary>Somebody who has chosen the first hero and played nothing.</summary>
    public const string Started = """{"version":2,"accountVersion":3,"comic":"brasito","panels":{"brasito":1}}""";

    /// <summary>Runs a test on a fresh game with a window of this size, in physical pixels.</summary>
    public void Play(int width, int height, Action<Player> test, string? save = null, bool touch = false, bool fits = false) => Do(() =>
    {
        // Without a save of its own, a test is played by somebody who has already chosen the first hero.
        var store = new MemorySave(save ?? Started);
        var platform = new TestPlatform { Touch = touch, Fits = fits };
        using var app = new GameApp(1, store, platform) { PretendSize = (width, height), Probe = new ScreenProbe() };
        test(new Player(app, store, platform));
    });

    /// <summary>The same game with one thread, and with several.</summary>
    public void PlayTwice(int width, int height, int threads, bool ahead, Action<Player, Player> test) => Do(() =>
    {
        MemorySave first = new(Started), second = new(Started);
        TestPlatform one = new(), many = new() { ForcedThreads = threads, Ahead = ahead };
        using var plain = new GameApp(1, first, one) { PretendSize = (width, height), Probe = new ScreenProbe() };
        using var busy = new GameApp(1, second, many) { PretendSize = (width, height), Probe = new ScreenProbe() };
        test(new Player(plain, first, one), new Player(busy, second, many));
    });

    /// <summary>Two games in the same window, on phones joined by a wire: the first one hosts. Changes are the rules of the host, as saved by Ajustes.</summary>
    public void PlayTogether(int width, int height, string changes, Action<Player, Player> test, string save) => Do(() =>
    {
        var (near, far) = Wire.Pair();
        TestPlatform one = new() { Line = near, Changes = new MemorySave(changes) }, two = new() { Line = far };
        MemorySave first = new(save), second = new(save.Replace("Ana", "Bia"));
        using var host = new GameApp(1, first, one) { PretendSize = (width, height), Probe = new ScreenProbe() };
        using var guest = new GameApp(1, second, two) { PretendSize = (width, height), Probe = new ScreenProbe() };
        test(new Player(host, first, one), new Player(guest, second, two));
    });

    public void Dispose()
    {
        Do(Raylib.CloseWindow);
        _work.CompleteAdding();
        _thread.Join();
        _work.Dispose();
    }
}

public sealed class MemorySave(string? text) : ISaveStore
{
    public string? Text => text;
    public string? Load() => text;
    public void Save(string value) => text = value;
}

/// <summary>Offers everything a browser offers, so every button is on the screen.</summary>
public sealed class TestPlatform : Platform
{
    /// <summary>The game everybody plays, without what is only for testing.</summary>
    public bool Release { get; set; }
    public override bool DevTools => !Release;
    /// <summary>Existing screen tests stay on one thread; tests about workers ask for more.</summary>
    public int? ForcedThreads { get; init; } = 1;
    public override int? ThreadsOverride => ForcedThreads;
    /// <summary>The rules beside the drawing, off like the threads.</summary>
    public bool? Ahead { get; init; } = false;
    public override bool? PlaysAheadOverride => Ahead;
    /// <summary>Workers are woken for any crowd, however small.</summary>
    public override int? ThreadsMinPoses => ForcedThreads > 1 ? 0 : null;
    public override int? ThreadsMinEnemies => ForcedThreads > 1 ? 0 : null;

    /// <summary>What was shown to be copied, and what the next file holds.</summary>
    public string Text { get; set; } = "";
    /// <summary>The keys held and the controllers in the hands of whoever plays, and what was asked of the motors.</summary>
    public HashSet<int> Keys { get; } = [];
    public List<PadState> Pads { get; } = [];
    public List<(int Pad, float Heavy, float Light)> Rumbles { get; } = [];
    public List<IReadOnlyList<(int Milliseconds, int Strength)>> Buzzes { get; } = [];
    public override bool KeyDown(int key) => Keys.Contains(key);
    public override void ReadPads(List<PadState> into) => into.AddRange(Pads);
    /// <summary>As on the Switch, whose controllers have lights with their number.</summary>
    public bool Lights { get; set; }
    public List<(int, int)> Swaps { get; } = [];
    public override bool PadLights => Lights;
    public override bool SwapPads(int one, int other) { Swaps.Add((one, other)); return true; }
    public override void Rumble(int pad, float heavy, float light, float seconds) => Rumbles.Add((pad, heavy, light));
    public override void VibratePhone(IReadOnlyList<(int Milliseconds, int Strength)> pulses) => Buzzes.Add(pulses);
    public override bool PhoneVibrates => Touch;
    public bool OwnProgram { get; set; }
    public bool Closed { get; private set; }
    public override bool CanQuit => OwnProgram;
    public override void Quit() => Closed = true;

    public override bool HasFullscreen => true;
    public override bool CanTurn => Touch;
    public bool? Turned { get; private set; }
    public override void Turn(bool wide) => Turned = wide;
    public override bool Fullscreen { get; set; }
    public override bool HasText => true;
    public override void Show(string title, string text) => Text = text;
    public bool Fits { get; init; }
    public override bool FitsGraphics => Fits;
    public override ISpeaker? Speaker { get; } = new TestSpeaker();
    public override bool HasFiles => true;
    public override void OpenFile(Action<string> done) => done(Text);
    public ITransport? Line { get; init; }
    public override ITransport? Transport => Line ?? _nobody;
    private readonly Nobody _nobody = new();
    public string Typed { get; set; } = "";
    public override void Ask(string title, string value, Action<string> done) => done(Typed);
}

/// <summary>Notes what a browser would be asked to play.</summary>
public sealed class TestSpeaker : ISpeaker
{
    public HashSet<string> Loaded { get; } = [];
    public List<string> Played { get; } = [];
    public Dictionary<string, float> Tunes { get; } = [];
    public bool Broken { get; set; }
    public bool Open() => true;
    public void Load(string id, byte[] ogg) { Assert.NotEmpty(ogg); Loaded.Add(id); }
    public void Play(string id, float volume, float rate) => Played.Add(id);
    public void Tune(string id, float volume) { Assert.Contains(id, Loaded); Tunes[id] = volume; }
    public double Position { get; set; } = -1;
    public double PositionOf(string id) => Tunes.ContainsKey(id) ? Position : -1;
    public void Drop(string id) { Assert.True(Tunes.Remove(id)); Loaded.Remove(id); }
    public double Lost => 12;
    public double Clock => 34;
    public string About => "teste";
}

/// <summary>A network where no one ever answers.</summary>
internal sealed class Nobody : ITransport
{
    public void Host(string room, Core.Network network) { }
    public void Join(string room, Core.Network network) { }
    public void Send(int peer, byte[] data, bool reliable) { }
    public void Drop(int peer) { }
    public void Close() { }
    public bool Poll(out NetEvent e) { e = default; return false; }
}

/// <summary>A wire between two phones: what one sends is there for the other at once.</summary>
internal sealed class Wire : ITransport
{
    private readonly Queue<NetEvent> _events = new();
    private Wire _other = null!;
    private bool _hosts, _open;

    public static (Wire, Wire) Pair()
    {
        Wire a = new(), b = new();
        (a._other, b._other) = (b, a);
        return (a, b);
    }

    private int Me => _hosts ? 0 : 1; // how the other side calls this one
    public void Host(string room, Core.Network network) { _hosts = true; _events.Enqueue(new(NetEventKind.Open)); }
    public void Join(string room, Core.Network network)
    {
        _open = _other._open = true;
        _events.Enqueue(new(NetEventKind.Joined, 0));
        _other._events.Enqueue(new(NetEventKind.Joined, 1));
    }
    public void Send(int peer, byte[] data, bool reliable) { if (_open) _other._events.Enqueue(new(NetEventKind.Data, Me, data)); }
    public void Drop(int peer) => Close();
    public void Close()
    {
        if (_open) _other._events.Enqueue(new(NetEventKind.Left, Me));
        _open = _other._open = false;
    }
    public bool Poll(out NetEvent e) => _events.TryDequeue(out e);
}

/// <summary>Someone in front of the game: sees what is drawn and touches the screen.</summary>
public sealed class Player(GameApp app, MemorySave save, TestPlatform platform)
{
    private double _now = 10;
    public GameApp App => app;
    public MemorySave Save => save;
    public TestPlatform Platform => platform;
    public ScreenProbe Seen => app.Probe!;
    public PixelViewport View => Seen.View;

    public void Frames(int count = 1)
    {
        for (int i = 0; i < count; i++) app.Frame(_now += 1 / 60.0);
    }

    public void Turn(int width, int height) { app.PretendSize = (width, height); Frames(2); }

    private Vector2 Physical(Vector2 at) => at * View.Scale + new Vector2(View.OffsetX, View.OffsetY);

    public void Finger(int phase, Vector2 at, int id = 1) { Vector2 p = Physical(at); app.Pointer(phase, p.X, p.Y, _now, id); }

    public void Tap(Vector2 at)
    {
        Finger(0, at);
        Frames(2);
        Finger(2, at);
        Frames(2);
    }

    /// <summary>Taps the middle of the button with this text.</summary>
    public void Tap(string label)
    {
        (Rectangle Area, string Label)[] found = [.. Seen.Touch.Where(t => t.Label.StartsWith(label, StringComparison.Ordinal))];
        Assert.True(found.Length > 0, $"no button \"{label}\" on {Seen.Scene}; there are: {string.Join(", ", Seen.Touch.Select(t => t.Label))}");
        Rectangle area = found[0].Area;
        Tap(new Vector2(area.X + area.Width / 2, area.Y + area.Height / 2));
    }
}
