using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Match.Protocol;
using Rules.Core;
using Rules.Core.Events;
using Rules.Core.State;

namespace Match.Server;

// The journal of a match in play, <data>/matches/live/<id>.jsonl: everything a restarted server needs to let both
// players rejoin it. It is the server's private working file, not a record: it is unsigned, it is never handed to
// anybody, and it is deleted once the match's signed record is durable. Records are still never put back into play.
//
// One line per step, each "<first 16 hex digits of the JSON's SHA-256> <JSON>\n". The first line is the header; every
// later line is one JournalEntry. A line is written and flushed to disk before anything it holds is sent to a player, so a
// line that a crash cut short was never shown to anyone and is dropped; damage anywhere else makes the whole journal
// unusable. Seat tokens appear only as their SHA-256, as in memory.
internal sealed record JournalHeader(
    string Format,
    int Version,
    string MatchId,
    string Code,
    DateTimeOffset CreatedAt,
    string Scenario,
    string? Map,
    string? Warbands,
    string ContentFingerprint,
    RecordEngine Engine)
{
    public const string CurrentFormat = "trench-sim.match-journal";
    public const int CurrentVersion = 1;
}

// A seat's token hashes (hex) after a change: the confirmed one, if any, and those issued since.
internal sealed record JournalSeat(Seat Seat, string? Current, IReadOnlyList<string> Issued);

// The answer to one command that used up its number, for resends after the restart.
internal sealed record JournalAnswer(Seat Seat, string CommandId, string Fingerprint, ServerMessage Answer);

// The match closed with this result; only its signed record was still to be written.
internal sealed record JournalClosed(RecordResult Result, DateTimeOffset At);

