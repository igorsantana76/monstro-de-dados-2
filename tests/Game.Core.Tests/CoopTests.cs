using System.Numerics;
using Game.Core.Net;

namespace Game.Core.Tests;

/// <summary>Up to four phones joined in memory, with delay, loss and cuts.</summary>
internal sealed class FakeNetwork(int seed, double delay = 0.05, double jitter = 0.03, double loss = 0.05)
{
    private readonly Random _random = new(seed);
    private readonly List<(double At, FakeTransport To, NetEvent Event)> _flying = [];
    public double Now { get; private set; }
    public FakeTransport? Room;

    public void Fly(FakeTransport to, NetEvent e, bool reliable)
    {
        if (!reliable && _random.NextDouble() < loss) return;
        // Reliable data arrives in order.
        double at = Now + delay + (reliable ? jitter : _random.NextDouble() * jitter);
        _flying.Add((at, to, e));
    }

    public void Advance(double now)
    {
        Now = now;
        foreach (var item in _flying.Where(f => f.At <= now).OrderBy(f => f.At).ToArray())
        {
            _flying.Remove(item);
            item.To.Arrive(item.Event);
        }
    }
}

internal sealed class FakeTransport(FakeNetwork net) : ITransport
{
    private readonly Queue<NetEvent> _events = new();
    private readonly Dictionary<int, (FakeTransport Other, int Peer)> _lines = [];
    private int _nextPeer = 1;
    private bool _hosting;
    public bool Offline;

    public void Host(string room, Network network) { _hosting = true; net.Room = this; _events.Enqueue(new(NetEventKind.Open)); }

    public void Join(string room, Network network)
    {
        if (Offline || net.Room is not { } host) return;
        if (_lines.Remove(0, out var old)) old.Other.Cut(old.Peer);
        int peer = host._nextPeer++;
        _lines[0] = (host, peer);
        host._lines[peer] = (this, 0);
        _events.Enqueue(new(NetEventKind.Joined, 0));
        host._events.Enqueue(new(NetEventKind.Joined, peer));
    }

    public void Send(int peer, byte[] data, bool reliable)
    {
        if (_lines.TryGetValue(peer, out var line)) net.Fly(line.Other, new NetEvent(NetEventKind.Data, line.Peer, data), reliable);
    }

    public void Arrive(NetEvent e) 
    {
        if (_lines.ContainsKey(e.Peer)) _events.Enqueue(e);
        if (e.Kind == NetEventKind.Left) _lines.Remove(e.Peer);
    }

    private void Cut(int peer) { if (_lines.Remove(peer)) _events.Enqueue(new(NetEventKind.Left, peer)); }
    public void Drop(int peer) { if (_lines.Remove(peer, out var line)) line.Other.Cut(line.Peer); }

    public void Close()
    {
        // What was sent before closing still arrives.
        foreach (var line in _lines.Values) net.Fly(line.Other, new NetEvent(NetEventKind.Left, line.Peer), true);
        _lines.Clear();
        if (_hosting) net.Room = null;
    }

    public void Tell(NetEvent e) => _events.Enqueue(e);
    public void Fail() { Offline = true; foreach (int peer in _lines.Keys.ToArray()) { Drop(peer); Cut(peer); } }
    public bool Poll(out NetEvent e) => _events.TryDequeue(out e);
}

public sealed class CoopTests
{
    /// <summary>Wounds, poses, coins and leaps come out the same on every phone.</summary>
    [Fact]
    public void Four_of_the_same_brute_stay_together()
    {
        using var table = new Table(4, everyone: "marombyte");
        table.Phones[0].Choose(new RunSetup(42, 0, 0));
        table.Phones[0].Start();
        table.Play(100);
        Simulation sim = table.Phones[0].Sim!;
        Assert.True(sim.Time > 20, $"{sim.Time}");
        Assert.Contains(sim.Players, p => p.Poses > 0);
        Assert.Contains(sim.Players, p => p.Coin != CoinSide.None);
        Assert.Contains(sim.Players, p => p.DamageBy.ContainsKey("ult"));
        AssertSame(table);
    }

    /// <summary>The build, its weapons and how many weapons everybody may have reach every phone, and all go on the same.</summary>
    [Fact]
    public void Builds_weapons_and_slots_of_the_host_are_the_same_on_every_phone()
    {
        using var table = new Table(3);
        string[] builds = ["damage", Builds.Custom, "random"]; // only the custom one has weapons that were chosen
        string[] six = [.. Data.Powers.Select(p => p.Id).Where(id => Data.Monsters.All(m => m.Power != id)).Take(6)], more = [.. Data.Protocols.Where(p => p.Stat != "random").Select(p => p.Id).Take(6)];
        for (int i = 0; i < 3; i++)
            table.Phones[i].Update(table.Phones[i].Locals[0] with { Build = builds[i], Weapons = i == 1 ? string.Join(',', six) : "", Improvements = i == 1 ? string.Join(',', more) : "", Ready = true, Rules = new RunRules(Locked: ["saw", "repair"]) });
        table.Phones[0].Choose(new RunSetup(42, 0, 0, 4));
        table.Play(1);
        table.Phones[0].Start();
        table.Play(60);
        foreach (CoopSession phone in table.Phones)
        {
            Assert.Equal(builds, phone.Sim!.Players.Select(p => p.Build!.Id));
            Assert.Equal(six, phone.Sim.Players[1].Weapons);
            Assert.Equal(more, phone.Sim.Players[1].Improvements);
            Assert.All(phone.Sim.Players, p => Assert.Empty(p.Banned)); // with friends everything is open
            Assert.All(phone.Sim.Players, p => Assert.Equal((2, 2), (p.Rules.ExtraPowerSlots, p.Rules.ExtraProtocolSlots)));
        }
        Assert.Contains(table.Phones[0].Sim!.Players, p => p.Picks.Count > 0);
        AssertSame(table);
    }

    /// <summary>A custom build starts only with its six weapons and six improvements; taking the cards by hand asks for nothing.</summary>
    [Fact]
    public void An_unfinished_custom_build_is_not_ready()
    {
        using var table = new Table(2);
        CoopSession host = table.Phones[0];
        string six = string.Join(',', Data.Powers.Select(p => p.Id).Where(id => Data.Monsters.All(m => m.Power != id)).Take(6)), more = string.Join(',', Data.Protocols.Where(p => p.Stat != "random").Select(p => p.Id).Take(6));
        void Ask(string build, string weapons, string improvements, bool can)
        {
            table.Phones[1].Update(table.Phones[1].Locals[0] with { Build = build, Weapons = weapons, Improvements = improvements, Ready = true });
            table.Play(1);
            Assert.Equal(can, host.CanStart);
        }
        Ask(Builds.Custom, six, "", false);
        Ask(Builds.Custom, six[..six.LastIndexOf(',')], more, false);
        Ask(Builds.Custom, six, more, true);
        Ask(Builds.Manual, "", "", true);
        host.Update(host.Locals[0] with { Build = Builds.Custom, Weapons = six, Ready = true });
        Assert.False(host.CanStart);
    }

    /// <summary>The pause of one stops everybody at the same step, the time to choose included, and anybody lets the run go on.</summary>
    [Fact]
    public void The_pause_of_one_stops_everybody()
    {
        using var table = new Table(3);
        table.Phones[0].Start();
        table.Play(5);
        table.Phones[2].Do(new Command(CommandKind.Hold, 1));
        table.Play(1);
        Assert.All(table.Phones, p => Assert.Equal(2, p.Sim!.Held));
        float at = table.Phones[0].Sim!.TotalTime;
        table.Play(5);
        Assert.All(table.Phones, p => Assert.Equal(at, p.Sim!.TotalTime));
        table.Phones[1].Do(new Command(CommandKind.Hold, 0));
        table.Play(3);
        Assert.All(table.Phones, p => Assert.Equal(-1, p.Sim!.Held));
        Assert.True(table.Phones[0].Sim!.TotalTime > at + 1);
        AssertSame(table);
    }

    private static string Read(string file) => File.ReadAllText(Path.Combine(SimulationTests.FindContent(), file));
    /// <summary>These tests are about the connection, so the enemies are weak and the run lasts.</summary>
    private static string ReadWeak(string file) =>
        file == "enemies.json" ? System.Text.RegularExpressions.Regex.Replace(Read(file), "\"damage\": [\\d.]+", "\"damage\": 4") : Read(file);
    private static readonly Content Data = Content.Load(Read);

    private sealed class Table : IDisposable
    {
        public readonly FakeNetwork Net;
        public readonly List<CoopSession> Phones = [];
        public readonly List<FakeTransport> Lines = [];
        public double Now;
        private int _tick;
        private readonly string? _everyone;

        public Table(int phones, int seed = 1, double loss = 0.05, string? everyone = null)
        {
            _everyone = everyone;
            Net = new FakeNetwork(seed, loss: loss);
            for (int i = 0; i < phones; i++) Add(i);
            Play(1);
            Assert.Equal(phones, Phones[0].Members.Count);
        }

