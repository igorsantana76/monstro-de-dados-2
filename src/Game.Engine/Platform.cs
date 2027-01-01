using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

/// <summary>What the debug tools need from the host. Every member is optional.</summary>
public class Platform
{
    /// <summary>A content folder that can be edited: in-game changes are written there and file edits reload.</summary>
    public string? ContentDirectory { get; init; }

    /// <summary>An absolute folder with assets/ and content/ for hosts where .NET file APIs cannot use the relative working directory (Switch).</summary>
    public virtual string? FilesDirectory => null;

    /// <summary>Where a file of assets/ or content/ is, absolute on hosts that need it and relative elsewhere.</summary>
    public string DataFile(string path) => FilesDirectory is { } root ? Path.Combine(root, path) : path;

    /// <summary>Where in-game changes are kept when the files cannot be written.</summary>
    public ISaveStore? Changes { get; init; }

    /// <summary>A touch screen.</summary>
    public virtual bool Touch { get; set; }

    /// <summary>A monitor or a TV with a mouse, keys or a controller, or a large tablet: the interface is smaller and has more room.</summary>
    public virtual bool Compact { get; set; }

    /// <summary>The short side of a touch screen in the units of the browser, which are about as large on every device; 0 where it is not known.</summary>
    public int TouchSide { get; set; }

    /// <summary>For automated checks: the size of the interface in place of interfaceRoom; 0 is that of the device.</summary>
    public float PretendRoom { get; init; }

    /// <summary>Whether this is a test build, where every map and difficulty is open.</summary>
    public virtual bool AllMapsOpen => false;

    /// <summary>Whether Debug and Ajustes are offered. Not in the game everybody plays, which also ignores changes kept from before.</summary>
    public virtual bool DevTools => true;

    /// <summary>The browser holds the page's own clock to 60 frames a second, whatever the screen does.</summary>
    public virtual bool HoldsClock => false;
    /// <summary>The pixels were handed over when the game opened, so the clock of the screen can be used.</summary>
    public virtual bool ScreenClock => false;

    /// <summary>Whether the person can copy and paste text.</summary>
    public virtual bool HasClipboard => true;

    /// <summary>Whether the frame rate is always shown, even when the person did not turn it on.</summary>
    public virtual bool ShowsFps => false;

    /// <summary>The screen's refresh rate when the platform knows it; 0 to ask the graphics library.</summary>
    public virtual int RefreshRate => 0;

    /// <summary>Forced thread count for measurements (--threads N or stress.txt); null follows the settings.</summary>
    public virtual int? ThreadsOverride => null;
    /// <summary>Largest number of threads (counting the main one) this platform accepts.</summary>
    public virtual int MaxThreads => 8;
    /// <summary>Automatic thread count on this platform, counting the main one.</summary>
    public virtual int AutomaticThreads => Workers.Automatic(Environment.ProcessorCount);
    /// <summary>Whether automatic threading is the default before the player chooses.</summary>
    public virtual bool AutomaticThreadsByDefault => true;
    /// <summary>Minimum visible bodies per frame before waking workers; null uses graphics.json (threadsMinPoses).</summary>
    public virtual int? ThreadsMinPoses => null;
    /// <summary>Minimum enemies per step for the parallel push; null uses graphics.json (threadsMinEnemies).</summary>
    public virtual int? ThreadsMinEnemies => null;
    /// <summary>CPU core of the calling worker, or -1 where the platform does not tell.</summary>
    public virtual int CurrentCore() => -1;
    /// <summary>OS CPU topology and pinning; null where the platform cannot pin threads (web, Switch).</summary>
    public virtual ICpuAffinity? Affinity => null;
    /// <summary>Forced CPU affinity switch for measurements (--pin-cores); null follows graphics.json.</summary>
    public virtual bool? PinCoresOverride => null;
    /// <summary>Whether threading pins threads to cores by default on this platform (Switch).</summary>
    public virtual bool PinCoresByDefault => false;
    /// <summary>Forced on or off for measurements (--beside on|off, or stress.txt on the Switch); null leaves the rules on the main thread.</summary>
    public virtual bool? PlaysAheadOverride => null;

    public virtual bool HasFullscreen => false;

    /// <summary>Whether the game covers the whole screen now. A browser may refuse, or leave it on its own.</summary>
    public virtual bool Fullscreen { get => false; set { } }

    /// <summary>Whether the game can change a phone from upright to its side and back.</summary>
    public virtual bool CanTurn => false;
    /// <summary>Called from a touch. Phones that do not let a page turn the screen get the picture turned instead.</summary>
    public virtual void Turn(bool wide) { }

    /// <summary>Whether the game wants the mouse for turning the camera.</summary>
    public bool WantsMouse { get; private set; }

    /// <summary>Whether the pointer is hidden and held now. A browser may refuse until the next click.</summary>
    public virtual bool MouseHeld => false;

    /// <summary>Called every frame.</summary>
    public void HoldMouse(bool on)
    {
        if (on == WantsMouse) return;
        WantsMouse = on;
        OnHoldMouse(on);
    }

