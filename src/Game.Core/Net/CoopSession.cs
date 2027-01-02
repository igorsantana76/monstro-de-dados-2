using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using Game.Core.Systems;

namespace Game.Core.Net;

public enum CoopStage : byte { Connecting, Lobby, Running, Closed }

/// <summary>What a person brings to the room.</summary>
/// <param name="Build">The id in builds.json that takes the cards by itself; empty is the one suggested for the character.</param>
public sealed record Guest(string Name, string Monster, RunRules Rules, bool Ready, string Build = Builds.Manual, string Weapons = "", string Outfit = "", string Improvements = "");

/// <param name="Slots">Weapons and improvements that everybody may have, chosen by the host; 0 leaves to each one what was bought in the shop.</param>
public sealed record RunSetup(ulong Seed, int Map, int Difficulty, int Slots = 0);

/// <summary>
/// A co-op room for up to eight. Every device runs the whole simulation; what travels is only what each person pressed.
/// The host orders everybody's inputs, one frame per step, and never waits for anybody: a device that lags or comes
/// back late receives the frames it missed and catches up. One connection can carry several people (local co-op).
/// </summary>
public sealed class CoopSession
{
    public const int MaxPlayers = 8;
    public const int MaxLocal = MaxPlayers;
    private const byte Protocol = 7;
    private const int CheckEvery = 120, PacketBytes = 1100, QueueLimit = 12, MaxCatchUp = 5, MaxPending = 120;
    // A reliable refusal is sent first; the connection closes only after this many seconds so the message can leave.
    private const double RefuseLingerSeconds = 0.5;

    private enum Note : byte { Hello, Refuse, Lobby, Update, Start, Command, Bye, Wait, Frames = 16, Inputs = 17 }

    /// <summary>A device asking to come in by code, waiting for the host's answer.</summary>
    public sealed class PendingRequest
    {
        public string Name { get; internal set; } = "";
        public int Count { get; internal set; }
        public string Version { get; internal set; } = "";
        internal int Peer;
        internal ulong Device;
        internal string Path = "";
        internal bool Split;
        internal List<Guest> Guests = [];
    }

    public sealed class Member
    {
        public Guest Guest = new("", "", new RunRules(), false);
        /// <summary>Whether the person's device is answering now.</summary>
        public bool Present = true;
        /// <summary>On the host, how the data gets to this person: the key of a text, or empty.</summary>
        public string Path = "";
        /// <summary>The build the person is running, when known.</summary>
        public string Version = "";
        /// <summary>Which shared screen this seat belongs to; seats of the same device share one.</summary>
        public int Screen;
        /// <summary>On a two-seat device: its two views are split third-person instead of shared top-down.</summary>
        public bool Split;
        /// <summary>Host local co-op: this seat's controller is away, so the autopilot plays it.</summary>
        public bool LocalAway { get; internal set; }
        /// <summary>Whether this device is the one holding this seat.</summary>
        public bool Owned;
        internal ulong Device;
        internal int Peer = -1;
        internal double HeardAt;
        // What the host keeps about a guest during a run.
        internal readonly Queue<ushort> Inputs = new();
        internal uint Queued, Used;
        internal ushort Last;
        internal int Acked = -1, Sent, Resyncs;
        internal double AckedAt;
        internal long SentBytes, RecvBytes;
        internal double NextSendAt;
    }

    private readonly ITransport _net;
    private readonly ContentStore _files;
    private readonly uint _rulesHash;
    private readonly string _build, _channel;
    private HashSet<string>? _monsterIds;
    private readonly ulong _device;
    private readonly List<PendingRequest> _requests = [];
    private readonly Dictionary<int, double> _strangers = []; // connected, but not introduced yet
    private readonly Dictionary<int, string> _paths = [];
    private readonly HashSet<ulong> _blocked = [];
    private readonly Dictionary<int, double> _dropAt = [];
    private readonly List<(int Player, Command Command)> _commands = [];
    private readonly List<byte[]> _frames = [];
    private readonly Dictionary<int, byte[]> _earlyFrames = [];
    private readonly Dictionary<int, uint> _checks = [];
    private Network _network;
    private List<Guest> _locals;
    private bool[] _localAway = [false];
    private bool _localSplit;
    private double _now = double.NaN, _heardHost, _retryAt, _startedAt, _calmSince, _stepsDue;
    private readonly Workers _workers;
    private bool _connected, _solo;
    private int _next;           // the next frame to play
    private uint _runId;
    private string _rules = "";

    public bool IsHost { get; }
    public string Room { get; private set; }
    /// <summary>
    /// The long secret that lets a link or QR join without the host's approval; rotated when the host removes somebody.
    /// On a guest it is the secret it was given (or empty for a typed code), kept so the device has one source of truth.
    /// </summary>
    public string Secret { get; private set; }
    /// <summary>Who asked for approval to enter, on the host.</summary>
    public IReadOnlyList<PendingRequest> Pending => _requests;
    /// <summary>The build the other side said it was running, when that matters (refusal or newer guest).</summary>
    public string OtherVersion { get; private set; } = "";
    /// <summary>On the host: somebody with a newer build, that cannot play with this one, tried to come in.</summary>
    public bool HostOutdated { get; private set; }
    public string NewerVersion { get; private set; } = "";
    public CoopStage Stage { get; private set; } = CoopStage.Connecting;
    /// <summary>While connecting, the key of the text that says what is being done.</summary>
    public string Step { get; private set; }
    /// <summary>On a guest, how the data gets to the host: the key of a text, or empty.</summary>
    public string Path { get; private set; } = "";
    /// <summary>
    /// The host's game is out of sight. The run must not stop for the others, so the autopilot plays for the host. A guest needs
    /// nothing: the host sees that it went silent.
    /// </summary>
    public bool Hidden { get; set; }
    /// <summary>Host first. During a run, the order is the order of the players.</summary>
    public List<Member> Members { get; } = [];
    /// <summary>This device's local players in local-seat order (seat 0 first).</summary>
    public IReadOnlyList<Guest> Locals => _locals;
    /// <summary>The first seat of this device.</summary>
    public int Slot { get; private set; }
    /// <summary>How many seats this device controls; they are contiguous from <see cref="Slot"/>.</summary>
    public int LocalCount { get; private set; } = 1;
    /// <summary>This device's two local seats use split view (only possible with exactly two).</summary>
    public bool LocalSplit => LocalCount == 2 && (Slot < Members.Count ? Members[Slot].Split : _localSplit);
    public RunSetup Setup { get; private set; } = new(1, 0, 0);
    /// <summary>The run, from the moment it starts. The session steps it.</summary>
    public Simulation? Sim { get; private set; }
    /// <summary>Changes whenever a new run object replaces the previous one.</summary>
    public int Runs { get; private set; }
    /// <summary>Key of the message that explains why the room closed.</summary>
    public string Reason { get; private set; } = "";
    /// <summary>The host is gone and this device goes on with the others on autopilot.</summary>
    public bool Solo => _solo;
    /// <summary>How far the present is between the last two steps, 0 to 1.</summary>
    public float Alpha { get; private set; } = 1;
    /// <summary>Seconds since the host was last heard; 0 on the host.</summary>
    public double Silence => IsHost || _solo ? 0 : Math.Max(0, _now - _heardHost);
    /// <summary>Frames received and not played yet.</summary>
    public int Backlog => IsHost || _solo ? 0 : _frames.Count - _next;
    public int Played => _next;
    /// <summary>Bytes sent and received for one seat since the room opened.</summary>
    public (long Sent, long Recv) Usage(int slot) => slot >= 0 && slot < Members.Count
        ? IsHost ? (Members[slot].SentBytes, Members[slot].RecvBytes)
        : Members[slot].Owned && slot == Slot ? (_selfSentBytes, _selfRecvBytes) : (0, 0)
        : (0, 0);
    private long _selfSentBytes, _selfRecvBytes;
    /// <summary>Whether this device controls the seat.</summary>
    public bool Owns(int slot) => slot >= 0 && slot < Members.Count && Members[slot].Owned;