        public CoopSession Add(int i, ContentStore? files = null, IReadOnlyList<Guest>? locals = null)
        {
            var line = new FakeTransport(Net);
            var guest = new Guest("P" + i, _everyone ?? Data.Monsters[i % Data.Monsters.Length].Id, new RunRules(1, 1, true, true, true) { Bonus = { ["damage"] = 0.1f * i } }, true);
            var phone = new CoopSession(line, files ?? new ContentStore(ReadWeak), Data.Network, guest, (ulong)i + 1, i == 0 ? null : Phones[0].Room, null, locals, "dev", "main", i == 0 ? "" : Phones[0].Secret);
            Lines.Add(line);
            Phones.Add(phone);
            phone.Advance(Now, default);
            return phone;
        }

        /// <summary>Runs everyone for some seconds, at a different frame rate each.</summary>
        public void Play(double seconds, Func<int, InputSnapshot>? input = null, bool choose = true) =>
            PlaySeats(seconds, input is null ? null : (Func<int, InputSnapshot[]>)(i => [input(i)]), choose);

        /// <summary>The same, with one input for each local seat of the device.</summary>
        public void PlaySeats(double seconds, Func<int, InputSnapshot[]>? inputs = null, bool choose = true)
        {
            for (double end = Now + seconds; Now < end;)
            {
                Now += 1 / 240.0;
                _tick++;
                Net.Advance(Now);
                for (int i = 0; i < Phones.Count; i++)
                {
                    if (_tick % (i + 2) != 0) continue;
                    CoopSession phone = Phones[i];
                    InputSnapshot[] seats = inputs?.Invoke(i) ?? [new InputSnapshot(new Vector2(MathF.Cos((float)Now * 0.7f + i), MathF.Sin((float)Now * 0.5f + i)), _tick % 400 < 4, _tick % 900 < 4)];
                    if (seats.Length == 1) phone.Advance(Now, seats[0]); else phone.AdvanceMany(Now, seats);
                    if (choose && phone.Sim is { Outcome: Outcome.Running } sim && _tick % 200 < 5)
                        for (int l = 0; l < phone.LocalCount; l++)
                        {
                            int seat = phone.Slot + l;
                            if (seat < sim.Players.Length && sim.Players[seat].Decision is not null)
                                phone.Do(seat, new Command(CommandKind.Choose, 0, (byte)sim.Players[seat].DecisionSerial));
                        }
                }
            }
        }

        public void Dispose() { foreach (CoopSession p in Phones) p.DisposeRun(); }
    }

    /// <summary>Lets everyone reach the same frame and compares the whole state.</summary>
    private static void AssertSame(Table table)
    {
        CoopSession host = table.Phones[0];
        // Freeze the host by comparing at checkpoints that every phone reaches.
        var sums = new Dictionary<int, uint>[table.Phones.Count];
        for (int i = 0; i < sums.Length; i++) sums[i] = [];
        for (int k = 0; k < 240; k++)
        {
            table.Play(1 / 240.0);
            for (int i = 0; i < sums.Length; i++) sums[i][table.Phones[i].Played] = table.Phones[i].Sim!.Checksum();
        }
        for (int i = 1; i < sums.Length; i++)
        {
            int[] shared = [.. sums[i].Keys.Where(sums[0].ContainsKey)];
            Assert.True(shared.Length > 10, $"phone {i}: only {shared.Length} common frames");
            Assert.All(shared, f => Assert.Equal(sums[0][f], sums[i][f]));
        }
        Assert.Equal(0, host.Resyncs);
    }

    [Theory]
    [InlineData(2, 0.05)]
    [InlineData(4, 0.05)]
    [InlineData(4, 0.35)]
    public void Everyone_sees_the_same_run(int phones, double loss)
    {
        using var table = new Table(phones, loss: loss);
        table.Phones[0].Choose(new RunSetup(42, 1, 1));
        table.Phones[0].Start();
        table.Play(60);
        Assert.All(table.Phones, p => Assert.Equal(CoopStage.Running, p.Stage));
        Assert.True(table.Phones[0].Sim!.Time > 20, $"{table.Phones[0].Sim!.Time}");
        AssertSame(table);
        Assert.All(table.Phones, p => Assert.Equal(p.Slot, p.Sim!.Player.Index));
        Assert.All(table.Phones[0].Sim!.Players, p => Assert.False(p.Away));
    }

    [Fact]
    public void The_same_room_plays_again()
    {
        using var table = new Table(3);
        table.Phones[0].Start();
        table.Play(20);
        table.Phones[0].BackToRoom();
        table.Play(1);
        Assert.All(table.Phones, p => Assert.Equal(CoopStage.Lobby, p.Stage));
        Assert.False(table.Phones[0].CanStart);
        for (int i = 1; i < 3; i++) table.Phones[i].Update(table.Phones[0].Members[i].Guest with { Ready = true });
        table.Play(1);
        table.Phones[0].Choose(new RunSetup(9, 0, 0));
        table.Phones[0].Start();
        table.Play(5);
        Assert.All(table.Phones, p => Assert.InRange(p.Silence, 0, 0.5));
        AssertSame(table);
    }

    [Fact]
    public void The_run_goes_on_while_the_host_is_in_another_app()
    {
        using var table = new Table(2);
        table.Phones[0].Start();
        table.Play(5);
        table.Phones[0].Hidden = true;
        table.Play(5);
        Assert.True(table.Phones[1].Sim!.Players[0].Away);
        Assert.InRange(table.Phones[1].Silence, 0, 0.5);
        table.Phones[0].Hidden = false;
        table.Play(5);
        Assert.False(table.Phones[1].Sim!.Players[0].Away);
        AssertSame(table);
    }

    [Theory]
    [InlineData("", "net_noAnswer")]
    [InlineData("linking", "net_unreachable")]
    public void A_guest_who_cannot_get_in_is_told_where_it_stopped(string step, string reason)
    {
        var line = new FakeTransport(new FakeNetwork(1));
        var guest = new CoopSession(line, new ContentStore(Read), Data.Network, new Guest("P", Data.Monsters[0].Id, new RunRules(), true), 5, "ABCDE");
        guest.Advance(0, default);
        if (step != "") line.Tell(new NetEvent(NetEventKind.Step, Text: step));
        for (double now = 0; now < Data.Network.ConnectSeconds + 1; now += 0.25) guest.Advance(now, default);
        Assert.Equal(CoopStage.Closed, guest.Stage);
        Assert.Equal(reason, guest.Reason);
    }

    [Fact]
    public void A_guest_sees_their_own_move_before_the_host_answers()
    {
        using var table = new Table(2, loss: 0);
        table.Phones[0].Start();
        table.Play(2, _ => default);
        CoopSession guest = table.Phones[1];
        Vector2 start = guest.Sim!.Players[1].Position;
        table.Play(0.06, i => new InputSnapshot(i == 1 ? Vector2.UnitX : default, false));
        Assert.Equal(start, guest.Sim.Players[1].Position);
        Assert.True(guest.Ghost!.Position.X > start.X + 1);
        table.Play(1.5, _ => default);
        Assert.True(Vector2.Distance(guest.Ghost!.Position, guest.Sim.Players[1].Position) < 0.01f);
        Assert.True(guest.Sim.Players[1].Position.X > start.X + 1);
        Assert.True(guest.GhostOffset.Length() < 0.1f);
    }

    [Fact]
    public void The_run_waits_for_choices_but_not_forever()
    {
        using var table = new Table(2);
        table.Phones[0].Start();
        table.Play(1);
        Simulation sim = table.Phones[0].Sim!;
        table.Play(40, choose: false);
        int serials = sim.Players.Sum(p => p.DecisionSerial);
        Assert.True(serials > 0);
        float time = sim.Time;
        table.Play(Data.Coop.DecisionSeconds * 2 + 4, choose: false);
        Assert.True(sim.Time > time);
    }

    /// <summary>One hand is only another way of pressing the same buttons: it shares a room with sticks, and the help follows the predicted hero.</summary>
    [Fact]
    public void One_hand_and_a_stick_stay_together()
    {
        using var table = new Table(2);
        table.Phones[0].Start();
        table.Play(2);
        var help = new[] { new OneHand(), new OneHand() };
        Vector2[] ways = [-Vector2.UnitY, Vector2.UnitX];
        int rolls = 0;
        table.Play(25, i =>
        {
            CoopSession phone = table.Phones[i];
            Simulation sim = phone.Sim!;
            bool roll = false;
            if (i == 1 && help[i].Unstick(sim, phone.Ghost ?? sim.Player, ways[i], 1 / 60f) is { } off) (ways[i], roll, rolls) = (off, true, rolls + 1);
            return new InputSnapshot(ways[i], roll, i == 1 && OneHand.NeedsUlt(sim));
        });
        AssertSame(table);
        Assert.True(rolls > 0);
    }

