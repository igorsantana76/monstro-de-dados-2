using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Game.Engine;
using Raylib_cs;

namespace Game.Switch;

public static class Program
{
    private const string Title = "Project Survivor: Data Leak";
    private const int DefaultStressWarmupSteps = 120;

    private readonly record struct StressRequest(int Enemies, int Steps, int Threads, int WarmupSteps);

    [DllImport("libnx", EntryPoint = "appletGetOperationMode", CallingConvention = CallingConvention.Cdecl)]
    private static extern int AppletGetOperationMode();

    [DllImport("libnx", EntryPoint = "svcGetInfo", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint SvcGetInfo(out ulong value, uint id0, uint handle, ulong id1);

    [DllImport("libnx", EntryPoint = "svcGetCurrentProcessorNumber", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint SvcGetCurrentProcessorNumber();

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

            StressRequest? stress = ReadStressRequest();
            if (stress is null) Splash.Show();
            EmbeddedContent.Ensure();
            try { SwitchLog.Line($"working directory: {Directory.GetCurrentDirectory()}"); }
            catch (Exception error) { SwitchLog.Exception("getcwd", error); }

            var platform = new SwitchPlatform(width, height);
            if (stress is { } request)
            {
                platform.StressThreads = request.Threads;
                SwitchLog.Line($"stress request: enemies {request.Enemies}, steps {request.Steps}, threads {request.Threads}, warmup {request.WarmupSteps}");
            }
            ulong seed = (ulong)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() & 0x7fffffff);
            using (var app = new GameApp(seed, new FileSaveStore(SwitchLog.SavePath), platform))
            {
                app.UseExternalPointer();
                var touch = new TouchInput(app);
                app.StartAudio();
                SwitchLog.Line($"game ready: cores {Environment.ProcessorCount}, permitted [{string.Join(", ", AllowedCores())}], threads {app.WorkerThreads}");
                Splash.Release();
                if (stress is { } run)
                {
                    app.StartStress(new StressOptions
                    {
                        Enemies = run.Enemies, Steps = run.Steps, WarmupSteps = run.WarmupSteps,
                        Health = 1000, Scale = 33, Quality = 1,
                    });
                    while (!Raylib.WindowShouldClose() && !platform.Quitting && !app.StressDone)
                    {
                        double now = Raylib.GetTime();
                        touch.Poll(now);
                        app.Frame(now);
                    }
                    string report = app.StressReport + CoreReport(app.WorkerThreads, app.WorkerCores);
                    File.WriteAllText(SwitchLog.StressReportPath, report);
                    SwitchLog.Line($"stress report written: {report.Length} chars");
                }
                else
                {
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
            try { Splash.Release(); } catch (Exception) { }
            try { if (Raylib.IsWindowReady()) Raylib.CloseWindow(); } catch (Exception error) { SwitchLog.Exception("close", error); }
            SwitchLog.Line("end");
        }
        return code;
    }

    private static StressRequest? ReadStressRequest()
    {
        try
        {
            if (!File.Exists(SwitchLog.StressRequestPath)) return null;
            string text = File.ReadAllText(SwitchLog.StressRequestPath).Trim();
            File.Delete(SwitchLog.StressRequestPath); // next launch is a normal one even if this run fails
            int[] numbers = [.. text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)];
            if (numbers.Length < 3) throw new FormatException("expected: enemies steps threads [warmupSteps]");
            return new StressRequest(
                Math.Max(1, numbers[0]), Math.Max(1, numbers[1]), Math.Clamp(numbers[2], 1, 8),
                numbers.Length >= 4 ? Math.Max(0, numbers[3]) : DefaultStressWarmupSteps);
        }
        catch (Exception error)
        {
            SwitchLog.Exception("stress request", error);
            try { File.WriteAllText(SwitchLog.StressReportPath, "erro no pedido de stress: " + error.Message + "\n"); } catch (Exception) { }
            return null;
        }
    }

    private static int[] AllowedCores()
    {
        try
        {
            if (SvcGetInfo(out ulong mask, 0, 0, 0) != 0 || mask == 0) return [];
            var cores = new List<int>();
            for (int i = 0; i < 32; i++) if ((mask & (1UL << i)) != 0) cores.Add(i);
            return [.. cores];
        }
        catch (Exception error) { SwitchLog.Exception("svcGetInfo", error); return []; }
    }

    private static string CoreReport(int threads, int[] workerCores)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== NUCLEOS ===");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Environment.ProcessorCount: {Environment.ProcessorCount}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Threads do jogo: {threads}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Nucleos dos workers (primeiro despertar): [{string.Join(", ", workerCores)}]"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Nucleos permitidos (svcGetInfo CoreMask): [{string.Join(", ", AllowedCores())}]"));
        try { sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Nucleo da thread principal agora: {SvcGetCurrentProcessorNumber()}")); }
        catch (Exception error) { SwitchLog.Exception("svcGetCurrentProcessorNumber", error); sb.AppendLine("Nucleo da thread principal: erro"); }
        return sb.ToString();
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
