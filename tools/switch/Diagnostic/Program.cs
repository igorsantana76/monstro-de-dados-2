using System.Globalization;
using System.Runtime.InteropServices;
using Raylib_cs;

namespace Game.Switch.Diagnostic;

/// <summary>Minimal NRO that checks the Switch toolchain pieces one by one and writes what happened to the SD card.</summary>
public static class Program
{
    private const string AppId = "monstro-de-dados-2-diag";
    private const string Root = "/switch/" + AppId;
    private const string LogPath = Root + "/UserData/diag.log";

    [DllImport("libnx", EntryPoint = "appletGetOperationMode", CallingConvention = CallingConvention.Cdecl)]
    private static extern int AppletGetOperationMode();

    [DllImport("libnx", EntryPoint = "nwindowGetDefault", CallingConvention = CallingConvention.Cdecl)]
    private static extern nint NwindowGetDefault();

    [DllImport("libnx", EntryPoint = "nwindowGetDimensions", CallingConvention = CallingConvention.Cdecl)]
    private static extern int NwindowGetDimensions(nint window, out uint width, out uint height);

    private static void Log(string text)
    {
        try { File.AppendAllText(LogPath, $"[{DateTime.UtcNow.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}] {text}\n"); }
        catch (Exception) { try { Console.Error.WriteLine(text); } catch (Exception) { } }
    }

    private static void LogError(string where, Exception error)
    {
        Log($"{where}: {error.GetType().FullName}: {error.Message}");
        foreach (string line in error.StackTrace?.Split('\n') ?? []) Log("  at " + line.TrimEnd());
        if (error.InnerException is { } inner) LogError(where + " / inner", inner);
    }

