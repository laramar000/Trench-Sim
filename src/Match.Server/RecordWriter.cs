using System.Threading.Channels;
using Match.Protocol;

namespace Match.Server;

// Where a match reports that it started and that it closed. The Lobby calls it under its lock, so these must only
// enqueue: file work happens elsewhere. (The journal is the exception; see StartJournal.)
public interface IMatchRecorder
{
    void MatchStarted(OpenMatch match);

    void MatchClosed(MatchRecordBody record);

    // Starts the journal that lets a restarted server go on with this match, or null when nothing is kept. Unlike the
    // calls above it writes at once: a step must be on disk before the players see it.
    internal MatchJournal? StartJournal(JournalHeader header, JournalEntry first) => null;
}

public sealed class NullRecorder : IMatchRecorder
{
    public static readonly NullRecorder Instance = new();

    public void MatchStarted(OpenMatch match)
    {
    }

    public void MatchClosed(MatchRecordBody record)
    {
    }
}

// Writes markers and records one at a time, in the order they were reported, on its own task. A marker is therefore
// always durable before its match's record is written. A record the disk refuses is tried again after each of the
// retry delays before it is given up.
public sealed class RecordWriter : IMatchRecorder, IAsyncDisposable
{
    private readonly RecordStore _store;
    private readonly Action<string> _log;
    private readonly IReadOnlyList<TimeSpan> _retryDelays;
    private readonly Channel<Func<Task>> _work = Channel.CreateUnbounded<Func<Task>>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly Task _running;
    private readonly List<(string MatchId, RecordKind Kind, RecordWriteOutcome Outcome)> _results = [];

    public RecordWriter(RecordStore store, Action<string>? log = null, IReadOnlyList<TimeSpan>? retryDelays = null)
    {
        _store = store;
        _log = log ?? (_ => { });
        _retryDelays = retryDelays ?? DefaultRetryDelays;
        _running = Task.Run(RunAsync);
    }

    // Short: the other markers and records wait behind a record being tried again.
    public static IReadOnlyList<TimeSpan> DefaultRetryDelays { get; } =
        [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(2)];

    public RecordStore Store => _store;

    // What happened to each record so far, for tests and diagnostics.
    public IReadOnlyList<(string MatchId, RecordKind Kind, RecordWriteOutcome Outcome)> Results
    {
        get
        {
            lock (_results)
            {
                return [.. _results];
            }
        }
    }

    public void MatchStarted(OpenMatch match) => _work.Writer.TryWrite(() =>
    {
        try
        {
            _store.WriteMarker(match);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Without a marker a crash would leave no trace of the match; say so. The record is still attempted.
            _log($"marker {match.MatchId}: NOT written ({e.GetType().Name})");
        }
        return Task.CompletedTask;
    });

    public void MatchClosed(MatchRecordBody record) => _work.Writer.TryWrite(async () =>
    {
        var outcome = await WriteAsync(record);
        lock (_results)
        {
            _results.Add((record.MatchId, record.Result.Kind, outcome));
        }
    });

    MatchJournal? IMatchRecorder.StartJournal(JournalHeader header, JournalEntry first) => _store.StartJournal(header, first);

    private async Task<RecordWriteOutcome> WriteAsync(MatchRecordBody record)
    {
        var signed = _store.Sign(record);
        foreach (var delay in _retryDelays)
        {
            if (_store.TryWriteRecord(record, signed, delay) is { } outcome)
            {
                return outcome;
            }
            await Task.Delay(delay);
        }
        return _store.TryWriteRecord(record, signed, retryIn: null)!.Value;
    }

    // Waits until everything reported so far has been written, or the time runs out. Returns true if it all was.
    public async Task<bool> DrainAsync(TimeSpan timeout)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_work.Writer.TryWrite(() =>
            {
                done.TrySetResult();
                return Task.CompletedTask;
            }))
        {
            return _running.IsCompleted;
        }
        return await Task.WhenAny(done.Task, Task.Delay(timeout)) == done.Task;
    }

    // Stops taking work and waits (up to the timeout) for what is queued.
    public async Task<bool> CompleteAsync(TimeSpan timeout)
    {
        _work.Writer.TryComplete();
        return await Task.WhenAny(_running, Task.Delay(timeout)) == _running;
    }

    public async ValueTask DisposeAsync() => await CompleteAsync(TimeSpan.FromSeconds(30));

    private async Task RunAsync()
    {
        await foreach (var item in _work.Reader.ReadAllAsync())
        {
            try
            {
                await item();
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // Never lose the writer to one bad record: the marker stays and recovery settles it.
                _log($"record writer: {e.GetType().Name}");
            }
        }
    }
}
