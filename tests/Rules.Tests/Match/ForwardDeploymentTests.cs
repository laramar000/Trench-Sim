using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Geometry;
using Rules.Core.State;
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
}
