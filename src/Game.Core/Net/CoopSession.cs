using System.Diagnostics;
using System.Numerics;
using Game.Core.Systems;

namespace Game.Core.Net;

public enum CoopStage : byte { Connecting, Lobby, Running, Closed }

/// <summary>What a person brings to the room.</summary>
public sealed record Guest(string Name, string Monster, RunRules Rules, bool Ready);

public sealed record RunSetup(ulong Seed, int Map, int Difficulty);

/// <summary>
/// A co-op room for up to four. Every phone runs the whole simulation; what travels is only what each person pressed.
/// The host puts everyone's inputs in order, one frame per step, and never waits for anybody: a phone that lags or
/// comes back late receives the frames it missed and catches up. All phones are connected to the host only.
/// </summary>
public sealed class CoopSession
{
    public const int MaxPlayers = 4;
    private const byte Protocol = 1;
    private const int CheckEvery = 120, PacketBytes = 1100, QueueLimit = 4, MaxCatchUp = 5;

    private enum Note : byte { Hello, Refuse, Lobby, Update, Start, Command, Bye, Frames = 16, Inputs = 17 }

    public sealed class Member
    {
        public Guest Guest = new("", "", new RunRules(), false);
        /// <summary>Whether the person's phone is answering now.</summary>
        public bool Present = true;
        /// <summary>On the host, how the data gets to this person: the key of a text, or empty.</summary>
        public string Path = "";
        internal ulong Device;
        internal int Peer = -1;
        internal double HeardAt;
        // What the host keeps about a guest during a run.
        internal readonly Queue<ushort> Inputs = new();
        internal uint Queued, Used;
        internal ushort Last;
        internal int Acked = -1, Sent, Resyncs;
        internal double AckedAt;
    }

    private readonly ITransport _net;
    private readonly ContentStore _files;
    private readonly uint _version;
    private readonly ulong _device;
    private readonly Dictionary<int, double> _strangers = []; // connected, but not introduced yet
    private readonly Dictionary<int, string> _paths = [];
    private readonly List<(int Player, Command Command)> _commands = [];
    private readonly List<byte[]> _frames = [];
    private readonly Dictionary<int, uint> _checks = [];
    private Network _network;
    private Guest _me;
    private double _now = double.NaN, _heardHost, _retryAt, _startedAt, _calmSince, _stepsDue;
    private readonly Workers _workers;
    private bool _connected, _solo;
    private int _next;           // the next frame to play
    private uint _runId;
    private string _rules = "";

    public bool IsHost { get; }
    public string Room { get; private set; }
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
    public int Slot { get; private set; }
    public RunSetup Setup { get; private set; } = new(1, 0, 0);
    /// <summary>The run, from the moment it starts. The session steps it.</summary>
    public Simulation? Sim { get; private set; }
    /// <summary>Changes whenever a new run object replaces the previous one.</summary>
    public int Runs { get; private set; }
    /// <summary>Key of the message that explains why the room closed.</summary>
    public string Reason { get; private set; } = "";
    /// <summary>The host is gone and this phone goes on with the others on autopilot.</summary>
    public bool Solo => _solo;
    /// <summary>How far the present is between the last two steps, 0 to 1.</summary>
    public float Alpha { get; private set; } = 1;
    /// <summary>Seconds since the host was last heard; 0 on the host.</summary>
    public double Silence => IsHost || _solo ? 0 : Math.Max(0, _now - _heardHost);
    /// <summary>Frames received and not played yet.</summary>
    public int Backlog => IsHost || _solo ? 0 : _frames.Count - _next;
    public int Played => _next;

    public CoopSession(ITransport net, ContentStore files, Network network, Guest me, ulong device, string? room = null, Workers? workers = null)
    {
        (_net, _files, _network, _me, _device) = (net, files, network, me, device);
        _workers = workers ?? Workers.None;
        _version = files.Fingerprint();
        IsHost = room is null;
        Step = IsHost ? "opening" : "searching";
        Room = room ?? NewRoom();
        if (IsHost)
        {
            Members.Add(new Member { Guest = me with { Ready = true }, Device = device });
            net.Host(Room, network);
        }
        else net.Join(Room, network);
    }

