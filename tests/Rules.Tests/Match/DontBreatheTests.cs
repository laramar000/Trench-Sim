using System.Collections.Immutable;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;

namespace Rules.Tests.Match;

// U179: Scenario X, Don't Breathe (1.0.2 pp. 187-189), stage A: roles, Gas Mines, Gas Clouds, deployment caps, Bunkers.
public class DontBreatheTests
{
    private static readonly ModelProfile Plain = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true);

    private static Scenario Map() =>
        Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.DontBreatheMap + ".json")).ToScenario();

    // Seat One has `one` models (A1..), seat Two `two` (B1..).
    private static BoardPlay Play(int one, int two)
    {
        var models = Enumerable.Range(1, one).Select(i => new SetupModel(new ModelId($"A{i}"), Seat.One, Plain))
            .Concat(Enumerable.Range(1, two).Select(i => new SetupModel(new ModelId($"B{i}"), Seat.Two, Plain)));
        return new BoardPlay(DontBreathe.Definition.Setup(Map(), Archetype.NoMansLand, models));
    }

    // Twelve markers in the placement area (x 10-30), `inZone` of them moved to the defender's zone (x 30-48) instead.
    private static ImmutableArray<Point2> Markers(int inZone = 0)
    {
        var area = new[] { "11", "15", "24", "28.5" }.SelectMany(x => new[] { "2", "18.5", "47" }.Select(y => P(x, y))).ToList();
        var zone = new[] { P("38", "2"), P("38", "11"), P("38", "24"), P("38", "37"), P("38", "47") };
        return [.. zone.Take(inZone).Concat(area.Take(Mines.Count - inZone))];
    }

    // Seat One (bigger) attacks from the west; the defender lays the markers; the D3 rolls 1; every model is set up
    // (A at x 2, B at x 38, clear of the trenches and Bunkers); then seat One activates first.
    private static BoardPlay ToActivation(BoardPlay play)
    {
        play.Do(new StartMatch());
        play.Do(new LayMines(Seat.Two, Markers(), FourDuds), 1);
        var total = play.State.Models.Length;
        var placed = 0;
        while (play.State.Phase == Phase.Deployment && play.State.Pending is null)
        {
            var seat = TurnRules.NextDeployer(play.State)!.Value;
            var next = play.State.Models.First(m => m.Seat == seat && !m.Deployed);
            placed++;
            play.Do(new PlaceModel(seat, next.Id, P(seat == Seat.One ? "2" : "38", (3 + 8 * (int.Parse(next.Id.Value[1..]) - 1)).ToString())));
        }
        // Seat Two, with fewer models, holds the Initiative.
        play.Do(new ChooseFirstActivation(Seat.Two, Seat.One));
        Assert.Equal(Phase.Activation, play.State.Phase);
        return play;
    }

    private static readonly ImmutableArray<string> FourDuds = ["mine-1", "mine-2", "mine-3", "mine-4"];

    [Fact]
    public void TheScenarioIsBuiltWithItsCard()
    {
        var play = Play(2, 1);
        Assert.Contains(DontBreathe.ScenarioId, CampaignTables.Built);
        Assert.Equal(DontBreathe.ScenarioId, ScenarioRules.Of(play.Setup)!.Id);
        Assert.Equal(6, play.Setup.TurnLimit);
        Assert.Equal(4, DontBreathe.Bunkers(play.State).Length);
    }

    [Fact]
    public void TheBiggerWarbandAttacksWithoutARollOff()
    {
        var play = Play(3, 2);
        play.Do(new StartMatch());
        Assert.Equal(Seat.One, play.State.Attacker);
        Assert.Equal(new PendingDecision(DecisionKind.LayMines, Seat.Two), play.State.Pending);
        Assert.Equal("east", play.State.Two.ZoneId);
        Assert.DoesNotContain(play.Log, e => e is RollOffResolved);
    }

    [Fact]
    public void EqualWarbandsRollOffForTheRoles()
    {
        var play = Play(2, 2);
        play.Do(new StartMatch(), 6, 1);
        Assert.Equal(new PendingDecision(DecisionKind.ChooseAttacker, Seat.One), play.State.Pending);
        play.Do(new ChooseAttacker(Seat.One, Seat.Two));
        Assert.Equal(Seat.Two, play.State.Attacker);
    }

    [Fact]
    public void AtMostFourGasMinesGoInTheDefendersZoneAndFourAreDuds()
    {
        var play = Play(3, 2);
        play.Do(new StartMatch());
        play.Refused(new LayMines(Seat.Two, Markers(5), FourDuds), ReasonCode.MinesIllegal);
        play.Refused(new LayMines(Seat.Two, Markers(), [.. FourDuds, "mine-5", "mine-6"]), ReasonCode.MinesIllegal);
        // Then the attacker's D3 for its extra models.
        play.Do(new LayMines(Seat.Two, Markers(4), FourDuds), 4);
        Assert.Equal(12, play.State.Mines.Length);
        Assert.Equal(2, play.State.GasExtra);
        Assert.Equal(8, DontBreathe.DeployCap(play.State, Seat.One));
        Assert.Equal(6, DontBreathe.DeployCap(play.State, Seat.Two));
    }

    [Fact]
    public void AGasCloudPlacesABloodMarkerOnAModelThatActivatesInIt()
    {
        var play = ToActivation(Play(2, 1));
        play.Put(BoardPlay.A(1), "12", "12").Put(BoardPlay.B(1), "40", "40");
        play.State = play.State with { GasClouds = [new GasCloud("gas-mine-9", P("15", "12"))] };
        Assert.Equal([BoardPlay.A(1)], DontBreathe.InGas(play.State, P("15", "12")).ToArray());
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        Assert.Contains(play.Log, e => e is GasBreathed g && g.Model == BoardPlay.A(1));
        Assert.Equal(1, play.M(BoardPlay.A(1)).BloodMarkers);
        // A model more than 6" from every cloud breathes clean air.
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, BoardPlay.B(1)));
        Assert.Equal(0, play.M(BoardPlay.B(1)).BloodMarkers);
    }

    [Fact]
    public void ABunkerIsControlledByMoreModelsWithin1Inch()
    {
        var play = ToActivation(Play(2, 1));
        // bunker-1 is x 31.75-35.75, y 13-17.
        play.Put(BoardPlay.A(1), "33", "12.5").Put(BoardPlay.A(2), "40", "40").Put(BoardPlay.B(1), "33", "17.5");
        var bunker = DontBreathe.Bunkers(play.State)[0];
        Assert.Null(DontBreathe.Controller(play.State, bunker));
        play.Put(BoardPlay.A(2), "31", "15");
        Assert.Equal(Seat.One, DontBreathe.Controller(play.State, bunker));
        Assert.Equal((DontBreathe.BunkerPoints, 0), DontBreathe.BunkerPointsNow(play.State));
    }
}
