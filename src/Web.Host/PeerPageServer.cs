using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Match.Protocol;
using Match.Server;

// The in-page Lobby for a player-hosted match: the host's own client talks over a loopback socket (connection 1),
// the guest's protocol JSON arrives from the page (connection 2) and the Lobby's replies for the guest are queued
// for the page to send on the WebRTC data channel. Same JSON as the WebSocket server.
internal sealed class PeerPageServer
{
    public static readonly ConnectionId HostId = new(1);
    public static readonly ConnectionId GuestId = new(2);

    private readonly object _gate = new();
    private readonly List<string> _guestOut = [];
    private LoopbackSocket? _host;
    private bool _guestOpen;

    public PeerPageServer(Func<Outbox, Lobby> makeLobby)
    {
        Lobby = makeLobby(new Outbox(Deliver, Close, DeliverBacklog));
    }

    public Lobby Lobby { get; }

    public WebSocket ConnectHost()
    {
        lock (_gate)
        {
            _host = new LoopbackSocket(this, HostId);
            return _host;
        }
    }

    public void OpenGuest()
    {
        lock (_gate)
        {
            _guestOpen = true;
        }
    }

    public void GuestReceive(string json)
    {
        Lobby.Receive(GuestId, Encoding.UTF8.GetBytes(json));
    }

    public void DisconnectGuest()
    {
        lock (_gate)
        {
            _guestOpen = false;
        }
        Lobby.Disconnect(GuestId);
    }

    public void Tick() => Lobby.Tick();

    public string DrainGuest()
    {
        lock (_gate)
        {
            if (_guestOut.Count == 0)
            {
                return "";
            }
            var text = string.Join('\n', _guestOut) + "\n";
            _guestOut.Clear();
            return text;
        }
    }

    private LoopbackSocket? HostSocket
    {
        get
        {
            lock (_gate)
            {
                return _host;
            }
        }
    }

    private void Deliver(ConnectionId to, ServerMessage message)
    {
        var json = Encoding.UTF8.GetString(Codec.Encode(message));
        if (to.Value == GuestId.Value)
        {
            lock (_gate)
            {
                if (_guestOpen)
                {
                    _guestOut.Add(json);
                }
            }
            return;
        }
        HostSocket?.Enqueue(Codec.Encode(message));
    }

    private void DeliverBacklog(ConnectionId to, IReadOnlyList<ServerMessage> messages)
    {
        foreach (var message in messages)
        {
            Deliver(to, message);
        }
    }

    private void Close(ConnectionId id)
    {
        if (id.Value == GuestId.Value)
        {
            lock (_gate)
            {
                _guestOut.Add("close");
                _guestOpen = false;
            }
            return;
        }
        HostSocket?.CloseFromServer(WebSocketCloseStatus.PolicyViolation, "seat token");
    }

    internal void ForgetHost(bool disconnect)
    {
        lock (_gate)
        {
            _host = null;
        }
        if (disconnect)
        {
            Lobby.Disconnect(HostId);
        }
    }

    // The host client's half of the loopback. Same contract as InPageServer's socket.
    private sealed class LoopbackSocket(PeerPageServer server, ConnectionId id) : WebSocket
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
            server.ForgetHost(disconnect: true);
            if (!_wasClosedByServer)
            {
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
            server.ForgetHost(disconnect: true);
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