    public CoopSession(ITransport net, ContentStore files, Network network, Guest me, ulong device, string? room = null, Workers? workers = null, IReadOnlyList<Guest>? locals = null,
        string build = "dev", string channel = "main", string secret = "", string hostRoom = "", bool split = false)
    {
        (_net, _files, _network, _device) = (net, files, network, device);
        (_build, _channel) = (build, channel);
        _workers = workers ?? Workers.None;
        _rulesHash = files.RulesFingerprint();
        _locals = [.. locals ?? [me]];
        if (_locals.Count == 0) _locals.Add(me);
        LocalCount = _locals.Count;
        if (LocalCount > MaxPlayers) { _locals.RemoveRange(MaxPlayers, LocalCount - MaxPlayers); LocalCount = MaxPlayers; }
        _localAway = new bool[LocalCount];
        IsHost = room is null;
        _localSplit = split && LocalCount == 2;
        // A local room has no remote guests, so it never needs a random secret (nor native crypto on the Switch).
        Secret = IsHost ? (secret != "" ? secret : net is LocalTransport ? "" : NewSecret()) : secret;
        Step = IsHost ? "opening" : "searching";
        Room = room ?? (hostRoom != "" ? hostRoom : NewRoom());
        if (IsHost)
        {
            for (int i = 0; i < _locals.Count; i++)
            {
                _locals[i] = _locals[i] with { Ready = Builds.Complete(_files.Load(), _locals[i]) };
                Members.Add(new Member { Guest = _locals[i], Device = device, Owned = true, Present = true, Version = build, Screen = 0, Split = _localSplit });
            }
            Slot = 0;
            net.Host(Room, network);
        }
        else
        {
            net.Join(Room, network);
        }
    }