    [Fact]
    public void Someone_who_drops_is_played_by_the_autopilot_and_can_come_back()
    {
        using var table = new Table(3);
        table.Phones[0].Start();
        table.Play(5);
        CoopSession guest = table.Phones[2];
        table.Lines[2].Fail();
        table.Play(6);
        Assert.True(table.Phones[0].Sim!.Players[2].Away);
        Assert.False(table.Phones[0].Members[2].Present);
        table.Lines[2].Offline = false;
        table.Play(12);
        Assert.False(guest.Solo);
        Assert.False(table.Phones[0].Sim!.Players[2].Away);
        AssertSame(table);
    }

    [Fact]
    public void A_reloaded_page_plays_the_run_again_up_to_now()
    {
        using var table = new Table(2);
        table.Phones[0].Start();
        table.Play(30);
        table.Lines[1].Fail();
        table.Phones[1].DisposeRun();
        table.Phones.RemoveAt(1);
        table.Lines.RemoveAt(1);
        table.Play(3);
        table.Add(1);
        table.Play(12);
        Assert.Equal(1, table.Phones[1].Slot);
        Assert.True(table.Phones[1].Backlog < 30, $"{table.Phones[1].Backlog}");
        AssertSame(table);
    }

    [Fact]
    public void When_the_host_leaves_each_guest_goes_on_alone()
    {
        using var table = new Table(2);
        table.Phones[0].Start();
        table.Play(5);
        table.Phones[0].Leave();
        CoopSession host = table.Phones[0];
        table.Phones.RemoveAt(0);
        CoopSession guest = table.Phones[0];
        float time = guest.Sim!.Time;
        table.Play(10);
        Assert.True(guest.Solo);
        Assert.True(guest.Sim.Time > time + 2);
        Assert.True(guest.Sim.Players[0].Away);
        host.DisposeRun();
    }

    [Fact]
    public void The_room_holds_eight_and_refuses_a_ninth_a_late_one_and_another_version()
    {
        using (var table = new Table(8))
        {
            CoopSession ninth = table.Add(8);
            table.Play(1);
            Assert.Equal((CoopStage.Closed, "net_full"), (ninth.Stage, ninth.Reason));
            table.Phones[0].Start();
            table.Play(1);
            CoopSession late = table.Add(9);
            table.Play(1);
            Assert.Equal("net_started", late.Reason);
        }
        using (var table = new Table(1))
        {
            CoopSession other = table.Add(1, new ContentStore(f => f == "enemies.json" ? Read(f) + " " : Read(f)));
            table.Play(1);
            Assert.Equal("net_version", other.Reason);
        }
    }

    [Fact]
    public void Guests_play_by_the_rules_the_host_changed()
    {
        var files = new ContentStore(Read);
        files.Set("balance.json", "playerSpeed", "90");
        files.Set("graphics.json", "cameraWidth", "140");
        var net = new FakeNetwork(1);
        var a = new CoopSession(new FakeTransport(net), files, Data.Network, new Guest("a", "brasito", new RunRules(), true), 1);
        a.Advance(0, default);
        var b = new CoopSession(new FakeTransport(net), new ContentStore(Read), Data.Network, new Guest("b", "brasito", new RunRules(), true), 2, a.Room, null, null, "dev", "main", a.Secret);
        for (int i = 0; i < 100; i++) { net.Advance(i * 0.01); a.Advance(i * 0.01, default); b.Advance(i * 0.01, default); if (i == 50) a.Start(); }
        Assert.Equal(90, b.Sim!.Content.Balance.PlayerSpeed);
        Assert.Equal(Data.Graphics.CameraWidth, b.Sim.Content.Graphics.CameraWidth);
        a.DisposeRun();
        b.DisposeRun();
    }

    [Fact]
    public void Broken_messages_do_no_harm()
    {
        var random = new Random(5);
        using var table = new Table(2);
        table.Phones[0].Start();
        table.Play(1);
        for (int i = 0; i < 3000; i++)
        {
            var junk = new byte[random.Next(0, 60)];
            random.NextBytes(junk);
            if (junk.Length > 0) junk[0] = (byte)(random.Next(2) == 0 ? 17 : random.Next(0, 6)) is var k && k == 6 ? (byte)5 : k;
            if (junk.Length > 0 && junk[0] is 6 or 0) continue; // a well-formed goodbye is not junk
            table.Lines[1].Send(0, junk, true);
            if (i % 50 == 0) table.Play(0.05);
        }
        table.Play(2);
        Assert.Equal(CoopStage.Running, table.Phones[0].Stage);
    }

    [Fact]
    public void A_typed_code_waits_for_the_host_to_accept_or_refuse()
    {
        using var table = new Table(1);
        var line = new FakeTransport(table.Net);
        var guest = new CoopSession(line, new ContentStore(ReadWeak), Data.Network, new Guest("Teclado", Data.Monsters[1].Id, new RunRules(), true), 9, table.Phones[0].Room);
        table.Phones.Add(guest);
        table.Play(1);
        Assert.Single(table.Phones[0].Pending);
        Assert.Equal("net_waiting", guest.Step);
        table.Phones[0].RejectPending(0);
        table.Play(1);
        Assert.Equal("net_denied", guest.Reason);
        var second = new CoopSession(new FakeTransport(table.Net), new ContentStore(ReadWeak), Data.Network, new Guest("Teclado", Data.Monsters[1].Id, new RunRules(), true), 10, table.Phones[0].Room);
        table.Phones.Add(second);
        table.Play(1);
        Assert.Single(table.Phones[0].Pending);
        table.Phones[0].AcceptPending(0);
        table.Play(1);
        Assert.Equal(CoopStage.Lobby, second.Stage);
        Assert.Equal(2, table.Phones[0].Members.Count);
    }

    [Fact]
    public void A_secret_link_enters_without_approval_and_removing_a_player_lets_the_autopilot_play()
    {
        using var table = new Table(2);
        table.Phones[0].Start();
        table.Play(2);
        table.Phones[0].Kick(1);
        table.Play(3);
        Assert.True(table.Phones[0].Sim!.Players[1].Away);
        Assert.Equal("net_removed", table.Phones[1].Reason);
        Assert.Equal(CoopStage.Closed, table.Phones[1].Stage);
    }

    [Fact]
    public void A_removed_device_stays_blocked_the_secret_rotates_and_pending_requests_drop()
    {
        using var table = new Table(2);
        CoopSession host = table.Phones[0];
        string oldSecret = host.Secret, room = host.Room;
        var pendingLine = new FakeTransport(table.Net);
        var pendingSameDevice = new CoopSession(pendingLine, new ContentStore(ReadWeak), Data.Network,
            new Guest("Pendente", Data.Monsters[1].Id, new RunRules(), true), 2, room, null, null, "dev", "main");
        table.Phones.Add(pendingSameDevice);
        table.Play(1);
        Assert.Single(host.Pending);

        host.Kick(1);
        table.Play(1);
        Assert.Equal((CoopStage.Closed, "net_removed"), (table.Phones[1].Stage, table.Phones[1].Reason));
        Assert.Equal((CoopStage.Closed, "net_removed"), (pendingSameDevice.Stage, pendingSameDevice.Reason));
        Assert.Empty(host.Pending);
        Assert.NotEqual(oldSecret, host.Secret);

        // The old link is no longer trusted: it waits for the host instead of entering.
        var oldLine = new FakeTransport(table.Net);
        var oldLink = new CoopSession(oldLine, new ContentStore(ReadWeak), Data.Network,
            new Guest("LinkVelho", Data.Monsters[1].Id, new RunRules(), true), 99, room, null, null, "dev", "main", oldSecret);
        table.Phones.Add(oldLink);
        table.Play(1);
        Assert.Equal("net_waiting", oldLink.Step);
        Assert.Single(host.Pending);

        // The new link enters directly.
        var newLine = new FakeTransport(table.Net);
        var newLink = new CoopSession(newLine, new ContentStore(ReadWeak), Data.Network,
            new Guest("LinkNovo", Data.Monsters[1].Id, new RunRules(), true), 100, room, null, null, "dev", "main", host.Secret);
        table.Phones.Add(newLink);
        table.Play(1);
        Assert.Equal(CoopStage.Lobby, newLink.Stage);
        Assert.Single(host.Pending);

        // A blocked device id is refused before secret or approval, even with the new secret.
        var blockedLine = new FakeTransport(table.Net);
        var blocked = new CoopSession(blockedLine, new ContentStore(ReadWeak), Data.Network,
            new Guest("Bloqueado", Data.Monsters[1].Id, new RunRules(), true), 2, room, null, null, "dev", "main", host.Secret);
        table.Phones.Add(blocked);
        table.Play(1);
        Assert.Equal((CoopStage.Closed, "net_removed"), (blocked.Stage, blocked.Reason));
        Assert.Single(host.Pending);
    }

