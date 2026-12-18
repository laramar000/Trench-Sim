using System.Text;
using System.Text.Json;
using Match.Protocol;

namespace Match.Server;

public enum LocalRecordItemKind
{
    // A match began and has no record yet (the in-page counterpart of the server's open-match marker).
    Started,

    // A match closed: Bytes is the whole unsigned local record (LocalRecord.Make).
    Closed,

    // A match closed and its record could not be made (Problem says why; Bytes is empty). The match itself is unharmed.
    Failed,
}

public sealed record LocalRecordItem(LocalRecordItemKind Kind, string MatchId, byte[] Bytes)
{
    // For a Failed item: why the record could not be made.
    public string? Problem { get; init; }
}

// The recorder for matches played in the page (docs/web.md): nothing is signed and nothing touches a file here. Each
// report is queued for the page to keep in browser storage: keep a Started marker until the same match's Closed
// record is stored, then drop the marker. The Lobby calls this under its lock, so it only queues.
public sealed class LocalRecorder : IMatchRecorder
{
    private readonly object _gate = new();
    private readonly List<Pending> _items = [];

    public void MatchStarted(OpenMatch match)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("matchId", match.MatchId);
            writer.WriteString("code", match.Code);
            writer.WriteString("createdAt", match.CreatedAt);
            writer.WriteString("scenario", match.Scenario);
            writer.WriteEndObject();
        }
        Add(new Pending(match.MatchId, null, stream.ToArray()));
    }

    // Only queues, as the contract says: the record is made when the page takes it, outside the Lobby's lock.
    public void MatchClosed(MatchRecordBody record) => Add(new Pending(record.MatchId, record, null));

    // What was reported since the last call, in order.
    public IReadOnlyList<LocalRecordItem> Take()
    {
        Pending[] pending;
        lock (_gate)
        {
            pending = [.. _items];
            _items.Clear();
        }
        var taken = new List<LocalRecordItem>(pending.Length);
        foreach (var item in pending)
        {
            if (item.Body is null)
            {
                taken.Add(new LocalRecordItem(LocalRecordItemKind.Started, item.MatchId, item.Marker!));
                continue;
            }
            try
            {
                taken.Add(new LocalRecordItem(LocalRecordItemKind.Closed, item.MatchId, LocalRecord.Make(item.Body)));
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                taken.Add(new LocalRecordItem(LocalRecordItemKind.Failed, item.MatchId, [])
                {
                    Problem = $"{e.GetType().Name}: {e.Message}",
                });
            }
        }
        return taken;
    }

    private void Add(Pending item)
    {
        lock (_gate)
        {
            _items.Add(item);
        }
    }

    private sealed record Pending(string MatchId, MatchRecordBody? Body, byte[]? Marker);
}