    private static string NewSecret()
    {
        Span<byte> bytes = stackalloc byte[18];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    /// <summary>
    /// Compares the numeric part (vX.Y.Z) of two build stamps; positive when a is newer. Equal numbers return 0 even
    /// when the commit hashes differ: a hash has no chronological order.
    /// </summary>
    public static int CompareVersion(string a, string b) => PartVersion(a).CompareTo(PartVersion(b));

    private static (int, int, int) PartVersion(string text)
    {
        ReadOnlySpan<char> s = text.AsSpan().Trim();
        while (s.Length > 0 && (s[0] == 'v' || s[0] == 'V')) s = s[1..];
        int end = 0;
        while (end < s.Length && (char.IsAsciiDigit(s[end]) || s[end] == '.')) end++;
        string[] bits = s[..end].ToString().Split('.');
        int Get(int i) => i < bits.Length && int.TryParse(bits[i], NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
        return (Get(0), Get(1), Get(2));
    }

    private static string NewRoom()
    {
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // no I or O, easy to read aloud
        return string.Create(5, 0, (span, _) => { for (int i = 0; i < span.Length; i++) span[i] = letters[Random.Shared.Next(letters.Length)]; });
    }

    /// <summary>What a person typed or pasted, as a room code; empty when it cannot be one.</summary>
    public static string CleanRoom(string typed) => CleanRoom(typed, 5);

    public static string CleanRoom(string typed, int length)
    {
        string code = new([.. typed.Trim().ToUpperInvariant().Where(char.IsAsciiLetterUpper)]);
        return code.Length == length ? code : "";
    }

    // ---- The room ------------------------------------------------------------------------------------------------

    private HashSet<string> MonsterIds => _monsterIds ??= [.. _files.Load().Monsters.Select(m => m.Id)];

    /// <summary>Host-side sanitising of every value a device sends for one of its local seats.</summary>
    private Guest CleanGuest(Guest sent, Guest? previous, RunRules? ownerRules)
    {
        string name = CleanName(sent.Name ?? "");
        if (name == "") name = previous?.Name is { Length: > 0 } old ? old : "Jogador";
        string monster = sent.Monster is { Length: > 0 } id && MonsterIds.Contains(id)
            ? id : previous?.Monster is { Length: > 0 } oldMonster && MonsterIds.Contains(oldMonster) ? oldMonster : _files.Load().Monsters[0].Id;
        RunRules rules = ownerRules ?? sent.Rules;
        var clean = new Guest(name, monster, rules, sent.Ready, Builds.Resolve(_files.Load(), sent.Build ?? "", monster),
            string.Join(',', Builds.Weapons(_files.Load(), sent.Weapons ?? "", monster)), Game.Core.Outfit.Read(_files.Load(), monster, sent.Outfit).Text,
            string.Join(',', Builds.Improvements(_files.Load(), sent.Improvements ?? "")));
        return Builds.Complete(_files.Load(), clean) ? clean : clean with { Ready = false };
    }

    /// <summary>Changes this person's name, monster or readiness.</summary>
    public void Update(Guest me) => UpdateLocal(0, me);

    /// <summary>Adds a local seat on this same device (local co-op), on the host or on a guest; the seat shares this device's screen.</summary>
    public bool AddLocal(Guest guest)
    {
        if (Stage != CoopStage.Lobby || LocalCount >= MaxPlayers) return false;
        Guest clean = CleanGuest(guest, null, LocalCount > 0 ? _locals[0].Rules : null);
        if (IsHost)
        {
            if (Members.Count(m => m.Owned || m.Peer >= 0) >= MaxPlayers) return false;
            _locals.Add(clean);
            Members.Insert(LocalCount, new Member { Guest = clean, Device = _device, Owned = true, Present = true, Version = _build, Screen = 0, Split = _localSplit });
            LocalCount++;
            Array.Resize(ref _localAway, LocalCount);
            ShareLobby();
            return true;
        }
        if (!_connected || Members.Count >= MaxPlayers) return false;
        _locals.Add(clean);
        LocalCount++;
        Array.Resize(ref _localAway, LocalCount);
        _net.Send(0, Write(Note.Update, w => { WriteLocals(w, _locals); w.Write((byte)255); w.Write((byte)(_localSplit ? 1 : 0)); }), true);
        return true;
    }

    /// <summary>
    /// Removes one of this device's extra local seats (never seat 1), lobby only, on the host or on a guest.
    /// The other seats keep their people, names, characters and controllers.
    /// </summary>
    public bool RemoveLocal(int localIndex)
    {
        if (Stage != CoopStage.Lobby || localIndex <= 0 || localIndex >= LocalCount) return false;
        int at = Slot + localIndex;
        _locals.RemoveAt(localIndex);
        LocalCount--;
        if (_localAway.Length > LocalCount)
        {
            var away = new bool[LocalCount];
            for (int i = 0, j = 0; i < _localAway.Length && j < away.Length; i++) { if (i == localIndex) continue; away[j++] = _localAway[i]; }
            _localAway = away;
        }
        if (at >= 0 && at < Members.Count) Members.RemoveAt(at);
        if (LocalCount != 2) _localSplit = false;
        if (IsHost)
        {
            foreach (Member m in Members) if (m.Owned) m.Split = _localSplit;
            ShareLobby();
            return true;
        }
        if (!_connected) return false;
        _net.Send(0, Write(Note.Update, w => { WriteLocals(w, _locals); w.Write((byte)localIndex); w.Write((byte)(_localSplit ? 1 : 0)); }), true);
        return true;
    }

    /// <summary>Two local seats may switch between split third-person views and the shared top-down camera in the lobby.</summary>
    public void SetLocalSplit(bool on)
    {
        on &= LocalCount == 2;
        if (Stage != CoopStage.Lobby || LocalSplit == on && _localSplit == on) return;
        _localSplit = on;
        if (Slot < Members.Count)
            for (int i = 0; i < LocalCount && Slot + i < Members.Count; i++) Members[Slot + i].Split = on;
        if (IsHost) { ShareLobby(); return; }
        if (_connected) _net.Send(0, Write(Note.Update, w => { WriteLocals(w, _locals); w.Write((byte)255); w.Write((byte)(on ? 1 : 0)); }), true);
    }

    /// <summary>A local controller is gone, so the autopilot plays its seat until it presses a button again.</summary>
    public void SetLocalAway(int localIndex, bool away)
    {
        if (localIndex < 0 || localIndex >= LocalCount) return;
        if (IsHost)
        {
            if (localIndex < Members.Count) Members[localIndex].LocalAway = away;
            return;
        }
        if (_localAway.Length < LocalCount) Array.Resize(ref _localAway, LocalCount);
        _localAway[localIndex] = away;
        if (Slot + localIndex < Members.Count) Members[Slot + localIndex].LocalAway = away;
    }

    /// <summary>Whether one of this device's local seats is being played by the autopilot while its controller is away.</summary>
    public bool IsLocalAway(int localIndex) =>
        localIndex >= 0 && localIndex < LocalCount && (IsHost ? localIndex < Members.Count && Members[localIndex].LocalAway : localIndex < _localAway.Length && _localAway[localIndex]);

    /// <summary>Changes one of this device's local seats; readiness and choices belong to that seat only.</summary>
    public void UpdateLocal(int localIndex, Guest me)
    {
        if (localIndex < 0 || localIndex >= _locals.Count) return;
        Guest clean = CleanGuest(me, _locals[localIndex], localIndex == 0 ? null : _locals[0].Rules);
        _locals[localIndex] = clean;
        // Every extra local seat of one owner uses the same RunRules as its seat 0.
        if (localIndex == 0)
            for (int i = 1; i < _locals.Count; i++)
            {
                _locals[i] = _locals[i] with { Rules = clean.Rules };
                if (IsHost && i < Members.Count) Members[i].Guest = Members[i].Guest with { Rules = clean.Rules };
            }
        if (IsHost)
        {
            if (localIndex < Members.Count) Members[localIndex].Guest = clean;
            ShareLobby();
            return;
        }
        if (!_connected) return;
        _net.Send(0, Write(Note.Update, w => { WriteLocals(w, _locals); w.Write((byte)255); w.Write((byte)(_localSplit ? 1 : 0)); }), true);
    }

    public void Choose(RunSetup setup)
    {
        if (!IsHost || setup == Setup) return;
        Setup = setup;
        ShareLobby();
    }

    public bool CanStart => IsHost && Stage == CoopStage.Lobby && Members.Count > 1 && Members.All(m => m.Guest.Ready);

    public void Start()
    {
        if (!CanStart) return;
        _runId = (uint)Random.Shared.Next(1, int.MaxValue);
        _rules = _files.ExportRules();
        foreach (Member m in Members)
        {
            m.Inputs.Clear();
            (m.Queued, m.Used, m.Last, m.Acked, m.Sent, m.Resyncs) = (0, 0, 0, -1, 0, 0);
            m.AckedAt = 0;
        }
        SendStartToAll();
        Begin();
    }

    /// <summary>Whether everyone who is still here has received the end of the run.</summary>
    public bool CanReturn => IsHost ? Stage == CoopStage.Lobby || Members.All(m => !m.Present || m.Peer < 0 || m.Owned || Connection(m.Peer).Acked >= _frames.Count || _now - Connection(m.Peer).HeardAt > _network.AwaySeconds)
        : Stage == CoopStage.Lobby;

    /// <summary>After a run, the host takes everyone back to the room.</summary>
    public void BackToRoom()
    {
        if (!IsHost || Stage != CoopStage.Running) return;
        Stage = CoopStage.Lobby;
        // Seats of devices that are gone leave; own local seats stay.
        Members.RemoveAll((Member m) => !m.Owned && m.Peer < 0);
        foreach (Member m in Members) if (!m.Owned) m.Guest = m.Guest with { Ready = false };
        ShareLobby();
    }

    public void Leave()
    {
        if (Stage == CoopStage.Closed) return;
        byte[] bye = Write(Note.Bye, _ => { });
        if (IsHost) { foreach (int peer in Peers()) _net.Send(peer, bye, true); }
        else if (_connected) _net.Send(0, bye, true);
        Close("");
    }

    private void Close(string reason)
    {
        Reason = reason;
        Stage = CoopStage.Closed;
        _net.Close();
    }

    public void DisposeRun()
    {
        Sim?.Dispose();
        Sim = null;
    }

    /// <summary>The connection that carries this peer, written on its first seat.</summary>
    private Member Connection(int peer)
    {
        foreach (Member m in Members) if (m.Peer == peer) return m;
        return Members.Count > 0 ? Members[0] : new Member();
    }

    private IEnumerable<int> Peers()
    {
        var seen = new HashSet<int>();
        foreach (Member m in Members) if (m.Peer >= 0 && seen.Add(m.Peer)) yield return m.Peer;
    }

    private List<Member> SeatsOf(int peer)
    {
        var seats = new List<Member>();
        foreach (Member m in Members) if (m.Peer == peer) seats.Add(m);
        return seats;
    }

    private void Begin()
    {
        Content content = IsHost ? _files.Load() : _files.LoadWith(_rules);
        Sim?.Dispose();
        Entrant[] entrants = [.. Members.Select(m => new Entrant(
            content.Monsters.FirstOrDefault(d => d.Id == m.Guest.Monster) ?? content.Monsters[0], Setup.Slots <= 0 ? Open(m.Guest.Rules) : Open(m.Guest.Rules) with
            {
                ExtraPowerSlots = Math.Max(0, Setup.Slots - content.Balance.PowerSlots), ExtraProtocolSlots = Math.Max(0, Setup.Slots - content.Balance.ProtocolSlots),
            }, m.Guest.Name, m.Guest.Build, m.Guest.Build == Builds.Custom ? m.Guest.Weapons : "", m.Guest.Build == Builds.Custom ? m.Guest.Improvements : "", Outfit: m.Guest.Outfit))];
        RunRules Open(RunRules rules) => content.Coop.UnlockAll != 0 ? rules with { LockedIds = [] } : rules;
        int[] screens = [.. Members.Select(m => m.Screen)];
        bool[] splits = [.. Members.Select(m => m.Split)];
        Sim = new Simulation(content, entrants, Setup.Seed, Setup.Map, Setup.Difficulty, Slot, _workers, null, screens, splits) { Cheers = true };
        Runs++;
        _frames.Clear();
        _earlyFrames.Clear();
        _checks.Clear();
        _commands.Clear();
        _pending = [.. Enumerable.Range(0, LocalCount).Select(_ => new List<ushort>())];
        _sampled = new uint[LocalCount];
        _ghosts = new PlayerState?[LocalCount];
        _ghostOffsets = new Vector2[LocalCount];
        (_next, _stepsDue, _play, _extra, _solo) = (0, 0, 0, 0, false);
        _lastCheck = (-1, 0);
        _nextInputSend = 0;
        _rollLatch = new bool[LocalCount];
        _ultLatch = new bool[LocalCount];
        Alpha = 1;
        _startedAt = _calmSince = _heardHost = _now;
        Stage = CoopStage.Running;
    }

    // ---- Every drawn frame ---------------------------------------------------------------------------------------

    private bool[] _rollLatch = [false], _ultLatch = [false];

    /// <summary>Handles the network and moves the run forward. Returns how many steps were played.</summary>
    public int Advance(double now, in InputSnapshot input)
    {
        Span<InputSnapshot> one = stackalloc InputSnapshot[1];
        one[0] = input;
        return AdvanceMany(now, one);
    }

    /// <summary>The same with one input for each seat of this device.</summary>
    public int AdvanceMany(double now, ReadOnlySpan<InputSnapshot> inputs)
    {
        double passed = double.IsNaN(_now) ? 0 : Math.Clamp(now - _now, 0, 0.5);
        if (double.IsNaN(_now)) _heardHost = _startedAt = _retryAt = now;
        _now = now;
        while (Stage != CoopStage.Closed && _net.Poll(out NetEvent e)) Handle(e);
        if (Stage == CoopStage.Closed) return 0;
        if (_dropAt.Count > 0)
        {
            foreach ((int peer, double at) in _dropAt.ToArray())
            {
                if (now < at) continue;
                _dropAt.Remove(peer);
                _net.Drop(peer);
            }
        }
        if (!IsHost) KeepConnected();
        foreach ((int peer, double since) in _strangers.ToArray())
            if (now - since > 10) { _strangers.Remove(peer); _net.Drop(peer); }
        if (Stage != CoopStage.Running || Sim is null) return 0;

        // A press between two steps waits for the next one.
        int count = Math.Min(LocalCount, inputs.Length);
        for (int i = 0; i < count; i++) { _rollLatch[i] |= inputs[i].Roll; _ultLatch[i] |= inputs[i].Ult; }
        Span<InputSnapshot> local = stackalloc InputSnapshot[Math.Max(1, LocalCount)];
        for (int i = 0; i < LocalCount; i++) local[i] = i < inputs.Length ? inputs[i] : default;
        return IsHost || _solo ? Author(passed, local) : Follow(passed, local);
    }

    private ushort TakeInput(int local, Vector2 move)
    {
        ushort packed = Wire.Pack(new InputSnapshot(move, _rollLatch[local], _ultLatch[local]));
        _rollLatch[local] = _ultLatch[local] = false;
        return packed;
    }

    /// <summary>Asks for something other than moving, at the next frame.</summary>
    public void Do(Command command) => Do(Slot, command);

    public void Do(int slot, Command command)
    {
        if (slot < Slot || slot >= Slot + LocalCount) return;
        if (IsHost || _solo) _commands.Add((slot, command));
        else if (_connected) _net.Send(0, Write(Note.Command, w => { w.Write((byte)slot); w.Write((byte)command.Kind); w.Write(command.Value); w.Write(command.Serial); }), true);
    }

    // ---- Host: decides the frames --------------------------------------------------------------------------------

    private int Author(double passed, ReadOnlySpan<InputSnapshot> local)
    {
        Simulation sim = Sim!;
        int steps = 0;
        if (sim.Outcome == Outcome.Running)
        {
            _stepsDue += passed * 60;
            if (_stepsDue > MaxCatchUp + 1) _stepsDue = MaxCatchUp;
            Span<ushort> inputs = stackalloc ushort[Members.Count];
            Span<byte> used = stackalloc byte[Members.Count];
            for (; _stepsDue >= 1; _stepsDue--, steps++)
            {
                for (int i = 0; i < Members.Count; i++)
                {
                    Member m = Members[i];
                    if (m.Owned && i >= Slot && i < Slot + LocalCount)
                    {
                        int at = i - Slot;
                        bool away = Hidden || m.LocalAway;
                        inputs[i] = away ? Wire.Pack(default, away: true) : TakeInput(at, local[at].Move);
                        m.Present = !away;
                        continue;
                    }
                    inputs[i] = NextInput(m);
                    used[i] = (byte)m.Used;
                }
                byte[] frame = Wire.Frame(inputs, used, _commands);
                _commands.Clear();
                _frames.Add(frame);
                Wire.Play(sim, frame);
                _next++;
                Check();
            }
            Alpha = sim.Outcome == Outcome.Running ? (float)Math.Clamp(_stepsDue, 0, 1) : 1;
        }
        if (IsHost) SendFrames();
        return steps;
    }

    private ushort NextInput(Member m)
    {
        m.Present = m.Peer >= 0 && _now - m.HeardAt < _network.AwaySeconds;
        if (_solo || !m.Present)
        {
            m.Present = false;
            m.Inputs.Clear();
            m.Used = m.Queued;
            return Wire.Pack(default, away: true);
        }
        if (m.Inputs.Count == 0) return m.Last = Wire.Hold(m.Last);
        ushort packed = m.Inputs.Dequeue();
        m.Used++;
        // A queue that keeps growing would only add delay; keep the newest direction and any button.
        while (m.Inputs.Count > QueueLimit)
        {
            ushort older = m.Inputs.Dequeue();
            packed = Wire.Merge(older, packed);
            m.Used++;
        }
        return m.Last = packed;
    }

    private void SendFrames()
    {
        bool over = Sim!.Outcome != Outcome.Running;
        foreach (int peer in Peers())
        {
            Member device = Connection(peer);
            // Nothing goes out before the guest says where it is, nor after it has everything.
            if (device.Acked < 0 || device.Acked >= _frames.Count) continue;
            double rate = device.Path == "pathRelay" ? _network.HostRateRelay : _network.HostRateDirect;
            if (!over && _now < device.NextSendAt) continue;
            // Usually everything not confirmed is repeated, so a lost packet costs nothing. Someone far behind gets each part
            // once, and again only if no answer comes.
            bool far = _frames.Count - device.Acked > 90;
            if (!far || _now - device.AckedAt > 0.5 || device.Sent < device.Acked) { device.Sent = device.Acked; device.AckedAt = _now; }
            int maxPackets = far ? 6 : rate <= 15 ? 4 : 2;
            bool sent = false;
            for (int packets = 0; packets < maxPackets && device.Sent < _frames.Count; packets++)
            {
                int first = device.Sent, bytes = 0, count = 0;
                while (first + count < _frames.Count && count < 255 && (bytes + _frames[first + count].Length <= PacketBytes || count == 0))
                    bytes += _frames[first + count++].Length;
                var packet = new byte[6 + bytes];
                packet[0] = (byte)Note.Frames;
                BitConverter.TryWriteBytes(packet.AsSpan(1), first);
                packet[5] = (byte)count;
                int at = 6;
                for (int i = 0; i < count; i++)
                {
                    _frames[first + i].CopyTo(packet, at);
                    at += _frames[first + i].Length;
                }
                _net.Send(peer, packet, false);
                device.SentBytes += packet.Length;
                device.Sent = first + count;
                sent = true;
            }
            if (sent || over) device.NextSendAt = _now + 1 / Math.Max(1, rate);
        }
    }

    // ---- Guest: follows the frames and predicts its own body -----------------------------------------------------

    private List<ushort>[] _pending = [new List<ushort>()]; // sent and not used by any played frame yet
    private uint[] _sampled = new uint[1];                  // number of the newest input, per local seat
    private double _play, _nextInputSend;
    private int _extra;
    private bool _starved;
    private (int Frame, uint Sum) _lastCheck = (-1, 0);
    private PlayerState?[] _ghosts = [null];

    /// <summary>
    /// The first local hero as the controls say it should be by now, ahead of the frames from the host. Null when there is
    /// nothing to predict. Only for drawing.
    /// </summary>
    public PlayerState? Ghost => LocalCount == 1 && _ghosts[0] is not null && Predicting(0) ? _ghosts[0] : null;
    /// <summary>Any local seat's predicted hero, for split view and shared screens with several local seats.</summary>
    public PlayerState? GhostAt(int local) => local >= 0 && local < LocalCount && local < _ghosts.Length && _ghosts[local] is not null && Predicting(local) ? _ghosts[local] : null;
    public float GhostAlpha => (float)Math.Clamp(_stepsDue, 0, 1);
    /// <summary>What is left of the last correction; it fades instead of jumping.</summary>
    public Vector2 GhostOffset => _ghostOffsets.Length > 0 ? _ghostOffsets[0] : Vector2.Zero;
    public Vector2 GhostOffsetAt(int local) => local >= 0 && local < _ghostOffsets.Length ? _ghostOffsets[local] : Vector2.Zero;
    private Vector2[] _ghostOffsets = new Vector2[1];

    private bool Predicting(int local) => !IsHost && !_solo && !IsLocalAway(local) && Sim is { Outcome: Outcome.Running } sim
        && Slot + local < sim.Players.Length && sim.Players[Slot + local] is { Idle: false, Away: false, Downed: false, Choosing: false };

    private int Follow(double passed, ReadOnlySpan<InputSnapshot> local)
    {
        Simulation sim = Sim!;
        // Playback runs a little faster or slower to keep a small reserve of frames.
        int backlog = Backlog, reserve = _network.BufferSteps + _extra, steps = 0;
        double rate = 1 + Math.Clamp((backlog - reserve) * 0.04, -0.15, 0.6);
        _play += passed * 60 * rate;
        long started = Stopwatch.GetTimestamp();
        bool behind = backlog > reserve + 24;
        Span<byte> used = stackalloc byte[Math.Max(1, sim.Players.Length)];
        while (_next < _frames.Count && (_play >= 1 || behind && Backlog > reserve && Stopwatch.GetElapsedTime(started).TotalMilliseconds < 18))
        {
            byte[] frame = _frames[_next];
            Wire.Play(sim, frame, used);
            _next++;
            steps++;
            _play = Math.Max(0, _play - 1);
            Confirm(used);
            Check();
        }
        if (_play >= 1)
        {
            // Out of frames: hold the picture, and keep a larger reserve for a while.
            _play = 1;
            if (!_starved && sim.Outcome == Outcome.Running) { _extra = Math.Min(_extra + 1, 12); _calmSince = _now; }
            _starved = true;
        }
        else if (steps > 0) _starved = false;
        if (_extra > 0 && _now - _calmSince > 8) { _extra--; _calmSince = _now; }
        Alpha = sim.Outcome == Outcome.Running ? (float)Math.Clamp(_play, 0, 1) : 1;

        // Redo the inputs the host has not used yet on top of the confirmed position.
        for (int l = 0; l < LocalCount; l++)
        {
            int index = Slot + l;
            if (index >= sim.Players.Length) break;
            PlayerState me = sim.Players[index];
            bool had = _ghosts[l] is not null;
            bool predicting = Predicting(l);
            Vector2 before = _ghosts[l]?.Position ?? me.Position;
            _ghosts[l] ??= new PlayerState { Monster = me.Monster, Rules = me.Rules };
            if (steps > 0 || !had || !predicting)
            {
                _ghosts[l]!.CopyMotion(me);
                if (predicting) foreach (ushort input in _pending[l]) PlayerSystem.Walk(sim, _ghosts[l]!, Wire.Unpack(input));
            }
            Vector2 offset = _ghostOffsets[l] + (before - _ghosts[l]!.Position);
            _ghostOffsets[l] = !predicting || DetMath.Length(offset) > 48 ? Vector2.Zero : offset * DetMath.Exp(-(float)passed * 12);
            if (!predicting) _ghosts[l] = null;
        }

        _stepsDue += passed * 60;
        if (_stepsDue > MaxCatchUp + 1) _stepsDue = MaxCatchUp;
        bool sampled = false;
        for (; _stepsDue >= 1; _stepsDue--)
        {
            for (int l = 0; l < LocalCount; l++)
            {
                int index = Slot + l;
                if (index >= sim.Players.Length || _pending.Length <= l) continue;
                bool away = l < _localAway.Length && _localAway[l];
                if (away) _rollLatch[l] = _ultLatch[l] = false;
                ushort packed = away ? Wire.Pack(default, away: true) : TakeInput(l, l < local.Length ? local[l].Move : default);
                _sampled[l]++;
                _pending[l].Add(packed);
                while (_pending[l].Count > MaxPending) _pending[l].RemoveAt(0);
                if (Predicting(l) && _ghosts[l] is { } ghost) PlayerSystem.Walk(sim, ghost, Wire.Unpack(packed));
            }
            sampled = true;
        }
        double inputRate = Path == "pathRelay" ? _network.GuestRateRelay : _network.GuestRateDirect;
        if (sampled && _connected && _now >= _nextInputSend)
        {
            SendInputs();
            _nextInputSend = _now + 1 / Math.Max(1, inputRate);
        }
        return steps;
    }

    /// <summary>Forgets the inputs up to the one a frame says it used.</summary>
    private void Confirm(ReadOnlySpan<byte> used)
    {
        for (int l = 0; l < LocalCount; l++)
        {
            int index = Slot + l;
            if (index >= used.Length || l >= _pending.Length) continue;
            int left = (byte)((byte)_sampled[l] - used[index]);
            if (left <= _pending[l].Count) _pending[l].RemoveRange(0, _pending[l].Count - left);
        }
    }

    private void SendInputs()
    {
        if (LocalCount == 0) return;
        byte[] payload = Write(Note.Inputs, w =>
        {
            w.Write(_runId);
            w.Write(_frames.Count);
            w.Write(_lastCheck.Frame);
            w.Write(_lastCheck.Sum);
            for (int l = 0; l < LocalCount; l++)
            {
                int count = Math.Min(_pending[l].Count, MaxPending);
                w.Write(_sampled[l] - (uint)count + 1);
                w.Write((byte)count);
                for (int i = _pending[l].Count - count; i < _pending[l].Count; i++) w.Write(_pending[l][i]);
            }
        });
        _net.Send(0, payload, false);
        _selfSentBytes += payload.Length;
    }

    private void KeepConnected()
    {
        double limit = Stage == CoopStage.Connecting ? _network.ConnectSeconds : _network.LostSeconds;
        if (_solo) return;
        double silent = _now - (Stage == CoopStage.Connecting ? _startedAt : _heardHost);
        if (silent > limit && (Stage != CoopStage.Lobby || !_connected))
        {
            if (Stage == CoopStage.Running && Sim is { Outcome: Outcome.Running }) GoSolo();
            else if (Stage != CoopStage.Running) Close(Stage != CoopStage.Connecting ? "net_hostLeft" : Step == "linking" ? "net_unreachable" : "net_noAnswer");
            return;
        }
        // Long silence on an open line means the line is dead even if nobody said so.
        if (_connected && Stage == CoopStage.Running && Sim is { Outcome: Outcome.Running } && _now - _heardHost > 6 && _now > _retryAt) _connected = false;
        if (_connected || _now < _retryAt || Stage == CoopStage.Connecting) return;
        _retryAt = _now + 10; // enough for a relay to take over from a direct way that no longer opens
        _net.Join(Room, _network);
    }

    private void GoSolo()
    {
        _solo = true;
        _connected = false;
        for (int i = 0; i < _ghosts.Length; i++) _ghosts[i] = null;
        _stepsDue = 0;
        _frames.RemoveRange(_next, _frames.Count - _next);
        _earlyFrames.Clear();
        _net.Close();
    }

    // ---- Both ends must agree ------------------------------------------------------------------------------------

    private void Check()
    {
        if (_next % CheckEvery != 0) return;
        uint sum = Sim!.Checksum();
        _lastCheck = (_next, sum);
        if (!IsHost) return;
        _checks[_next] = sum;
        _checks.Remove(_next - CheckEvery * 30);
    }

    /// <summary>Test hook: how many times a guest had to replay the run because it no longer matched.</summary>
    public int Resyncs => Members.Sum(m => m.Resyncs);

    // ---- Messages ------------------------------------------------------------------------------------------------

    private void Handle(NetEvent e)
    {
        switch (e.Kind)
        {
            case NetEventKind.Open:
                if (IsHost && Stage == CoopStage.Connecting) Stage = CoopStage.Lobby;
                break;
            case NetEventKind.Joined when IsHost: _strangers[e.Peer] = _now; break;
            case NetEventKind.Joined:
                _connected = true;
                _heardHost = _now;
                Step = "waitHost";
                _net.Send(0, Write(Note.Hello, w =>
                {
                    w.Write(Protocol);
                    w.Write(_rulesHash);
                    w.Write(_channel);
                    w.Write(_build);
                    w.Write(Secret);
                    w.Write(_device);
                    WriteLocals(w, _locals);
                    w.Write((byte)(_localSplit ? 1 : 0));
                }), true);
                break;
            case NetEventKind.Left when IsHost:
                _strangers.Remove(e.Peer);
                _dropAt.Remove(e.Peer);
                _requests.RemoveAll(p => p.Peer == e.Peer);
                List<Member> gone = SeatsOf(e.Peer);
                if (gone.Count == 0) break;
                foreach (Member m in gone) { m.Peer = -1; m.Present = false; }
                if (Stage != CoopStage.Running) { Members.RemoveAll(m => gone.Contains(m)); ShareLobby(); }
                break;
            case NetEventKind.Left:
                _connected = false;
                _retryAt = _now + 1;
                break;
            case NetEventKind.Step: Step = e.Text; break;
            case NetEventKind.Path when IsHost:
                // It may come before the guest has said who they are.
                _paths[e.Peer] = e.Text;
                foreach (Member m in SeatsOf(e.Peer)) m.Path = e.Text;
                break;
            case NetEventKind.Path: Path = e.Text; break;
            case NetEventKind.Failed:
                if (e.Text == "net_taken" && IsHost)
                {
                    Room = NewRoom();
                    _net.Host(Room, _network);
                }
                // Once inside, a failure of the meeting service does not matter: the devices talk directly.
                else if (Stage == CoopStage.Connecting) Close(e.Text);
                break;
            case NetEventKind.Data:
                // Whatever another device sends may be damaged or hostile; a message that does not read well is ignored.
                try { Read(e.Peer, e.Data!); }
                catch (Exception error) when (error is IOException or ArgumentException or FormatException or InvalidDataException or OverflowException or IndexOutOfRangeException or EndOfStreamException) { }
                break;
        }
    }

    private void Read(int peer, byte[] data)
    {
        if (data.Length == 0 || data.Length > 32768) return;
        if (IsHost) { if (ConnectionOrNull(peer) is { } traffic) traffic.RecvBytes += data.Length; }
        else _selfRecvBytes += data.Length;
        var note = (Note)data[0];
        using var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1));
        if (!IsHost) { ReadAsGuest(note, data, r); return; }
        Member? from = ConnectionOrNull(peer);
        if (from is null)
        {
            if (note == Note.Hello) Meet(peer, r);
            return;
        }
        foreach (Member m in SeatsOf(peer)) m.HeardAt = _now;
        switch (note)
        {
            case Note.Update:
                if (Stage != CoopStage.Running)
                {
                    List<Guest> guests = ReadLocals(r);
                    int removed = r.ReadByte();
                    bool split = r.ReadByte() != 0;
                    List<Member> seats = SeatsOf(peer);
                    if (seats.Count > 0)
                    {
                        // A guest removed one of its extra local seats; remove the same seat here first.
                        if (Stage == CoopStage.Lobby && removed != 255 && removed > 0 && removed < seats.Count)
                        {
                            Members.Remove(seats[removed]);
                            seats.RemoveAt(removed);
                        }
                        for (int i = 0; i < guests.Count; i++)
                            guests[i] = CleanGuest(guests[i], i < seats.Count ? seats[i].Guest : null, i == 0 ? null : guests[0].Rules);
                        int shared = Math.Min(guests.Count, seats.Count);
                        for (int i = 0; i < shared; i++) seats[i].Guest = guests[i];
                        int extra = guests.Count - seats.Count;
                        // A guest asked for more local seats on its device. The seats stay together, on its screen.
                        if (extra > 0 && Stage == CoopStage.Lobby)
                        {
                            int used = Members.Count(m => m.Owned || m.Peer >= 0);
                            int take = Math.Min(extra, MaxPlayers - used);
                            int insertAt = Members.IndexOf(seats[^1]) + 1;
                            for (int i = 0; i < take; i++)
                                Members.Insert(insertAt + i, new Member
                                {
                                    Guest = guests[seats.Count + i], Device = seats[0].Device, Peer = peer, HeardAt = _now,
                                    Path = seats[0].Path, Present = true, Version = seats[0].Version, Screen = seats[0].Screen,
                                });
                        }
                        bool canSplit = guests.Count == 2;
                        foreach (Member m in Members) if (m.Peer == peer) m.Split = split && canSplit;
                    }
                    ShareLobby();
                }
                break;
            case Note.Bye:
                List<Member> leaving = SeatsOf(peer);
                foreach (Member m in leaving) { m.Peer = -1; m.Present = false; m.Device = 0; }
                _net.Drop(peer);
                if (Stage != CoopStage.Running) { Members.RemoveAll(m => leaving.Contains(m)); ShareLobby(); }
                break;
            case Note.Command:
                if (Stage == CoopStage.Running && _commands.Count < 32)
                {
                    int player = r.ReadByte();
                    var command = new Command((CommandKind)r.ReadByte(), r.ReadByte(), r.ReadByte());
                    if (player >= 0 && player < Members.Count && Members[player].Peer == peer) _commands.Add((player, command));
                }
                break;
            case Note.Inputs: ReadInputs(from, peer, r); break;
        }
    }

