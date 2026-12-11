using System.Collections.Immutable;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;

namespace Rules.Tests.Match;

// U177: Scenario III, Relic Hunt (1.0.2 pp. 158-159).
public class RelicHuntTests
{
    private static readonly ModelProfile Small = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true);
    private static readonly ModelProfile Large = new(L("6"), L("0.8"), L("18"), hasMeleeWeapon: true);

    // Seat One has `one` models (A1..), seat Two `two` (B1..), on an open 36" table with the usual zones.
    private static BoardPlay Play(int one, int two, ModelProfile? oneProfile = null, ModelProfile? twoProfile = null)
    {
        var zones = new[] { new DeploymentZone("west", F("0", "0", "6", "36")), new DeploymentZone("east", F("30", "0", "36", "36")) };
        var scenario = new Scenario(Field("36", [], zones), []);
        var models = Enumerable.Range(1, one).Select(i => new SetupModel(new ModelId($"A{i}"), Seat.One, oneProfile ?? Small))
            .Concat(Enumerable.Range(1, two).Select(i => new SetupModel(new ModelId($"B{i}"), Seat.Two, twoProfile ?? Small)));
        return new BoardPlay(RelicHunt.Definition.Setup(scenario, null, models));
    }

    // Zones: seat One takes the west.
    private static void ToDeployment(BoardPlay play)
    {
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West));
    }

    // Deploys every model that may be set up: seat One at x 2, seat Two at x 34, rows 3" apart. The last placement
    // passes `last` as its dice.
    private static void Deploy(BoardPlay play, params int[] last)
    {
        while (play.State.Phase == Phase.Deployment)
        {
            var seat = TurnRules.NextDeployer(play.State)!.Value;
            var model = play.State.Models.First(m => m.Seat == seat && !m.Deployed && Reinforcements.MayDeploy(play.State, m));
            var index = int.Parse(model.Id.Value[1..]);
            var done = TurnRules.DeploymentDone(play.State with { Models = play.State.Models.Select(m => m.Id == model.Id ? m with { Deployed = true } : m).ToImmutableArray() });
            play.Do(new PlaceModel(seat, model.Id, P(seat == Seat.One ? "2" : "34", (3 * index).ToString())), done ? last : []);
        }
    }

    private static BoardPlay Activating()
    {
        var play = Play(2, 1);
        ToDeployment(play);
        Deploy(play); // nobody has reinforcements; Initiative goes to seat Two (fewer models)
        play.Do(new ChooseFirstActivation(Seat.Two, Seat.One));
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        return play;
    }

    private static TakeSelfAction Claim(Seat seat, ModelId model) => new(seat, model, SelfActionKind.ClaimRelic);

    [Fact]
    public void TheScenarioIsBuiltWithItsCardAndDeeds()
    {
        var play = Play(1, 1);
        Assert.Contains(RelicHunt.ScenarioId, CampaignTables.Built);
        Assert.Equal([GloriousDeed.BloodSacrifice, GloriousDeed.CastThemDown, GloriousDeed.ProtectTheRelic, GloriousDeed.RelicHunter, GloriousDeed.ResistAndBite, GloriousDeed.Sniper],
            Deeds.For(play.Setup).ToArray());
        Assert.Equal(RelicHunt.ScenarioId, ScenarioRules.Of(play.Setup)!.Id);
        Assert.Equal(4, RelicHunt.TurnLimit);
        Assert.Equal(6, RelicHunt.Relics.Length);
    }

    [Fact]
    public void EachSideSetsUpSixAndALargeBaseCountsAsTwo()
    {
        var play = Play(8, 4, Small, Large);
        ToDeployment(play);
        Deploy(play, 6, 1, 6); // Turn 1: seat One wins the reinforcements roll-off, D3 = 3
        Assert.Equal(6, play.State.Models.Count(m => m.Seat == Seat.One && m.Deployed));
        Assert.Equal(3, play.State.Models.Count(m => m.Seat == Seat.Two && m.Deployed)); // 3 large bases fill the 6
        Assert.Equal(new ReinforcementWave(3, Seat.One), play.State.Reinforcing.Wave);
        Assert.Equal(new PendingDecision(DecisionKind.Reinforce, Seat.One), play.State.Pending);
        play.Do(new Reinforce(Seat.One, BoardPlay.A(7), P("0.5", "34")));
        play.Do(new Reinforce(Seat.Two, BoardPlay.B(4), P("35.2", "34")));
        play.Do(new Reinforce(Seat.One, BoardPlay.A(8), P("0.5", "35.5")));
        Assert.Contains(play.Log, e => e is ReinforcementsDone { Turn: 1 });
        Assert.True(play.State.Models.All(m => m.Deployed));
    }

    [Fact]
    public void AModelBeyondTheCapIsRefusedAtDeployment()
    {
        var play = Play(7, 6);
        ToDeployment(play);
        while (play.State.Models.Count(m => m.Seat == Seat.One && m.Deployed) < 6)
        {
            var seat = TurnRules.NextDeployer(play.State)!.Value;
            var model = play.State.Models.First(m => m.Seat == seat && !m.Deployed);
            play.Do(new PlaceModel(seat, model.Id, P(seat == Seat.One ? "2" : "34", (3 * int.Parse(model.Id.Value[1..])).ToString())));
        }
        Assert.False(Reinforcements.MayDeploy(play.State, play.State.FindModel(BoardPlay.A(7))!));
    }

    [Fact]
    public void InfiltratorsDeployNormally()
    {
        var play = Play(2, 1, Small with { Traits = ModelTraits.Infiltrator });
        ToDeployment(play);
        play.Refused(new PlaceModel(Seat.One, BoardPlay.A(1), P("10", "18")), ReasonCode.PlacementIllegal);
        play.Do(new PlaceModel(Seat.One, BoardPlay.A(1), P("5", "18")));
    }

    [Fact]
    public void AModelWithin1InchClaimsAReliquaryForTheRestOfTheTurn()
    {
        var play = Activating().Put(BoardPlay.A(1), "16", "8");
        play.Refused(Claim(Seat.One, BoardPlay.A(1)), ReasonCode.NotACandidate); // 3.5" from Reliquary 1
        play.Put(BoardPlay.A(1), "18", "13.4");
        play.Do(Claim(Seat.One, BoardPlay.A(1)), 4, 3);
        Assert.Equal(new RelicClaim("relic-5", Seat.One, BoardPlay.A(1)), Assert.Single(play.State.RelicClaims));
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.ClaimRelic));
        Assert.Equal("There is no unclaimed Reliquary within 1\" of the model.", RelicHunt.ClaimRefusal(play.State, play.State.FindModel(BoardPlay.B(1))! with { Position = P("18", "11") }));
    }

    [Fact]
    public void AFailedClaimLeavesTheReliquaryAndIsNotRisky()
    {
        var play = Activating().Put(BoardPlay.A(1), "18", "13.4");
        play.Do(Claim(Seat.One, BoardPlay.A(1)), 1, 2);
        Assert.Empty(play.State.RelicClaims);
        Assert.Equal(Phase.Activation, play.State.Phase);
        Assert.Equal(BoardPlay.A(1), play.State.ActiveModel);
    }

    [Fact]
    public void ReliquariesOneToFourLeaveTheTableAfterTurnsOneAndTwo()
    {
        var play = Activating().Put(BoardPlay.A(1), "12", "7");
        Assert.Equal("relic-1", RelicHunt.ClaimableBy(play.State, play.State.FindModel(BoardPlay.A(1))!));
        var turn2 = play.State with { Turn = 2 };
        Assert.Null(RelicHunt.ClaimableBy(turn2, turn2.FindModel(BoardPlay.A(1))!));
        Assert.Equal(["relic-3", "relic-4", "relic-5", "relic-6"], RelicHunt.Active(2).Select(r => r.Id));
        Assert.Equal(["relic-5", "relic-6"], RelicHunt.Active(3).Select(r => r.Id));
    }

    [Fact]
    public void ClaimsScoreOneEachUpToFourThenTwoEachInTurnFour()
    {
        var state = Play(1, 1).State;
        var five = Enumerable.Range(1, 5).Select(i => new RelicClaim($"relic-{i}", Seat.One, BoardPlay.A(1))).Append(new RelicClaim("relic-6", Seat.Two, BoardPlay.B(1)));
        var claimed = state with { Turn = 3, RelicClaims = [.. five] };
        Assert.Equal(4, RelicHunt.PointsFor(claimed, Seat.One));
        Assert.Equal(1, RelicHunt.PointsFor(claimed, Seat.Two));
        Assert.Equal(10, RelicHunt.PointsFor(claimed with { Turn = 4 }, Seat.One));
    }

    [Fact]
    public void NobodyTakesMoraleChecks()
    {
        var play = Activating();
        var hurt = play.State with { Models = [.. play.State.Models.Select(m => m.Seat == Seat.One ? m with { Status = ModelStatus.OutOfAction } : m)] };
        Assert.False(TurnRules.NeedsMoraleCheck(hurt, Seat.One));
    }

    [Fact]
    public void OneModelClaimingTwoReliquariesIsRelicHunter()
    {
        var play = Activating().Put(BoardPlay.A(1), "18", "13.4");
        play.Do(Claim(Seat.One, BoardPlay.A(1)), 4, 3);
        play.State = play.State with { Actions = ActionsTaken.None };
        play.Put(BoardPlay.A(1), "18", "22.6");
        play.Do(Claim(Seat.One, BoardPlay.A(1)), 4, 3);
        Assert.Contains(play.Log, e => e is GloriousDeedCompleted { Deed: GloriousDeed.RelicHunter, Seat: Seat.One });
    }
}
