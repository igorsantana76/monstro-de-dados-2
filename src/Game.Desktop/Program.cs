using System.Globalization;
using Game.Core;
using Game.Core.Net;
using Game.Desktop;
using Game.Engine;
using Raylib_cs;

string startDirectory = Directory.GetCurrentDirectory();
// Options, mainly for automated checks: --size 360x800 --frames 120 --screenshot out.png
Directory.SetCurrentDirectory(AppContext.BaseDirectory);
string[] size = Option("--size", "1280x720").Split('x');
int frames = int.Parse(Option("--frames", "0"), CultureInfo.InvariantCulture);
string screenshot = Option("--screenshot", "");
int stress = int.Parse(Option("--stress", "0"), CultureInfo.InvariantCulture);
string stressOut = Option("--stress-out", "");
double stressWarmup = double.Parse(Option("--stress-warmup", "2"), CultureInfo.InvariantCulture);
double stressSeconds = double.Parse(Option("--stress-seconds", "5"), CultureInfo.InvariantCulture);
int stressSteps = int.Parse(Option("--stress-steps", "0"), CultureInfo.InvariantCulture);
int stressWarmupSteps = int.Parse(Option("--stress-warmup-steps", stressSteps > 0 ? "120" : "0"), CultureInfo.InvariantCulture);
float stressHealth = float.Parse(Option("--stress-health", "1000"), CultureInfo.InvariantCulture);
int stressScale = int.Parse(Option("--stress-scale", "33"), CultureInfo.InvariantCulture);
int stressQuality = int.Parse(Option("--stress-quality", "1"), CultureInfo.InvariantCulture);
bool stressFreeze = args.Contains("--stress-freeze"), stressWait = args.Contains("--stress-wait"), stressNoGl = args.Contains("--stress-no-gl");
int forcedThreads = int.Parse(Option("--threads", "0"), CultureInfo.InvariantCulture);
bool pinCores = args.Contains("--pin-cores");
int stressRules = int.Parse(Option("--stress-rules", "1"), CultureInfo.InvariantCulture);
string stressReport = "";

Raylib.SetConfigFlags(ConfigFlags.ResizableWindow);
Raylib.InitWindow(int.Parse(size[0], CultureInfo.InvariantCulture), int.Parse(size[1], CultureInfo.InvariantCulture), "Project Survivor: Data Leak");

Raylib.SetExitKey(KeyboardKey.Null); // Esc pauses, and the start menu has a button to close

