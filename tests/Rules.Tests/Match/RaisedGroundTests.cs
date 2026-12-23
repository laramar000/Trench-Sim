using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U197: raised ground (hills, embankments) and bridges. The table here is 36" with two banks 5" high, x 12 to 24, and the
// bridge between them, y 14 to 22.
public class RaisedGroundTests
{
    private static readonly RaisedGround[] Line =
    [
        new("bank-1", F("12", "0", "24", "14"), L("5")),
        new("bank-2", F("12", "22", "24", "36"), L("5")),
        new("bridge", F("12", "14", "24", "22"), L("5"), bridge: true),
    ];

    private static Battlefield Banks(params TerrainBlock[] terrain) => Field("36", terrain) with { Raised = [.. Line] };

    private static BoardPlay Play(params TerrainBlock[] terrain) =>
        new BoardPlay(2, _ => MeleePlay.Brawler, DragonHunt.TurnLimit,
            new Scenario(Field("36", terrain, new BoardPlay().Setup.Scenario!.Battlefield.Zones.ToArray()) with { Raised = [.. Line] }, []), GreatWar.ScenarioId).ToActivation();

    private static ModelBody On(string id, string x, string y, bool under = false) => ModelBody.Standing(Banks(), id, MeleePlay.Brawler, P(x, y), under);

    private static bool Legal(ModelBody mover, IEnumerable<Obstacle> others, params (string, string)[] path) =>
        Movement.CheckPath(Banks(), mover, Path(path), L("40"), others).IsLegal;

    [Fact]
    [Trait("Rule", "U197: a bank's sides are Open; its height counts for sight and the Elevated position, not for measuring")]
    public void ABankIsWalkedUpAndSeenFrom()
    {
        Assert.Equal(L("4"), Movement.Cost(Banks(), On("a", "10", "5"), Path(("14", "5"))));
        var top = On("t", "13", "5");
        var foot = On("f", "11.5", "5");
        Assert.True(Measure.IsWithin(top, foot, L("1")));
        Assert.True(SightHeights.IsElevated(Banks(), top, foot));
        Assert.False(SightHeights.IsElevated(Banks(), foot, top));
        // Across the bank: hidden from the ground, seen from the top.
        Assert.Equal(Visibility.None, HeightSight.Between(Banks(), On("a", "8", "5"), On("b", "28", "5")).Visibility);
        Assert.NotEqual(Visibility.None, HeightSight.Between(Banks(), On("t", "23", "5"), On("b", "28", "5")).Visibility);
    }

    [Fact]
    [Trait("Rule", "U197: a wall on a bank stands on it")]
    public void TerrainOnABankIsThatMuchHigher()
    {
        var field = Banks(Wall("wall", "16", "4", "17", "8"));
        Assert.Equal(L("8"), SightHeights.TopOn(field, field.Terrain[0]));
        Assert.Equal(Visibility.None, HeightSight.Between(field, On("a", "14", "6"), On("b", "20", "6")).Visibility);
        Assert.Throws<ArgumentException>(() => Banks(Wall("wall", "11", "4", "13", "8")));
        Assert.Throws<ArgumentException>(() => Field("36") with { Raised = [Line[0], Line[2]] });
    }

    [Fact]
    [Trait("Rule", "U197: over the bridge by its ends, under it between its long sides")]
    public void OverAndUnderTheBridge()
    {
        Assert.True(Legal(On("a", "18", "10"), [], ("18", "26")));
        Assert.True(Legal(On("a", "8", "18"), [], ("28", "18")));
        // Onto the deck, then off its side: no; from under it into a support: no.
        Assert.False(Legal(On("a", "18", "10"), [], ("18", "18"), ("28", "18")));
        Assert.False(Legal(On("a", "8", "18"), [], ("18", "18"), ("18", "26")));
        Assert.False(Legal(On("a", "18", "18", under: true), [], ("18", "10")));
        Assert.True(Legal(On("a", "18", "18", under: true), [], ("26", "18")));
        // A model on the deck is not in the way of one passing below, but one below is.
        Assert.True(Legal(On("a", "8", "18"), [Enemy(On("b", "18", "18"))], ("28", "18")));
        Assert.False(Legal(On("a", "8", "18"), [Enemy(On("b", "18", "18", under: true))], ("28", "18")));
        Assert.True(Legal(On("a", "18", "10"), [Enemy(On("b", "18", "18", under: true))], ("18", "26")));
        Assert.Equal(L("5"), Measure.Gap(On("a", "18", "18"), On("b", "18", "18", under: true)));
        Assert.False(Measure.Overlap(On("a", "18", "18"), On("b", "18", "18", under: true)));
    }

    [Fact]
    [Trait("Rule", "U197: the deck hides what is under it, and is seen under")]
    public void TheDeckBlocksSight()
    {
        Assert.Equal(Visibility.None, HeightSight.Between(Banks(), On("a", "18", "18"), On("b", "18", "16", under: true)).Visibility);
        Assert.Equal(Visibility.Full, HeightSight.Between(Banks(), On("a", "4", "18"), On("b", "32", "18")).Visibility);
        Assert.Equal(Visibility.Full, HeightSight.Between(Banks(), On("a", "4", "18"), On("b", "18", "18", under: true)).Visibility);
    }

    [Fact]
    [Trait("Rule", "U197: whether a model is on the bridge or under it is kept until it leaves")]
    public void AMatchKeepsWhoIsUnderTheBridge()
    {
        var play = Play().Put(A(1), "10", "18").Put(A(2), "16", "13").Put(B(1), "30", "30").Put(B(2), "30", "4");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new MoveModel(Seat.One, A(1), Path(("16", "18"))));
        Assert.True(play.M(A(1)).Under);
        Assert.Equal(Length.Zero, SightHeights.StandingHeight(TurnSequence.TableNow(play.State)!, Board.BodyOf(play.State, play.M(A(1)))!, ModelPosition.OnGround));
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, B(1)));
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, A(2)));
        // Straight above it: no clash.
        play.Do(new MoveModel(Seat.One, A(2), Path(("16", "18"))));
        Assert.False(play.M(A(2)).Under);
    }

    [Fact]
    [Trait("Rule", "U197: a charge goes over or under the bridge, never from one to the other")]
    public void ChargesKeepToTheirLevel()
    {
        var under = Play().Put(A(1), "9", "18").Put(A(2), "2", "2").Put(B(1), "17", "18").Put(B(2), "34", "2");
        // B1 is on the deck: the way up is round by a bank, not over the side.
        Assert.True(Board.PlanCharge(under.State, under.M(A(1)), under.M(B(1)), 6).Path.Length > 2);
        under.State = under.State with { Models = [.. under.State.Models.Select(m => m.Id == B(1) ? m with { Under = true } : m)] };
        under.Do(new ActivateModel(Seat.One, A(1)));
        under.Do(new ChargeModel(Seat.One, A(1), B(1)), 6);
        Assert.True(under.M(A(1)).Under);
        Assert.True(Board.IsEngaged(under.State, under.M(A(1))));
        // Straight below a model on the deck: no fight.
        under.State = under.State with { Models = [.. under.State.Models.Select(m => m.Id == B(1) ? m with { Under = false } : m)] };
        Assert.False(Board.IsEngaged(under.State, under.M(A(1))));
    }
}