    public static int Main()
    {
        try
        {
            Directory.CreateDirectory(Root + "/UserData");
            File.WriteAllText(LogPath, "");
        }
        catch (Exception error) { try { Console.Error.WriteLine(error); } catch (Exception) { } }
        Log("start");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error) LogError("unhandled", error);
        };
        try
        {
            string cwd;
            try { cwd = Directory.GetCurrentDirectory(); } catch (Exception error) { cwd = "<" + error.GetType().Name + ">"; }
            Log($"cwd={cwd} .NET={Environment.Version} {RuntimeInformation.OSArchitecture}");
            string testFile = Root + "/UserData/io-test.txt";
            File.WriteAllText(testFile, "teste-io-ok");
            Log("file-io=" + File.ReadAllText(testFile));

            int mode = AppletGetOperationMode();
            uint nativeWidth = 0, nativeHeight = 0;
            int rc = NwindowGetDimensions(NwindowGetDefault(), out nativeWidth, out nativeHeight);
            Log($"mode={mode} (0 handheld, 1 console) window={nativeWidth}x{nativeHeight} rc={rc}");
            int width = mode == 1 ? 1920 : 1280, height = mode == 1 ? 1080 : 720;

            Raylib.SetTraceLogLevel(TraceLogLevel.Info);
            Log($"calling InitWindow({width},{height})");
            Raylib.InitWindow(width, height, "Project Survivor - Diagnostico");
            bool ready = Raylib.IsWindowReady();
            Log($"windowReady={ready} render={Raylib.GetRenderWidth()}x{Raylib.GetRenderHeight()} gl={Rlgl.GetVersion()}");
            if (!ready) throw new InvalidOperationException("a janela nao abriu");
            Raylib.SetExitKey(KeyboardKey.Null);

            const string vs = "#version 100\nprecision highp float;\nattribute vec3 vertexPosition;\nvoid main(){gl_Position=vec4(vertexPosition,1.0);}";
            const string fs = "#version 100\nprecision highp float;\nvoid main(){gl_FragColor=vec4(0.2,0.8,0.4,1.0);}";
            Shader shader = Raylib.LoadShaderFromMemory(vs, fs);
            Log($"shader id={shader.Id} default={Rlgl.GetShaderIdDefault()}");
            if (shader.Id != 0) Raylib.UnloadShader(shader);

            RenderTexture2D target = Raylib.LoadRenderTexture(256, 256);
            Log($"renderTarget id={target.Id} texture={target.Texture.Id} depth={target.Depth.Id}");
            if (target.Id != 0)
            {
                Raylib.BeginTextureMode(target);
                Raylib.ClearBackground(new Color(30, 60, 120, 255));
                Raylib.EndTextureMode();
                Raylib.UnloadRenderTexture(target);
                Log("renderTarget draw ok");
            }

            try
            {
                Rlgl.SetVertexAttributeDivisor(0, 0);
                Rlgl.DrawVertexArrayInstanced(0, 0, 1);
                Log("instancing call ok");
            }
            catch (Exception error) { LogError("instancing", error); }

            try
            {
                Raylib.InitAudioDevice();
                bool audio = Raylib.IsAudioDeviceReady();
                Log("audio ready=" + audio);
                if (audio) Raylib.CloseAudioDevice();
            }
            catch (Exception error) { LogError("audio", error); }

            double start = Raylib.GetTime(), nextLog = start + 1;
            while (!Raylib.WindowShouldClose() && Raylib.GetTime() - start < 30)
            {
                Raylib.BeginDrawing();
                Raylib.ClearBackground(new Color(18, 22, 50, 255));
                int size = width >= 1920 ? 32 : 24, y = size + 16;
                Raylib.DrawText("PROJECT SURVIVOR - DIAGNOSTICO", size, y, size, new Color(255, 246, 200, 255)); y += size + 12;
                Raylib.DrawText($"modo={mode} janela={width}x{height} render={Raylib.GetRenderWidth()}x{Raylib.GetRenderHeight()}", size - 4, y, size - 4, Color.White); y += size;
                Raylib.DrawText($"GLES={Rlgl.GetVersion()} FPS={Raylib.GetFPS()}", size - 4, y, size - 4, Color.White); y += size;
                Raylib.DrawText($"toques={Raylib.GetTouchPointCount()} controles={PadCount()}", size - 4, y, size - 4, Color.White); y += size;
                Raylib.DrawText($"fecha em {(int)Math.Ceiling(30 - (Raylib.GetTime() - start))}s", size - 6, y, size - 6, new Color(160, 230, 220, 255));
                float bar = width / 3f;
                Raylib.DrawRectangle(0, height - 48, (int)bar, 48, new Color(220, 60, 60, 255));
                Raylib.DrawRectangle((int)bar, height - 48, (int)bar, 48, new Color(60, 220, 100, 255));
                Raylib.DrawRectangle((int)(bar * 2), height - 48, (int)bar, 48, new Color(70, 120, 255, 255));
                Raylib.EndDrawing();
                double now = Raylib.GetTime();
                if (now >= nextLog)
                {
                    nextLog = now + 1;
                    Log($"sec={now - start:0.0} fps={Raylib.GetFPS()} touches={Raylib.GetTouchPointCount()} pads={PadCount()}");
                }
            }
            Log("loop end");
        }
        catch (Exception error)
        {
            LogError("fatal", error);
            ShowFailure();
            return 1;
        }
        finally
        {
            try { if (Raylib.IsWindowReady()) Raylib.CloseWindow(); } catch (Exception error) { LogError("close", error); }
            Log("end");
        }
        return 0;
    }

    private static int PadCount()
    {
        int count = 0;
        for (int i = 0; i < 4; i++) if (Raylib.IsGamepadAvailable(i)) count++;
        return count;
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
                Raylib.ClearBackground(new Color(45, 10, 10, 255));
                Raylib.DrawText("ERRO no diagnostico - veja UserData/diag.log e mono-aot.log", 24, 24, 20, Color.White);
                Raylib.EndDrawing();
            }
        }
        catch (Exception) { }
    }
}
