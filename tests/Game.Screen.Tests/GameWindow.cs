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

    /// <summary>Runs a test on a fresh game with a window of this size, in physical pixels.</summary>
    public void Play(int width, int height, Action<Player> test, string? save = null) => Do(() =>
    {
        var store = new MemorySave(save);
        var platform = new TestPlatform();
        using var app = new GameApp(1, store, platform) { PretendSize = (width, height), Probe = new ScreenProbe() };
        test(new Player(app, store, platform));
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
    /// <summary>What was shown to be copied, and what the next file holds.</summary>
    public string Text { get; set; } = "";
    public override bool HasFullscreen => true;
    public override bool Fullscreen { get; set; }
    public override bool HasText => true;
    public override void Show(string title, string text) => Text = text;
    public override bool HasFiles => true;
    public override void OpenFile(Action<string> done) => done(Text);
    public override ITransport? Transport { get; } = new Nobody();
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
