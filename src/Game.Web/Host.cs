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

    /// <summary>Opens the canvas at its size in physical pixels.</summary>
    [JSExport]
    internal static void Start(int width, int height, int seed)
    {
        Raylib.InitWindow(width, height, "Game");
        s_app = new GameApp((ulong)seed, new BrowserSaveStore());
    }

    [JSExport]
    internal static void Resize(int width, int height) => Raylib.SetWindowSize(width, height);

    [JSExport]
    internal static void Frame(double milliseconds) => s_app?.Frame(milliseconds / 1000);

    [JSExport]
    internal static void Pointer(int phase, double x, double y, double milliseconds) =>
        s_app?.Pointer(phase, (float)x, (float)y, milliseconds / 1000);

    [JSExport]
    internal static void StartAudio() => s_app?.StartAudio();

    [JSExport]
    internal static void ClearInput() => s_app?.ClearInput();
}
