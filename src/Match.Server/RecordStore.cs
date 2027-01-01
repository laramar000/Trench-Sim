using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Match.Protocol;

namespace Match.Server;

// A match that has started and has no durable record yet. Written when the second player joins, removed once the
// match's record is durable and verified. One left behind at start-up means the record was lost.
public sealed record OpenMatch(
    string MatchId,
    string Code,
    DateTimeOffset CreatedAt,
    string Scenario,
    string ContentFingerprint,
    RecordEngine Engine);

// Why the server could not start with its data folder. It never works around these.
public sealed class ServerDataException(string message, Exception? inner = null) : Exception(message, inner);

// The server's signing key, in <data>/keys. It is created only on the first start (no keys folder yet) or when asked
// for explicitly; a missing or damaged key otherwise stops the server, so it never quietly takes on a new identity.
//
// Permissions (where Unix file modes exist; guaranteed and tested on Linux, best effort on macOS, not checked on
// Windows): keys/ and keys/signing.key must grant no group or other permission (0700 and 0600 as created, or
// stricter), and neither may be a symbolic link. Anything else stops the server; it never repairs the modes, and the
// message names the path and mode only, never the key.
public sealed class SigningKey : IDisposable
{
    private const UnixFileMode GroupOrOther = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
        | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

    private SigningKey(ECDsa key)
    {
        Key = key;
        KeyId = RecordKeys.KeyIdOf(key);
        PublicPem = key.ExportSubjectPublicKeyInfoPem();
    }

    public ECDsa Key { get; }
    public string KeyId { get; }
    public string PublicPem { get; }
    public bool Created { get; private init; }

    public TrustedKey Trusted => new(KeyId, Key);

