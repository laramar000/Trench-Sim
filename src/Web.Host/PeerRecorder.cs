using Match.Protocol;
using Match.Server;

// Journals a player-hosted match under /peer/live so the page can copy it to IndexedDB after every command.
internal sealed class PeerRecorder : IMatchRecorder
{
    private readonly LocalRecorder _local = new();

    public string? JournalPath { get; private set; }

    public LocalRecorder Local => _local;

    public void MatchStarted(OpenMatch match) => _local.MatchStarted(match);

    public void MatchClosed(MatchRecordBody record)
    {
        _local.MatchClosed(record);
        if (JournalPath is { } path)
        {
            try { File.Delete(path); } catch (IOException) { }
            JournalPath = null;
        }
    }

    MatchJournal? IMatchRecorder.StartJournal(JournalHeader header, JournalEntry first)
    {
        Directory.CreateDirectory("/peer/live");
        JournalPath = "/peer/live/" + header.MatchId + ".jsonl";
        return MatchJournal.Create(JournalPath, header, first, faults: null, _ => { });
    }

    public string Snapshot()
    {
        if (JournalPath is not { } path || !File.Exists(path))
        {
            return "";
        }
        return Convert.ToBase64String(File.ReadAllBytes(path));
    }

    public SavedMatch? RestoreFile(string base64, out string problem)
    {
        problem = "";
        Directory.CreateDirectory("/peer/live");
        var bytes = Convert.FromBase64String(base64);
        // The header names the match; write under a temp name, read, then keep the real path.
        var temp = "/peer/live/restore.jsonl";
        File.WriteAllBytes(temp, bytes);
        var saved = MatchJournal.Read(temp, out problem);
        if (saved is null)
        {
            return null;
        }
        var path = "/peer/live/" + saved.Header.MatchId + ".jsonl";
        File.WriteAllBytes(path, bytes);
        JournalPath = path;
        try { File.Delete(temp); } catch (IOException) { }
        return saved with { Path = path, Length = bytes.Length };
    }

    public MatchJournal? Reopen(SavedMatch saved) => MatchJournal.Reopen(saved, faults: null, _ => { });
}
