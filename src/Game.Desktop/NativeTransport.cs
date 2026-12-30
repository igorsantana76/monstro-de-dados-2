using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DataChannelDotnet;
using DataChannelDotnet.Bindings;
using DataChannelDotnet.Data;
using DataChannelDotnet.Impl;
using Game.Core;
using Game.Core.Net;

namespace Game.Desktop;

/// <summary>
/// Online co-op on desktop: the same PeerServer signaling and WebRTC data channels as the browser, with libdatachannel
/// and the managed DataChannelDotnet wrapper. The signaling only introduces the devices; the run travels over the
/// encrypted WebRTC data channels, directly or through TURN.
/// </summary>
internal sealed class NativeTransport : ITransport, IDisposable
{
    private const int IdLength = 16;
    private const string Alphabet = "0123456789abcdefghijklmnopqrstuvwxyz";
    private readonly ConcurrentQueue<NetEvent> _events = new();
    private readonly string _channel;
    private Room? _room;
    private bool _disposed;

    public NativeTransport(string channel = "main") => _channel = channel == "qa" ? "qa" : "main";

    public void Host(string room, Network network)
    {
        Close();
        _room = new Room(this, true, room, network, _channel);
    }

    public void Join(string room, Network network)
    {
        if (_room is { IsHost: false } same && same.Code == room)
        {
            same.Call();
            return;
        }
        Close();
        _room = new Room(this, false, room, network, _channel);
        _room.Call();
    }

    public void Send(int peer, byte[] data, bool reliable) => _room?.Send(peer, data, reliable);

    public void Drop(int peer) => _room?.Drop(peer);

    public void Close()
    {
        Room? room = _room;
        _room = null;
        room?.Close();
        while (_events.TryDequeue(out _)) { }
    }

