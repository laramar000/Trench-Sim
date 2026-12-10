using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U171: Scenario XII, Great War (1.0.2 p. 195): no Objectives, no Glorious Deeds, five Turns, no Morale Checks, and
// Victory Points for enemy models taken Out of Action by their Cost (ducats / 10 plus Glory / 3, each rounded up).
public class GreatWarTests
{
    [Theory]
    [InlineData(100, 6, 12)] // the book's example
    [InlineData(95, 0, 10)]
    [InlineData(101, 0, 11)]
    [InlineData(0, 1, 1)]
    [InlineData(0, 4, 2)]
    [InlineData(0, 0, 0)]
    public void AModelScoresItsCostDividedAndRoundedUp(int ducats, int glory, int points) =>
        Assert.Equal(points, GreatWar.PointsFor(Rifleman with { CostDucats = ducats, CostGlory = glory }));

    [Fact]
    public void TheScenarioIsBuiltWithItsCardAndNoDeeds()
    {
        var play = new BoardPlay(1, null, GreatWar.TurnLimit, null, GreatWar.ScenarioId);
        Assert.Contains(GreatWar.ScenarioId, CampaignTables.Built);
        Assert.Empty(Deeds.For(play.Setup));
        var card = ScenarioRules.Of(play.Setup);
        Assert.NotNull(card);
        Assert.Equal(GreatWar.ScenarioId, card.Id);
        Assert.Equal(5, GreatWar.TurnLimit);
    }

    [Fact]
    public void NoMoraleCheckIsTakenEvenWithTheWholeWarbandDown()
    {
        var play = new BoardPlay(2, null, GreatWar.TurnLimit, null, GreatWar.ScenarioId);
        var state = play.State;
        foreach (var model in state.Models.Where(m => m.Seat == Seat.One))
        {
            state = TurnRules.WithModel(state, model with { Status = ModelStatus.Down });
        }
        Assert.False(TurnRules.NeedsMoraleCheck(state, Seat.One));
        var claim = new BoardPlay(2);
        var other = claim.State;
        foreach (var model in other.Models.Where(m => m.Seat == Seat.One))
        {
            other = TurnRules.WithModel(other, model with { Status = ModelStatus.Down });
        }
        Assert.True(TurnRules.NeedsMoraleCheck(other, Seat.One));
    }
}

public class GreatWarSoakTests
{
    // Bot matches on the Great War map with every model priced: each match ends; no Morale Check, flight, Objective or
    // deed; and each warband's Victory Points are exactly what the enemy models it took Out of Action cost.
    [Fact]
    public void BotMatchesOnTheGreatWarMapEndAndScoreWhatWasTakenOut()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.GreatWarMap + ".json"));
        var failures = new List<string>();
        var scored = 0;
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                MatchSetup? setup = null;
                var result = Sim.Runner.Run(seed, warbands, setupOf: models =>
                    setup = GreatWar.Definition.Setup(map.ToScenario(), map.ArchetypeKind,
                        models.Select((m, i) => m with { Profile = m.Profile! with { CostDucats = 15 + 10 * i, CostGlory = i % 3 } })));
                if (!result.Terminal)
                {
                    failures.Add(result.Describe());
                }
                Assert.DoesNotContain(result.Log, e => e is MoraleCheckRolled or WarbandFled or ObjectivesScored or TrenchesScored or GloriousDeedCompleted);
                var state = MatchState.None;
                foreach (var e in result.Log)
                {
                    state = Reducer.Apply(state, e);
                }
                foreach (var seat in new[] { Seat.One, Seat.Two })
                {
                    var owed = state.Models.Where(m => m.Seat == seat.Opponent() && m.Status == ModelStatus.OutOfAction)
                        .Sum(m => GreatWar.PointsFor(setup!.ProfileOf(m.Id)));
                    Assert.Equal(owed, state.SeatFor(seat).VictoryPoints);
                    scored += owed;
                }
                Assert.True(result.Outcome!.Reason is OutcomeReason.VictoryPoints or OutcomeReason.AllEnemiesOutOfAction, result.Describe());
            }
        }
        Assert.Empty(failures);
        Assert.True(scored > 0);
    }
}
