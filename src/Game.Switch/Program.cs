using System.Globalization;
using System.Runtime.InteropServices;
using Game.Engine;
using Raylib_cs;

namespace Game.Switch;

public static class Program
{
    private const string Title = "Project Survivor: Data Leak";

    [DllImport("libnx", EntryPoint = "appletGetOperationMode", CallingConvention = CallingConvention.Cdecl)]
    private static extern int AppletGetOperationMode();

    [DllImport("libnx", EntryPoint = "nwindowGetDefault", CallingConvention = CallingConvention.Cdecl)]
    private static extern nint NwindowGetDefault();

    [DllImport("libnx", EntryPoint = "nwindowGetDimensions", CallingConvention = CallingConvention.Cdecl)]
    private static extern int NwindowGetDimensions(nint window, out uint width, out uint height);

    public static int Main()
    {
        SwitchLog.Begin();
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error) SwitchLog.Exception("unhandled", error);
        };
        int code = 0;
        try
        {
            (int width, int height) = Screen();
            SwitchLog.Line($"screen {width}x{height}, .NET {Environment.Version}, {RuntimeInformation.OSArchitecture}");
            Raylib.SetTraceLogLevel(TraceLogLevel.Info);
            Raylib.InitWindow(width, height, Title);
            if (!Raylib.IsWindowReady()) throw new InvalidOperationException("raylib could not open the window");
            Raylib.SetExitKey(KeyboardKey.Null);
            Shaders.UseEs2 = true;
            SwitchLog.Line($"window ready: render {Raylib.GetRenderWidth()}x{Raylib.GetRenderHeight()}, GL {Rlgl.GetVersion()}");

            EmbeddedContent.Ensure();
            try { SwitchLog.Line($"working directory: {Directory.GetCurrentDirectory()}"); }
            catch (Exception error) { SwitchLog.Exception("getcwd", error); }

            var platform = new SwitchPlatform(width, height);
            ulong seed = (ulong)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() & 0x7fffffff);
            using (var app = new GameApp(seed, new FileSaveStore(SwitchLog.SavePath), platform))
            {
                app.UseExternalPointer();
                var touch = new TouchInput(app);
                app.StartAudio();
                SwitchLog.Line("game ready");
                double nextReport = 5;
                while (!Raylib.WindowShouldClose() && !platform.Quitting)
                {
                    double now = Raylib.GetTime();
                    touch.Poll(now);
                    app.Frame(now);
                    if (now >= nextReport)
                    {
                        nextReport = now + 5;
                        SwitchLog.Line($"fps {Raylib.GetFPS()}, time {now.ToString("0.0", CultureInfo.InvariantCulture)} s");
                    }
                }
                SwitchLog.Line("leaving game loop");
            }
            SwitchLog.Line("game disposed");
        }
        catch (Exception error)
        {
            code = 1;
            SwitchLog.Exception("fatal", error);
            ShowFailure();
        }
        finally
        {
            try { if (Raylib.IsWindowReady()) Raylib.CloseWindow(); } catch (Exception error) { SwitchLog.Exception("close", error); }
            SwitchLog.Line("end");
        }
        return code;
    }

    private static (int Width, int Height) Screen()
    {
        try
        {
            int mode = AppletGetOperationMode();
            uint nativeWidth = 0, nativeHeight = 0;
            int rc = NwindowGetDimensions(NwindowGetDefault(), out nativeWidth, out nativeHeight);
            SwitchLog.Line($"applet mode {mode} (0 handheld, 1 console), default window {nativeWidth}x{nativeHeight} (rc {rc})");
            return mode == 1 ? (1920, 1080) : (1280, 720);
        }
        catch (Exception error)
        {
            SwitchLog.Exception("screen query", error);
            return (1280, 720);
        }
    }

    private static void ShowFailure()
    {
        try
        {
            if (!Raylib.IsWindowReady()) return;
            double start = Raylib.GetTime();
            while (!Raylib.WindowShouldClose() && Raylib.GetTime() - start < 10)
            {
                Raylib.BeginDrawing();
                Raylib.ClearBackground(new Color(12, 14, 34, 255));
                Raylib.DrawText("Project Survivor: Data Leak", 24, 24, 24, new Color(255, 246, 200, 255));
                Raylib.DrawText("ERRO ao iniciar. Veja o arquivo:", 24, 70, 18, Color.White);
                Raylib.DrawText("/switch/monstro-de-dados-2/UserData/switch.log", 24, 96, 18, Color.White);
                Raylib.DrawText("e o mono-aot.log na mesma pasta.", 24, 122, 18, Color.White);
                Raylib.EndDrawing();
            }
        }
        catch (Exception)
        {
            // Nothing more can be shown.
        }
    }
}