using var pads = new Pads();
var platform = new DesktopPlatform(pads)
{
    Touch = args.Contains("--touch"), // controls and camera as on a phone; the mouse is the thumb
    Compact = !args.Contains("--touch"),
    PretendRoom = float.Parse(Option("--room", "0"), CultureInfo.InvariantCulture), // the size of the interface, in place of interfaceRoom
    // Edits go to the repository's own files, so they are picked up at once and kept by git.
    ContentDirectory = FindContent(startDirectory) ?? FindContent(AppContext.BaseDirectory),
    PretendPad = Option("--pad", ""), // xbox, playstation, nintendo or other: draws as if one were in use
    ForcedThreads = forcedThreads > 0 ? forcedThreads : null,
    Ahead = Option("--beside", "") switch { "on" => true, "off" => false, _ => null }, // --beside on|off: rules beside the drawing, for measurements
    PinCores = pinCores, // --pin-cores: experiment, pins main and workers to different physical cores
};
ISaveStore saves = stress > 0 ? new NoSave() : new FileSaveStore(Path.Combine(startDirectory, "save.json"));
using (var app = new GameApp(seed: 1, saves, platform))
{
    // --film 12 --frames 80 --screenshot out/ saves each frame of a film with this many per second; --die-at 20 brings the last scene in after that many.
    double film = double.Parse(Option("--film", "0"), CultureInfo.InvariantCulture);
    int dieAt = int.Parse(Option("--die-at", "0"), CultureInfo.InvariantCulture), skip = int.Parse(Option("--skip", "0"), CultureInfo.InvariantCulture);
    if (stress > 0)
    {
        app.StartStress(new StressOptions
        {
            Enemies = stress, WarmupSeconds = stressWarmup, Seconds = stressSeconds, Steps = stressSteps, RulesPerFrame = stressRules, WarmupSteps = stressWarmupSteps, Health = stressHealth,
            Scale = stressScale, Quality = stressQuality, FreezeRules = stressFreeze, WaitForChip = stressWait, NoRender = stressNoGl,
        });
    }
    else
    {
        // Automated checks: --run N [--map N --difficulty N] starts a run played by the autopilot, --ahead N simulates N seconds first.
        if (Option("--run", "") is { Length: > 0 } monster)
        {
            app.AutoStart(int.Parse(monster, CultureInfo.InvariantCulture), autopilot: !args.Contains("--hands"), // --hands leaves the hero to the person
                int.Parse(Option("--map", "0"), CultureInfo.InvariantCulture), int.Parse(Option("--difficulty", "0"), CultureInfo.InvariantCulture));
            app.FastForward(float.Parse(Option("--ahead", "0"), CultureInfo.InvariantCulture));
            // --at Npc stands next to the first one; --event stars begins that event.
            if (Option("--at", "") is { Length: > 0 } kind) app.Visit(kind);
            if (Option("--bosses", "") is { Length: > 0 } more) app.CallBosses(int.Parse(more, CultureInfo.InvariantCulture));
            if (Option("--entrance", "") is { Length: > 0 } since) app.BringBosses(float.Parse(since, CultureInfo.InvariantCulture)); // the bosses on their way, this far in
            if (Option("--win", "") is { Length: > 0 } after) app.WinMap(float.Parse(after, CultureInfo.InvariantCulture)); // the map is beaten, and what follows is this far in
            if (Option("--place", "") is { Length: > 0 } place) app.PutHero(place);
            if (Option("--feast", "") is { Length: > 0 } into) app.BeatBosses(float.Parse(into, CultureInfo.InvariantCulture)); // the scene of a beaten map, this far in
            if (Option("--die", "") is { Length: > 0 } seconds) app.Kill(float.Parse(seconds, CultureInfo.InvariantCulture)); // the last scene, this far in
            if (Option("--deal", "") is { Length: > 0 } draw) app.Deal(draw, float.Parse(Option("--deal-at", "9"), CultureInfo.InvariantCulture)); // level, tower, module, chest or boss, this far into the draw
            if (Option("--wave", "") is { Length: > 0 } wave) app.StartWave(wave, float.Parse(Option("--wave-at", "4"), CultureInfo.InvariantCulture)); // an event of waves.json, this far in
            if (Option("--event", "") is { Length: > 0 } id) app.StartEvent(id);
            if (Option("--speed-demo", "") is { Length: > 0 } minute) app.SpeedDemo(int.Parse(minute, CultureInfo.InvariantCulture)); // clean survival at this minute, for previews
            if (args.Contains("--emerge")) app.EmergePreview(); // the survival miniboss rising in front of the hero, for previews
            if (Option("--knock-demo", "") is { Length: > 0 } knock) // one common enemy hits the hero once, for previews
                app.KnockDemo(knock == "normal" ? null : int.Parse(knock, CultureInfo.InvariantCulture));
            if (Option("--hud-demo", "") is { Length: > 0 } hudBosses) app.HudDemo(int.Parse(hudBosses, CultureInfo.InvariantCulture)); // HUD prints
            if (Option("--test-start", "") is { Length: > 0 } preset) app.StartTestPreset(preset); // test build: 7:15, 3 powers and 3 protocols level 10
        }
        // --show name,name [--action walk --yaw 0.5 --cell 40] lines up models; --open Shop opens a menu.
        if (Option("--show", "") is { Length: > 0 } models)
            app.Gallery(models.Split(','), Option("--action", "move"), float.Parse(Option("--yaw", "0.35"), CultureInfo.InvariantCulture),
                float.Parse(Option("--cell", "40"), CultureInfo.InvariantCulture));
        // The view is from behind the hero; --chase 90 turns it, --above looks from above.
        if (args.Contains("--above")) app.LookFromAbove();
        if (args.Contains("--chase")) app.LookFromBehind(float.Parse(Option("--chase", "0"), CultureInfo.InvariantCulture), float.Parse(Option("--pitch", "20"), CultureInfo.InvariantCulture));
        if (args.Contains("--eyes")) app.LookThroughEyes(float.Parse(Option("--eyes", "0"), CultureInfo.InvariantCulture), float.Parse(Option("--pitch", "4"), CultureInfo.InvariantCulture));
        if (Option("--open", "") is { Length: > 0 } scene) app.Open(scene);
        if (args.Contains("--hitbox")) app.ShowHitboxes();
        app.PictureOnly = args.Contains("--bare"); // no words and no buttons
        app.AutoChoose = args.Contains("--auto-cards"); // previews: takes the first card instead of stopping on it
        app.NoHud = args.Contains("--no-hud"); // previews: only the scene, for HUD mockups
        app.StartAudio();
    }
    bool focused = true;
    for (int frame = 1; !Raylib.WindowShouldClose() && !platform.Quitting; frame++)
    {
        if (focused != Raylib.IsWindowFocused())
        {
            focused = !focused;
            app.ClearInput();
        }
        app.Frame(film > 0 ? frame / film : Raylib.GetTime());
        if (stress > 0)
        {
            if (app.StressDone) break;
            continue;
        }
        if (film > 0 && frame > skip) SaveScreenshot(Path.Combine(startDirectory, $"{screenshot}{frame - skip - 1:000}.png"));
        if (film > 0 && frame == dieAt) app.Kill();
        if (frame != frames) continue;
        if (Option("--scene", "") is { Length: > 0 } scenePath) app.SaveScene(Path.Combine(startDirectory, scenePath));
        if (screenshot != "" && film == 0) SaveScreenshot(Path.Combine(startDirectory, screenshot));
        break;
    }
    stressReport = app.StressReport;
}
Raylib.CloseWindow();
if (stress > 0 && stressReport != "")
{
    Console.Write(stressReport);
    if (stressOut != "") File.WriteAllText(stressOut, stressReport);
}