    private Member? ConnectionOrNull(int peer)
    {
        foreach (Member m in Members) if (m.Peer == peer) return m;
        return null;
    }

    private void Meet(int peer, BinaryReader r)
    {
        _strangers.Remove(peer);
        byte protocol = r.ReadByte();
        uint rules = r.ReadUInt32();
        string channel = r.ReadString();
        string build = r.ReadString();
        void Refuse(string why) => _net.Send(peer, Write(Note.Refuse, w => { w.Write(why); w.Write(_build); w.Write(_channel); }), true);
        void RefuseVersion()
        {
            // Only a build that cannot play here says that this game is old; another build of the same rules just comes in.
            if (channel == _channel && CompareVersion(build, _build) > 0 && (HostOutdated || CompareVersion(build, NewerVersion) > 0))
                (HostOutdated, NewerVersion) = (true, build);
            Refuse(channel != _channel ? "net_channel" : "net_version");
        }
        // What comes after the build changes with the protocol, so another protocol is answered before reading it.
        if (protocol != Protocol) { RefuseVersion(); return; }
        string secret = r.ReadString();
        ulong device = r.ReadUInt64();
        List<Guest> guests = ReadLocals(r);
        bool split = r.ReadByte() != 0;
        // A removed device is refused before secret or approval handling, on its own id even if it lies about nothing else.
        if (_blocked.Contains(device))
        {
            Refuse("net_removed");
            _dropAt[peer] = _now + RefuseLingerSeconds;
            return;
        }
        if (channel != _channel || rules != _rulesHash) { RefuseVersion(); return; }
        string path = _paths.GetValueOrDefault(peer, "");
        bool trusted = Secret.Length > 0 && string.Equals(secret, Secret, StringComparison.Ordinal);
        if (Stage == CoopStage.Running)
        {
            // Someone who fell out of this run comes back to their own seats (a typed code cannot bring a new person in).
            List<Member> back = [.. Members.Where(m => !m.Owned && m.Device == device && (m.Peer < 0 || _now - m.HeardAt > 1.5))];
            if (back.Count == 0 || back.Count != guests.Count)
            {
                Refuse("net_started");
                return;
            }
            int oldPeer = back[0].Peer;
            if (oldPeer >= 0 && oldPeer != peer) _net.Drop(oldPeer);
            foreach (Member m in back) { m.Peer = peer; m.HeardAt = _now; m.Acked = -1; m.Path = path; m.Present = true; m.Version = build; }
            SendStart(back[0], fresh: false);
            return;
        }
        // A device coming back takes its old seats in the lobby.
        List<Member> stale = [.. Members.Where(m => !m.Owned && m.Device == device && m.Peer < 0)];
        if (stale.Count > 0 && stale.Count == guests.Count)
        {
            Members.RemoveAll(m => stale.Contains(m));
            Admit(peer, device, guests, build, path, split);
            return;
        }
        if (!trusted)
        {
            // A typed code waits for the host to accept.
            _requests.RemoveAll(p => p.Peer == peer || p.Device == device);
            _requests.Add(new PendingRequest
            {
                Peer = peer, Device = device, Guests = guests, Path = path, Version = build, Count = guests.Count, Split = split,
                Name = string.Join(", ", guests.Select(g => g.Name)),
            });
            _net.Send(peer, Write(Note.Wait, _ => { }), true);
            return;
        }
        Admit(peer, device, guests, build, path, split);
    }