    private static string NewRoom()
    {
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // no I or O, easy to read aloud
        return string.Create(5, 0, (span, _) => { for (int i = 0; i < span.Length; i++) span[i] = letters[Random.Shared.Next(letters.Length)]; });
    }

    /// <summary>What a person typed or pasted, as a room code; empty when it cannot be one.</summary>
    public static string CleanRoom(string typed)
    {
        string code = new([.. typed.Trim().ToUpperInvariant().Where(char.IsAsciiLetterUpper)]);
        return code.Length == 5 ? code : "";
    }

    // ---- The room ------------------------------------------------------------------------------------------------

    /// <summary>Changes this person's name, monster or readiness.</summary>
    public void Update(Guest me)
    {
        _me = me;
        if (IsHost) { Members[0].Guest = me with { Ready = true }; ShareLobby(); }
        else if (_connected) _net.Send(0, Write(Note.Update, w => WriteGuest(w, me)), true);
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
        }
        foreach (Member m in Members) SendStart(m);
        Begin();
    }

    /// <summary>Whether everyone who is still here has received the end of the run.</summary>
    public bool CanReturn => IsHost ? Stage == CoopStage.Lobby || Members.All(m => !m.Present || m.Peer < 0 || m.Acked >= _frames.Count || _now - m.HeardAt > _network.AwaySeconds)
        : Stage == CoopStage.Lobby;

    /// <summary>After a run, the host takes everyone back to the room.</summary>
    public void BackToRoom()
    {
        if (!IsHost || Stage != CoopStage.Running) return;
        Stage = CoopStage.Lobby;
        Members.RemoveAll(m => m.Peer < 0 && m.Device != _device);
        foreach (Member m in Members.Skip(1)) m.Guest = m.Guest with { Ready = false };
        ShareLobby();
    }

    public void Leave()
    {
        if (Stage == CoopStage.Closed) return;
        byte[] bye = Write(Note.Bye, _ => { });
        if (IsHost) { foreach (Member m in Members) if (m.Peer >= 0) _net.Send(m.Peer, bye, true); }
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

    private void Begin()
    {
        Content content = IsHost ? _files.Load() : _files.LoadWith(_rules);
        Sim?.Dispose();
        Entrant[] entrants = [.. Members.Select(m => new Entrant(
            content.Monsters.FirstOrDefault(d => d.Id == m.Guest.Monster) ?? content.Monsters[0], m.Guest.Rules, m.Guest.Name))];
        Sim = new Simulation(content, entrants, Setup.Seed, Setup.Map, Setup.Difficulty, Slot, _workers) { Cheers = true };
        Runs++;
        _frames.Clear();
        _checks.Clear();
        _commands.Clear();
        _pending.Clear();
        _ghost = null;
        (_next, _lastSent, _stepsDue, _play, _extra, _sampled, _solo) = (0, 0, 0, 0, 0, 0, false);
        _lastCheck = (-1, 0);
        Alpha = 1;
        _startedAt = _calmSince = _heardHost = _now;
        Stage = CoopStage.Running;
    }

    // ---- Every drawn frame ---------------------------------------------------------------------------------------

    private bool _roll, _ult;

    /// <summary>Handles the network and moves the run forward. Returns how many steps were played.</summary>
    public int Advance(double now, in InputSnapshot input)
    {
        double passed = double.IsNaN(_now) ? 0 : Math.Clamp(now - _now, 0, 0.5);
        if (double.IsNaN(_now)) _heardHost = _startedAt = _retryAt = now;
        _now = now;
        while (Stage != CoopStage.Closed && _net.Poll(out NetEvent e)) Handle(e);
        if (Stage == CoopStage.Closed) return 0;
        if (!IsHost) KeepConnected();
        foreach ((int peer, double since) in _strangers.ToArray())
            if (now - since > 10) { _strangers.Remove(peer); _net.Drop(peer); }
        if (Stage != CoopStage.Running || Sim is null) return 0;

        // A press between two steps waits for the next one.
        _roll |= input.Roll;
        _ult |= input.Ult;
        return IsHost || _solo ? Author(passed, input.Move) : Follow(passed, input.Move);
    }

    private ushort TakeInput(Vector2 move)
    {
        ushort packed = Wire.Pack(new InputSnapshot(move, _roll, _ult));
        _roll = _ult = false;
        return packed;
    }

    /// <summary>Asks for something other than moving, at the next frame.</summary>
    public void Do(Command command)
    {
        if (IsHost || _solo) _commands.Add((Slot, command));
        else if (_connected) _net.Send(0, Write(Note.Command, w => { w.Write((byte)command.Kind); w.Write(command.Value); w.Write(command.Serial); }), true);
    }

    // ---- Host: decides the frames --------------------------------------------------------------------------------

    private int Author(double passed, Vector2 move)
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
                    if (i == Slot)
                    {
                        inputs[i] = Hidden ? Wire.Pack(default, away: true) : TakeInput(move);
                        m.Present = !Hidden;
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
        // A queue that keeps growing would only add delay.
        while (m.Inputs.Count > QueueLimit) { packed = Wire.Merge(packed, m.Inputs.Dequeue()); m.Used++; }
        return m.Last = packed;
    }

    private int _lastSent;

    private void SendFrames()
    {
        bool over = Sim!.Outcome != Outcome.Running;
        if (!over && _frames.Count - _lastSent < 2) return;
        _lastSent = _frames.Count;
        foreach (Member m in Members)
        {
            // Nothing goes out before the guest says where it is.
            if (m.Peer < 0 || m.Acked < 0 || m.Acked >= _frames.Count) continue;
            // Usually everything not confirmed is repeated, so a lost packet costs nothing. Someone far behind gets each part
            // once, and again only if no answer comes.
            bool far = _frames.Count - m.Acked > 90;
            if (!far || _now - m.AckedAt > 0.5 || m.Sent < m.Acked) { m.Sent = m.Acked; m.AckedAt = _now; }
            for (int packets = 0; packets < (far ? 6 : 2) && m.Sent < _frames.Count; packets++)
            {
                int first = m.Sent, bytes = 0, count = 0;
                while (first + count < _frames.Count && count < 255 && bytes + _frames[first + count].Length <= PacketBytes || count == 0)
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
                _net.Send(m.Peer, packet, false);
                m.Sent = first + count;
            }
        }
    }

    // ---- Guest: follows the frames and predicts its own body -----------------------------------------------------

    private readonly List<ushort> _pending = []; // sent and not used by any played frame yet
    private uint _sampled;                       // number of the newest input
    private double _play;
    private int _extra;
    private bool _starved;
    private (int Frame, uint Sum) _lastCheck = (-1, 0);
    private PlayerState? _ghost;

    /// <summary>
    /// The guest's own body as the controls say it should be by now, ahead of the frames from the host. Null when there is
    /// nothing to predict. Only for drawing.
    /// </summary>
    public PlayerState? Ghost => _ghost is not null && Predicting ? _ghost : null;
    public float GhostAlpha => (float)Math.Clamp(_stepsDue, 0, 1);
    /// <summary>What is left of the last correction; it fades instead of jumping.</summary>
    public Vector2 GhostOffset { get; private set; }

    private bool Predicting => !IsHost && !_solo && Sim is { Outcome: Outcome.Running, AnyDecision: false } sim
        && sim.Players[Slot] is { Idle: false, Away: false, Downed: false };

    private int Follow(double passed, Vector2 move)
    {
        Simulation sim = Sim!;
        // Playback runs a little faster or slower to keep a small reserve of frames.
        int backlog = Backlog, reserve = _network.BufferSteps + _extra, steps = 0;
        double rate = 1 + Math.Clamp((backlog - reserve) * 0.04, -0.15, 0.6);
        _play += passed * 60 * rate;
        long started = Stopwatch.GetTimestamp();
        bool behind = backlog > reserve + 24;
        while (_next < _frames.Count && (_play >= 1 || behind && Backlog > reserve && Stopwatch.GetElapsedTime(started).TotalMilliseconds < 18))
        {
            byte used = Wire.Play(sim, _frames[_next]);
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
        PlayerState me = sim.Players[Slot];
        bool had = Ghost is not null;
        Vector2 before = _ghost?.Position ?? me.Position;
        _ghost ??= new PlayerState { Monster = me.Monster, Rules = me.Rules };
        if (steps > 0 || !had)
        {
            _ghost.CopyMotion(me);
            if (Predicting) foreach (ushort input in _pending) PlayerSystem.Walk(sim, _ghost, Wire.Unpack(input));
        }
        Vector2 offset = GhostOffset + (before - _ghost.Position);
        GhostOffset = !Predicting || offset.Length() > 48 ? Vector2.Zero : offset * MathF.Exp(-(float)passed * 12);

        _stepsDue += passed * 60;
        if (_stepsDue > MaxCatchUp + 1) _stepsDue = MaxCatchUp;
        bool sampled = false;
        for (; _stepsDue >= 1; _stepsDue--)
        {
            ushort packed = TakeInput(move);
            _sampled++;
            _pending.Add(packed);
            if (_pending.Count > 60) _pending.RemoveAt(0);
            if (Predicting) PlayerSystem.Walk(sim, _ghost, Wire.Unpack(packed));
            sampled = true;
        }
        if (sampled && _connected) SendInputs();
        return steps;
    }

    /// <summary>Forgets the inputs up to the one a frame says it used. Only the last eight bits travel.</summary>
    private void Confirm(byte used)
    {
        int left = (byte)((byte)_sampled - used);
        if (left <= _pending.Count) _pending.RemoveRange(0, _pending.Count - left);
    }

    private void SendInputs()
    {
        int count = Math.Min(_pending.Count, 40);
        _net.Send(0, Write(Note.Inputs, w =>
        {
            w.Write(_runId);
            w.Write(_frames.Count);
            w.Write(_lastCheck.Frame);
            w.Write(_lastCheck.Sum);
            w.Write(_sampled - (uint)count + 1);
            w.Write((byte)count);
            for (int i = _pending.Count - count; i < _pending.Count; i++) w.Write(_pending[i]);
        }), false);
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
        _ghost = null;
        _stepsDue = 0;
        _frames.RemoveRange(_next, _frames.Count - _next);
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
                    w.Write(_version);
                    w.Write(_device);
                    WriteGuest(w, _me);
                }), true);
                break;
            case NetEventKind.Left when IsHost:
                _strangers.Remove(e.Peer);
                if (Members.Find(m => m.Peer == e.Peer) is not { } gone) break;
                gone.Peer = -1;
                gone.Present = false;
                if (Stage != CoopStage.Running) { Members.Remove(gone); ShareLobby(); }
                break;
            case NetEventKind.Left:
                _connected = false;
                _retryAt = _now + 1;
                break;
            case NetEventKind.Step: Step = e.Text; break;
            case NetEventKind.Path when IsHost:
                // It may come before the guest has said who they are.
                _paths[e.Peer] = e.Text;
                if (Members.Find(m => m.Peer == e.Peer) is { } far) far.Path = e.Text;
                break;
            case NetEventKind.Path: Path = e.Text; break;
            case NetEventKind.Failed:
                if (e.Text == "net_taken" && IsHost)
                {
                    Room = NewRoom();
                    _net.Host(Room, _network);
                }
                // Once inside, a failure of the meeting service does not matter: the phones talk directly.
                else if (Stage == CoopStage.Connecting) Close(e.Text);
                break;
            case NetEventKind.Data:
                // Whatever another device sends may be damaged or hostile; a message that does not read well is ignored.
                try { Read(e.Peer, e.Data!); }
                catch (Exception error) when (error is IOException or ArgumentException or FormatException or InvalidDataException or OverflowException) { }
                break;
        }
    }

    private void Read(int peer, byte[] data)
    {
        if (data.Length == 0) return;
        var note = (Note)data[0];
        using var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1));
        if (!IsHost) { ReadAsGuest(note, data, r); return; }
        Member? from = Members.Find(m => m.Peer == peer);
        if (from is null)
        {
            if (note == Note.Hello) Meet(peer, r);
            return;
        }
        from.HeardAt = _now;
        switch (note)
        {
            case Note.Update:
                Guest guest = ReadGuest(r);
                if (Stage != CoopStage.Running) { from.Guest = guest; ShareLobby(); }
                break;
            case Note.Bye:
                from.Peer = -1;
                from.Present = false;
                from.Device = 0;
                _net.Drop(peer);
                if (Stage != CoopStage.Running) { Members.Remove(from); ShareLobby(); }
                break;
            case Note.Command:
                if (Stage == CoopStage.Running && _commands.Count < 32) _commands.Add((Members.IndexOf(from), new Command((CommandKind)r.ReadByte(), r.ReadByte(), r.ReadByte())));
                break;
            case Note.Inputs: ReadInputs(from, r); break;
        }
    }

    private void Meet(int peer, BinaryReader r)
    {
        _strangers.Remove(peer);
        byte protocol = r.ReadByte();
        uint version = r.ReadUInt32();
        ulong device = r.ReadUInt64();
        Guest guest = ReadGuest(r);
        void Refuse(string why) => _net.Send(peer, Write(Note.Refuse, w => w.Write(why)), true);
        if (protocol != Protocol || version != _version) { Refuse("net_version"); return; }
        if (Stage == CoopStage.Running)
        {
            // Someone who fell out of this run comes back to their own monster.
            if (Members.Skip(1).FirstOrDefault(m => m.Device == device && m.Peer != peer && (m.Peer < 0 || _now - m.HeardAt > 1.5)) is not { } back)
            {
                Refuse("net_started");
                return;
            }
            if (back.Peer >= 0) _net.Drop(back.Peer);
            (back.Peer, back.HeardAt, back.Acked) = (peer, _now, -1);
            SendStart(back);
            return;
        }
        // The same phone coming back takes its old place.
        if (Members.Skip(1).FirstOrDefault(m => m.Device == device && _now - m.HeardAt > 6) is { } stale) { _net.Drop(stale.Peer); Members.Remove(stale); }
        if (Members.Count >= MaxPlayers) { Refuse("net_full"); return; }
        Members.Add(new Member { Guest = guest, Device = device, Peer = peer, HeardAt = _now, Path = _paths.GetValueOrDefault(peer, "") });
        ShareLobby();
    }

    private void ReadInputs(Member from, BinaryReader r)
    {
        if (Stage != CoopStage.Running || r.ReadUInt32() != _runId) return;
        int have = r.ReadInt32(), checkedAt = r.ReadInt32();
        uint sum = r.ReadUInt32(), first = r.ReadUInt32();
        int count = r.ReadByte();
        if (have < 0 || have > _frames.Count) return;
        if (from.Acked < 0) { from.Queued = from.Used = first - 1; from.Inputs.Clear(); from.Acked = have; from.Sent = have; from.AckedAt = _now; }
        else if (have > from.Acked) { from.Acked = have; from.AckedAt = _now; }
        for (int i = 0; i < count; i++)
        {
            ushort input = r.ReadUInt16();
            uint number = first + (uint)i;
            if ((int)(number - from.Queued) <= 0) continue;
            // Inputs older than the window were lost for good.
            if (number != from.Queued + 1) from.Used += number - from.Queued - 1;
            from.Queued = number;
            from.Inputs.Enqueue(input);
        }
        while (from.Inputs.Count > 40) { from.Inputs.Dequeue(); from.Used++; }
        if (_checks.TryGetValue(checkedAt, out uint mine) && mine != sum && from.Resyncs < 2)
        {
            // This phone no longer shows the same run: it plays everything again from the start.
            from.Resyncs++;
            from.Acked = -1;
            _runId = _runId == 0 ? 1 : _runId;
            SendStart(from, fresh: true);
        }
    }

    private void ReadAsGuest(Note note, byte[] data, BinaryReader r)
    {
        _heardHost = _now;
        switch (note)
        {
            case Note.Refuse:
                string why = r.ReadString();
                Close(why is "net_version" or "net_full" or "net_started" ? why : "net_unreachable");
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
                int first = BitConverter.ToInt32(data, 1), at = 6;
                for (int i = 0; i < data[5]; i++)
                {
                    int length = Wire.FrameLength(data[at], Sim.Players.Length);
                    if (at + length > data.Length) return;
                    if (first + i == _frames.Count) _frames.Add(data.AsSpan(at, length).ToArray());
                    at += length;
                }
                break;
        }
    }

    private void SendStart(Member to, bool fresh = false)
    {
        if (to.Peer < 0) return;
        _net.Send(to.Peer, Write(Note.Start, w =>
        {
            w.Write(_runId);
            w.Write(fresh);
            w.Write(_rules);
            WriteLobby(w, to);
        }), true);
    }

    private void ShareLobby()
    {
        if (!IsHost || Stage == CoopStage.Running) return;
        foreach (Member m in Members)
            if (m.Peer >= 0) _net.Send(m.Peer, Write(Note.Lobby, w => WriteLobby(w, m)), true);
    }

    private void WriteLobby(BinaryWriter w, Member to)
    {
        w.Write((byte)Members.IndexOf(to));
        w.Write(Setup.Seed);
        w.Write((byte)Setup.Map);
        w.Write((byte)Setup.Difficulty);
        w.Write((byte)Members.Count);
        foreach (Member m in Members) WriteGuest(w, m.Guest);
    }

    private void ReadLobby(BinaryReader r)
    {
        int slot = r.ReadByte();
        var setup = new RunSetup(r.ReadUInt64(), r.ReadByte(), r.ReadByte());
        int count = r.ReadByte();
        if (count is < 1 or > MaxPlayers || slot >= count) throw new InvalidDataException("lobby");
        var members = new List<Member>();
        for (int i = 0; i < count; i++) members.Add(new Member { Guest = ReadGuest(r) });
        (Slot, Setup) = (slot, setup);
        Members.Clear();
        Members.AddRange(members);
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
        w.Write((byte)g.Rules.ExtraPowerSlots);
        w.Write((byte)g.Rules.ExtraProtocolSlots);
        w.Write(g.Rules.CanReroll);
        w.Write(g.Rules.CanSkip);
        w.Write(g.Rules.CanBan);
        w.Write((byte)g.Rules.Bonus.Count);
        foreach ((string stat, float value) in g.Rules.Bonus) { w.Write(stat); w.Write(value); }
    }

    private static Guest ReadGuest(BinaryReader r)
    {
        string name = CleanName(r.ReadString()), monster = r.ReadString();
        bool ready = r.ReadBoolean();
        byte powers = r.ReadByte(), protocols = r.ReadByte();
        bool reroll = r.ReadBoolean(), skip = r.ReadBoolean(), ban = r.ReadBoolean();
        var bonus = new Dictionary<string, float>();
        for (int i = r.ReadByte(); i > 0; i--)
        {
            string stat = r.ReadString();
            float value = r.ReadSingle();
            if (Stats.Exists(stat) && float.IsFinite(value)) bonus[stat] = value;
        }
        return new Guest(name, monster, new RunRules(powers, protocols, reroll, skip, ban) { Bonus = bonus }, ready);
    }

    public static string CleanName(string name)
    {
        string clean = new([.. name.Where(c => c is >= ' ' and < (char)127 or > (char)160 and <= (char)255).Take(10)]);
        return clean.Trim();
    }
}