    public static SigningKey Load(string dataDirectory, bool createNew = false, IWriteFaults? faults = null)
    {
        var keys = Path.Combine(dataDirectory, "keys");
        var privatePath = Path.Combine(keys, "signing.key");
        var publicPath = Path.Combine(keys, "signing.pub");
        RefuseLink(keys);
        var firstStart = !Directory.Exists(keys);
        if (!firstStart)
        {
            if (!OperatingSystem.IsWindows())
            {
                RefuseShared(keys, File.GetUnixFileMode(keys));
            }
            RefuseLink(privatePath);
        }
        if (firstStart || (createNew && !File.Exists(privatePath)))
        {
            if (!firstStart && File.Exists(publicPath))
            {
                throw new ServerDataException($"{publicPath} still exists. Move it to keys/retired/ before creating a new signing key.");
            }
            CreateDirectory(keys);
            var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            DurableFile.Write(privatePath, System.Text.Encoding.ASCII.GetBytes(key.ExportPkcs8PrivateKeyPem()), faults);
            DurableFile.Write(publicPath, System.Text.Encoding.ASCII.GetBytes(key.ExportSubjectPublicKeyInfoPem()), faults,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
            return new SigningKey(key) { Created = true };
        }
        if (createNew)
        {
            throw new ServerDataException($"{privatePath} exists. A new signing key is created only after the old one is retired.");
        }
        if (!File.Exists(privatePath))
        {
            throw new ServerDataException($"The signing key {privatePath} is missing. Restore it, or retire the old key and start with --new-signing-key.");
        }

        string pem;
        try
        {
            using var handle = File.OpenHandle(privatePath, FileMode.Open, FileAccess.Read);
            if (!OperatingSystem.IsWindows())
            {
                // Checked on the open file, so the mode is the mode of what is read.
                RefuseShared(privatePath, File.GetUnixFileMode(handle));
            }
            using var stream = new FileStream(handle, FileAccess.Read);
            using var reader = new StreamReader(stream, System.Text.Encoding.ASCII);
            pem = reader.ReadToEnd();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ServerDataException($"The signing key {privatePath} cannot be read ({e.GetType().Name}).");
        }

        var loaded = ECDsa.Create();
        try
        {
            loaded.ImportFromPem(pem);
            _ = loaded.ExportParameters(includePrivateParameters: true);
        }
        catch (Exception e) when (e is ArgumentException or CryptographicException or IOException or UnauthorizedAccessException)
        {
            loaded.Dispose();
            // The parser's message is not passed on: it is about the key's contents.
            throw new ServerDataException($"The signing key {privatePath} is not a readable PKCS#8 PEM key ({e.GetType().Name}).");
        }
        if (!RecordKeys.IsP256(loaded))
        {
            loaded.Dispose();
            throw new ServerDataException($"The signing key {privatePath} is not a P-256 key.");
        }
        var signing = new SigningKey(loaded);
        var published = File.Exists(publicPath) ? RecordKeys.FromPem(File.ReadAllText(publicPath)) : null;
        if (published?.KeyId != signing.KeyId)
        {
            loaded.Dispose();
            throw new ServerDataException($"{publicPath} is missing or does not match the signing key.");
        }
        return signing;
    }

    // A link could point the server at a key, or a folder, that someone else controls.
    private static void RefuseLink(string path)
    {
        if (new FileInfo(path).LinkTarget is not null)
        {
            throw new ServerDataException($"{path} is a symbolic link. The signing key and its folder must be real files; replace the link with the file it points to.");
        }
    }

    private static void RefuseShared(string path, UnixFileMode mode)
    {
        if ((mode & GroupOrOther) != 0)
        {
            throw new ServerDataException(
                $"{path} has mode {Convert.ToString((int)mode, 8).PadLeft(4, '0')}, which lets other users reach the signing key. " +
                $"It must grant no group or other permission (chmod {(Directory.Exists(path) ? "700" : "600")}). The server does not change it for you.");
        }
    }

    internal static void CreateDirectory(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    public void Dispose() => Key.Dispose();
}

public enum RecordWriteOutcome
{
    // Durable, read back and verified as the kind that was written. Only now is the record reported as written.
    Written,

    // Not written, or not verified on read-back. The journal and the open-match marker stay: the next start writes the
    // record from the journal, or without one records the match as Unrecorded.
    Failed,
}

// What start-up recovery did.
public sealed record RecoveryReport(int TempFilesRemoved, int MarkersCleared, IReadOnlyList<string> Unrecorded, IReadOnlyList<string> BadRecords, int BadMarkers)
{
    // Matches still in play when the server stopped, for the Lobby to restore.
    internal IReadOnlyList<SavedMatch> Restorable { get; init; } = [];
    public IReadOnlyList<string> Restored => [.. Restorable.Select(m => m.Header.MatchId)];

    // Matches that had closed but whose record was not written yet: written now, from the journal.
    public IReadOnlyList<string> Completed { get; init; } = [];

    // Journals that could not be used (damaged, or made under other rules), set aside as .bad.
    public IReadOnlyList<string> BadJournals { get; init; } = [];
}

// Match records, open-match markers and the journals of matches in play, in <data>/matches. Not thread-safe: the
// RecordWriter calls it from one task. The journal calls are the exception: they touch only their own match's file.
public sealed class RecordStore
{
    private readonly SigningKey _key;
    private readonly IWriteFaults? _faults;
    private readonly Action<string> _log;
    private readonly TimeProvider _time;

    public RecordStore(string dataDirectory, SigningKey key, IWriteFaults? faults = null, Action<string>? log = null, TimeProvider? time = null)
    {
        _key = key;
        _faults = faults;
        _log = log ?? (_ => { });
        _time = time ?? TimeProvider.System;
        MatchesDirectory = Path.Combine(dataDirectory, "matches");
        OpenDirectory = Path.Combine(MatchesDirectory, "open");
        LiveDirectory = Path.Combine(MatchesDirectory, "live");
        SigningKey.CreateDirectory(MatchesDirectory);
        SigningKey.CreateDirectory(OpenDirectory);
        SigningKey.CreateDirectory(LiveDirectory);
    }

    public string MatchesDirectory { get; }
    public string OpenDirectory { get; }
    public string LiveDirectory { get; }

    public static string Build { get; } = ReadBuild();

    public string RecordPath(string matchId) => Path.Combine(MatchesDirectory, MatchIds.Check(matchId, nameof(matchId)) + ".json");

    public string MarkerPath(string matchId) => Path.Combine(OpenDirectory, MatchIds.Check(matchId, nameof(matchId)) + ".json");

    public string JournalPath(string matchId) => Path.Combine(LiveDirectory, MatchIds.Check(matchId, nameof(matchId)) + ".jsonl");

    internal MatchJournal? StartJournal(JournalHeader header, JournalEntry first) =>
        MatchJournal.Create(JournalPath(header.MatchId), header, first, _faults, _log);

    internal MatchJournal? ReopenJournal(SavedMatch saved) => MatchJournal.Reopen(saved, _faults, _log);

    public void WriteMarker(OpenMatch match)
    {
        DurableFile.Write(MarkerPath(match.MatchId), JsonSerializer.SerializeToUtf8Bytes(match, RecordFormat.Options), _faults);
    }

    // Signs and writes a record, reads it back and verifies it with the server's own key, and only then removes the
    // journal and the marker. Fails closed: any problem leaves them for recovery and reports Failed. One attempt; the
    // RecordWriter makes more while the server runs.
    public RecordWriteOutcome WriteRecord(MatchRecordBody body) => TryWriteRecord(body, Sign(body), retryIn: null)!.Value;

    internal byte[] Sign(MatchRecordBody body) => RecordFormat.Sign(body, _key.Key);

    // One attempt at writing a signed record. With retryIn, null when the disk refused the write, which another attempt
    // may get past; every other outcome is final. All attempts at one record pass the same signed bytes.
    internal RecordWriteOutcome? TryWriteRecord(MatchRecordBody body, byte[] signed, TimeSpan? retryIn)
    {
        var path = RecordPath(body.MatchId);
        try
        {
            if (File.Exists(path))
            {
                if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(signed))
                {
                    _log($"record {body.MatchId}: NOT written (another file has its name)");
                    return RecordWriteOutcome.Failed;
                }
                // An earlier attempt renamed it into place and then could not flush the folder. Keep those bytes
                // and flush the folder again, so a later failure cannot throw a matching record away.
                _faults?.Before(WriteStep.SyncDirectory, path);
                DurableFile.SyncDirectory(MatchesDirectory);
            }
            else
            {
                DurableFile.Write(path, signed, _faults);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (retryIn is { } wait)
            {
                _log($"record {body.MatchId}: not written yet ({e.GetType().Name}); trying again in {wait.TotalSeconds.ToString(CultureInfo.InvariantCulture)} s");
                return null;
            }
            _log($"record {body.MatchId}: NOT written ({e.GetType().Name}); it is left to the next start");
            return RecordWriteOutcome.Failed;
        }
        var expected = body.Result.Kind switch
        {
            RecordKind.Completed => VerdictKind.Completed,
            RecordKind.Aborted => VerdictKind.Aborted,
            _ => VerdictKind.Unrecorded,
        };
        if (!VerifiesAs(path, body.MatchId, expected, out var verdict))
        {
            _log($"record {body.MatchId}: written but did NOT verify on read-back ({verdict}); the marker stays");
            return RecordWriteOutcome.Failed;
        }
        try
        {
            foreach (var leftover in new[] { JournalPath(body.MatchId), MarkerPath(body.MatchId) })
            {
                if (File.Exists(leftover))
                {
                    DurableFile.DeleteDurably(leftover);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The record is durable and verified; a stale marker is cleared at the next start.
            _log($"record {body.MatchId}: written and verified; the journal or marker could not be removed ({e.GetType().Name})");
        }
        _log($"record {body.MatchId}: written and verified ({expected})");
        return RecordWriteOutcome.Written;
    }

    // Start-up: removes leftover temporary files, then settles every journal and every open-match marker. A journal whose
    // match was still in play is kept for the Lobby; one whose match had closed gives the record that was still to be
    // written; one that cannot be used is set aside as .bad. Then a marker whose record exists and verifies is cleared, one
    // whose match is restored stays; otherwise the record (if any) is set aside as .bad and a signed Unrecorded stub takes its place.
    public RecoveryReport Recover()
    {
        var temps = 0;
        foreach (var dir in new[] { MatchesDirectory, OpenDirectory, LiveDirectory })
        {
            foreach (var file in Directory.EnumerateFiles(dir).Where(DurableFile.IsTemp).ToList())
            {
                File.Delete(file);
                temps++;
            }
        }

        var cleared = 0;
        var badMarkers = 0;
        var unrecorded = new List<string>();
        var badRecords = new List<string>();
        var restorable = new Dictionary<string, SavedMatch>(StringComparer.Ordinal);
        var completed = new List<string>();
        var badJournals = new List<string>();
        foreach (var journalPath in Directory.EnumerateFiles(LiveDirectory, "*.jsonl").Order(StringComparer.Ordinal).ToList())
        {
            var saved = SettleJournal(journalPath, badRecords, completed, badJournals);
            if (saved is not null && restorable.Values.Any(m => m.Header.Code == saved.Header.Code))
            {
                SetAsideJournal(journalPath, "its match code is taken by another match", badJournals);
            }
            else if (saved is not null)
            {
                restorable.Add(saved.Header.MatchId, saved);
                _log($"recovery: match {saved.Header.MatchId} was in play; its players can rejoin");
            }
        }

        foreach (var markerPath in Directory.EnumerateFiles(OpenDirectory, "*.json").Order(StringComparer.Ordinal).ToList())
        {
            OpenMatch? marker;
            try
            {
                marker = JsonSerializer.Deserialize<OpenMatch>(File.ReadAllBytes(markerPath), RecordFormat.Options);
                if (marker is null || Path.GetFileNameWithoutExtension(markerPath) != marker.MatchId)
                {
                    throw new JsonException("The marker does not name its own match.");
                }
                MatchIds.Check(marker.MatchId, nameof(marker.MatchId));
            }
            catch (Exception e) when (e is JsonException or ArgumentException or NotSupportedException)
            {
                File.Move(markerPath, markerPath + ".bad", overwrite: true);
                _log($"recovery: unreadable marker {Path.GetFileName(markerPath)} set aside");
                badMarkers++;
                continue;
            }

            if (restorable.ContainsKey(marker.MatchId))
            {
                continue;
            }
            if (HasRecord(marker.MatchId, badRecords))
            {
                DurableFile.DeleteDurably(markerPath);
                cleared++;
                continue;
            }

            var stub = new MatchRecordBody(marker.MatchId, marker.Code, marker.CreatedAt, _time.GetUtcNow(), marker.Engine,
                marker.Scenario, marker.ContentFingerprint, [], new RecordResult(RecordKind.Unrecorded, 0, null, null, "RecordLost", null));
            if (WriteRecord(stub) != RecordWriteOutcome.Written)
            {
                throw new ServerDataException($"Could not record the lost match {marker.MatchId} as Unrecorded.");
            }
            unrecorded.Add(marker.MatchId);
            _log($"recovery: match {marker.MatchId} started but has no record; recorded as Unrecorded");
        }
        return new RecoveryReport(temps, cleared, unrecorded, badRecords, badMarkers)
        {
            Restorable = [.. restorable.Values],
            Completed = completed,
            BadJournals = badJournals,
        };
    }

    // One journal left from the last run; the match to restore, or null when there is nothing to go on with.
    private SavedMatch? SettleJournal(string journalPath, List<string> badRecords, List<string> completed, List<string> badJournals)
    {
        var saved = MatchJournal.Read(journalPath, out var problem);
        // A record already there settles the match, whatever the journal says.
        if (saved is not null && HasRecord(saved.Header.MatchId, badRecords))
        {
            DurableFile.DeleteDurably(journalPath);
            return null;
        }
        if (saved is null)
        {
            SetAsideJournal(journalPath, problem, badJournals);
            return null;
        }
        var header = saved.Header;
        if (saved.Closed is not { } closed)
        {
            if (!File.Exists(MarkerPath(header.MatchId)))
            {
                // It stopped before the marker was written; without one, losing the journal later would leave no trace.
                WriteMarker(new OpenMatch(header.MatchId, header.Code, header.CreatedAt, header.Scenario, header.ContentFingerprint, header.Engine));
            }
            return saved;
        }
        var setup = ((Rules.Core.Events.MatchCreated)saved.Log[0].Event).Setup;
        var body = MatchHost.BodyOf(header.MatchId, header.Code, header.CreatedAt, closed.At, header.Engine, header.Scenario, header.Map, setup, saved.Log, closed.Result);
        if (WriteRecord(body) == RecordWriteOutcome.Written)
        {
            completed.Add(header.MatchId);
            _log($"recovery: match {header.MatchId} had closed; its record is written now");
        }
        else
        {
            SetAsideJournal(journalPath, "its record could not be written", badJournals);
        }
        return null;
    }

    private void SetAsideJournal(string path, string problem, List<string> badJournals)
    {
        File.Move(path, path + ".bad", overwrite: true);
        DurableFile.SyncDirectory(LiveDirectory);
        badJournals.Add(Path.GetFileNameWithoutExtension(path));
        _log($"recovery: journal {Path.GetFileNameWithoutExtension(path)} cannot be used: {problem}; set aside as .bad");
    }

    // True when the match has a record of this server's that verifies. One that does not verify is set aside as .bad.
    private bool HasRecord(string matchId, List<string> badRecords)
    {
        var recordPath = RecordPath(matchId);
        if (!File.Exists(recordPath))
        {
            return false;
        }
        if (VerifiesAs(recordPath, matchId, null, out _))
        {
            return true;
        }
        File.Move(recordPath, recordPath + ".bad", overwrite: true);
        DurableFile.SyncDirectory(MatchesDirectory);
        badRecords.Add(matchId);
        _log($"recovery: record {matchId} did not verify; set aside as .bad");
        return false;
    }

    // True when the file verifies with this server's key, for this match, as the expected kind (or as any kind of
    // genuine record when expected is null).
    private bool VerifiesAs(string path, string matchId, VerdictKind? expected, out VerdictKind verdict)
    {
        RecordVerdict result;
        try
        {
            result = RecordVerifier.VerifyFile(path, [_key.Trusted]);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            verdict = VerdictKind.Invalid;
            return false;
        }
        verdict = result.Kind;
        // A record made under an older rules version (a match left open before an update, or its Unrecorded stub)
        // cannot be replayed here, but its signature with this server's key was checked before the version, so it is
        // this server's own record: recovery takes it rather than refusing to start (rules 1.1, 2026-12-08).
        if (result is { Kind: VerdictKind.Unverifiable, Reason: VerdictReason.UnsupportedRules, Body: { } older })
        {
            var kind = older.Result.Kind switch
            {
                RecordKind.Completed => VerdictKind.Completed,
                RecordKind.Aborted => VerdictKind.Aborted,
                _ => VerdictKind.Unrecorded,
            };
            return older.MatchId == matchId && (expected is null || expected == kind);
        }
        var genuine = result.Kind is VerdictKind.Completed or VerdictKind.Aborted or VerdictKind.Unrecorded;
        return genuine && result.Body?.MatchId == matchId && (expected is null || expected == result.Kind);
    }

    private static string ReadBuild()
    {
        var version = typeof(RecordStore).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        var build = plus >= 0 ? version[(plus + 1)..] : "unknown";
        return build.Length is >= 1 and <= ProtocolLimits.MaxIdLength && build.All(c => c is > ' ' and <= '~') ? build : "unknown";
    }
}