    private void Admit(int peer, ulong device, List<Guest> guests, string build, string path, bool split = false)
    {
        for (int i = 0; i < guests.Count; i++)
            guests[i] = CleanGuest(guests[i], null, i == 0 ? null : guests[0].Rules);
        int used = Members.Count(m => m.Owned || m.Peer >= 0);
        if (used + guests.Count > MaxPlayers)
        {
            _net.Send(peer, Write(Note.Refuse, w => { w.Write("net_full"); w.Write(_build); w.Write(_channel); }), true);
            return;
        }
        int screen = 1;
        foreach (Member m in Members) if (m.Screen >= screen) screen = m.Screen + 1;
        bool canSplit = guests.Count == 2;
        foreach (Guest g in guests)
            Members.Add(new Member { Guest = g, Device = device, Peer = peer, HeardAt = _now, Path = path, Present = true, Version = build, Screen = screen, Split = split && canSplit });
        ShareLobby();
    }

    /// <summary>Host: lets a request entered by code into the room.</summary>
    public void AcceptPending(int index)
    {
        if (!IsHost || index < 0 || index >= _requests.Count) return;
        PendingRequest request = _requests[index];
        _requests.RemoveAt(index);
        Admit(request.Peer, request.Device, request.Guests, request.Version, request.Path, request.Split);
    }

