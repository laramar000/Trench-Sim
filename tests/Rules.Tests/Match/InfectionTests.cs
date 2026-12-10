using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 INFECTION MARKERS (U144): an attack with the keyword places Infection Markers instead of Blood Markers; they
// are spent as Blood Markers are (Blood first), a model with any gains 1 as it activates (up to 6), and rules that remove
// Blood Markers leave them. Touch of the Fly Lord, Parasite Host and Infected Proboscis.
public class InfectionTests
{
    private static readonly ModelProfile Infector = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { MeleeWeaponKeywords = WeaponKeywords.Infection };
    private static readonly ModelProfile Brawler = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true);

    private static BoardPlay Engaged(ModelProfile attacker)
    {
        var play = new BoardPlay(2, id => id == A(1) ? attacker : Brawler).ToActivation();
        play.Put(A(1), "9", "1.2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 INFECTION MARKERS: the attack places Infection Markers instead of Blood Markers")]
    public void AnInfectingHitPlacesInfection()
    {
        var play = Engaged(Infector);
        // Hit 4 + 4; Injury 2 + 3 = 5, a Minor Hit: 1 marker.
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 2, 3);
        Assert.Equal((0, 1), (play.M(B(1)).BloodMarkers, play.M(B(1)).InfectionMarkers));

        var plain = Engaged(Brawler);
        plain.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 2, 3);
        Assert.Equal((1, 0), (plain.M(B(1)).BloodMarkers, plain.M(B(1)).InfectionMarkers));
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 INFECTION MARKERS: a model with any gains 1 more as it activates, up to 6")]
    public void InfectionGrowsOnActivation()
    {
        var play = new BoardPlay(2).ToActivation();
        play.Put(A(1), "4", "2").Put(A(2), "4", "30").Put(B(1), "30", "2").Put(B(2), "30", "30");
        play.Infect(A(1), 2).Infect(A(2), 6);
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(3, play.M(A(1)).InfectionMarkers);
        Assert.Equal(6, play.M(A(2)).InfectionMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 INFECTION MARKERS: with Blood Markers a model can hold more than 6 to spend, and all can be spent")]
    public void MoreThanSixMarkersCanBeSpent()
    {
        var play = Engaged(Brawler);
        play.Mark(B(1), 6).Infect(B(1), 2);
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4);
        Assert.Contains(new SpendMarkers(Seat.One, 8), TurnSequence.LegalCommands(play.State));
        play.Do(new SpendMarkers(Seat.One, 8), 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);
        Assert.Equal(0, play.M(B(1)).InfectionMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 INFECTION MARKERS: spent as Blood Markers are, Blood first")]
    public void InfectionIsSpentAfterBlood()
    {
        var play = Engaged(Brawler);
        play.Mark(B(1), 1).Infect(B(1), 2);
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(new PendingDecision(DecisionKind.SpendMarkersOnInjuryRoll, Seat.One), play.State.Pending);
        Assert.Contains(new SpendMarkers(Seat.One, 3), TurnSequence.LegalCommands(play.State));
        // +2 INJURY DICE: 1, 1, 1, 1 is a Minor Hit, so 1 new Blood Marker.
        play.Do(new SpendMarkers(Seat.One, 2), 1, 1, 1, 1);
        Assert.Equal((1, 1), (play.M(B(1)).BloodMarkers, play.M(B(1)).InfectionMarkers));
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Touch of the Fly Lord: a Melee Attack that places markers places 1 more Infection Marker")]
    public void TheFlyLordAddsInfection()
    {
        var play = Engaged(Brawler with { FlyLord = true });
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 2, 3);
        Assert.Equal((1, 1), (play.M(B(1)).BloodMarkers, play.M(B(1)).InfectionMarkers));
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Parasite Host: when its Melee Attack places markers, 1 Infection (else Blood) Marker comes off it")]
    public void AParasiteHostSheds()
    {
        var play = Engaged(Brawler with { ParasiteHost = true });
        play.Infect(A(1), 2).Mark(A(1), 1);
        // It already activated (2 Infection, 1 Blood); the opponent spends none of its markers on the hit roll.
        play.Do(new FightModel(Seat.One, A(1), B(1)));
        play.Do(new SpendMarkers(Seat.Two, 0), 4, 4, 2, 3);
        Assert.Equal((1, 1), (play.M(A(1)).BloodMarkers, play.M(A(1)).InfectionMarkers));
    }
}
