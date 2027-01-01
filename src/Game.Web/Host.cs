using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Game.Core.Net;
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

    [JSImport("globalThis.gameSave.keep")]
    internal static partial void KeepSave(string text);

    private sealed class BrowserSaveStore : ISaveStore
    {
        public string? Load() => LoadSave();
        public void Save(string text) => StoreSave(text);
        public void Keep(string old) => KeepSave(old);
    }

    [JSImport("globalThis.gameSave.loadChanges")]
    internal static partial string? LoadChanges();

    [JSImport("globalThis.gameSave.storeChanges")]
    internal static partial void StoreChanges(string text);

    [JSImport("globalThis.gameText.ask")]
    internal static partial void AskText(string title, string current);

    [JSImport("globalThis.gameText.show")]
    internal static partial void ShowText(string title, string text);

    [JSImport("globalThis.gameMouse.hold")]
    internal static partial void HoldPointer(bool on);

    [JSImport("globalThis.gameMouse.isHeld")]
    internal static partial bool IsMouseHeld();

    [JSImport("globalThis.gameMouse.show")]
    internal static partial void ShowPointer(bool on);

    /// <summary>Writes 7 numbers for each controller: index, buttons, the two sticks, and whether it is new in its place. Returns how many there are.</summary>
    [JSImport("globalThis.gamePads.read")]
    internal static partial int ReadGamepads([JSMarshalAs<JSType.MemoryView>] Span<double> into);

    [JSImport("globalThis.gamePads.name")]
    internal static partial string GamepadName(int index);

    [JSImport("globalThis.gamePads.rumble")]
    internal static partial void RumblePad(int index, double heavy, double light, double milliseconds);

    [JSImport("globalThis.gamePads.vibrate")]
    internal static partial void VibratePage([JSMarshalAs<JSType.Array<JSType.Number>>] int[] pattern);

    [JSImport("globalThis.gamePads.canVibrate")]
    internal static partial bool CanVibrate();

    [JSImport("globalThis.gameFile.save")]
    internal static partial void SaveTextFile(string name, string text);

    [JSImport("globalThis.gameFile.open")]
    internal static partial void OpenTextFile();

    [JSImport("globalThis.gameScreen.can")]
    internal static partial bool CanFill();

    [JSImport("globalThis.gameScreen.isFull")]
    internal static partial bool IsFull();


    [JSImport("globalThis.gameScreen.holdsClock")]
    private static partial bool PageIsHeld();

    [JSImport("globalThis.gameScreen.screenClock")]
    private static partial bool WasHandedOver();

    /// <summary>Whether the frame rate kept in the save needs the clock of the screen, asked before the game opens. Only for touch screens, so nothing chosen is 60.</summary>
    [JSExport]
    internal static bool WantsScreenClock() => Game.Core.Profile.Parse(LoadSave()).MaxFps is var fps and not Game.Core.Profile.NoFps && FramePacer.NeedsScreen(fps);

    [JSImport("globalThis.gameScreen.about")]
    internal static partial string AboutDevice();

    [JSImport("globalThis.gameScreen.machine")]
    internal static partial string AboutMachine();

    [JSImport("globalThis.gameScreen.build")]
    internal static partial string Build();

    [JSImport("globalThis.gameSound.open")]
    internal static partial bool OpenSound();

    [JSImport("globalThis.gameSound.broken")]
    internal static partial bool SoundBroken();

    [JSImport("globalThis.gameSound.load")]
    internal static partial void LoadSound(string id, byte[] ogg);

    [JSImport("globalThis.gameSound.play")]
    internal static partial void PlaySound(string id, float volume, float rate);

    [JSImport("globalThis.gameSound.tune")]
    internal static partial void PlayTune(string id, float volume);

    [JSImport("globalThis.gameSound.drop")]
    internal static partial void DropTune(string id);

    [JSImport("globalThis.gameSound.position")]
    internal static partial double PositionOfTune(string id);

    [JSImport("globalThis.gameSound.lost")]
    internal static partial double SoundLost();

    [JSImport("globalThis.gameSound.clock")]
    internal static partial double SoundClock();

    [JSImport("globalThis.gameSound.about")]
    internal static partial string AboutSound();

    /// <summary>The browser's own audio thread, through sound.js.</summary>
    private sealed class BrowserSpeaker : ISpeaker
    {
        public bool Open() => OpenSound();
        public bool Broken => SoundBroken();
        public void Load(string id, byte[] ogg) => LoadSound(id, ogg);
        public void Play(string id, float volume, float rate) => PlaySound(id, volume, rate);
        public void Tune(string id, float volume) => PlayTune(id, volume);
        public double PositionOf(string id) => PositionOfTune(id);
        public void Drop(string id) => DropTune(id);
        public double Lost => SoundLost();
        public double Clock => SoundClock();
        public string About => AboutSound();
    }

    [JSImport("globalThis.gameChannel.isQa")]
    private static partial bool IsQaPage();

    [JSImport("globalThis.gameChannel.version")]
    private static partial string PageVersion();

    [JSImport("globalThis.gameScreen.state")]
    internal static partial string StateOfScreen();

    [JSImport("globalThis.gameScreen.turn")]
    internal static partial void TurnScreen(bool wide);

    [JSImport("globalThis.gameScreen.fill")]
    internal static partial void Fill(bool on);

    private sealed class BrowserChanges : ISaveStore
    {
        public string? Load() => LoadChanges();
        public void Save(string text) => StoreChanges(text);
    }

    [JSImport("globalThis.gameNet.can")]
    internal static partial bool CanConnect();

    [JSImport("globalThis.gameNet.host")]
    internal static partial void HostRoom(string room, string config);

    [JSImport("globalThis.gameNet.join")]
    internal static partial void JoinRoom(string room, string config);

    [JSImport("globalThis.gameNet.send")]
    internal static partial void SendTo(int peer, byte[] data, bool reliable);

    [JSImport("globalThis.gameNet.drop")]
    internal static partial void DropPeer(int peer);

    [JSImport("globalThis.gameNet.close")]
    internal static partial void CloseRoom();

    [JSImport("globalThis.gameNet.invited")]
    internal static partial string InvitedTo();

    [JSImport("globalThis.gameNet.invitedSecret")]
    internal static partial string InvitedSecretOf();

    [JSImport("globalThis.gameNet.inviteUrl")]
    internal static partial string InviteAddress(string room, string secret);

    [JSImport("globalThis.gameNet.share")]
    internal static partial bool ShareInvite(string room, string secret, string text);

    [JSImport("globalThis.gameNet.refreshVersion")]
    internal static partial void RefreshLatestVersion();

    [JSImport("globalThis.gameNet.version")]
    internal static partial string LatestVersionOf();

    [JSImport("globalThis.gameNet.rememberRoom")]
    internal static partial void RememberRoomJs(string room, string secret, bool host);

    [JSImport("globalThis.gameNet.rememberedRoom")]
    internal static partial string RememberedRoomJs();

    [JSImport("globalThis.gameNet.forgetRoom")]
    internal static partial void ForgetRoomJs();

    [JSImport("globalThis.gameNet.reload")]
    internal static partial void ReloadPage();

    /// <summary>WebRTC, through net.js.</summary>
    private sealed class BrowserTransport : ITransport
    {
        public readonly Queue<NetEvent> Events = new();
        public void Host(string room, Game.Core.Network network) { Events.Clear(); HostRoom(room, network.Serialize()); }
        public void Join(string room, Game.Core.Network network) => JoinRoom(room, network.Serialize());
        public void Send(int peer, byte[] data, bool reliable) => SendTo(peer, data, reliable);
        public void Drop(int peer) => DropPeer(peer);
        public void Close() { CloseRoom(); Events.Clear(); }
        public bool Poll(out NetEvent e) => Events.TryDequeue(out e);
    }

    private static readonly BrowserTransport s_transport = new();

    [JSExport]
    internal static void Deliver(int kind, int peer, byte[] data, string text) =>
        s_transport.Events.Enqueue(new NetEvent((NetEventKind)kind, peer, data, text));

    private sealed class BrowserPlatform : Platform
    {
        public override ITransport? Transport => CanConnect() ? s_transport : null;
        public override string InvitedRoom => InvitedTo();
        public override string InvitedSecret => InvitedSecretOf();
        public override string Channel => IsQaPage() ? "qa" : "main";
        public override string Version
        {
            get
            {
                string page = PageVersion();
                return string.IsNullOrWhiteSpace(page) ? BuildStamp.Version : page;
            }
        }
        public override bool UpdatesInPlace => true;
        public override string InviteUrl(string room, string secret) => InviteAddress(room, secret);
        public override bool Invite(string room, string secret, string text) => ShareInvite(room, secret, text);
        public override void RefreshVersion() => RefreshLatestVersion();
        public override string LatestVersion() => LatestVersionOf();
        public override void RememberRoom(string room, string secret, bool host) => RememberRoomJs(room, secret, host);
        public override bool RememberedRoom(out string room, out string secret, out bool host)
        {
            room = secret = "";
            host = false;
            string text = RememberedRoomJs();
            if (text == "") return false;
            string[] parts = text.Split('|');
            if (parts.Length != 3) return false;
            (room, secret, host) = (parts[0], parts[1], parts[2] == "1");
            return room != "";
        }
        public override void ForgetRoom() => ForgetRoomJs();
        public override void ReloadForUpdate() => ReloadPage();
        public Action<string>? Pending;
        private const int MostPads = 8, Numbers = 7;
        private readonly double[] _pads = new double[MostPads * Numbers];
        private readonly Dictionary<int, (PadKind Kind, PadLook Look)> _kinds = [];

        public override void ReadPads(List<PadState> into)
        {
            int count = ReadGamepads(_pads);
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<double> pad = _pads.AsSpan(i * Numbers, Numbers);
                int index = (int)pad[0];
                // The name crosses over only when another controller takes the place.
                if (pad[6] != 0 || !_kinds.ContainsKey(index)) _kinds[index] = (PadState.KindOf(GamepadName(index)), PadState.LookOf(GamepadName(index)));
                into.Add(new PadState(index, _kinds[index].Kind, (uint)pad[1], new((float)pad[2], (float)pad[3]), new((float)pad[4], (float)pad[5]), Look: _kinds[index].Look));
            }
        }
        public override void Rumble(int pad, float heavy, float light, float seconds) => RumblePad(pad, heavy, light, seconds * 1000);
        public override bool PhoneVibrates => Touch && CanVibrate();
        public override void VibratePhone(IReadOnlyList<(int Milliseconds, int Strength)> pulses) => VibratePage([.. pulses.Select(p => p.Milliseconds)]);
        protected override void OnHidePointer(bool on) => ShowPointer(!on);
        public override bool HasText => true;
        public override bool HoldsClock => PageIsHeld();
        public override bool ScreenClock => WasHandedOver();
        public override bool AllMapsOpen => IsQaPage();
        public override bool DevTools => IsQaPage();
        public override bool HasFullscreen => CanFill();
        public override bool CanTurn => Touch;
        public override void Turn(bool wide) => TurnScreen(wide);
        public override bool Fullscreen { get => IsFull(); set => Fill(value); }
        public override void Ask(string title, string current, Action<string> done)
        {
            Pending = done;
            AskText(title, current);
        }
        public override bool MouseHeld => IsMouseHeld();
        protected override void OnHoldMouse(bool on) => HoldPointer(on);
        public override string About => $"{Build()} | {AboutDevice()} | {AboutMachine()}";
        public override ISpeaker? Speaker { get; } = new BrowserSpeaker();
        public override bool FitsGraphics => true;
        public override string ScreenState => StateOfScreen();
        public override bool HasFiles => true;
        public override void SaveFile(string name, string text) => SaveTextFile(name, text);
        public override void OpenFile(Action<string> done)
        {
            Pending = done;
            OpenTextFile();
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

    /// <summary>What the person typed in the box opened by <see cref="AskText"/>, or the file they picked.</summary>
    [JSExport]
    internal static void Answer(string text)
    {
        s_platform.Pending?.Invoke(text);
        s_platform.Pending = null;
    }

    /// <summary>Opens the canvas at its size in physical pixels.</summary>
    [JSExport]
    internal static void Start(int width, int height, int seed, bool touch, int touchSide, string preset)
    {
        s_platform.Touch = touch;
        s_platform.Compact = !touch;
        s_platform.TouchSide = touch ? touchSide : 0;
        Raylib.InitWindow(width, height, "Project Survivor: Data Leak");
        s_app = new GameApp((ulong)seed, new BrowserSaveStore(), s_platform);
        if (!string.IsNullOrWhiteSpace(preset)) s_app.StartTestPreset(preset);
    }

    [JSExport]
    internal static void Resize(int width, int height) => Raylib.SetWindowSize(width, height);

    [JSExport]
    internal static bool Frame(double milliseconds) => s_app?.Frame(milliseconds / 1000) ?? false;

    [JSExport]
    internal static int MostPixels() => s_app?.MostPixels ?? 0;

    [JSExport]
    internal static void Refreshed(double milliseconds) => s_app?.Refreshed(milliseconds / 1000);

    /// <summary>What clock.js should draw by: a <see cref="ClockKind"/>.</summary>
    [JSExport]
    internal static int Clock() => (int)(s_app?.Pace ?? ClockKind.Page);

    [JSExport]
    internal static void KeepRoom(double milliseconds) => s_app?.KeepRoom(milliseconds / 1000);

    [JSExport]
    internal static void Pointer(int phase, double x, double y, double milliseconds, int id, bool mouse) =>
        s_app?.Pointer(phase, (float)x, (float)y, milliseconds / 1000, id, mouse);

    /// <summary>Whether a click here may hide the pointer and hand the mouse to the camera.</summary>
    [JSExport]
    internal static bool TakesMouse(double x, double y) => s_app?.TakesMouse((float)x, (float)y) ?? false;

    [JSExport]
    internal static void MouseTurn(double x, double y) => s_app?.MouseTurn((float)x, (float)y);

    [JSExport]
    internal static void MouseButton(int button, bool down, double x, double y) => s_app?.MouseButton(button, down, (float)x, (float)y);

    [JSExport]
    internal static void MouseMoved(double x, double y) => s_app?.MouseMoved((float)x, (float)y);

    [JSExport]
    internal static void MouseLost() => s_app?.MouseLost();

    [JSExport]
    internal static void StartAudio() => s_app?.StartAudio();

    [JSExport]
    internal static void ClearInput() => s_app?.ClearInput();
}