    /// <summary>Host: says no to a request entered by code.</summary>
    public void RejectPending(int index)
    {
        if (!IsHost || index < 0 || index >= _requests.Count) return;
        PendingRequest request = _requests[index];
        _requests.RemoveAt(index);
        _net.Send(request.Peer, Write(Note.Refuse, w => { w.Write("net_denied"); w.Write(_build); w.Write(_channel); }), true);
    }

    /// <summary>
    /// Host: removes a person (all seats of that device from the room) and keeps the device id blocked for the lifetime of
    /// the room; in a run the seats go to the autopilot. Rotates the room secret so the old link stops being trusted.
    /// Identity is client-supplied, so rotation plus host approval is the real protection.
    /// </summary>
    public void Kick(int slot)
    {
        if (!IsHost || slot < 0 || slot >= Members.Count) return;
        Member member = Members[slot];
        if (member.Owned) return;
        ulong device = member.Device;
        int peer = member.Peer;
        List<Member> seats = [.. Members.Where(m => !m.Owned && m.Device == device)];
        _blocked.Add(device);
        void RefuseTo(int target, double after = 0)
        {
            if (target < 0) return;
            _net.Send(target, Write(Note.Refuse, w => { w.Write("net_removed"); w.Write(_build); w.Write(_channel); }), true);
            _dropAt[target] = _now + RefuseLingerSeconds + after;
        }
        RefuseTo(peer);
        // Pending requests from the same device leave the queue and its connection is closed after the refusal.
        foreach (PendingRequest pending in _requests.Where(p => p.Device == device || p.Peer == peer).ToArray())
        {
            _requests.Remove(pending);
            if (pending.Peer != peer) RefuseTo(pending.Peer);
        }
        Secret = NewSecret();
        if (Stage == CoopStage.Running)
        {
            foreach (Member m in seats) { m.Peer = -1; m.Present = false; m.Device = 0; m.Inputs.Clear(); }
        }
        else
        {
            Members.RemoveAll(m => seats.Contains(m));
            ShareLobby();
        }
    }