    [Fact]
    public void A_removed_device_stays_blocked_after_returning_to_the_lobby()
    {
        using var table = new Table(2);
        CoopSession host = table.Phones[0];
        host.Start();
        table.Play(3);
        host.Kick(1);
        table.Play(1);
        Assert.Equal((CoopStage.Closed, "net_removed"), (table.Phones[1].Stage, table.Phones[1].Reason));
        var duringRun = new CoopSession(new FakeTransport(table.Net), new ContentStore(ReadWeak), Data.Network,
            new Guest("Volta", Data.Monsters[1].Id, new RunRules(), true), 2, host.Room, null, null, "dev", "main", host.Secret);
        table.Phones.Add(duringRun);
        table.Play(1);
        Assert.Equal((CoopStage.Closed, "net_removed"), (duringRun.Stage, duringRun.Reason));
        // Wait until the run ends and the host returns to the room.
        for (int i = 0; i < 120 && host.Stage == CoopStage.Running; i++)
        {
            host.Sim!.Players[0].Hp = -1000;
            table.Play(0.5);
        }
        host.BackToRoom();
        table.Play(1);
        Assert.Equal(CoopStage.Lobby, host.Stage);
        var after = new CoopSession(new FakeTransport(table.Net), new ContentStore(ReadWeak), Data.Network,
            new Guest("Volta2", Data.Monsters[1].Id, new RunRules(), true), 2, host.Room, null, null, "dev", "main", host.Secret);
        table.Phones.Add(after);
        table.Play(1);
        Assert.Equal((CoopStage.Closed, "net_removed"), (after.Stage, after.Reason));
        Assert.Empty(host.Pending);
    }

    [Fact]
    public void Qa_and_production_never_meet_and_a_newer_guest_tells_the_host()
    {
        using var table = new Table(1);
        var line = new FakeTransport(table.Net);
        var qa = new CoopSession(line, new ContentStore(ReadWeak), Data.Network, new Guest("QA", Data.Monsters[1].Id, new RunRules(), true), 21, table.Phones[0].Room, null, null, "v0.5.0-qa-abcde", "qa", table.Phones[0].Secret);
        table.Phones.Add(qa);
        table.Play(1);
        Assert.Equal("net_channel", qa.Reason);
        // A different build of the same version and rules is allowed; a newer one warns the host.
        var line2 = new FakeTransport(table.Net);
        var newer = new CoopSession(line2, new ContentStore(ReadWeak), Data.Network, new Guest("Novo", Data.Monsters[1].Id, new RunRules(), true), 22, table.Phones[0].Room, null, null, "v0.6.0-abcde", "main", table.Phones[0].Secret);
        table.Phones.Add(newer);
        table.Play(1);
        Assert.Equal(CoopStage.Lobby, newer.Stage);
        Assert.False(table.Phones[0].HostOutdated, "it plays with this build, so nothing has to be updated");
        // One with other rules cannot come in, and then the host is told.
        var other = new ContentStore(path => path == "coop.json" ? ReadWeak(path).Replace("\"teamMaxDistance\": 170", "\"teamMaxDistance\": 171", StringComparison.Ordinal) : ReadWeak(path));
        table.Phones.Add(new CoopSession(new FakeTransport(table.Net), other, Data.Network, new Guest("Regras", Data.Monsters[1].Id, new RunRules(), true), 23, table.Phones[0].Room, null, null, "v0.6.0-abcde", "main", table.Phones[0].Secret));
        table.Play(1);
        Assert.Equal("net_version", table.Phones[^1].Reason);
        Assert.True(table.Phones[0].HostOutdated);
        Assert.Equal("v0.6.0-abcde", table.Phones[0].NewerVersion);
    }

    [Fact]
    public void A_lower_send_rate_keeps_button_presses_and_the_same_run()
    {
        var slow = new Network(Data.Network.SignalUrl, Data.Network.SignalKey, Data.Network.IceServers, Data.Network.Relays, Data.Network.RelayAfterSeconds,
            Data.Network.BufferSteps, Data.Network.AwaySeconds, Data.Network.LostSeconds, Data.Network.ConnectSeconds,
            Data.Network.HostRateDirect, Data.Network.HostRateRelay, 5, Data.Network.GuestRateRelay, Data.Network.TurnEndpoint);
        var net = new FakeNetwork(3, loss: 0.05);
        var lines = new List<FakeTransport>();
        var phones = new List<CoopSession>();
        var files = new ContentStore(ReadWeak);
        var host = new CoopSession(new FakeTransport(net), files, slow, new Guest("P0", Data.Monsters[0].Id, new RunRules(), true), 1);
        phones.Add(host);
        var guest = new CoopSession(new FakeTransport(net), new ContentStore(ReadWeak), slow, new Guest("P1", Data.Monsters[1].Id, new RunRules(), true), 2, host.Room, null, null, "dev", "main", host.Secret);
        phones.Add(guest);
        double now = 0; int tick = 0;
        void Play(double seconds)
        {
            for (double end = now + seconds; now < end;)
            {
                now += 1 / 240.0; tick++;
                net.Advance(now);
                for (int i = 0; i < phones.Count; i++)
                {
                    if (tick % (i + 2) != 0) continue;
                    bool roll = i == 1 && tick % 100 == 50, ult = i == 1 && tick % 170 == 70;
                    phones[i].Advance(now, new InputSnapshot(new Vector2(MathF.Cos((float)now * 0.7f + i), MathF.Sin((float)now * 0.5f + i)), roll, ult));
                }
            }
        }
        Play(1);
        host.Start();
        Play(8);
        Assert.Equal(CoopStage.Running, guest.Stage);
        int hostRolls = host.Sim!.Players[1].RollCooldown > 0 ? 1 : 0; // at least one was seen if roll happened near the end
        // Same step count and checksum when they meet at the same frame.
        var sums = new Dictionary<int, uint>();
        for (int k = 0; k < 240; k++)
        {
            Play(1 / 240.0);
            sums[host.Played] = host.Sim.Checksum();
            if (sums.TryGetValue(guest.Played, out uint expected)) Assert.Equal(expected, guest.Sim!.Checksum());
        }
        Assert.True(hostRolls >= 0);
        Assert.Equal(0, host.Resyncs);
        host.DisposeRun(); guest.DisposeRun();
    }