    protected virtual void OnHoldMouse(bool on) { }

    /// <summary>Whether a key is down, by the numbers of raylib.</summary>
    public virtual bool KeyDown(int key) => Raylib.IsKeyDown((KeyboardKey)key);

    /// <summary>The controllers connected now, as many as the host allows.</summary>
    public virtual void ReadPads(List<PadState> into) { }

    /// <summary>Whether each controller shows the number of its place in lights, as those of the Switch do. The Id is then that place, from 0.</summary>
    public virtual bool PadLights => false;

    /// <summary>Exchanges the places of two controllers, and with them their lights and their Ids. False when it could not.</summary>
    public virtual bool SwapPads(int one, int other) => false;

    /// <summary>Makes a controller vibrate at once, in place of what it was doing. Strengths go from 0 to 1.</summary>
    public virtual void Rumble(int pad, float heavy, float light, float seconds) { }

    /// <summary>Makes the phone vibrate: milliseconds and strength (0 to 255, 0 is a pause), in order. An empty list stops it.</summary>
    public virtual void VibratePhone(IReadOnlyList<(int Milliseconds, int Strength)> pulses) { }
    public virtual bool PhoneVibrates => false;
    public virtual bool PhoneHasStrength => false;

    private bool _pointerHidden;

    /// <summary>With a controller in use the arrow of the mouse is out of the way. Called every frame.</summary>
    public void HidePointer(bool on)
    {
        if (on == _pointerHidden) return;
        _pointerHidden = on;
        OnHidePointer(on);
    }

    protected virtual void OnHidePointer(bool on) { }
    public bool PointerHidden => _pointerHidden;

    /// <summary>A program of its own can close itself; a page cannot.</summary>
    public virtual bool CanQuit => false;
    public virtual void Quit() { }

    /// <summary>How to reach other players; null where the host does not allow it.</summary>
    public virtual ITransport? Transport => null;

    /// <summary>The room in the link that opened the game, or empty.</summary>
    public virtual string InvitedRoom => "";

    /// <summary>The secret after # in a link that opened the game, or empty.</summary>
    public virtual string InvitedSecret => "";

    /// <summary>Whether this build is QA or main; the two never meet in the same room.</summary>
    public virtual string Channel => "main";
    /// <summary>Most local seats this platform can take on one screen (4 on the Switch, 8 elsewhere).</summary>
    public virtual int MaxLocalSeats => 8;

    /// <summary>The full address of an invitation, on the address the game is served from.</summary>
    public virtual string InviteUrl(string room, string secret) => $"?sala={room}#{secret}";

    /// <summary>Sends an invitation to a room. True when it was copied, for the person to paste somewhere.</summary>
    public virtual bool Invite(string room, string secret, string text) => false;

    /// <summary>The build this device is running: the page's data-version in a browser, the assembly stamp elsewhere.</summary>
    public virtual string Version => BuildStamp.Version;
    /// <summary>Asks the site or update service which build is the newest one.</summary>
    public virtual void RefreshVersion() { }
    public virtual string LatestVersion() => "";
    /// <summary>Keeps the room to come back to after an update and reload.</summary>
    public virtual void RememberRoom(string room, string secret, bool host) { }
    public virtual bool RememberedRoom(out string room, out string secret, out bool host) { room = secret = ""; host = false; return false; }
    public virtual void ForgetRoom() { }
    /// <summary>Whether updating can reload this build in place, as in a browser; a PC build is updated from outside.</summary>
    public virtual bool UpdatesInPlace => false;
    public virtual void ReloadForUpdate() { }

    /// <summary>True when <see cref="Ask"/> and <see cref="Show"/> do something.</summary>
    public virtual bool HasText => false;

    /// <summary>Lets the person type a value; <paramref name="done"/> is not called if they give up.</summary>
    public virtual void Ask(string title, string current, Action<string> done) { }

    /// <summary>True when <see cref="SaveFile"/> and <see cref="OpenFile"/> do something.</summary>
    public virtual bool HasFiles => false;

    public virtual void SaveFile(string name, string text) { }

    /// <summary>Lets the person pick a text file; <paramref name="done"/> is not called if they give up.</summary>
    public virtual void OpenFile(Action<string> done) { }

    /// <summary>The device and its graphics chip, and how the window sits on the screen, for the speed test.</summary>
    public virtual string About => "";
    public virtual string ScreenState => "";

    /// <summary>What plays the sounds in place of raylib; null where raylib does.</summary>
    public virtual ISpeaker? Speaker => null;

    /// <summary>Whether the graphics are fitted to the device the first time the game opens.</summary>
    public virtual bool FitsGraphics => false;
    /// <summary>The graphics of a device that is always the same, in place of the fitting: the level from 1, the size of the scene in percent now, and the most frames per second.</summary>
    public virtual (int Level, int Percent, int Fps)? Preset => null;

    /// <summary>Shows text that the person can copy.</summary>
    public virtual void Show(string title, string text) { }
}