    private void ReadInputs(Member connection, int peer, BinaryReader r)
    {
        if (Stage != CoopStage.Running || r.ReadUInt32() != _runId) return;
        int have = r.ReadInt32(), checkedAt = r.ReadInt32();
        uint sum = r.ReadUInt32();
        if (have < 0 || have > _frames.Count) return;
        List<Member> seats = SeatsOf(peer);
        if (seats.Count == 0) return;
        Member first = seats[0];
        bool fresh = first.Acked < 0;
        for (int s = 0; s < seats.Count; s++)
        {
            uint firstNumber = r.ReadUInt32();
            int count = r.ReadByte();
            if (count > MaxPending) return;
            Member seat = seats[s];
            if (fresh)
            {
                seat.Used = seat.Queued = firstNumber > 0 ? firstNumber - 1 : 0;
                seat.Inputs.Clear();
            }
            for (int i = 0; i < count; i++)
            {
                ushort input = r.ReadUInt16();
                uint number = firstNumber + (uint)i;
                if ((int)(number - seat.Queued) <= 0) continue;
                if (number != seat.Queued + 1) seat.Used += number - seat.Queued - 1;
                seat.Queued = number;
                seat.Inputs.Enqueue(input);
            }
            while (seat.Inputs.Count > MaxPending)
            {
                // At the limit keep the newest direction and any button that was pressed on the way.
                ushort drop = seat.Inputs.Dequeue();
                if (seat.Inputs.Count > 0) seat.Inputs.Enqueue(Wire.Merge(drop, seat.Inputs.Dequeue()));
                seat.Used++;
            }
        }
        if (fresh) { first.Acked = have; first.Sent = have; first.AckedAt = _now; }
        else if (have > first.Acked) { first.Acked = have; first.AckedAt = _now; }
        if (_checks.TryGetValue(checkedAt, out uint mine) && mine != sum && first.Resyncs < 2)
        {
            // This device no longer shows the same run: it plays everything again from the start.
            first.Resyncs++;
            first.Acked = -1;
            _runId = _runId == 0 ? 1 : _runId;
            SendStart(first, fresh: true);
        }
    }

