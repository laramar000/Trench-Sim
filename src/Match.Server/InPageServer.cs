using System.Net.WebSockets;
using System.Threading.Channels;
using Match.Protocol;

namespace Match.Server;

// The server without a network (web pivot, docs/web.md): a Lobby whose connections are in-memory sockets. A client
// session attached to Connect()'s socket (ClientSession.Attach) talks to the Lobby exactly as it would over a
// WebSocket: the same JSON, the same one-lock ordering, the same closes (a policy close arrives as a Close frame with
// its status), so hot-seat in the page is the ordinary protocol with a different transport.
//
// Deliveries are queued, never run inside the Lobby's lock: a send only writes to the receiving socket's channel.
public sealed class InPageServer
{
    private readonly object _gate = new();
    private readonly Dictionary<long, Action<byte[]?>> _ends = [];
    private long _next;

    // makeLobby gets the Outbox that delivers to this server's sockets.
    public InPageServer(Func<Outbox, Lobby> makeLobby)
    {
        ArgumentNullException.ThrowIfNull(makeLobby);
        Lobby = makeLobby(new Outbox(Deliver, Close, DeliverBacklog));
    }

    public Lobby Lobby { get; }

    public int Connections
    {
        get
        {
            lock (_gate)
            {
                return _ends.Count;
            }
        }
    }

    // A new open connection; the client side of it.
    public WebSocket Connect()
    {
        lock (_gate)
        {
            var id = new ConnectionId(++_next);
            var socket = new LoopbackSocket(this, id);
            _ends[id.Value] = message =>
            {
                if (message is null)
                {
                    socket.CloseFromServer(WebSocketCloseStatus.PolicyViolation, "seat token");
                    return;
                }
                socket.Enqueue(message);
            };
            return socket;
        }
    }

    // A connection carried by something else (a player-hosted match's guest). deliver gets each message, then null for the
    // Lobby's policy close; it is called under the Lobby's lock, so it only queues.
    internal ConnectionId Attach(Action<byte[]?> deliver)
    {
        lock (_gate)
        {
            var id = new ConnectionId(++_next);
            _ends[id.Value] = deliver;
            return id;
        }
    }

    internal void Detach(ConnectionId id) => Forget(id, disconnect: true);

    // Time passing (rejoin windows, join time-outs), for the page to call about once a second.
    public void Tick() => Lobby.Tick();

    private Action<byte[]?>? Find(ConnectionId id)
    {
        lock (_gate)
        {
            return _ends.GetValueOrDefault(id.Value);
        }
    }

    private void Deliver(ConnectionId to, ServerMessage message) => Find(to)?.Invoke(Codec.Encode(message));

    private void DeliverBacklog(ConnectionId to, IReadOnlyList<ServerMessage> messages)
    {
        var end = Find(to);
        foreach (var message in messages)
        {
            end?.Invoke(Codec.Encode(message));
        }
    }

    // The Lobby's policy close: what is queued is delivered first, then the Close frame.
    private void Close(ConnectionId id) => Find(id)?.Invoke(null);

    private void Forget(ConnectionId id, bool disconnect)
    {
        lock (_gate)
        {
            if (!_ends.Remove(id.Value))
            {
                return;
            }
        }
        if (disconnect)
        {
            Lobby.Disconnect(id);
        }
    }

    // The client's half of one connection. Single reader (the session's receive loop) and single writer (its sender).
    private sealed class LoopbackSocket(InPageServer server, ConnectionId id) : WebSocket
    {
        private readonly Channel<byte[]?> _incoming = Channel.CreateUnbounded<byte[]?>(new UnboundedChannelOptions { SingleReader = true });
        private readonly MemoryStream _partial = new();
        private byte[]? _current;
        private int _offset;
        private WebSocketState _state = WebSocketState.Open;
        private WebSocketCloseStatus? _closeStatus;
        private string? _closeText;
        private bool _wasClosedByServer;

        public override WebSocketCloseStatus? CloseStatus => _closeStatus;
        public override string? CloseStatusDescription => _closeText;
        public override WebSocketState State => _state;
        public override string? SubProtocol => "trench-sim.v2";

        public void Enqueue(byte[] message) => _incoming.Writer.TryWrite(message);

        public void CloseFromServer(WebSocketCloseStatus status, string text)
        {
            lock (_partial)
            {
                if (_state != WebSocketState.Open)
                {
                    return;
                }
                _wasClosedByServer = true;
                _closeStatus = status;
                _closeText = text;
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
            if (messageType != WebSocketMessageType.Text)
            {
                // As the network transport does: messages are UTF-8 text.
                if (endOfMessage)
                {
                    _partial.SetLength(0);
                    server.Lobby.RefuseUnread(id, ProtocolError.Malformed, "Messages are UTF-8 text.");
                }
                return ValueTask.CompletedTask;
            }
            _partial.Write(buffer.Span);
            if (endOfMessage)
            {
                var message = _partial.ToArray();
                _partial.SetLength(0);
                if (message.Length > ProtocolLimits.MaxClientMessageBytes)
                {
                    server.Lobby.RefuseUnread(id, ProtocolError.TooLarge, $"A message is at most {ProtocolLimits.MaxClientMessageBytes} bytes.");
                }
                else
                {
                    try
                    {
                        server.Lobby.Receive(id, message);
                    }
                    catch (Exception e) when (e is not OutOfMemoryException)
                    {
                        // As over a network: a connection whose message the server could not handle is gone.
                        Abort();
                        throw new WebSocketException(WebSocketError.ConnectionClosedPrematurely, "The in-page server failed.", e);
                    }
                }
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
            server.Forget(id, disconnect: true);
            if (!_wasClosedByServer)
            {
                // Our close: the receive loop sees the end of the stream.
                _incoming.Writer.TryWrite(null);
                _incoming.Writer.TryComplete();
            }
            return Task.CompletedTask;
        }

        public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) =>
            CloseOutputAsync(closeStatus, statusDescription, cancellationToken);

        public override void Abort()
        {
            lock (_partial)
            {
                _state = WebSocketState.Aborted;
            }
            server.Forget(id, disconnect: true);
            _incoming.Writer.TryComplete();
        }

        public override void Dispose()
        {
            if (_state is WebSocketState.Open or WebSocketState.CloseReceived or WebSocketState.CloseSent)
            {
                Abort();
            }
        }
    }
}