// One step, all or nothing: a command's events with its answer (and the result, when they end the match), a refusal by
// the rules, a change of seat tokens, or an abort.
internal sealed record JournalEntry
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RecordedEvent>? Events { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JournalAnswer? Answer { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<JournalSeat>? Seats { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JournalClosed? Closed { get; init; }
}

// A journal read back and replayed: every event applied through the rules with a matching hash.
internal sealed record SavedMatch(
    string Path,
    long Length,
    JournalHeader Header,
    IReadOnlyList<EventPublished> Log,
    MatchState State,
    IReadOnlyDictionary<Seat, JournalSeat> Seats,
    IReadOnlyList<JournalAnswer> Answers,
    JournalClosed? Closed);

// The open journal of one match. The MatchHost appends to it under the Lobby's lock, unlike the record writer's work:
// the whole point is that the step is on disk before the players see it.
internal sealed class MatchJournal : IDisposable
{
    // Far more than a match needs (a record is at most 16 MiB). Refused commands are written too, so this is what stops a
    // client that sends them for ever from filling the disk: a journal that would grow past it is given up.
    public const long MaxBytes = 64L * 1024 * 1024;

    private const int ChecksumLength = 16;

    private readonly string _path;
    private readonly IWriteFaults? _faults;
    private readonly Action<string> _log;
    private FileStream? _stream;

    private MatchJournal(string path, FileStream stream, IWriteFaults? faults, Action<string> log)
    {
        _path = path;
        _stream = stream;
        _faults = faults;
        _log = log;
    }

    // Starts a match's journal with its first step. Null when it cannot be written: the match is then played without
    // one, and a restart loses it.
    public static MatchJournal? Create(string path, JournalHeader header, JournalEntry first, IWriteFaults? faults, Action<string> log)
    {
        try
        {
            var bytes = (byte[])[.. Line(header), .. Line(first)];
            // The browser's file system has no libc fsync; a player-hosted match keeps the same journal format
            // and the page copies it to IndexedDB after every command.
            if (OperatingSystem.IsBrowser())
            {
                File.WriteAllBytes(path, bytes);
            }
            else
            {
                DurableFile.Write(path, bytes, faults);
            }
            return new MatchJournal(path, OpenAtEnd(path, null), faults, log);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GiveUp(path, header.MatchId, e, log);
            return null;
        }
    }

    // Goes on with a journal read at start-up, first cutting off a line a crash left unfinished.
    public static MatchJournal? Reopen(SavedMatch saved, IWriteFaults? faults, Action<string> log)
    {
        try
        {
            return new MatchJournal(saved.Path, OpenAtEnd(saved.Path, saved.Length), faults, log);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GiveUp(saved.Path, saved.Header.MatchId, e, log);
            return null;
        }
    }

    // Writes one step and flushes it to disk. False when that failed: the journal is then deleted, because a journal
    // with a step missing would put the players back to before something they have seen.
    public bool Append(JournalEntry entry)
    {
        if (_stream is not { } stream)
        {
            return false;
        }
        try
        {
            var line = Line(entry);
            if (stream.Position + line.Length > MaxBytes)
            {
                throw new IOException("The journal is full.");
            }
            _faults?.Before(WriteStep.Write, _path);
            stream.Write(line);
            _faults?.Before(WriteStep.Flush, _path);
            stream.Flush(flushToDisk: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Dispose();
            GiveUp(_path, Path.GetFileNameWithoutExtension(_path), e, _log);
            return false;
        }
    }

    public void Dispose()
    {
        try
        {
            _stream?.Dispose();
        }
        catch (IOException)
        {
            // Closing flushes what a failed write left behind; the journal is being given up then anyway.
        }
        _stream = null;
    }

    // Reads and replays a journal. Null, with the reason, when it cannot be used. Never throws for what is in the file.
    public static SavedMatch? Read(string path, out string problem)
    {
        problem = "";
        try
        {
            var info = new FileInfo(path);
            if (info.LinkTarget is not null || info.Length > MaxBytes)
            {
                problem = "not a journal this server wrote";
                return null;
            }
            return Replay(path, File.ReadAllBytes(path), ref problem);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // Only the type: an exception's text may quote the file.
            problem = $"damaged ({e.GetType().Name})";
            return null;
        }
    }

    private static SavedMatch? Replay(string path, byte[] bytes, ref string problem)
    {
        JournalHeader? header = null;
        var state = MatchState.None;
        var log = new List<EventPublished>();
        var seats = new Dictionary<Seat, JournalSeat>();
        var answers = new List<JournalAnswer>();
        JournalClosed? closed = null;
        var offset = 0;
        while (offset < bytes.Length)
        {
            var end = Array.IndexOf(bytes, (byte)'\n', offset);
            var json = end < 0 ? default : Checked(bytes.AsSpan(offset, end - offset));
            if (json.IsEmpty)
            {
                if (header is not null && (end < 0 || end == bytes.Length - 1))
                {
                    // The last line, cut short by a crash before anything in it was sent.
                    break;
                }
                problem = "damaged (a line does not match its checksum)";
                return null;
            }
            if (header is null)
            {
                header = JsonSerializer.Deserialize<JournalHeader>(json, RecordFormat.Options)!;
                if (header.Format != JournalHeader.CurrentFormat || header.Version != JournalHeader.CurrentVersion
                    || header.MatchId != Path.GetFileNameWithoutExtension(path))
                {
                    problem = "not a journal this server reads";
                    return null;
                }
                MatchIds.Check(header.MatchId, nameof(header.MatchId));
                // Never go on with a match under rules other than the ones it was started with.
                if (header.Engine.RulesVersion != RecordFormat.RulesVersion
                    || header.Engine.StateHashVersion != RecordFormat.StateHashVersion
                    || header.Engine.ReplayCompatibility != RecordFormat.ReplayCompatibility)
                {
                    problem = $"made under other rules ({header.Engine.RulesVersion}, replay version {header.Engine.ReplayCompatibility})";
                    return null;
                }
            }
            else
            {
                if (closed is not null)
                {
                    problem = "damaged (it goes on after the match closed)";
                    return null;
                }
                var entry = JsonSerializer.Deserialize<JournalEntry>(json, RecordFormat.Options)!;
                foreach (var e in entry.Events ?? [])
                {
                    state = Reducer.Apply(state, e.Event);
                    if (e.Seq != log.Count + 1 || StateHash.Compute(state) != e.Hash)
                    {
                        problem = $"damaged (event {log.Count + 1} does not replay)";
                        return null;
                    }
                    log.Add(new EventPublished(e.Seq, e.Event, e.Hash));
                }
                foreach (var seat in entry.Seats ?? [])
                {
                    seats[seat.Seat] = seat;
                }
                if (entry.Answer is { } answer)
                {
                    answers.Add(answer);
                }
                closed = entry.Closed;
            }
            offset = end + 1;
        }
        if (header is null || log.Count == 0 || log[0].Event is not MatchCreated created || seats.Count != 2
            || RecordFormat.ContentFingerprint(created.Setup) != header.ContentFingerprint
            || (closed is null && state.Phase == Phase.Ended))
        {
            problem = "damaged (incomplete)";
            return null;
        }
        return new SavedMatch(path, offset, header, log, state, seats, answers, closed);
    }

    private static FileStream OpenAtEnd(string path, long? length)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read | FileShare.Delete, bufferSize: 0);
        try
        {
            if (length is { } keep && stream.Length != keep)
            {
                stream.SetLength(keep);
                stream.Flush(flushToDisk: true);
            }
            stream.Seek(0, SeekOrigin.End);
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private static void GiveUp(string path, string matchId, Exception e, Action<string> log)
    {
        DurableFile.TryDelete(path);
        log($"journal {matchId}: NOT written ({e.GetType().Name}); the match goes on, but a restart will lose it");
    }

    private static byte[] Line<T>(T value)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(value, RecordFormat.Options);
        return [.. Checksum(json), (byte)' ', .. json, (byte)'\n'];
    }

    private static byte[] Checksum(ReadOnlySpan<byte> json) =>
        System.Text.Encoding.ASCII.GetBytes(Convert.ToHexStringLower(SHA256.HashData(json))[..ChecksumLength]);

    // The JSON of a line whose checksum holds, or empty.
    private static ReadOnlySpan<byte> Checked(ReadOnlySpan<byte> line)
    {
        if (line.Length <= ChecksumLength + 1 || line[ChecksumLength] != (byte)' ')
        {
            return default;
        }
        var json = line[(ChecksumLength + 1)..];
        return line[..ChecksumLength].SequenceEqual(Checksum(json)) ? json : default;
    }
}