// raylib only saves into the working directory.
static void SaveScreenshot(string path)
{
    string temporary = $"screenshot{Environment.ProcessId}.png"; // several checks may run at once
    Raylib.TakeScreenshot(temporary);
    File.Move(temporary, path, overwrite: true);
}

string Option(string name, string fallback)
{
    int index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
}

static string? FindContent(string from)
{
    for (var folder = new DirectoryInfo(from); folder is not null; folder = folder.Parent)
        if (File.Exists(Path.Combine(folder.FullName, "Game.slnx"))) return Path.Combine(folder.FullName, "content");
    return null;
}

/// <summary>Stress measurements do not read or write the player's save.</summary>
internal sealed class NoSave : ISaveStore
{
    public string? Load() => null;
    public void Save(string text) { }
}

internal sealed class DesktopPlatform(Pads pads) : Platform
{
    // There is no online play on the PC for now (decided by Igor): NativeTransport stays in the code, and is not offered here.
#if DESKTOP_QA
    public override bool AllMapsOpen => true;
    public override string Channel => "qa";
#endif
    public bool Quitting { get; private set; }
    public override bool CanQuit => true;
    public override void Quit() => Quitting = true;
    public string PretendPad { get; init; } = "";
    public int? ForcedThreads { get; init; }
    public bool PinCores { get; init; }
    public bool? Ahead { get; init; }
    public override bool? PlaysAheadOverride => Ahead;
    private readonly OsCpuAffinity _affinity = new();
    public override int? ThreadsOverride => ForcedThreads;
    public override ICpuAffinity? Affinity => _affinity;
    public override bool? PinCoresOverride => PinCores ? true : null;
    public override int CurrentCore() => _affinity.CurrentCpu();
    private bool _pretended;
    public override void ReadPads(List<PadState> into)
    {
        if (PretendPad == "") { pads.Read(into); return; }
        // A button without a use, pressed once, puts it in charge.
        into.Add(new PadState(0, Enum.Parse<PadKind>(PretendPad, ignoreCase: true), _pretended ? 1u << 8 : 0, default, default));
        _pretended = true;
    }
    public override void Rumble(int pad, float heavy, float light, float seconds) => pads.Rumble(pad, heavy, light, seconds);
    protected override void OnHidePointer(bool on) => ShowPointer();

    public override bool FitsGraphics => Environment.GetCommandLineArgs().Length == 1; // not in automated checks
    private bool _full;
    private bool _held;
    public override bool MouseHeld => _held;
    protected override void OnHoldMouse(bool on)
    {
        _held = on;
        if (on) Raylib.DisableCursor(); else Raylib.EnableCursor();
        ShowPointer();
    }
    private void ShowPointer()
    {
        if (_held) return; // held is hidden already
        if (PointerHidden) Raylib.HideCursor(); else Raylib.ShowCursor();
    }
    public override bool CanTurn => Touch; // --touch plays as a phone: the window changes its sides
    public override void Turn(bool wide)
    {
        int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        if (w > h != wide) Raylib.SetWindowSize(h, w);
    }
    public override bool HasFullscreen => true;
    public override bool Fullscreen
    {
        get => _full;
        set { if (value != _full) { Raylib.ToggleBorderlessWindowed(); _full = value; } }
    }
}
