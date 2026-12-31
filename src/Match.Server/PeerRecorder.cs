using Match.Protocol;

namespace Match.Server;

// Journals a player-hosted match in a folder of the page's own file system, for the page to keep a copy of. No record is made.
internal sealed class PeerRecorder(string folder) : IMatchRecorder
{
    private string? _path;

    // How much of the match is journalled: the journal only grows, so the same length is the same journal. Null before
    // the match starts and once it is over.
    public long? Length => _path is { } path && new FileInfo(path) is { Exists: true } file ? file.Length : null;

    public void MatchStarted(OpenMatch match)
    {
    }

    public void MatchClosed(MatchRecordBody record)
    {
        if (_path is { } path)
        {
            _path = null;
            DurableFile.TryDelete(path);
        }
    }

    MatchJournal? IMatchRecorder.StartJournal(JournalHeader header, JournalEntry first)
    {
        _path = PathOf(header.MatchId);
        return MatchJournal.Create(_path, header, first, faults: null, _ => { });
    }

    public byte[] Read() => File.ReadAllBytes(_path!);

    // Puts a kept copy back under the name the journal requires: its match's id.
    public SavedMatch? Restore(string matchId, byte[] journal, out string problem)
    {
        MatchIds.Check(matchId, nameof(matchId));
        var path = PathOf(matchId);
        File.WriteAllBytes(path, journal);
        var saved = MatchJournal.Read(path, out problem);
        _path = saved is null ? null : path;
        return saved;
    }

    private string PathOf(string matchId)
    {
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, matchId + ".jsonl");
    }
}