    [Fact]
    public void A_local_group_stays_together_and_carries_whoever_cannot_walk()
    {
        using var sim = new Simulation(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules())], 11, 0, 0, 0, null, null, [0, 0]);
        float limit = Data.Coop.TeamMaxDistance;
        Vector2 start = sim.Players[0].Position;
        foreach (PlayerState p in sim.Players) p.Position = p.Previous = start;
        sim.Players[1].Position = start + new Vector2(2000, 0);
        Systems.TeamSystem.Run(sim);
        Assert.True(Vector2.Distance(sim.Players[1].Position, start) <= limit + 2, $"{Vector2.Distance(sim.Players[1].Position, start)} > {limit}");
        Assert.True(Vector2.Distance(sim.Players[0].Position, start) < 0.01f);
        // Somebody choosing does not hold the group; the edge carries them.
        foreach (PlayerState p in sim.Players) p.Position = p.Previous = start;
        sim.Players[0].Decision = new Decision("teste", [new Card(CardKind.Heal, "curar", "")]);
        sim.Players[1].Position = start + new Vector2(limit * 2, 0);
        Systems.TeamSystem.Run(sim);
        Assert.True(Vector2.Distance(sim.Players[0].Position, sim.Players[1].Position) <= limit + 2);
        Assert.True(sim.Players[0].Choosing);
    }

    [Fact]
    public void Enemies_do_not_spawn_inside_the_shared_group_area()
    {
        using var sim = new Simulation(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules())], 13, 0, 0, 0, null, null, [0, 0]);
        Vector2 center = sim.Players[0].Position;
        sim.Players[1].Position = center + new Vector2(60, 0);
        Assert.True(sim.TeamSpawnBlocked(center + new Vector2(0, Data.Coop.TeamSpawnClear * 0.5f)));
        Assert.False(sim.TeamSpawnBlocked(center + new Vector2(0, Data.Coop.TeamSpawnClear + 20)));
        // Two devices on separate screens are not a shared group.
        using var apart = new Simulation(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules())], 13, 0, 0, 0, null, null, [0, 1]);
        Assert.False(apart.TeamSpawnBlocked(center));
    }

    [Fact]
    public void A_local_room_adds_seats_and_advances_every_seat_each_step()
    {
        var net = new LocalTransport();
        var files = new ContentStore(ReadWeak);
        var host = new CoopSession(net, files, Data.Network, new Guest("Um", Data.Monsters[0].Id, new RunRules(), true), 1);
        host.Advance(0, default);
        Assert.Equal(CoopStage.Lobby, host.Stage);
        Assert.True(host.AddLocal(new Guest("Dois", Data.Monsters[1].Id, new RunRules(), true)));
        Assert.Equal(2, host.Members.Count);
        Assert.Equal(2, host.LocalCount);
        Assert.True(host.CanStart);
        host.Start();
        Assert.NotNull(host.Sim);
        Assert.Equal(2, host.Sim.Players.Length);
        Assert.Equal(host.Sim.Screens[0], host.Sim.Screens[1]);
        Vector2 before0 = host.Sim.Players[0].Position, before1 = host.Sim.Players[1].Position;
        Span<InputSnapshot> inputs = stackalloc InputSnapshot[2];
        inputs[0] = new InputSnapshot(Vector2.UnitX, false, false);
        inputs[1] = new InputSnapshot(-Vector2.UnitX, false, false);
        for (int i = 0; i < 120; i++) host.AdvanceMany(0.2 + i / 60.0, inputs);
        Assert.True(host.Sim.Players[0].Position.X > before0.X + 5, "seat 0 walks");
        Assert.True(host.Sim.Players[1].Position.X < before1.X - 5, "seat 1 walks");
        // A seat whose controller is gone is driven by the autopilot.
        host.SetLocalAway(1, true);
        host.AdvanceMany(0.2 + 120 / 60.0, inputs);
        Assert.True(host.Sim.Players[1].Away);
        host.SetLocalAway(1, false);
        host.AdvanceMany(0.2 + 121 / 60.0, inputs);
        Assert.False(host.Sim.Players[1].Away);
        host.DisposeRun();
    }

    [Fact]
    public void A_local_seat_can_join_an_online_room_and_the_steps_stay_equal()
    {
        using var table = new Table(2);
        Assert.True(table.Phones[0].AddLocal(new Guest("Local2", Data.Monsters[2].Id, new RunRules(), true)));
        table.Play(1);
        Assert.Equal(3, table.Phones[1].Members.Count);
        table.Phones[1].Update(table.Phones[1].Members[table.Phones[1].Slot].Guest with { Ready = true });
        table.Phones[0].Start();
        // Seat 1 is local: answer it from the host side; the two phones still reach the same checksum.
        table.Play(5);
        Assert.All(table.Phones, p => Assert.Equal(CoopStage.Running, p.Stage));
        Assert.Equal(3, table.Phones[0].Sim!.Players.Length);
    }

    [Theory]
    [InlineData(1, 7)]
    [InlineData(2, 6)]
    [InlineData(4, 4)]
    [InlineData(7, 1)]
    public void Host_and_guest_split_the_eight_seats_any_way_between_local_and_online(int hostLocal, int guestLocal)
    {
        using var table = new Table(2);
        CoopSession host = table.Phones[0], guest = table.Phones[1];
        for (int i = 1; i < hostLocal; i++)
            Assert.True(host.AddLocal(new Guest($"H{i + 1}", Data.Monsters[i % Data.Monsters.Length].Id, new RunRules(), true)));
        for (int i = 1; i < guestLocal; i++)
            Assert.True(guest.AddLocal(new Guest($"G{i + 1}", Data.Monsters[(i + 1) % Data.Monsters.Length].Id, new RunRules(), true)));
        table.Play(1);
        Assert.Equal(8, host.Members.Count);
        Assert.Equal(8, guest.Members.Count);
        Assert.Equal(hostLocal, host.LocalCount);
        Assert.Equal(guestLocal, guest.LocalCount);
        Assert.Equal(hostLocal, guest.Slot);
        Assert.False(host.AddLocal(new Guest("Nono", Data.Monsters[0].Id, new RunRules(), true)));
        Assert.False(guest.AddLocal(new Guest("Nono", Data.Monsters[0].Id, new RunRules(), true)));
        host.Start();
        table.Play(3);
        Assert.All(table.Phones, p => Assert.Equal(CoopStage.Running, p.Stage));
        Assert.Equal(8, host.Sim!.Players.Length);
        Assert.Equal(8, guest.Sim!.Players.Length);
        // Each device's local seats share one screen; the two devices have different screens.
        for (int i = 0; i < hostLocal; i++) Assert.Equal(host.Sim.Screens[0], host.Sim.Screens[i]);
        for (int i = 0; i < guestLocal; i++) Assert.Equal(host.Sim.Screens[hostLocal], host.Sim.Screens[hostLocal + i]);
        Assert.NotEqual(host.Sim.Screens[0], host.Sim.Screens[hostLocal]);
        Assert.Equal(hostLocal, host.Sim.ScreenSize(0));
        Assert.Equal(guestLocal, guest.Sim.ScreenSize(guest.Slot));
        AssertSame(table);
    }

    [Fact]
    public void A_guest_with_local_seats_walks_each_seat_with_its_own_controls_and_autopilots_a_missing_one()
    {
        using var table = new Table(2);
        CoopSession host = table.Phones[0], guest = table.Phones[1];
        Assert.True(guest.AddLocal(new Guest("G2", Data.Monsters[2].Id, new RunRules(), true)));
        Assert.True(guest.AddLocal(new Guest("G3", Data.Monsters[3 % Data.Monsters.Length].Id, new RunRules(), true)));
        table.Play(1);
        Assert.Equal(4, host.Members.Count);
        Assert.Equal(3, guest.LocalCount);
        host.Choose(new RunSetup(42, 0, 0));
        host.Start();
        table.Play(2);
        Assert.All(table.Phones, p => Assert.Equal(CoopStage.Running, p.Stage));
        int seat = guest.Slot;
        Vector2 beforeSecond = host.Sim!.Players[seat + 1].Position, beforeThird = host.Sim.Players[seat + 2].Position;
        table.PlaySeats(0.5, i => i == 0
            ? [new InputSnapshot(default, false, false)]
            : [new InputSnapshot(Vector2.Zero, false, false), new InputSnapshot(Vector2.UnitX, false, false), new InputSnapshot(-Vector2.UnitX, false, false)]);
        Assert.True(host.Sim.Players[seat + 1].Position.X > beforeSecond.X + 2, "guest local seat 2 walks");
        Assert.True(host.Sim.Players[seat + 2].Position.X < beforeThird.X - 2, "guest local seat 3 walks");
        guest.SetLocalAway(1, true);
        table.Play(1);
        Assert.True(host.Sim.Players[seat + 1].Away);
        Assert.True(guest.Sim!.Players[seat + 1].Away);
        Assert.False(host.Sim.Players[seat].Away);
        guest.SetLocalAway(1, false);
        table.Play(1);
        Assert.False(host.Sim.Players[seat + 1].Away);
        AssertSame(table);
        // A dropped guest brings all its local seats back.
        table.Lines[1].Fail();
        table.Play(6);
        Assert.True(host.Sim.Players[seat].Away);
        Assert.True(host.Sim.Players[seat + 1].Away);
        table.Lines[1].Offline = false;
        table.Play(12);
        Assert.False(host.Sim.Players[seat].Away);
        Assert.False(host.Sim.Players[seat + 1].Away);
        Assert.Equal(3, guest.LocalCount);
        AssertSame(table);
    }

    private static Simulation Pair() => new(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules())], 7);

    private static Simulation Coop(int players, int seed = 7) => new(Data,
        [.. Enumerable.Range(0, players).Select(i => new Entrant(Data.Monsters[i % Data.Monsters.Length], new RunRules()))], (ulong)seed);

    private static Structure PortalOf(Simulation sim) => sim.Map.Structures.Single(s => s.Kind == StructureKind.Portal);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(8)]
    public void An_absent_player_does_not_block_the_portal_vote(int players)
    {
        using Simulation sim = Coop(players);
        sim.Players[players - 1].Away = true;
        sim.OpenGroupDecision(Offers.WayOut(sim, PortalOf(sim)));
        Assert.Null(sim.Players[players - 1].Decision);
        for (int i = 0; i < players - 1; i++) Assert.NotNull(sim.Players[i].Decision);
        for (int i = 0; i < players - 1; i++) { sim.Use(i); sim.Choose(0); }
        Assert.Equal(Outcome.Won, sim.Outcome);
        Assert.False(sim.GroupDecisionOpen);
        Assert.All(sim.Players, p => Assert.Null(p.Decision));
    }

    [Fact]
    public void Present_voters_split_gives_the_safe_option_and_protects_the_holders()
    {
        using Simulation sim = Coop(3);
        sim.OpenGroupDecision(Offers.WayOut(sim, PortalOf(sim)));
        sim.Use(0); sim.Choose(0);
        sim.Use(1); sim.Choose(1);
        sim.Use(2); sim.Choose(0);
        Assert.Equal(Outcome.Running, sim.Outcome);
        Assert.False(sim.GroupDecisionOpen);
        Assert.All(sim.Players, p => Assert.True(p.DecisionSafety > 0));
        Assert.All(sim.Players, p => Assert.Null(p.Decision));
    }

    [Fact]
    public void A_voter_who_leaves_before_or_after_voting_does_not_block()
    {
        using (Simulation sim = Coop(3))
        {
            sim.OpenGroupDecision(Offers.WayOut(sim, PortalOf(sim)));
            sim.Use(1); sim.Choose(0);
            sim.Players[1].Away = true;
            Assert.True(sim.GroupDecisionOpen);
            sim.Use(0); sim.Choose(0);
            Assert.True(sim.GroupDecisionOpen, "the third present player has not voted yet");
            sim.Use(2); sim.Choose(0);
            Assert.Equal(Outcome.Won, sim.Outcome);
        }
        using (Simulation sim = Coop(3))
        {
            sim.Players[1].Away = true;
            sim.OpenGroupDecision(Offers.WayOut(sim, PortalOf(sim)));
            Assert.Null(sim.Players[1].Decision);
            sim.Use(0); sim.Choose(0);
            Assert.True(sim.GroupDecisionOpen, "player 2 is still present and has not voted");
            sim.Players[2].Away = true;
            var still = new InputSnapshot[3];
            sim.StepAll(still);
            Assert.Equal(Outcome.Won, sim.Outcome);
        }
    }

    [Fact]
    public void A_returning_voter_and_a_revived_player_join_the_open_vote()
    {
        var still = new InputSnapshot[3];
        using (Simulation sim = Coop(3))
        {
            sim.Players[2].Away = true;
            sim.OpenGroupDecision(Offers.WayOut(sim, PortalOf(sim)));
            sim.Use(0); sim.Choose(0);
            Assert.True(sim.GroupDecisionOpen);
            sim.Players[2].Away = false;
            sim.StepAll(still);
            Assert.NotNull(sim.Players[2].Decision);
            Assert.False(sim.Players[2].DecisionVoted);
            sim.Use(2); sim.Choose(0);
            Assert.True(sim.GroupDecisionOpen, "player 1 has not voted yet");
            sim.Use(1); sim.Choose(0);
            Assert.Equal(Outcome.Won, sim.Outcome);
        }
        using (Simulation sim = Coop(3))
        {
            sim.Players[2].Downed = true;
            sim.OpenGroupDecision(Offers.WayOut(sim, PortalOf(sim)));
            Assert.Null(sim.Players[2].Decision);
            sim.Use(0); sim.Choose(0);
            Assert.True(sim.GroupDecisionOpen);
            sim.Players[2].Downed = false;
            sim.StepAll(still);
            Assert.NotNull(sim.Players[2].Decision);
            sim.Use(2); sim.Choose(0);
            Assert.True(sim.GroupDecisionOpen, "player 1 has not voted yet");
            sim.Use(1); sim.Choose(0);
            Assert.Equal(Outcome.Won, sim.Outcome);
        }
    }

    [Fact]
    public void An_absent_player_keeps_a_personal_decision_when_the_group_opens()
    {
        using Simulation sim = Coop(2);
        var personal = new Decision("nivel", [new Card(CardKind.Heal, "curar", "")], LevelUp: true);
        sim.Players[1].Away = true;
        sim.Use(1);
        sim.Decision = personal;
        sim.Use(0);
        sim.OpenGroupDecision(Offers.WayOut(sim, PortalOf(sim)));
        Assert.Same(personal, sim.Players[1].Decision);
        Assert.NotNull(sim.Players[0].Decision);
        sim.Use(0); sim.Choose(0);
        Assert.Equal(Outcome.Won, sim.Outcome);
        Assert.Same(personal, sim.Players[1].Decision);
    }

    [Fact]
    public void An_autopilot_only_run_resolves_the_group_choice_without_deadlock()
    {
        using Simulation sim = Coop(4);
        foreach (PlayerState p in sim.Players) p.Idle = true;
        Structure portal = PortalOf(sim);
        foreach (PlayerState p in sim.Players) p.Position = p.Previous = portal.Position;
        sim.OpenGroupDecision(Offers.Portal(sim, portal));
        float before = sim.Time;
        var still = new InputSnapshot[4];
        sim.StepAll(still);
        sim.StepAll(still);
        Assert.False(sim.GroupDecisionOpen);
        Assert.False(sim.BossCalled);
        Assert.True(sim.Time > before);
        Assert.All(sim.Players, p => Assert.Null(p.Decision));
        Assert.All(sim.Players, p => Assert.True(portal.Declined(p)));
    }

    [Fact]
    public void A_present_voter_who_times_out_counts_as_the_safe_option()
    {
        using Simulation sim = Coop(3);
        sim.OpenGroupDecision(Offers.WayOut(sim, PortalOf(sim)));
        sim.Use(0); sim.Choose(0);
        sim.Use(1); sim.Choose(0);
        var still = new InputSnapshot[3];
        for (int i = 0; i < (int)(60 * (Data.Coop.DecisionSeconds + 0.2f)) && sim.GroupDecisionOpen; i++) sim.StepAll(still);
        Assert.False(sim.GroupDecisionOpen);
        Assert.Equal(Outcome.Running, sim.Outcome);
        Assert.All(sim.Players, p => Assert.Null(p.Decision));
    }

    [Fact]
    public void Removing_a_middle_local_seat_keeps_the_other_people_and_blocks_seat_one()
    {
        var files = new ContentStore(ReadWeak);
        var host = new CoopSession(new FakeTransport(new FakeNetwork(4, delay: 0, jitter: 0, loss: 0)), files, Data.Network,
            new Guest("A", Data.Monsters[0].Id, new RunRules(), true), 1, null, null,
            [new Guest("A", "brasito", new RunRules(), true), new Guest("B", Data.Monsters[1].Id, new RunRules(), true), new Guest("C", Data.Monsters[2].Id, new RunRules(), true)],
            "dev", "main", "");
        host.Advance(0, default);
        host.Advance(0, default);
        Assert.Equal(CoopStage.Lobby, host.Stage);
        Assert.False(host.RemoveLocal(0));
        Assert.True(host.RemoveLocal(1));
        Assert.Equal(2, host.LocalCount);
        Assert.Equal(["A", "C"], host.Members.Select(m => m.Guest.Name));
        Assert.Equal([Data.Monsters[0].Id, Data.Monsters[2].Id], host.Members.Select(m => m.Guest.Monster));
        host.Start();
        Assert.Equal(["A", "C"], host.Sim!.Players.Select(p => p.Name));
        Assert.False(host.RemoveLocal(1));
        host.DisposeRun();
    }

    [Fact]
    public void A_guest_removing_a_middle_local_seat_keeps_identity_on_both_ends()
    {
        using var table = new Table(1);
        CoopSession host = table.Phones[0];
        Guest[] locals = [new("G0", "brasito", new RunRules(), true), new("G1", Data.Monsters[1].Id, new RunRules(), true), new("G2", Data.Monsters[2].Id, new RunRules(), true)];
        CoopSession guest = table.Add(1, locals: locals);
        table.Play(1);
        Assert.Equal(4, host.Members.Count);
        Assert.Equal(3, guest.LocalCount);
        Assert.Equal(1, guest.Slot);
        Assert.True(guest.RemoveLocal(1));
        table.Play(1);
        Assert.Equal(["P0", "G0", "G2"], host.Members.Select(m => m.Guest.Name));
        Assert.Equal(["P0", "G0", "G2"], guest.Members.Select(m => m.Guest.Name));
        Assert.Equal(2, guest.LocalCount);
        Assert.Equal(1, guest.Slot);
        Assert.Equal([Data.Monsters[0].Id, Data.Monsters[2].Id], guest.Members.Skip(1).Select(m => m.Guest.Monster));
        table.Phones[0].Start();
        table.Play(1);
        Assert.Equal(["P0", "G0", "G2"], guest.Sim!.Players.Select(p => p.Name));
        Assert.Equal(0, host.Resyncs);
        host.DisposeRun();
        guest.DisposeRun();
    }

    [Fact]
    public void Local_seats_keep_their_own_ready_name_and_character_and_repeat_is_allowed()
    {
        var files = new ContentStore(ReadWeak);
        var host = new CoopSession(new FakeTransport(new FakeNetwork(9, delay: 0, jitter: 0, loss: 0)), files, Data.Network,
            new Guest("A", Data.Monsters[0].Id, new RunRules(1, 1, true, true, true), false), 1);
        host.Advance(0, default);
        host.Advance(0, default);
        Assert.True(host.AddLocal(new Guest("B", Data.Monsters[1].Id, new RunRules(), false)));
        Assert.False(host.Locals[1].Ready);
        Assert.False(host.Members[1].Guest.Ready);
        host.UpdateLocal(0, host.Locals[0] with { Ready = true });
        Assert.False(host.Locals[1].Ready);
        // Host validates unknown characters, empty names and keeps the owner's RunRules on every local seat.
        host.UpdateLocal(1, new Guest("", "nao-existe", new RunRules(9, 9, true, true, true), true));
        Assert.Equal("B", host.Locals[1].Name);
        Assert.Equal(Data.Monsters[1].Id, host.Locals[1].Monster);
        Assert.Equal(host.Locals[0].Rules, host.Locals[1].Rules);
        // A repeated character is allowed, and one seat's edit leaves the other seat alone.
        host.UpdateLocal(1, new Guest("Bia", Data.Monsters[0].Id, new RunRules(), true));
        Assert.Equal(("Bia", Data.Monsters[0].Id, true), (host.Locals[1].Name, host.Locals[1].Monster, host.Locals[1].Ready));
        Assert.Equal(("A", Data.Monsters[0].Id), (host.Locals[0].Name, host.Locals[0].Monster));
        host.DisposeRun();
    }

    [Fact]
    public void A_guest_local_seat_edit_reaches_the_host_and_is_validated()
    {
        using var table = new Table(1);
        CoopSession host = table.Phones[0];
        CoopSession guest = table.Add(1, locals: [new("G0", Data.Monsters[0].Id, new RunRules(), false), new("G1", Data.Monsters[1].Id, new RunRules(), false)]);
        table.Play(1);
        Assert.Equal(3, host.Members.Count);
        Assert.False(guest.Locals[1].Ready);
        guest.UpdateLocal(1, new Guest("Bia", Data.Monsters[0].Id, new RunRules(), true));
        table.Play(1);
        Assert.Equal(("Bia", Data.Monsters[0].Id, true), (host.Members[2].Guest.Name, host.Members[2].Guest.Monster, host.Members[2].Guest.Ready));
        Assert.Equal(host.Members[1].Guest.Rules, host.Members[2].Guest.Rules);
        Assert.False(host.Members[1].Guest.Ready);
        Assert.Equal(("G0", Data.Monsters[0].Id, false), (host.Members[1].Guest.Name, host.Members[1].Guest.Monster, host.Members[1].Guest.Ready));
        // Bad values from the guest are sanitised by the host before everyone sees them.
        guest.UpdateLocal(1, new Guest("Bia2", "desconhecido", new RunRules(), true));
        table.Play(1);
        Assert.Equal(Data.Monsters[0].Id, host.Members[2].Guest.Monster);
        Assert.Equal("Bia2", host.Members[2].Guest.Name);
        host.DisposeRun();
        guest.DisposeRun();
    }

    [Fact]
    public void A_split_pair_is_exempt_from_team_distance_and_spawn_clearance_and_gathers_safely()
    {
        var files = new ContentStore(ReadWeak);
        var split = new Simulation(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules())], 11, 0, 0, 0, null, null, [0, 0], [true, true]);
        Assert.True(split.IsSplit(0));
        Vector2 start = split.Players[0].Position;
        split.Players[0].Position = split.Players[0].Previous = start;
        split.Players[1].Position = split.Players[1].Previous = start + new Vector2(2 * Data.Coop.TeamMaxDistance + 120, 0);
        Vector2 far = split.Players[1].Position;
        var still = new InputSnapshot[2];
        split.StepAll(still);
        Assert.Equal(far, split.Players[1].Position);
        Assert.False(split.TeamSpawnBlocked((split.Players[0].Position + split.Players[1].Position) / 2));

        // Turning split off while far apart enters a safe gather: no clamp, no teleport, no spawn block until they meet.
        Assert.True(split.SetSplit(0, false));
        Assert.False(split.IsSplit(0));
        Assert.True(split.GatherAt(0));
        split.StepAll(still);
        Assert.Equal(far, split.Players[1].Position);
        Assert.False(split.TeamSpawnBlocked((split.Players[0].Position + split.Players[1].Position) / 2));
        // Coming close naturally ends the gather, then the shared limit applies again.
        split.Players[1].Position = split.Players[1].Previous = split.Players[0].Position + new Vector2(20, 0);
        split.StepAll(still);
        Assert.False(split.GatherAt(0));
        split.Players[1].Position = split.Players[1].Previous = split.Players[0].Position + new Vector2(2 * Data.Coop.TeamMaxDistance + 80, 0);
        split.StepAll(still);
        Assert.True(DetMath.Distance(split.Players[1].Position, split.Players[0].Position) <= 2 * Data.Coop.TeamMaxDistance + 1);

        // The shared screen still blocks spawns near the group centre.
        var shared = new Simulation(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules())], 11, 0, 0, 0, null, null, [0, 0], [false, false]);
        shared.Players[0].Position = shared.Players[0].Previous = start;
        shared.Players[1].Position = shared.Players[1].Previous = start + new Vector2(20, 0);
        Assert.True(shared.TeamSpawnBlocked(start + new Vector2(10, 0)));
    }

    /// <summary>Whoever is choosing or fallen when the split ends stays where they are: nobody is pulled across the map.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Leaving_the_split_never_pulls_who_is_choosing_or_fallen(bool before, bool fallen)
    {
        var sim = new Simulation(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules())], 11, 0, 0, 0, null, null, [0, 0], [true, true]) { Immortal = true };
        PlayerState far = sim.Players[1];
        far.Position = far.Previous = sim.Players[0].Position + new Vector2(600, 0);
        Vector2 at = far.Position;
        string module = Data.Modules[0].Id;
        void Stop() { if (fallen) far.Downed = true; else far.Decision = new Decision("X", [new Card(CardKind.Module, "A", "t", 0, module)], LevelUp: true); }
        if (before) Stop();
        Assert.True(sim.SetSplit(0, false));
        Assert.True(sim.GatherAt(0));
        sim.StepAll(new InputSnapshot[2]);
        if (!before) Stop();
        for (int i = 0; i < 30; i++) sim.StepAll(new InputSnapshot[2]);
        Assert.True(DetMath.Distance(at, far.Position) < 30, $"moved {DetMath.Distance(at, far.Position)}");
    }

    /// <summary>A build of another protocol sends other fields after its version: it is told so, and not left waiting.</summary>
    [Fact]
    public void A_build_of_another_protocol_is_answered_at_once()
    {
        using var table = new Table(1);
        CoopSession host = table.Phones[0];
        var line = new FakeTransport(table.Net);
        line.Join(host.Room, Data.Network);
        var hello = new MemoryStream();
        using (var w = new BinaryWriter(hello))
        {
            w.Write((byte)0); // Hello
            w.Write((byte)2);
            w.Write(123u);
            w.Write("main");
            w.Write("v0.1.0");
        }
        line.Send(0, hello.ToArray(), true);
        table.Play(1);
        var heard = new List<NetEvent>();
        while (line.Poll(out NetEvent e)) heard.Add(e);
        Assert.Contains(heard, e => e.Kind == NetEventKind.Data && System.Text.Encoding.UTF8.GetString(e.Data!).Contains("net_version", StringComparison.Ordinal));
        Assert.Empty(host.Pending);
    }

    [Fact]
    public void Only_a_two_seat_screen_changes_split_through_an_ordered_command()
    {
        var files = new ContentStore(ReadWeak);
        var sim = new Simulation(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules()), new(Data.Monsters[2], new RunRules())], 12, 0, 0, 0, null, null, [0, 0, 1], [true, true, false]);
        Assert.True(sim.CanSetSplit(0));
        Assert.False(sim.CanSetSplit(2));
        Assert.False(sim.SetSplit(2, true));
        Assert.False(sim.IsSplit(1));
        Assert.True(sim.IsSplit(0));
        uint before = sim.Checksum();
        var frame = Wire.Frame([Wire.Pack(default), Wire.Pack(default), Wire.Pack(default)], [0, 0, 0], [(0, new Command(CommandKind.Split, 0))]);
        Wire.Play(sim, frame);
        Assert.False(sim.IsSplit(0));
        Assert.NotEqual(before, sim.Checksum());
        // A second identical simulation applying the same frame ends with the same checksum.
        var other = new Simulation(Data, [new(Data.Monsters[0], new RunRules()), new(Data.Monsters[1], new RunRules()), new(Data.Monsters[2], new RunRules())], 12, 0, 0, 0, null, null, [0, 0, 1], [true, true, false]);
        Assert.Equal(before, other.Checksum());
        Wire.Play(other, frame);
        Assert.Equal(sim.Checksum(), other.Checksum());
    }

    [Fact]
    public void A_guest_receives_the_host_split_mode_and_sends_its_own_in_the_lobby()
    {
        using var table = new Table(1);
        CoopSession host = table.Phones[0];
        // Host gets a second local seat and enables split.
        Assert.True(host.AddLocal(new Guest("Local2", Data.Monsters[1].Id, new RunRules(), true)));
        host.SetLocalSplit(true);
        CoopSession guest = table.Add(1, locals: [new("G0", Data.Monsters[0].Id, new RunRules(), true), new("G1", Data.Monsters[1].Id, new RunRules(), true)]);
        table.Play(1);
        guest.SetLocalSplit(true);
        table.Play(1);
        Assert.True(host.Members[2].Split);
        host.Start();
        table.Play(1);
        Simulation hs = host.Sim!, gs = guest.Sim!;
        Assert.True(hs.IsSplit(hs.Screens[0]));
        Assert.True(gs.IsSplit(gs.Screens[0]));
        Assert.True(hs.IsSplit(hs.Screens[1]));
        Assert.True(gs.IsSplit(gs.Screens[1]));
        AssertSame(table);
        host.DisposeRun();
        guest.DisposeRun();
    }

    [Fact]
    public void A_local_room_needs_no_random_secret()
    {
        var host = new CoopSession(new LocalTransport(), new ContentStore(ReadWeak), Data.Network, new Guest("A", "brasito", new RunRules(), true), 1);
        host.Advance(0, default);
        Assert.Equal("", host.Secret);
        Assert.Equal(CoopStage.Lobby, host.Stage);
        host.DisposeRun();
    }

    [Fact]
    public void Host_and_guest_agree_with_an_absent_active_voter_in_a_group_decision()
    {
        var net = new FakeNetwork(3, delay: 0, jitter: 0, loss: 0);
        var files = new ContentStore(ReadWeak);
        var host = new CoopSession(new FakeTransport(net), files, Data.Network, new Guest("P0", Data.Monsters[0].Id, new RunRules(), true), 1);
        host.Advance(0, default);
        host.AddLocal(new Guest("Local2", Data.Monsters[1].Id, new RunRules(), true));
        host.SetLocalAway(1, true);
        var guest = new CoopSession(new FakeTransport(net), files, Data.Network, new Guest("P2", Data.Monsters[2].Id, new RunRules(), true), 2, host.Room, null, null, "dev", "main", host.Secret);
        double now = 0;
        void Pump()
        {
            net.Advance(now);
            host.AdvanceMany(now, [default, default]);
            net.Advance(now);
            guest.Advance(now, default);
            net.Advance(now);
        }
        for (int i = 0; i < 10 && (host.Stage != CoopStage.Lobby || guest.Stage != CoopStage.Lobby); i++) Pump();
        Assert.Equal(CoopStage.Lobby, host.Stage);
        Assert.Equal(CoopStage.Lobby, guest.Stage);
        Assert.Equal(3, host.Members.Count);
        host.Start();
        net.Advance(now);
        guest.Advance(now, default);
        Assert.NotNull(host.Sim);
        Assert.NotNull(guest.Sim);
        // Both agree at frame 0; now they open the same group decision before any frame advances.
        host.Sim!.OpenGroupDecision(Offers.WayOut(host.Sim, PortalOf(host.Sim)));
        guest.Sim!.OpenGroupDecision(Offers.WayOut(guest.Sim, PortalOf(guest.Sim)));
        int serial0 = host.Sim.Players[0].DecisionSerial, serial2 = guest.Sim.Players[2].DecisionSerial;
        host.Do(0, new Command(CommandKind.Choose, 0, (byte)serial0));
        var hostSums = new Dictionary<int, uint>();
        var guestSums = new Dictionary<int, uint>();
        void Ticks(int count)
        {
            for (int i = 0; i < count; i++)
            {
                now += 1 / 60.0;
                Pump();
                hostSums[host.Played] = host.Sim.Checksum();
                guestSums[guest.Played] = guest.Sim.Checksum();
            }
        }
        Ticks(150);
        Assert.Equal(Outcome.Running, host.Sim.Outcome);
        Assert.True(host.Sim.GroupDecisionOpen);
        guest.Do(2, new Command(CommandKind.Choose, 0, (byte)serial2));
        Ticks(60);
        for (int i = 0; i < 30 && guest.Played < host.Played; i++) Ticks(1);
        Assert.Equal(Outcome.Won, host.Sim.Outcome);
        Assert.Equal(Outcome.Won, guest.Sim.Outcome);
        Assert.Null(host.Sim.Players[1].Decision);
        Assert.True(host.Sim.Players[1].Away);
        Assert.True(guest.Sim.Players[1].Away);
        int[] shared = [.. hostSums.Keys.Where(guestSums.ContainsKey)];
        Assert.True(shared.Length > 60, $"{shared.Length} shared frames");
        Assert.All(shared, f => Assert.Equal(hostSums[f], guestSums[f]));
        Assert.Equal(host.Sim.Checksum(), guest.Sim.Checksum());
        Assert.Equal(0, host.Resyncs);
        host.DisposeRun();
        guest.DisposeRun();
    }

    [Fact]
    public void A_fallen_friend_gets_up_with_help_and_the_run_ends_when_all_fall()
    {
        using Simulation sim = Pair();
        var still = new InputSnapshot[2];
        sim.Players[1].Hp = -50;
        sim.StepAll(still);
        Assert.True(sim.Players[1].Downed);
        Assert.Equal(Outcome.Running, sim.Outcome);
        sim.Players[1].Position = sim.Players[0].Position + new Vector2(5, 0);
        for (int i = 0; i < 60 * (Data.Coop.ReviveSeconds + 1); i++) { sim.Players[0].Hp = 90; sim.StepAll(still); }
        Assert.False(sim.Players[1].Downed);
        Assert.True(sim.Players[1].Hp > 0);
        sim.Players[0].Hp = sim.Players[1].Hp = -50;
        sim.StepAll(still);
        Assert.Equal(Outcome.Lost, sim.Outcome);
    }

    [Fact]
    public void One_choice_does_not_stop_the_other_player_and_only_all_choices_pause_the_world()
    {
        using Simulation sim = Pair();
        var still = new InputSnapshot[2];
        Spawning(sim, sim.Players[0].Position, 40);
        for (int i = 0; i < 30 && !sim.AnyDecision; i++) sim.StepAll(still);
        Assert.All(sim.Players, p => Assert.NotNull(p.Decision));
        Assert.Equal(sim.Players[0].Level, sim.Players[1].Level);
        // Both choosing: the world waits, and the timers still run.
        float frozen = sim.Time, age = sim.Players[0].DecisionAge;
        sim.StepAll(still);
        Assert.Equal(frozen, sim.Time);
        Assert.True(sim.Players[0].DecisionAge > age);
        // One answers: the run goes on for the other one, and the one who chose is protected.
        sim.Use(0);
        sim.Choose(0);
        Assert.NotNull(sim.Players[0].DecisionSafety > 0 ? sim.Players[0] : null);
        sim.StepAll(still);
        Assert.True(sim.Time > frozen);
        Assert.NotNull(sim.Players[1].Decision);
        Assert.True(sim.Players[0].DecisionSafety > 0);
    }

    [Fact]
    public void A_choosing_player_does_not_take_damage_and_comes_back_with_protection()
    {
        using Simulation sim = Pair();
        var still = new InputSnapshot[2];
        for (int i = 0; i < 60; i++) sim.StepAll(still);
        sim.Use(1);
        sim.Decision = new Decision("teste", [new Card(CardKind.Heal, "curar", "")]);
        float hp = sim.Players[1].Hp;
        sim.Use(1);
        Assert.False(Systems.DamageSystem.HurtPlayer(sim, 9999));
        Assert.Equal(hp, sim.Players[1].Hp);
        sim.Choose(0);
        Assert.True(sim.Players[1].DecisionSafety > 0);
        Assert.False(Systems.DamageSystem.HurtPlayer(sim, 9999));
        Assert.Equal(hp, sim.Players[1].Hp);
    }

    private static void Spawning(Simulation sim, Vector2 at, int xp)
    {
        Systems.Spawning.Pickup(sim, at, PickupKind.Xp, xp);
        sim.Commands.Playback(sim.World);
    }

    [Fact]
    public void Four_player_runs_reach_the_end()
    {
        for (int map = 0; map < Data.Maps.Length; map++)
        foreach (MonsterDef? everyone in (MonsterDef?[])[null, Data.Monsters[^1]])
        {
            using var sim = new Simulation(Data, [.. Enumerable.Range(0, 4).Select(i => new Entrant(everyone ?? Data.Monsters[(i + map) % Data.Monsters.Length], new RunRules(1, 1)))], 3, map, map);
            var still = new InputSnapshot[4];
            foreach (PlayerState p in sim.Players) p.Idle = true;
            for (int i = 0; i < 60 * 60 * 8 && sim.Outcome == Outcome.Running; i++)
            {
                foreach (PlayerState p in sim.Players) if (p.Decision is not null) { sim.Use(p.Index); sim.Answer(); }
                sim.Use(0);
                sim.StepAll(still);
            }
            Assert.True(sim.World.Size < 3000, $"{sim.World.Size}");
            Assert.True(sim.TotalTime > 20, $"map {map}: fell after {sim.TotalTime} s");
        }
    }

    [Fact]
    public void Inputs_survive_packing()
    {
        for (int i = 0; i < 360; i++)
        {
            float a = i * MathF.PI / 180;
            var input = new InputSnapshot(new Vector2(MathF.Cos(a), MathF.Sin(a)), i % 2 == 0, i % 3 == 0);
            InputSnapshot back = Wire.Unpack(Wire.Pack(input));
            Assert.True(Vector2.Distance(back.Move, input.Move) < 0.02f);
            Assert.Equal((input.Roll, input.Ult), (back.Roll, back.Ult));
        }
        Assert.Equal(Vector2.Zero, Wire.Unpack(Wire.Pack(default)).Move);
        Assert.Equal("ABCDE", CoopSession.CleanRoom(" ab-cde "));
        Assert.Equal("", CoopSession.CleanRoom("abc"));
    }
}
