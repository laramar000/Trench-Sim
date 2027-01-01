using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using Match.Protocol;
using Rules.Core.State;
using Sim;

namespace Match.Server;

// One match hosted in a player's page (docs/web.md, "Player-hosted online play"): the ordinary Lobby, with the host's own
// client on an in-page socket. The guest's messages come from the page and are not trusted: anything a real guest would
// not send at that moment gets the guest dropped, and the match goes on waiting (or stays paused) for another connection.
public sealed class PeerPageServer
{
    // Longer than the hosted server's codes: the page also makes the key that hides the two pages' introduction from it.
    public const int CodeLength = 12;

    // How long a paused match waits. Nobody else needs the room, and each player can leave when they have waited enough.
    public static readonly TimeSpan RejoinWindow = TimeSpan.FromDays(7);

    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly InPageServer _server;
    private readonly PeerRecorder _recorder;
    private readonly DeferredDice _dice = new();
    private readonly List<string> _toGuest = [];
    private ConnectionId? _guest;

    public PeerPageServer(
        IReadOnlyDictionary<string, MatchSetup> scenarios,
        string folder,
        IReadOnlyDictionary<string, MapDefinition>? maps = null,
        RosterMatches? rosters = null,
        TimeProvider? time = null)
    {
        _recorder = new PeerRecorder(folder);
        _server = new InPageServer(outbox => new Lobby(scenarios, () => _dice, outbox, newCode: () => Code, maxMatches: 1,
            time: time, rejoinWindow: RejoinWindow, recorder: _recorder, maps: maps, rosters: rosters));
    }

    public string Code { get; private set; } = RandomNumberGenerator.GetString(CodeAlphabet, CodeLength);

    public Lobby Lobby => _server.Lobby;

    // True until a guest has taken the second seat. Only then are dice agreed.
    public bool IsWaiting => Lobby.StatusOf(Code) == MatchStatus.Waiting;

    public bool GuestIsSeated => _guest is { } guest && Lobby.IsSeated(guest);

    public WebSocket ConnectHost() => _server.Connect();

    // A new connection from a guest; the one before it is gone. A guest of a waiting match agrees its own dice.
    public void OpenGuest()
    {
        DropGuest();
        if (IsWaiting)
        {
            _dice.Clear();
        }
        ConnectionId? id = null;
        id = _guest = _server.Attach(json =>
        {
            if (_guest != id)
            {
                return;
            }
            if (json is null)
            {
                _toGuest.Add("close");
                return;
            }
            _toGuest.Add(Encoding.UTF8.GetString(json));
        });
    }

    // False when the guest was dropped for what it sent.
    public bool GuestReceive(string json)
    {
        if (_guest is not { } guest)
        {
            return false;
        }
        var message = json.Length <= ProtocolLimits.MaxClientMessageBytes ? Encoding.UTF8.GetBytes(json) : null;
        if (!_dice.Ready || message is null || message.Length > ProtocolLimits.MaxClientMessageBytes
            || Codec.ParseClient(message, out _) is not (JoinMatch or Rejoin or TokenSaved or SubmitCommand))
        {
            DropGuest();
            return false;
        }
        Lobby.Receive(guest, message);
        return true;
    }

    public void DropGuest()
    {
        if (_guest is { } guest)
        {
            _guest = null;
            _toGuest.Clear();
            _server.Detach(guest);
        }
    }

    // The seed both sides agreed. Taken once from each guest, and never once the match has begun.
    public bool UseDice(int seed)
    {
        if (_guest is null || !IsWaiting || _dice.Ready)
        {
            return false;
        }
        _dice.Use(seed);
        return true;
    }

    // What the Lobby has for the guest: a message a line, or "close" when the guest is to be cut off.
    public string DrainGuest()
    {
        var text = string.Join('\n', _toGuest);
        _toGuest.Clear();
        return text;
    }

    public void Tick() => _server.Tick();

    // The match as it stands, for the page to keep; null while there is nothing to keep (not begun, or over).
    public PeerSnapshot? Snapshot(string known)
    {
        if (_recorder.Length is not { } length)
        {
            return null;
        }
        var mark = $"{length}:{_dice.Rolls}";
        return new PeerSnapshot(mark, mark == known ? null : _recorder.Read(), _dice.Seed, _dice.Rolls);
    }

    // Goes on with a kept match, paused until both seats rejoin. The reason when it cannot, or null.
    public string? Restore(string matchId, byte[] journal, int seed, int rolls)
    {
        if (_recorder.Restore(matchId, journal, out var problem) is not { } saved)
        {
            return problem;
        }
        Code = saved.Header.Code;
        _dice.Use(seed, rolls);
        Lobby.Restore(saved, MatchJournal.Reopen(saved, faults: null, _ => { }));
        return null;
    }
}

// Journal is null when it is the one the page already has (the mark is the one it gave).
public sealed record PeerSnapshot(string Mark, byte[]? Journal, int Seed, int Rolls);
