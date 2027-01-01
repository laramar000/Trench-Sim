using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Geometry;
using Rules.Core.State;
using Sim;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U137): an INFILTRATOR may always set up with its whole base within 6" of its deployment zone; a model with
// Forward Positions may too, touching a terrain piece at least 1/2" high. West zone: x 0 to 6, bases 1" across.
public class ForwardDeploymentTests
{
    private static readonly ModelProfile Infiltrator = Rifleman with { Traits = ModelTraits.Infiltrator };
    private static readonly ModelProfile Forward = Rifleman with { ForwardPositions = true };

    private static BoardPlay Ready(ModelProfile a1, params TerrainBlock[] terrain)
    {
        var play = new BoardPlay(2, id => id.Value[0] == 'A' ? a1 : Rifleman, scenario: MeleePlay.WithTerrain(terrain));
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, "west"), 5, 2);
        return play;
    }

    [Theory]
    [InlineData("11.5", true)]   // base edge exactly 6" from the zone
    [InlineData("11.51", false)]
    [InlineData("3", true)]      // inside the zone as before
    [Trait("Rule", "Rules 1.1 INFILTRATOR: up to 6\" outside the deployment zone")]
    public void AnInfiltratorSetsUpWithinSixInchesOfItsZone(string x, bool legal)
    {
        var play = Ready(Infiltrator);
        var place = new PlaceModel(Seat.One, A(1), P(x, "18"));
        if (legal)
        {
            play.Do(place);
            Assert.Equal(P(x, "18"), play.M(A(1)).Position);
        }
        else
        {
            var refused = play.Refused(place, ReasonCode.PlacementIllegal);
            Assert.Equal(Placement.ForwardText, refused.Text);
        }
    }

    [Fact]
    [Trait("Rule", "Scenario I p. 152: other models set up wholly within the zone")]
    public void APlainModelStillSetsUpInsideItsZone()
    {
        var play = Ready(Rifleman);
        play.Refused(new PlaceModel(Seat.One, A(1), P("8", "18")), ReasonCode.PlacementIllegal);
    }

    [Theory]
    [InlineData(true, true, true)]    // touches a 3/4" wall
    [InlineData(true, false, false)]  // touches only a 1/4" piece
    [InlineData(false, true, false)]  // the wall is 1" away
    [Trait("Rule", "Forward Positions: up to 6\" outside the zone, touching terrain at least 1/2\" high")]
    public void ForwardPositionsNeedsTerrainAtLeastHalfAnInchHigh(bool touching, bool tall, bool legal)
    {
        var wall = new TerrainBlock("wall", F(touching ? "9.5" : "10.5", "16", touching ? "10" : "11", "20"), tall ? TerrainProfile.Cover : TerrainProfile.Low);
        var play = Ready(Forward, wall);
        var place = new PlaceModel(Seat.One, A(1), P("9", "18"));
        if (legal)
        {
            play.Do(place);
        }
        else
        {
            Assert.Equal(Placement.ForwardCoverText, play.Refused(place, ReasonCode.PlacementIllegal).Text);
        }
    }

    [Fact]
    [Trait("Rule", "Forward Positions: whole base within 6\" of the zone")]
    public void ForwardPositionsStillKeepsWithinSixInches()
    {
        var wall = new TerrainBlock("wall", F("12", "16", "13", "20"), TerrainProfile.Cover);
        var play = Ready(Forward, wall);
        Assert.Equal(Placement.ForwardText, play.Refused(new PlaceModel(Seat.One, A(1), P("11.6", "18")), ReasonCode.PlacementIllegal).Text);
    }

    [Fact]
    [Trait("Rule", "Model Placement p. 31: bases cannot overlap, outside the zone too")]
    public void AnInfiltratorCannotSetUpOnAnotherBase()
    {
        var play = Ready(Infiltrator);
        play.Do(new PlaceModel(Seat.One, A(1), P("10", "18")));
        play.Do(new PlaceModel(Seat.Two, B(1), P("34", "10")));
        Assert.NotEqual(Placement.ForwardText, play.Refused(new PlaceModel(Seat.One, A(2), P("10.5", "18")), ReasonCode.PlacementIllegal).Text);
    }

    // ---- Hallucinogen Disguise (U244) ----

    private static readonly ModelProfile Disguised = Infiltrator with { Gear = Gear.Disguised };

    private static PlaceModel Set(string x, string y) => new(Seat.One, A(1), P(x, y));

    [Theory]
    [InlineData("25", true)]      // edge to edge exactly 8" from B1 at x 34
    [InlineData("25.001", false)]
    [InlineData("18", true)]      // far outside its zone
    [Trait("Rule", "U244 Hallucinogen Disguise: anywhere at least 8\" from every enemy")]
    public void ADisguiseKeepsOnlyEightInchesFromEnemies(string x, bool legal)
    {
        var play = Ready(Disguised);
        play.Do(new PlaceModel(Seat.One, A(2), P("3", "5")));
        play.Do(new PlaceModel(Seat.Two, B(1), P("34", "18")));
        if (legal)
        {
            play.Do(Set(x, "18"));
            Assert.Equal(P(x, "18"), play.M(A(1)).Position);
        }
        else
        {
            Assert.Equal(Placement.DisguiseText, play.Refused(Set(x, "18"), ReasonCode.PlacementIllegal).Text);
        }
    }

    [Fact]
    [Trait("Rule", "U244: its own zone is no exception to the 8\"; with no enemy on the table nothing but ordinary placement counts")]
    public void TheGapCountsInItsOwnZoneAndOnlyAgainstModelsOnTheTable()
    {
        Ready(Disguised).Do(Set("34", "18")); // inside the enemy's empty zone
        var play = Ready(Disguised);
        play.Do(new PlaceModel(Seat.One, A(2), P("3", "5")));
        play.Do(new PlaceModel(Seat.Two, B(1), P("34", "18")));
        play.Put(B(1), "9", "18");
        Assert.Equal(Placement.DisguiseText, play.Refused(Set("3", "18"), ReasonCode.PlacementIllegal).Text);
        play.Do(Set("3", "30"));
    }

    [Fact]
    [Trait("Rule", "U244: ordinary placement still applies: bases, blocking terrain, the table's edge")]
    public void ADisguiseKeepsTheOrdinaryPlacementRules()
    {
        var wall = new TerrainBlock("wall", F("14", "16", "15", "20"), TerrainProfile.Low, TerrainKind.Impassable);
        var play = Ready(Disguised, wall);
        play.Refused(Set("14.2", "18"), ReasonCode.PlacementIllegal);
        play.Refused(Set("18", "0"), ReasonCode.PlacementIllegal);
        play.Do(new PlaceModel(Seat.One, A(2), P("3", "5")));
        play.Do(new PlaceModel(Seat.Two, B(1), P("34", "30")));
        play.Refused(Set("3.5", "5"), ReasonCode.PlacementIllegal);
        play.Do(Set("18", "0.5"));
    }

    [Theory]
    [InlineData(Perks.Watchful)]
    [InlineData(Perks.Watchdog)]
    [Trait("Rule", "U244: Binoculars and Guard Dogs do not keep it away")]
    public void ADisguiseIgnoresWatchers(Perks watch)
    {
        foreach (var (gear, legal) in new[] { (Gear.None, false), (Gear.Disguised, true) })
        {
            var play = new BoardPlay(2, id => id.Value[0] == 'A' ? Infiltrator with { Gear = gear } : Rifleman with { Perks = watch }, scenario: MeleePlay.WithTerrain());
            play.Do(new StartMatch(), 6, 1);
            play.Do(new ChooseDeploymentZone(Seat.One, "west"), 5, 2);
            play.Do(new PlaceModel(Seat.One, A(2), P("3", "5")));
            play.Do(new PlaceModel(Seat.Two, B(1), P("34", "18")));
            play.Put(B(1), "20", "18");
            Assert.Equal(legal, TurnSequence.Check(play.State, Set("11", "18")) is null);
        }
    }

    [Fact]
    [Trait("Rule", "U244: without INFILTRATOR (lost in a campaign) the disguise does nothing")]
    public void ADisguiseNeedsInfiltrator() =>
        Ready(Rifleman with { Gear = Gear.Disguised }).Refused(Set("12", "18"), ReasonCode.PlacementIllegal);

    [Fact]
    [Trait("Rule", "U244: no scenario rule for INFILTRATORS holds it: keep-clear gaps, and no forward setup at all")]
    public void ADisguiseIgnoresScenarioLimits()
    {
        var objective = new TerrainBlock("objective", F("17", "17", "19", "19"), TerrainProfile.Low);
        var field = MeleePlay.WithTerrain(objective).Battlefield;
        var body = new ModelBody("A1", P("15", "18"), L("0.5"));
        PlacementResult Set(ModelProfile p) => Placement.CheckDeployment(field, body, [], "west", p, ["objective"], forwardAllowed: false, clearGap: L("8"), enemies: []);
        Assert.False(Set(Infiltrator).IsLegal);
        Assert.True(Set(Disguised).IsLegal);
    }

    [Fact]
    [Trait("Rule", "U244: the computer opponent may set a disguised model further ahead than an ordinary INFILTRATOR")]
    public void TheComputerMaySetADisguiseBeyondTheUsualInfiltratorReach()
    {
        var play = Ready(Disguised);
        play.Do(new PlaceModel(Seat.One, A(2), P("3", "5")));
        play.Do(new PlaceModel(Seat.Two, B(1), P("34", "18")));
        var places = new SmartBot(Seat.One, 5).Propose(play.State).OfType<PlaceModel>().Where(p => p.Model == A(1)).ToList();
        Assert.Contains(places, p => p.At.X.Thousandths > 12000 && TurnSequence.Check(play.State, p) is null);
    }
}
