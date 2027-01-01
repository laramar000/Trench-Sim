using Match.Protocol;
using Match.Server;
using Rules.Core.State;

namespace Server.Tests;

// The cap on the time one match spends paused, all disconnects added up, through the Lobby with a hand-moved clock.
public class PauseBudgetTests
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Budget = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);

    private static TimeSpan Minutes(int n) => TimeSpan.FromMinutes(n);

    private sealed class Game
    {
        private readonly Dictionary<Seat, string> _tokens;
        private readonly Dictionary<Seat, TestClient> _seated;

        public Game(TimeSpan? window = null)
        {
            Harness = new Harness(1, rejoinWindow: window ?? Window, time: Time, recorder: Recorder, pauseBudget: Budget);
            var (one, two) = Harness.Pair();
            Code = one.Welcome!.Code;
            _seated = new() { [Seat.One] = one, [Seat.Two] = two };
            _tokens = new() { [Seat.One] = one.Token!, [Seat.Two] = two.Token! };
        }

        public ManualTime Time { get; } = new();
        public CapturingRecorder Recorder { get; } = new();
        public Harness Harness { get; }
        public string Code { get; }
        public DateTimeOffset Now => Time.GetUtcNow();
        public MatchStatus? Status => Harness.Lobby.StatusOf(Code);
        public DateTimeOffset? Deadline(Seat seat) => Harness.Lobby.DeadlineOf(Code, seat);
        public TestClient this[Seat seat] => _seated[seat];

        public void Drop(Seat seat)
        {
            Harness.Lobby.Disconnect(_seated[seat].Id);
            PumpAll();
        }

        public void Rejoin(Seat seat)
        {
            var client = Harness.Connect();
            client.Rejoin(Code, _tokens[seat]);
            _seated[seat] = client;
            _tokens[seat] = client.Token ?? _tokens[seat];
        }

        public void Wait(TimeSpan by)
        {
            Time.Advance(by);
            Harness.Lobby.Tick();
            PumpAll();
        }

        public void AwayFor(Seat seat, TimeSpan time)
        {
            Drop(seat);
            Wait(time);
            Rejoin(seat);
        }

        private void PumpAll() => Harness.Clients.Values.ToList().ForEach(c => c.Pump());
    }

    private static void AssertExpired(Game game, Seat left, Seat told)
    {
        Assert.Equal(MatchStatus.Aborted, game.Status);
        Assert.Equal((AbortReason.RejoinExpired, (Seat?)left), (game[told].Aborted!.Reason, game[told].Aborted!.Seat));
        var record = Assert.Single(game.Recorder.Closed);
        Assert.Equal((RecordKind.Aborted, nameof(AbortReason.RejoinExpired), (Seat?)left), (record.Result.Kind, record.Result.Reason, record.Result.Seat));
    }

    [Fact]
    public void TheHostedServersCapIsFifteenMinutes()
    {
        Assert.Equal(Budget, Lobby.DefaultPauseBudget);
        Assert.Equal(Budget, new MatchServerOptions().PauseBudget);
    }

    [Fact]
    public void OneDisconnectStillPausesForItsWholeWindow()
    {
        var game = new Game();
        game.Drop(Seat.Two);
        Assert.Equal(MatchStatus.Paused, game.Status);
        Assert.Equal(game.Now + Window, Assert.IsType<MatchPaused>(game[Seat.One].Pauses[^1]).RejoinBy);
        game.Wait(Window - Tick);
        Assert.Equal(MatchStatus.Paused, game.Status);
        game.Wait(Tick);
        AssertExpired(game, left: Seat.Two, told: Seat.One);
    }

    [Fact]
    public void RepeatedDisconnectsShortenTheWindowAndThenAbortTheMatch()
    {
        var game = new Game();
        for (var i = 0; i < 3; i++)
        {
            game.AwayFor(Seat.Two, Minutes(4));
            Assert.Equal(MatchStatus.Playing, game.Status);
        }

        // Twelve minutes are spent, whichever seat leaves next.
        game.Drop(Seat.One);
        Assert.Equal(game.Now + Minutes(3), game.Deadline(Seat.One));
        Assert.Equal(game.Now + Minutes(3), Assert.IsType<MatchPaused>(game[Seat.Two].Pauses[^1]).RejoinBy);
        game.Wait(Minutes(3) - Tick);
        Assert.Equal(MatchStatus.Paused, game.Status);
        game.Wait(Tick);
        AssertExpired(game, left: Seat.One, told: Seat.Two);
    }

    [Fact]
    public void RejoiningBeforeTheCapResumesAndTimeInPlayDoesNotCount()
    {
        var game = new Game();
        for (var i = 0; i < 3; i++)
        {
            game.AwayFor(Seat.Two, Minutes(4));
            game.Wait(Minutes(60));
        }
        game.AwayFor(Seat.Two, Minutes(3) - Tick);
        Assert.Equal(MatchStatus.Playing, game.Status);
        Assert.Null(game[Seat.Two].Aborted);
        Play.ToEnd(game[Seat.One], game[Seat.Two], 1);
        Assert.Equal(RecordKind.Completed, Assert.Single(game.Recorder.Closed).Result.Kind);
    }

    [Fact]
    public void WithTheCapUsedUpTheNextDisconnectAbortsAtOnce()
    {
        var game = new Game();
        for (var i = 0; i < 2; i++)
        {
            game.AwayFor(Seat.Two, Minutes(5) - Tick);
        }
        // Back at the last moment, before the server looked: the third window is used to the full.
        game.Drop(Seat.Two);
        game.Time.Advance(Minutes(5) + Tick + Tick);
        game.Rejoin(Seat.Two);
        Assert.Equal(MatchStatus.Playing, game.Status);

        var pauses = game[Seat.One].Pauses.Count;
        game.Drop(Seat.Two);
        Assert.Equal(pauses, game[Seat.One].Pauses.Count);
        AssertExpired(game, left: Seat.Two, told: Seat.One);
    }

    [Fact]
    public void BothSeatsAwayAtOnceCountOnce()
    {
        var game = new Game();
        for (var i = 0; i < 3; i++)
        {
            game.Drop(Seat.Two);
            game.Drop(Seat.One);
            game.Wait(Minutes(4));
            game.Rejoin(Seat.One);
            game.Rejoin(Seat.Two);
        }
        game.Drop(Seat.Two);
        Assert.Equal(game.Now + Minutes(3), game.Deadline(Seat.Two));
    }

    [Theory]
    [InlineData(false, Seat.Two)]
    [InlineData(true, Seat.One)]
    public void DeadlinesCutByTheCapAreEqualAndTheSeatThatLeftFirstIsNamed(bool twoComesBackAndLeavesAgain, Seat named)
    {
        var game = new Game();
        for (var i = 0; i < 3; i++)
        {
            game.AwayFor(Seat.One, Minutes(4));
        }

        game.Drop(Seat.Two);
        var end = game.Now + Minutes(3);
        game.Wait(Minutes(1));
        game.Drop(Seat.One);
        if (twoComesBackAndLeavesAgain)
        {
            game.Wait(Minutes(1));
            game.Rejoin(Seat.Two);
            game.Drop(Seat.Two);
        }
        Assert.Equal(end, game.Deadline(Seat.One));
        Assert.Equal(end, game.Deadline(Seat.Two));

        game.Wait(end - game.Now);
        Assert.Equal(MatchStatus.Aborted, game.Status);
        Assert.Equal(named, Assert.Single(game.Recorder.Closed).Result.Seat);
    }

    [Fact]
    public void AWindowLongerThanTheCapIsCutToIt()
    {
        var game = new Game(window: Minutes(30));
        game.Drop(Seat.Two);
        Assert.Equal(game.Now + Budget, game.Deadline(Seat.Two));
    }

    [Fact]
    public void AZeroRejoinWindowStillAbortsAtOnce()
    {
        var game = new Game(window: TimeSpan.Zero);
        game.Drop(Seat.Two);
        Assert.Equal(AbortReason.Disconnected, game[Seat.One].Aborted!.Reason);
    }

    [Fact]
    public void ALobbyWithNoPauseBudgetKeepsTheFullWindowAfterManyDisconnects()
    {
        var time = new ManualTime(DateTimeOffset.UnixEpoch);
        var harness = new Harness(1, rejoinWindow: Window, time: time, pauseBudget: null);
        var (one, two) = harness.Pair();
        var token = two.Token!;
        for (var i = 0; i < 4; i++)
        {
            harness.Lobby.Disconnect(two.Id);
            one.Pump();
            time.Advance(Minutes(4));
            harness.Lobby.Tick();
            two = harness.Connect();
            two.Rejoin(one.Welcome!.Code, token);
            token = two.Token ?? token;
            one.Pump();
            two.Pump();
        }
        harness.Lobby.Disconnect(two.Id);
        one.Pump();
        Assert.Equal(time.GetUtcNow() + Window, harness.Lobby.DeadlineOf(one.Welcome!.Code, Seat.Two));
        Assert.Equal(MatchStatus.Paused, harness.Lobby.StatusOf(one.Welcome.Code));
    }
}
