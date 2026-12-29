using System.Globalization;

namespace Game.Switch;

/// <summary>A small text log on the SD card, so what happened can be read when the screen shows nothing.</summary>
internal static class SwitchLog
{
#if SWITCH_QA
    public const string AppId = "monstro-de-dados-2-qa";
#else
    public const string AppId = "monstro-de-dados-2";
#endif
    /// <summary>Absolute SD paths: .NET on the Switch cannot turn a relative path into a valid one from the working directory.</summary>
    public const string Root = "/switch/" + AppId;
    public const string LogPath = Root + "/UserData/switch.log";
    public const string SavePath = Root + "/save.json";
    public const string StressRequestPath = Root + "/UserData/stress.txt";
    public const string StressReportPath = Root + "/UserData/stress-report.txt";
    private static readonly object Gate = new();

    public static void Begin()
    {
        try
        {
            Directory.CreateDirectory(Root + "/UserData");
            File.WriteAllText(LogPath, "");
        }
        catch (Exception)
        {
            // The console output still goes to the native log.
        }
        Line($"start {DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} UTC");
    }

    public static void Line(string message)
    {
        try
        {
            lock (Gate) File.AppendAllText(LogPath, $"[{DateTime.UtcNow.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}] {message}\n");
        }
        catch (Exception)
        {
            try { Console.Error.WriteLine(message); } catch (Exception) { }
        }
    }

    public static void Exception(string where, Exception error)
    {
        Line($"{where}: {error.GetType().FullName}: {error.Message}");
        foreach (string line in error.StackTrace?.Split('\n') ?? []) Line("  at " + line.TrimEnd());
        if (error.InnerException is { } inner) Exception(where + " / inner", inner);
    }
}
