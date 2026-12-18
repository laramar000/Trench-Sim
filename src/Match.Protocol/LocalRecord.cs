using System.Text;
using System.Text.Json;

namespace Match.Protocol;

// What replaying an unsigned local record found. There is deliberately no "verified" here: nobody signed it.
public enum LocalReplayKind
{
    // The log replays under this build's rules, every stored hash matches and the result is the log's own end, and the
    // match was decided by the rules.
    Completed,

    // The same, for a match that stopped before the rules ended it: no winner, no draw.
    Aborted,

    // The match started and its record was lost (a stub).
    Unrecorded,

    // The file is not a local record, or its log does not replay.
    Invalid,

    // A well-formed local record made under other rules than this build replays.
    Unverifiable,
}

public sealed record LocalReplay(LocalReplayKind Kind, string Detail, MatchRecordBody? Body = null);

// The record of a match played in the browser's own page (docs/web.md). The page has no server key: ECDSA is not
// available there and a key the player holds would prove nothing about the dice. So the file is a different format
// from a signed record, says in itself that it is unsigned, and is refused by RecordVerifier (which reads only
// trench-sim.match-record). Replaying it checks that the log is a legal match under the rules; it does not prove who
// made it or that the dice were fair. It is for the player's own history, not for sharing as evidence.
public static class LocalRecord
{
    public const string Format = "trench-sim.local-record";
    public const int RecordVersion = 1;

    // Written as it is (plain ASCII, nothing to escape): the browser build has no reflection-based JSON without options.
    private const string Notice = "Not signed. Replaying it shows the moves are legal; it does not show who made it or that the dice were fair.";

    public static byte[] Make(MatchRecordBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        using var output = new MemoryStream();
        output.Write(Encoding.UTF8.GetBytes(
            $"{{\"format\":\"{Format}\",\"recordVersion\":{RecordVersion},\"signed\":false,\"notice\":\"{Notice}\",\"body\":"));
        output.Write(RecordFormat.EncodeBody(body));
        output.Write("}\n"u8);
        return output.ToArray();
    }

    // Reads and replays a local record. Never throws for anything in the file.
    public static LocalReplay Replay(ReadOnlySpan<byte> file)
    {
        try
        {
            return ReplayCore(file);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return new LocalReplay(LocalReplayKind.Invalid, "The local record could not be read.");
        }
    }

    private static LocalReplay ReplayCore(ReadOnlySpan<byte> file)
    {
        if (file.Length > RecordFormat.MaxBytes || !System.Text.Unicode.Utf8.IsValid(file))
        {
            return new LocalReplay(LocalReplayKind.Invalid, $"A local record is UTF-8 text of at most {RecordFormat.MaxBytes} bytes.");
        }
        MatchRecordBody? body = null;
        string? format = null;
        int? version = null;
        bool? signed = null;
        try
        {
            using var document = JsonDocument.Parse(file.ToArray(), new JsonDocumentOptions { MaxDepth = RecordFormat.MaxDepth });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Unreadable();
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!seen.Add(property.Name))
                {
                    return Unreadable();
                }
                switch (property.Name)
                {
                    case "format" when property.Value.ValueKind == JsonValueKind.String:
                        format = property.Value.GetString();
                        break;
                    case "recordVersion" when property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out var v):
                        version = v;
                        break;
                    case "signed" when property.Value.ValueKind is JsonValueKind.False:
                        signed = false;
                        break;
                    case "notice" when property.Value.ValueKind == JsonValueKind.String:
                        break;
                    case "body" when property.Value.ValueKind == JsonValueKind.Object:
                        body = JsonSerializer.Deserialize<MatchRecordBody>(property.Value.GetRawText(), RecordFormat.Options);
                        break;
                    default:
                        return Unreadable();
                }
            }
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return Unreadable();
        }
        if (format != Format || version != RecordVersion || signed != false || body is null)
        {
            return Unreadable();
        }

        var verdict = RecordVerifier.ReplayBody(body);
        var kind = verdict.Kind switch
        {
            VerdictKind.Completed => LocalReplayKind.Completed,
            VerdictKind.Aborted => LocalReplayKind.Aborted,
            VerdictKind.Unrecorded => LocalReplayKind.Unrecorded,
            VerdictKind.Unverifiable => LocalReplayKind.Unverifiable,
            _ => LocalReplayKind.Invalid,
        };
        return new LocalReplay(kind, $"Unsigned local record. {verdict.Detail}", body);
    }

    private static LocalReplay Unreadable() =>
        new(LocalReplayKind.Invalid, $"This is not a {Format} file (an unsigned local record).");
}