    private void ReadAsGuest(Note note, byte[] data, BinaryReader r)
    {
        _heardHost = _now;
        switch (note)
        {
            case Note.Refuse:
                string why = r.ReadString();
                try { OtherVersion = r.ReadString(); _ = r.ReadString(); }
                catch (Exception) { /* an older refusal has only the reason */ }
                if (why is "net_version" or "net_channel" or "net_full" or "net_started" or "net_denied" or "net_removed") Close(why);
                else Close("net_unreachable");
                break;
            case Note.Wait:
                Step = "net_waiting";
                break;
            case Note.Lobby:
                // The run is over for the host: show its last moments before going back.
                while (Stage == CoopStage.Running && Sim is { Outcome: Outcome.Running } && _next < _frames.Count) { Wire.Play(Sim, _frames[_next]); _next++; }
                ReadLobby(r);
                Stage = CoopStage.Lobby;
                break;
            case Note.Start:
                uint run = r.ReadUInt32();
                bool fresh = r.ReadBoolean();
                string rules = r.ReadString();
                ReadLobby(r);
                if (run == _runId && Sim is not null && !fresh) break; // only the connection was new
                (_runId, _rules) = (run, rules);
                Begin();
                break;
            case Note.Bye:
                if (Stage == CoopStage.Running && Sim is { Outcome: Outcome.Running }) GoSolo();
                else Close("net_hostLeft");
                break;
            case Note.Frames when Stage == CoopStage.Running && Sim is not null:
                if (data.Length < 6) break;
                int first = BitConverter.ToInt32(data, 1), at = 6, count = data[5];
                if (first < 0) return;
                for (int i = 0; i < count; i++)
                {
                    if (at >= data.Length) return;
                    int length = Wire.FrameLength(data[at], Sim.Players.Length);
                    if (length <= 0 || at + length > data.Length) return;
                    long number = (long)first + i;
                    if (number >= _frames.Count && number <= _frames.Count + 600)
                    {
                        byte[] copy = data.AsSpan(at, length).ToArray();
                        if (number == _frames.Count)
                        {
                            _frames.Add(copy);
                            while (_earlyFrames.Remove(_frames.Count, out byte[]? next)) _frames.Add(next);
                        }
                        else _earlyFrames[(int)number] = copy;
                    }
                    at += length;
                }
                break;
        }
    }

    private void SendStart(Member to, bool fresh = false)
    {
        if (to.Peer < 0) return;
        int firstSlot = Members.IndexOf(to);
        // All seats of this device start at once.
        List<Member> seats = SeatsOf(to.Peer);
        int localCount = seats.Count;
        _net.Send(to.Peer, Write(Note.Start, w =>
        {
            w.Write(_runId);
            w.Write(fresh);
            w.Write(_rules);
            WriteLobby(w, firstSlot, localCount);
        }), true);
    }

    private void SendStartToAll()
    {
        foreach (int peer in Peers())
        {
            Member first = Connection(peer);
            SendStart(first);
        }
    }

    private void ShareLobby()
    {
        if (!IsHost || Stage == CoopStage.Running) return;
        foreach (int peer in Peers())
        {
            List<Member> seats = SeatsOf(peer);
            int firstSlot = Members.IndexOf(seats[0]);
            _net.Send(peer, Write(Note.Lobby, w => WriteLobby(w, firstSlot, seats.Count)), true);
        }
    }

    private void WriteLobby(BinaryWriter w, int slot, int localCount)
    {
        w.Write((byte)slot);
        w.Write((byte)localCount);
        w.Write(Setup.Seed);
        w.Write((byte)Setup.Map);
        w.Write((byte)Setup.Difficulty);
        w.Write((byte)Setup.Slots);
        w.Write((byte)Members.Count);
        foreach (Member m in Members) { WriteGuest(w, m.Guest); w.Write((byte)Math.Clamp(m.Screen, 0, 255)); w.Write((byte)(m.Split ? 1 : 0)); }
    }

    private void ReadLobby(BinaryReader r)
    {
        int slot = r.ReadByte(), localCount = r.ReadByte();
        var setup = new RunSetup(r.ReadUInt64(), r.ReadByte(), r.ReadByte(), r.ReadByte());
        int count = r.ReadByte();
        if (count is < 1 or > MaxPlayers || slot >= count || localCount < 1 || slot + localCount > count) throw new InvalidDataException("lobby");
        var members = new List<Member>();
        for (int i = 0; i < count; i++)
        {
            Guest g = ReadGuest(r);
            int screen = r.ReadByte();
            bool split = r.ReadByte() != 0;
            members.Add(new Member { Guest = g, Owned = i >= slot && i < slot + localCount, Present = true, Screen = screen, Split = split });
        }
        (Slot, LocalCount, Setup) = (slot, localCount, setup);
        if (!IsHost)
        {
            if (_locals.Count > LocalCount) _locals.RemoveRange(LocalCount, _locals.Count - LocalCount);
            for (int i = _locals.Count; i < LocalCount; i++) _locals.Add(members[slot + i].Guest);
            for (int i = 0; i < LocalCount && i < _locals.Count; i++)
                _locals[i] = _locals[i] with { Ready = members[slot + i].Guest.Ready };
            if (_localAway.Length != LocalCount) Array.Resize(ref _localAway, LocalCount);
            _localSplit = members[slot].Split;
        }
        Members.Clear();
        Members.AddRange(members);
    }

    private static List<Guest> ReadLocals(BinaryReader r)
    {
        int count = r.ReadByte();
        if (count is < 1 or > MaxLocal) throw new InvalidDataException("locals");
        var guests = new List<Guest>(count);
        for (int i = 0; i < count; i++) guests.Add(ReadGuest(r));
        return guests;
    }

    private static void WriteLocals(BinaryWriter w, IReadOnlyList<Guest> guests)
    {
        w.Write((byte)Math.Min(guests.Count, byte.MaxValue));
        foreach (Guest g in guests) WriteGuest(w, g);
    }

    private static byte[] Write(Note note, Action<BinaryWriter> body)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write((byte)note);
        body(w);
        return stream.ToArray();
    }

    private static void WriteGuest(BinaryWriter w, Guest g)
    {
        w.Write(g.Name);
        w.Write(g.Monster);
        w.Write(g.Ready);
        w.Write(g.Build);
        w.Write(g.Weapons);
        w.Write(g.Outfit);
        w.Write(g.Improvements);
        w.Write((byte)g.Rules.ExtraPowerSlots);
        w.Write((byte)g.Rules.ExtraProtocolSlots);
        w.Write(g.Rules.CanReroll);
        w.Write(g.Rules.CanSkip);
        w.Write(g.Rules.CanBan);
        w.Write((byte)g.Rules.Bonus.Count);
        foreach ((string stat, float value) in g.Rules.Bonus) { w.Write(stat); w.Write(value); }
        w.Write((byte)g.Rules.LockedIds.Length);
        foreach (string id in g.Rules.LockedIds) w.Write(id);
    }

    private static Guest ReadGuest(BinaryReader r)
    {
        string name = CleanName(r.ReadString()), monster = r.ReadString();
        bool ready = r.ReadBoolean();
        string build = r.ReadString(), weapons = r.ReadString(), outfit = r.ReadString(), improvements = r.ReadString();
        byte powers = r.ReadByte(), protocols = r.ReadByte();
        bool reroll = r.ReadBoolean(), skip = r.ReadBoolean(), ban = r.ReadBoolean();
        var bonus = new Dictionary<string, float>();
        for (int i = r.ReadByte(); i > 0; i--)
        {
            string stat = r.ReadString();
            float value = r.ReadSingle();
            if (Stats.Exists(stat) && float.IsFinite(value)) bonus[stat] = value;
        }
        string[] locked = [.. Enumerable.Range(0, r.ReadByte()).Select(_ => r.ReadString())];
        return new Guest(name, monster, new RunRules(powers, protocols, reroll, skip, ban, locked) { Bonus = bonus }, ready, build, weapons, outfit, improvements);
    }

    public static string CleanName(string name)
    {
        string clean = new([.. name.Where(c => c is >= ' ' and < (char)127 or > (char)160 and <= (char)255).Take(10)]);
        return clean.Trim();
    }
}
