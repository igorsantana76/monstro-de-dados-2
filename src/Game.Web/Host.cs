using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Game.Engine;
using Raylib_cs;

[assembly: SupportedOSPlatform("browser")]

namespace Game.Web;

/// <summary>Browser host. main.js owns the frame loop, since blocking here would freeze the page.</summary>
public static partial class Host
{
    private static GameApp? s_app;

    public static void Main() { }

    [JSImport("globalThis.gameSave.load")]
    internal static partial string? LoadSave();

    [JSImport("globalThis.gameSave.store")]
    internal static partial void StoreSave(string text);

    private sealed class BrowserSaveStore : ISaveStore
    {
        public string? Load() => LoadSave();
        public void Save(string text) => StoreSave(text);
    }

    [JSImport("globalThis.gameSave.loadChanges")]
    internal static partial string? LoadChanges();

    [JSImport("globalThis.gameSave.storeChanges")]
    internal static partial void StoreChanges(string text);

    [JSImport("globalThis.gameText.ask")]
    internal static partial void AskText(string title, string current);

    [JSImport("globalThis.gameText.show")]
    internal static partial void ShowText(string title, string text);

    [JSImport("globalThis.gameScreen.can")]
    internal static partial bool CanFill();

    [JSImport("globalThis.gameScreen.isFull")]
    internal static partial bool IsFull();

    [JSImport("globalThis.gameScreen.fillOnTouch")]
    internal static partial void FillOnTouch(bool wanted);

    [JSImport("globalThis.gameScreen.fill")]
    internal static partial void Fill(bool on);

    private sealed class BrowserChanges : ISaveStore
    {
        public string? Load() => LoadChanges();
        public void Save(string text) => StoreChanges(text);
    }

    private sealed class BrowserPlatform : Platform
    {
        public Action<string>? Pending;
        public override bool HasText => true;
        public override bool HasFullscreen => CanFill();
        public override bool Fullscreen { get => IsFull(); set => Fill(value); }
        public override void Ask(string title, string current, Action<string> done)
        {
            Pending = done;
            AskText(title, current);
        }
        public override void Show(string title, string text) => ShowText(title, text);
    }

    private static readonly BrowserPlatform s_platform = new() { Changes = new BrowserChanges() };

    /// <summary>The content files the page should fetch before starting, so they can change without a rebuild.</summary>
    [JSExport]
    internal static string ContentFiles() => string.Join(',', Game.Core.Content.Files);

    [JSExport]
    internal static void SetContent(string file, string text)
    {
        Directory.CreateDirectory("content");
        File.WriteAllText(Path.Combine("content", file), text);
    }

    /// <summary>What the person typed in the box opened by <see cref="AskText"/>.</summary>
    [JSExport]
    internal static void Answer(string text)
    {
        s_platform.Pending?.Invoke(text);
        s_platform.Pending = null;
    }

    /// <summary>Opens the canvas at its size in physical pixels.</summary>
    [JSExport]
    internal static void Start(int width, int height, int seed, bool touch)
    {
        s_platform.Touch = touch;
        Raylib.InitWindow(width, height, "Game");
        s_app = new GameApp((ulong)seed, new BrowserSaveStore(), s_platform);
        FillOnTouch(touch && !s_app.PrefersWindow);
    }

    [JSExport]
    internal static void Resize(int width, int height) => Raylib.SetWindowSize(width, height);

    [JSExport]
    internal static void Frame(double milliseconds) => s_app?.Frame(milliseconds / 1000);

    [JSExport]
    internal static void Pointer(int phase, double x, double y, double milliseconds, int id) =>
        s_app?.Pointer(phase, (float)x, (float)y, milliseconds / 1000, id);

    [JSExport]
    internal static void StartAudio() => s_app?.StartAudio();

    [JSExport]
    internal static void ClearInput() => s_app?.ClearInput();
}