    public bool Poll(out NetEvent e) => _events.TryDequeue(out e);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Close();
    }

    internal void Emit(NetEvent e)
    {
        if (!_disposed) _events.Enqueue(e);
    }

    internal void Emit(NetEventKind kind, int peer = 0, byte[]? data = null, string text = "") =>
        Emit(new NetEvent(kind, peer, data, text));

    internal static string RandomText(int length)
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(length);
        char[] chars = new char[length];
        for (int i = 0; i < chars.Length; i++) chars[i] = Alphabet[bytes[i] % Alphabet.Length];
        return new string(chars);
    }

    private sealed class Signal : IDisposable
    {
        private readonly string _url;
        private readonly Action _open;
        private readonly Action<SignalMessage> _message;
        private readonly Action<string> _fail;
        private readonly CancellationTokenSource _cts = new();
        private readonly ConcurrentQueue<string> _outbox = new();
        private readonly SemaphoreSlim _outSignal = new(0);
        private ClientWebSocket? _socket;
        private volatile bool _closed, _ready, _opened;
        private int _failures;
        private long _openedAt;

        public Signal(string id, Network network, Action open, Action<string> fail, Action<SignalMessage> message)
        {
            _open = open;
            _fail = fail;
            _message = message;
            string baseUrl = network.SignalUrl.TrimEnd('/');
            _url = $"{baseUrl}/peerjs?key={Uri.EscapeDataString(network.SignalKey)}&id={Uri.EscapeDataString(id)}&token={Uri.EscapeDataString(RandomText(16))}&version=1.5.5";
            _ = Task.Run(RunAsync);
        }

        public void Send(string type, string dst, object payload)
        {
            if (_closed) return;
            _outbox.Enqueue(JsonSerializer.Serialize(new { type, dst, payload }));
            if (_ready) _outSignal.Release();
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            try { _cts.Cancel(); } catch (ObjectDisposedException) { }
            try { _socket?.Abort(); } catch (ObjectDisposedException) { } catch (WebSocketException) { }
            _outSignal.Release();
        }

        public void Dispose()
        {
            Close();
            _cts.Dispose();
            _outSignal.Dispose();
        }

        private void Fail(string why) => _fail(why);

        private async Task RunAsync()
        {
            while (!_closed)
            {
                ClientWebSocket? socket = null;
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                try
                {
                    socket = new ClientWebSocket();
                    _socket = socket;
                    await socket.ConnectAsync(new Uri(_url), linked.Token).ConfigureAwait(false);
                    Task receive = ReceiveAsync(socket, linked.Token);
                    Task send = SendAsync(socket, linked.Token);
                    Task beat = HeartbeatAsync(socket, linked.Token);
                    await receive.ConfigureAwait(false);
                    linked.Cancel();
                    try { await Task.WhenAll(send, beat).WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false); } catch (Exception) { }
                }
                catch (OperationCanceledException) when (_closed) { break; }
                catch (Exception) { }
                finally
                {
                    _ready = false;
                    if (ReferenceEquals(_socket, socket)) _socket = null;
                    try { socket?.Dispose(); } catch (Exception) { }
                    try { linked.Cancel(); } catch (Exception) { }
                }
                if (_closed) break;
                long now = Environment.TickCount64;
                if (_opened && now - _openedAt > 10000) _failures = 0;
                if ((!_opened || now - _openedAt <= 10000) && ++_failures >= 3)
                {
                    Fail("net_signal");
                    Close();
                    break;
                }
                try { await Task.Delay(2000, _cts.Token).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
            }
        }

        private async Task ReceiveAsync(ClientWebSocket socket, CancellationToken token)
        {
            byte[] buffer = new byte[8192];
            using var message = new MemoryStream();
            while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close) break;
                message.Write(buffer, 0, result.Count);
                if (message.Length > 1_000_000) message.SetLength(0);
                if (!result.EndOfMessage) continue;
                string text = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                message.SetLength(0);
                Handle(text);
            }
        }

        private void Handle(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            using JsonDocument document = JsonDocument.Parse(text);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("type", out JsonElement typeElement) || typeElement.ValueKind != JsonValueKind.String) return;
            string type = typeElement.GetString() ?? "";
            if (type == "OPEN")
            {
                _ready = true;
                _opened = true;
                _openedAt = Environment.TickCount64;
                _open();
                _outSignal.Release();
                return;
            }
            if (type == "ID-TAKEN")
            {
                Close();
                Fail("net_taken");
                return;
            }
            if (type == "ERROR")
            {
                Close();
                Fail("net_signal");
                return;
            }
            JsonElement? payload = root.TryGetProperty("payload", out JsonElement body) && body.ValueKind != JsonValueKind.Null ? body.Clone() : null;
            if (payload is null && type != "EXPIRE") return;
            string src = root.TryGetProperty("src", out JsonElement srcElement) && srcElement.ValueKind == JsonValueKind.String ? srcElement.GetString() ?? "" : "";
            string dst = root.TryGetProperty("dst", out JsonElement dstElement) && dstElement.ValueKind == JsonValueKind.String ? dstElement.GetString() ?? "" : "";
            _message(new SignalMessage(type, src, dst, payload));
        }

        private async Task SendAsync(ClientWebSocket socket, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await _outSignal.WaitAsync(token).ConfigureAwait(false);
                    while (_ready && _outbox.TryDequeue(out string? text))
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(text);
                        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, token).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                try { socket.Abort(); } catch (Exception) { }
            }
        }

        private async Task HeartbeatAsync(ClientWebSocket socket, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await Task.Delay(5000, token).ConfigureAwait(false);
                    if (!_ready) continue;
                    byte[] bytes = Encoding.UTF8.GetBytes("{\"type\":\"HEARTBEAT\"}");
                    await socket.SendAsync(bytes, WebSocketMessageType.Text, true, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                try { socket.Abort(); } catch (Exception) { }
            }
        }
    }

    private sealed record SignalMessage(string Type, string Src, string Dst, JsonElement? Payload);

    private sealed class Room
    {
        private readonly NativeTransport _owner;
        private readonly Network _network;
        private readonly string _prefix, _target;
        private readonly Signal _signal;
        private readonly CancellationTokenSource _cts = new();
        private readonly ConcurrentQueue<SignalMessage> _inbox = new();
        private readonly SemaphoreSlim _inboxSignal = new(0);
        private readonly Dictionary<int, Line> _lines = [];
        private readonly List<string> _iceServers = [];
        private readonly object _gate = new();
        private readonly Task _serversReady;
        private int _nextPeer = 1, _expired;
        private long _expiredAt;
        private volatile bool _closed, _announced, _answered;

        public bool IsHost { get; }
        public string Code { get; }

        public Room(NativeTransport owner, bool isHost, string code, Network network, string channel)
        {
            _owner = owner;
            IsHost = isHost;
            Code = code;
            _network = network;
            _prefix = "monstro-de-dados-2-" + (channel == "qa" ? "qa-" : "");
            _target = _prefix + code;
            string id = isHost ? _target : NativeTransport.RandomText(16);
            foreach (IceServer server in network.IceServers) AddIceServer(server.Urls, server.Username, server.Credential);
            _serversReady = LoadTurnAsync();
            _signal = new Signal(id, network, OnSignalOpen, OnSignalFail, OnSignalMessage);
            _ = Task.Run(PumpAsync);
        }

        public void Call()
        {
            if (IsHost || _closed) return;
            _ = CallAsync();
        }

        public void Send(int peer, byte[] data, bool reliable)
        {
            Line? line;
            lock (_gate) _lines.TryGetValue(peer, out line);
            line?.Send(data, reliable);
        }

        public void Drop(int peer)
        {
            Line? line;
            lock (_gate) _lines.TryGetValue(peer, out line);
            line?.End(quiet: true);
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            try { _cts.Cancel(); } catch (ObjectDisposedException) { }
            _signal.Close();
            List<Line> lines;
            lock (_gate)
            {
                lines = [.. _lines.Values];
                _lines.Clear();
            }
            foreach (Line line in lines) line.Release();
            _ = Task.Run(async () =>
            {
                await Task.Delay(400).ConfigureAwait(false);
                foreach (Line line in lines) line.DisposeNative();
            });
        }

        internal string[] IceServers
        {
            get { lock (_gate) return [.. _iceServers]; }
        }

        internal void Tell(string type, string to, object payload)
        {
            if (!_closed) _signal.Send(type, to, payload);
        }

        internal void Emit(NetEventKind kind, int peer = 0, byte[]? data = null, string text = "") =>
            _owner.Emit(kind, peer, data, text);

        internal void RemoveLine(Line line)
        {
            lock (_gate)
                if (_lines.TryGetValue(line.Peer, out Line? current) && ReferenceEquals(current, line)) _lines.Remove(line.Peer);
        }

        private void OnSignalOpen()
        {
            if (_closed) return;
            if (IsHost && !_announced)
            {
                _announced = true;
                Emit(NetEventKind.Open);
            }
        }

        private void OnSignalFail(string reason)
        {
            if (_closed) return;
            if (reason == "net_taken")
            {
                Emit(NetEventKind.Failed, 0, null, reason);
                return;
            }
            _ = Task.Run(async () =>
            {
                await Task.Delay(8000).ConfigureAwait(false);
                if (!_closed) Emit(NetEventKind.Failed, 0, null, reason);
            });
        }

        private void OnSignalMessage(SignalMessage message)
        {
            if (_closed) return;
            _inbox.Enqueue(message);
            _inboxSignal.Release();
        }

        private async Task PumpAsync()
        {
            while (!_closed)
            {
                try { await _inboxSignal.WaitAsync(_cts.Token).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
                while (!_closed && _inbox.TryDequeue(out SignalMessage? message))
                {
                    try { await HearAsync(message).ConfigureAwait(false); }
                    catch (Exception) { }
                }
            }
        }

        private async Task HearAsync(SignalMessage message)
        {
            if (IsHost) await HearGuestAsync(message).ConfigureAwait(false);
            else await HearHostAsync(message).ConfigureAwait(false);
        }

        private async Task HearGuestAsync(SignalMessage message)
        {
            if (message.Payload is not { } payload) return;
            if (!payload.TryGetProperty("connectionId", out JsonElement linkElement) || linkElement.ValueKind != JsonValueKind.String) return;
            string src = message.Src, link = linkElement.GetString() ?? "";
            if (src == "" || link == "") return;
            if (message.Type == "OFFER")
            {
                await _serversReady.ConfigureAwait(false);
                if (_closed) return;
                Line? line = LineOf(src, link);
                if (line is null || line.Described || line.Over) return;
                string sdp = ReadSdp(payload);
                if (sdp != "") line.ReceiveOffer(sdp);
            }
            else if (message.Type == "CANDIDATE")
            {
                await _serversReady.ConfigureAwait(false);
                if (_closed) return;
                Line? line = LineOf(src, link);
                if (line is not null && TryReadCandidate(payload, out string content, out string mid)) line.AddCandidate(content, mid);
            }
        }

        private async Task HearHostAsync(SignalMessage message)
        {
            if (message.Src != _target) return;
            Line? line;
            lock (_gate) _lines.TryGetValue(0, out line);
            if (message.Type == "EXPIRE")
            {
                if (_answered || line is { Joined: true }) return;
                long now = Environment.TickCount64;
                if (now - _expiredAt < 1500) return;
                _expiredAt = now;
                if (++_expired >= 5)
                {
                    line?.End(quiet: true);
                    Emit(NetEventKind.Failed, 0, null, "net_noRoom");
                    return;
                }
                _ = Task.Run(async () =>
                {
                    await Task.Delay(1500).ConfigureAwait(false);
                    if (!_closed && !_answered) Call();
                });
                return;
            }
            if (message.Payload is not { } payload) return;
            if (!payload.TryGetProperty("connectionId", out JsonElement linkElement) || linkElement.ValueKind != JsonValueKind.String) return;
            string link = linkElement.GetString() ?? "";
            if (line is null || link != line.Link) return;
            if (message.Type == "CANDIDATE")
            {
                if (TryReadCandidate(payload, out string content, out string mid)) line.AddCandidate(content, mid);
                return;
            }
            if (message.Type != "ANSWER") return;
            if (!_answered)
            {
                _answered = true;
                Emit(NetEventKind.Step, 0, null, "linking");
            }
            if (line.Described || line.Over) return;
            string sdp = ReadSdp(payload);
            if (sdp != "") line.ReceiveAnswer(sdp);
        }

        private async Task CallAsync()
        {
            try
            {
                await _serversReady.ConfigureAwait(false);
                if (_closed) return;
                Line? old;
                lock (_gate)
                {
                    _lines.TryGetValue(0, out old);
                    _lines.Remove(0);
                }
                old?.End(quiet: true);
                _answered = false;
                Line line = new(this, 0, _target, "dc_" + NativeTransport.RandomText(16));
                lock (_gate)
                {
                    if (_closed) { line.End(quiet: true); return; }
                    _lines[0] = line;
                }
                line.SendOffer();
            }
            catch (Exception) { }
        }

        private Line? LineOf(string src, string link)
        {
            List<Line> stale = [];
            Line? created = null;
            lock (_gate)
            {
                foreach (Line line in _lines.Values)
                {
                    if (line.Remote == src && line.Link == link) return line;
                }
                foreach (Line line in _lines.Values)
                    if (line.Remote == src && !line.Joined) stale.Add(line);
                if (_lines.Count - stale.Count >= 8) return null;
                foreach (Line line in stale) _lines.Remove(line.Peer);
                created = new Line(this, _nextPeer++, src, link);
                _lines[created.Peer] = created;
            }
            foreach (Line line in stale) line.End(quiet: true);
            return created;
        }

        private static string ReadSdp(JsonElement payload)
        {
            if (!payload.TryGetProperty("sdp", out JsonElement sdp)) return "";
            if (sdp.ValueKind == JsonValueKind.String) return sdp.GetString() ?? "";
            if (sdp.ValueKind == JsonValueKind.Object && sdp.TryGetProperty("sdp", out JsonElement text) && text.ValueKind == JsonValueKind.String) return text.GetString() ?? "";
            return "";
        }

        private static bool TryReadCandidate(JsonElement payload, out string content, out string mid)
        {
            content = mid = "";
            if (!payload.TryGetProperty("candidate", out JsonElement candidate) || candidate.ValueKind != JsonValueKind.Object) return false;
            if (candidate.TryGetProperty("candidate", out JsonElement value) && value.ValueKind == JsonValueKind.String) content = value.GetString() ?? "";
            if (candidate.TryGetProperty("sdpMid", out JsonElement id) && id.ValueKind == JsonValueKind.String) mid = id.GetString() ?? "";
            if (mid == "") mid = "0";
            return content != "";
        }

        private async Task LoadTurnAsync()
        {
            try
            {
                string endpoint = _network.TurnEndpoint.Trim();
                if (endpoint == "" || !Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("http" or "https")) return;
                using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };
                using StringContent body = new("{\"ttl\":900}", Encoding.UTF8, "application/json");
                using HttpResponseMessage answer = await http.PostAsync(uri, body).ConfigureAwait(false);
                if (!answer.IsSuccessStatusCode) return;
                using JsonDocument document = JsonDocument.Parse(await answer.Content.ReadAsStringAsync().ConfigureAwait(false));
                if (!document.RootElement.TryGetProperty("iceServers", out JsonElement servers)) return;
                if (servers.ValueKind == JsonValueKind.Array) foreach (JsonElement server in servers.EnumerateArray()) AddIceElement(server);
                else if (servers.ValueKind == JsonValueKind.Object) AddIceElement(servers);
            }
            catch (Exception) { /* TURN is optional: the public servers stay */ }
        }

        private void AddIceElement(JsonElement server)
        {
            if (server.ValueKind != JsonValueKind.Object) return;
            string username = server.TryGetProperty("username", out JsonElement user) && user.ValueKind == JsonValueKind.String ? user.GetString() ?? "" : "";
            string credential = server.TryGetProperty("credential", out JsonElement pass) && pass.ValueKind == JsonValueKind.String ? pass.GetString() ?? "" : "";
            if (!server.TryGetProperty("urls", out JsonElement urls)) return;
            if (urls.ValueKind == JsonValueKind.String) AddIceServer(urls.GetString() ?? "", username, credential);
            else if (urls.ValueKind == JsonValueKind.Array)
                foreach (JsonElement one in urls.EnumerateArray())
                    if (one.ValueKind == JsonValueKind.String) AddIceServer(one.GetString() ?? "", username, credential);
        }

        private void AddIceServer(string urls, string username, string credential)
        {
            foreach (string raw in urls.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string url = raw;
                int colon = url.IndexOf(':');
                if (colon > 0 && !string.IsNullOrEmpty(username) && !url[(colon + 1)..].Contains('@', StringComparison.Ordinal))
                {
                    string scheme = url[..colon];
                    if (scheme.Equals("turn", StringComparison.OrdinalIgnoreCase) || scheme.Equals("turns", StringComparison.OrdinalIgnoreCase))
                        url = $"{scheme}:{username}:{credential}@{url[(colon + 1)..]}";
                }
                lock (_gate)
                    if (!_iceServers.Contains(url, StringComparer.Ordinal)) _iceServers.Add(url);
            }
        }
    }

    private sealed class Line
    {
        private readonly Room _room;
        private readonly IRtcPeerConnection _pc;
        private readonly IRtcDataChannel _sure, _fast;
        private readonly System.Threading.Timer _timeout;
        private readonly CancellationTokenSource _life = new();
        private readonly List<RtcCandidate> _early = [], _localEarly = [];
        private readonly object _gate = new();
        private bool _sureOpen, _fastOpen, _localSent;
        public readonly int Peer;
        public readonly string Remote, Link;
        public bool Described, Joined, Over;

        public Line(Room room, int peer, string remote, string link)
        {
            _room = room;
            Peer = peer;
            Remote = remote;
            Link = link;
            _pc = new RtcPeerConnection(new RtcPeerConfiguration
            {
                IceServers = room.IceServers,
                DisableAutoNegotiation = true,
                EnableIceTcp = true,
            });
            _pc.OnCandidateSafe += (_, candidate) => QueueCandidate(candidate);
            _pc.OnConnectionStateChange += (_, state) =>
            {
                if (!Over && state is rtcState.RTC_FAILED or rtcState.RTC_CLOSED) End(quiet: Joined);
            };
            _sure = _pc.CreateDataChannel(new RtcCreateDataChannelArgs { Label = "sure", Negotiated = true, ManualStream = true, Stream = 0 });
            _fast = _pc.CreateDataChannel(new RtcCreateDataChannelArgs
            {
                Label = "fast", Negotiated = true, ManualStream = true, Stream = 1,
                Unordered = true, Unreliable = true, MaxRetransmits = 0,
            });
            Setup(_sure, sure: true);
            Setup(_fast, sure: false);
            _timeout = new System.Threading.Timer(_ => { if (!Joined) End(quiet: true); }, null, 40000, Timeout.Infinite);
        }

        private void Setup(IRtcDataChannel channel, bool sure)
        {
            channel.OnOpen += _ =>
            {
                if (Over) return;
                bool joined = false;
                lock (_gate)
                {
                    if (sure) _sureOpen = true; else _fastOpen = true;
                    if (_sureOpen && _fastOpen && !Joined) { Joined = true; joined = true; }
                }
                if (joined) OnJoined();
            };
            channel.OnBinaryReceivedSafe += (_, data) =>
            {
                if (Over) return;
                byte[] copy = data.Data.ToArray();
                _room.Emit(NetEventKind.Data, Peer, copy);
            };
            channel.OnClose += _ => { if (!Over) End(quiet: Joined); };
            channel.OnError += (_, _) => { if (!Over) End(quiet: Joined); };
        }

        private void OnJoined()
        {
            _timeout.Change(Timeout.Infinite, Timeout.Infinite);
            _room.Emit(NetEventKind.Joined, Peer);
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(300, _life.Token).ConfigureAwait(false);
                    TellPath();
                    await Task.Delay(3700, _life.Token).ConfigureAwait(false);
                    TellPath();
                }
                catch (OperationCanceledException) { }
                catch (Exception) { }
            });
        }

        private void TellPath()
        {
            if (Over) return;
            if (!_pc.TryGetSelectedCandidatePair(out RtcCandidatePair? pair)) return;
            string local = pair?.LocalCandidate ?? "", remote = pair?.RemoteCandidate ?? "";
            if (local == "" && remote == "") return;
            string path = PathOf(local, remote);
            _room.Emit(NetEventKind.Path, Peer, null, path);
        }

        private static string PathOf(string local, string remote)
        {
            if (local.Contains(" typ relay", StringComparison.OrdinalIgnoreCase) || remote.Contains(" typ relay", StringComparison.OrdinalIgnoreCase)) return "pathRelay";
            if (privateAddress(remote) || remote.Contains(".local", StringComparison.OrdinalIgnoreCase)) return "pathLocal";
            return "pathInternet";

            static bool privateAddress(string candidate)
            {
                foreach (string part in candidate.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!IPAddress.TryParse(part, out IPAddress? address)) continue;
                    if (IPAddress.IsLoopback(address)) return true;
                    if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        byte[] b = address.GetAddressBytes();
                        if (b[0] == 10 || b[0] == 127 || b[0] == 169 && b[1] == 254 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and <= 31) return true;
                    }
                    else if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.GetAddressBytes()[0] == 0xfd) return true;
                }
                return false;
            }
        }

        private void QueueCandidate(RtcCandidate candidate)
        {
            if (Over) return;
            bool sendNow;
            lock (_gate)
            {
                sendNow = _localSent;
                if (!sendNow) _localEarly.Add(candidate);
            }
            if (sendNow) SendCandidate(candidate);
        }

        private void SendCandidate(RtcCandidate candidate) =>
            _room.Tell("CANDIDATE", Remote, new
            {
                candidate = new { candidate = candidate.Content, sdpMid = candidate.Mid, sdpMLineIndex = 0 },
                type = "data",
                connectionId = Link,
            });

        private void FlushLocalCandidates()
        {
            List<RtcCandidate> copy;
            lock (_gate)
            {
                _localSent = true;
                copy = [.. _localEarly];
                _localEarly.Clear();
            }
            foreach (RtcCandidate candidate in copy) SendCandidate(candidate);
        }

        public void SendOffer()
        {
            if (Over) return;
            try
            {
                _pc.SetLocalDescription(RtcDescriptionType.Offer);
                string offer = _pc.LocalDescription ?? "";
                if (offer == "") return;
                _room.Tell("OFFER", Remote, new
                {
                    sdp = new { type = "offer", sdp = offer },
                    type = "data",
                    connectionId = Link,
                    label = Link,
                    reliable = true,
                    serialization = "binary",
                });
                FlushLocalCandidates();
            }
            catch (Exception) { End(quiet: true); }
        }

        public void ReceiveOffer(string sdp)
        {
            if (Over || Described) return;
            Described = true;
            try
            {
                _pc.SetRemoteDescription(new RtcDescription { Type = RtcDescriptionType.Offer, Sdp = sdp });
                FlushRemoteCandidates();
                _pc.SetLocalDescription(RtcDescriptionType.Answer);
                string answer = _pc.LocalDescription ?? "";
                if (answer != "")
                    _room.Tell("ANSWER", Remote, new
                    {
                        sdp = new { type = "answer", sdp = answer },
                        type = "data",
                        connectionId = Link,
                    });
                FlushLocalCandidates();
            }
            catch (Exception) { End(quiet: true); }
        }

        public void ReceiveAnswer(string sdp)
        {
            if (Over || Described) return;
            Described = true;
            try
            {
                _pc.SetRemoteDescription(new RtcDescription { Type = RtcDescriptionType.Answer, Sdp = sdp });
                FlushRemoteCandidates();
            }
            catch (Exception) { End(quiet: true); }
        }

        public void AddCandidate(string content, string mid)
        {
            if (Over) return;
            var candidate = new RtcCandidate { Content = content, Mid = mid == "" ? "0" : mid };
            bool apply;
            lock (_gate)
            {
                apply = Described;
                if (!apply) _early.Add(candidate);
            }
            if (apply) ApplyCandidate(candidate);
        }

        private void ApplyCandidate(RtcCandidate candidate)
        {
            try { _pc.AddRemoteCandidate(candidate); } catch (Exception) { }
        }

        private void FlushRemoteCandidates()
        {
            List<RtcCandidate> copy;
            lock (_gate)
            {
                copy = [.. _early];
                _early.Clear();
            }
            foreach (RtcCandidate candidate in copy) ApplyCandidate(candidate);
        }

        public void Send(byte[] data, bool reliable)
        {
            if (Over) return;
            IRtcDataChannel channel = reliable ? _sure : _fast;
            if (!channel.IsOpen) return;
            try { channel.Send(data); } catch (Exception) { }
        }

        public void Release()
        {
            if (Over) return;
            Over = true;
            try { _life.Cancel(); } catch (ObjectDisposedException) { }
            try { _timeout.Dispose(); } catch (Exception) { }
            _room.RemoveLine(this);
        }

        public void End(bool quiet)
        {
            if (Over) return;
            bool wasJoined = Joined;
            Release();
            if (!quiet && wasJoined) _room.Emit(NetEventKind.Left, Peer);
            _ = Task.Run(DisposeNative);
        }

        public void DisposeNative()
        {
            try { _sure.Dispose(); } catch (Exception) { }
            try { _fast.Dispose(); } catch (Exception) { }
            try { _pc.Dispose(); } catch (Exception) { }
            try { _life.Dispose(); } catch (Exception) { }
        }
    }
}
