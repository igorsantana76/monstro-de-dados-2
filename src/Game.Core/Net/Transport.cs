namespace Game.Core.Net;

public enum NetEventKind : byte
{
    /// <summary>The room exists and others can come in (host only).</summary>
    Open,
    /// <summary>A direct connection is ready. For a guest, peer 0 is the host.</summary>
    Joined,
    Left,
    Data,
    /// <summary>It did not work; <see cref="NetEvent.Text"/> is the key of the message to show.</summary>
    Failed,
    /// <summary>A guest got further on the way in; <see cref="NetEvent.Text"/> is the key of the message to show.</summary>
    Step,
    /// <summary>How the data travels, as the key of a text: local network, internet or relay.</summary>
    Path,
}

public readonly record struct NetEvent(NetEventKind Kind, int Peer = 0, byte[]? Data = null, string Text = "");

/// <summary>Local co-op: a room without a network. It only opens and never carries another device.</summary>
public sealed class LocalTransport : ITransport
{
    private bool _open;
    public void Host(string room, Network network) => _open = true;
    public void Join(string room, Network network) { }
    public void Send(int peer, byte[] data, bool reliable) { }
    public void Drop(int peer) { }
    public void Close() => _open = false;
    public bool Poll(out NetEvent e)
    {
        if (_open) { _open = false; e = new NetEvent(NetEventKind.Open); return true; }
        e = default;
        return false;
    }
}

/// <summary>Moves bytes between phones. The browser does it with WebRTC; tests do it in memory.</summary>
public interface ITransport
{
    void Host(string room, Network network);
    void Join(string room, Network network);
    /// <summary>Unreliable data may be lost or arrive out of order, but never waits for what was lost.</summary>
    void Send(int peer, byte[] data, bool reliable);
    void Drop(int peer);
    void Close();
    bool Poll(out NetEvent e);
}
