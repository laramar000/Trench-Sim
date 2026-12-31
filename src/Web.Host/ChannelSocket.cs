using System.Net.WebSockets;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using System.Threading.Channels;

// The guest's WebSocket stand-in: bytes go to the page, which sends them on the WebRTC data channel, and the page
// delivers what comes back. One guest connection at a time.
internal sealed class ChannelSocket : WebSocket
{
    private static ChannelSocket? _live;
    private readonly Channel<byte[]?> _incoming = Channel.CreateUnbounded<byte[]?>(new UnboundedChannelOptions { SingleReader = true });
    private readonly MemoryStream _partial = new();
    private byte[]? _current;
    private int _offset;
    private WebSocketState _state = WebSocketState.Open;
    private WebSocketCloseStatus? _closeStatus;
    private string? _closeText;

    public static ChannelSocket Attach()
    {
        var old = _live;
        _live = new ChannelSocket();
        // Only the live socket closes the page's connection, so the old one's end leaves the new connection alone.
        old?.Abort();
        return _live;
    }

    public static void Deliver(string json) => _live?.Enqueue(Encoding.UTF8.GetBytes(json));

    public static void RemoteClose() => _live?.CloseFromPeer();

    public override WebSocketCloseStatus? CloseStatus => _closeStatus;
    public override string? CloseStatusDescription => _closeText;
    public override WebSocketState State => _state;
    public override string? SubProtocol => "trench-sim.v2";

    private void Enqueue(byte[] message) => _incoming.Writer.TryWrite(message);

    private void CloseFromPeer()
    {
        lock (_partial)
        {
            if (_state != WebSocketState.Open)
            {
                return;
            }
            _closeStatus = WebSocketCloseStatus.NormalClosure;
            _closeText = "peer";
            _state = WebSocketState.CloseReceived;
        }
        _incoming.Writer.TryWrite(null);
        _incoming.Writer.TryComplete();
    }

    public override async ValueTask<ValueWebSocketReceiveResult> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (_current is null)
        {
            byte[]? next;
            try
            {
                next = await _incoming.Reader.ReadAsync(cancellationToken);
            }
            catch (ChannelClosedException)
            {
                next = null;
            }
            if (next is null)
            {
                return new ValueWebSocketReceiveResult(0, WebSocketMessageType.Close, true);
            }
            _current = next;
            _offset = 0;
        }
        var count = Math.Min(buffer.Length, _current.Length - _offset);
        _current.AsMemory(_offset, count).CopyTo(buffer);
        _offset += count;
        var last = _offset == _current.Length;
        if (last)
        {
            _current = null;
        }
        return new ValueWebSocketReceiveResult(count, WebSocketMessageType.Text, last);
    }

    public override ValueTask SendAsync(ReadOnlyMemory<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
    {
        if (_state != WebSocketState.Open)
        {
            throw new WebSocketException(WebSocketError.InvalidState, "The connection is not open.");
        }
        _partial.Write(buffer.Span);
        if (endOfMessage)
        {
            var text = Encoding.UTF8.GetString(_partial.ToArray());
            _partial.SetLength(0);
            PeerLink.Send(text);
        }
        return ValueTask.CompletedTask;
    }

    public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken) =>
        SendAsync(buffer.AsMemory(), messageType, endOfMessage, cancellationToken).AsTask();

    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Use the Memory overload.");

    public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
    {
        lock (_partial)
        {
            if (_state == WebSocketState.Open)
            {
                _state = WebSocketState.CloseSent;
                _closeStatus = closeStatus;
                _closeText = statusDescription;
            }
            else if (_state == WebSocketState.CloseReceived)
            {
                _state = WebSocketState.Closed;
            }
        }
        LeavePage();
        _incoming.Writer.TryWrite(null);
        _incoming.Writer.TryComplete();
        return Task.CompletedTask;
    }

    private void LeavePage()
    {
        if (!ReferenceEquals(_live, this))
        {
            return;
        }
        _live = null;
        try { PeerLink.Close(); } catch (Exception e) when (e is JSException or InvalidOperationException) { }
    }

    public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) =>
        CloseOutputAsync(closeStatus, statusDescription, cancellationToken);

    public override void Abort()
    {
        lock (_partial)
        {
            _state = WebSocketState.Aborted;
        }
        _incoming.Writer.TryComplete();
        LeavePage();
    }

    public override void Dispose()
    {
        if (_state is WebSocketState.Open or WebSocketState.CloseReceived or WebSocketState.CloseSent)
        {
            Abort();
        }
    }
}

internal static partial class PeerLink
{
    [JSImport("globalThis.trenchPeerSend")]
    public static partial void Send(string json);

    [JSImport("globalThis.trenchPeerClose")]
    public static partial void Close();

    [JSImport("globalThis.trenchPeerOpen")]
    public static partial Task Open();
}
