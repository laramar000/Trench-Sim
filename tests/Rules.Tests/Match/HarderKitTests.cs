using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U207): weapons fired harder, hits that leave something behind for the activation, Hold Your Fire!, the Demonic
// Aura Grenade and the Tenderiser Maul.
public class HarderKitTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("24"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Rules.Core.Geometry.Length.Zero, hasMeleeWeapon: true);
    private static readonly UseRite Drive = new(Seat.One, A(1), Rites.Overdrive);

    private static ModelProfile Gun(WeaponKeywords k) => Rifle with { RangedWeaponKeywords = k, Rites = Rites.Overdrive };

    private static BoardPlay Table(ModelProfile one, ModelProfile two, string bx = "12", string ay = "5", string by = "46")
    {
        var play = new BoardPlay(3, id => id == A(1) ? one : id.Value.StartsWith('A') ? Rifle : two).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), bx, "2").Put(A(2), "4", ay).Put(A(3), "24", "46").Put(B(2), "40", by).Put(B(3), "44", "46");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U207: Autocannon Full Auto: 5 attacks, RISKY, +1 INJURY DICE, then RELOAD ends the activation")]
    public void AnAutocannonFiresFullAuto()
    {
        var shot = new Shoot(Seat.One, A(1), B(1));
        var plain = Table(Gun(WeaponKeywords.FullAuto | WeaponKeywords.Automatic3), Rifle);
        plain.Do(shot, 1, 2);
        Assert.Equal(2, plain.State.Volley!.Left);
        plain.Refused(Drive, ReasonCode.NotACandidate);

        var play = Table(Gun(WeaponKeywords.FullAuto | WeaponKeywords.Automatic3), Rifle);
        play.Do(Drive);
        play.Refused(Drive, ReasonCode.NotACandidate);
        var hit = play.Do(shot, 4, 4, 1, 1, 1).Events;
        Assert.True(hit.OfType<RangedSuccessRolled>().Single().Check.Risky);
        Assert.Equal(1, hit.OfType<InjuryRolled>().Single().Injury.NetDice);
        Assert.Equal((4, true), (play.State.Volley!.Left, play.State.Volley.Reload));
        for (var i = 0; i < 4; i++)
        {
            play.Do(shot, 4, 4);
            play.Do(new SpendMarkers(Seat.One, 0), 1, 1, 1);
        }
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U207: Punt Gun and Bound Gatling Gun: STRONG or touching a friend; BLAST 3\" and a marker, or 2 attacks; RELOAD")]
    public void AGunIsOverchargedWithHelp()
    {
        var shot = new Shoot(Seat.One, A(1), B(1));
        Table(Gun(WeaponKeywords.Overcharges), Rifle).Refused(Drive, ReasonCode.NotACandidate);
        var play = Table(Gun(WeaponKeywords.Overcharges), Rifle, ay: "3");
        play.Do(Drive);
        var events = play.Do(shot, 4, 4, 1, 1).Events;
        Assert.Single(events.OfType<BlastHit>());
        Assert.Equal((1, null), (play.M(A(1)).BloodMarkers, play.State.ActiveModel));

        var strong = Table(Gun(WeaponKeywords.Excruciates) with { Traits = ModelTraits.NegateHeavy }, Rifle);
        strong.Do(Drive);
        strong.Do(shot, 1, 2);
        Assert.Equal(1, strong.State.Volley!.Left);
        strong.Do(shot, 1, 2);
        Assert.Null(strong.State.ActiveModel);
    }

    private const WeaponKeywords Arsenal = WeaponKeywords.Bombards | WeaponKeywords.Automatic3;

    [Fact]
    [Trait("Rule", "U245: Bombardment Horde: BLAST 3\" and SCATTER instead of AUTOMATIC (3), for that Shoot ACTION only")]
    public void AnArsenalBombards()
    {
        var shot = new Shoot(Seat.One, A(1), B(1));
        var plain = Table(Gun(Arsenal), Rifle);
        plain.Refused(new ShootPoint(Seat.One, A(1), P("12", "2")), ReasonCode.NotACandidate);
        Assert.Empty(plain.Do(shot, 4, 4, 1, 1).Events.OfType<BlastHit>());
        Assert.Equal(2, plain.State.Volley!.Left);
        plain.Refused(Drive, ReasonCode.NotACandidate);

        // No help needed; one shot, at everyone within 3" of the target.
        var play = Table(Gun(Arsenal), Rifle);
        play.Put(B(2), "14", "2");
        play.Do(Drive);
        play.Refused(Drive, ReasonCode.NotACandidate);
        Assert.Equal(new[] { B(1), B(2) }, play.Do(shot, 4, 4, 1, 1, 1, 1).Events.OfType<BlastHit>().Single().Hit.ToArray());
        Assert.Null(play.State.Volley);
        play.Refused(shot, ReasonCode.ActionAlreadyTaken);
        Assert.Equal((A(1), 0), (play.State.ActiveModel, play.M(A(1)).BloodMarkers));
        play.Do(new EndActivation(Seat.One));
        Assert.Null(play.State.Boost);
    }

    [Fact]
    [Trait("Rule", "U245: the swapped shot scatters on a miss, and may be aimed at a point")]
    public void ABombardmentScattersAndIsAimedAtAPoint()
    {
        var play = Table(Gun(Arsenal), Rifle);
        play.Do(Drive);
        play.Do(new Shoot(Seat.One, A(1), B(1)), 2, 3);
        Assert.Equal(new PendingDecision(DecisionKind.ChooseScatterPoint, Seat.Two), play.State.Pending);

        var aimed = Table(Gun(Arsenal), Rifle);
        aimed.Do(Drive);
        Assert.Equal(new[] { B(1) }, aimed.Do(new ShootPoint(Seat.One, A(1), P("13", "4")), 4, 4, 1, 1).Events.OfType<PointBlastHit>().Single().Hit.ToArray());
        Assert.Null(aimed.State.Volley);
    }

    [Fact]
    [Trait("Rule", "U207: Jaws of Iron: +1 DICE to Melee Attacks at the model it hit, this activation")]
    public void TheJawsHoldTheirTarget()
    {
        int Dice(int[] shot, int[] blow)
        {
            var play = Table(new ModelProfile(L("6"), L("0.5"), L("6"), hasMeleeWeapon: true) { RangedWeaponKeywords = WeaponKeywords.Snaps | WeaponKeywords.Assault }, Rifle, "6.5");
            play.Do(new Shoot(Seat.One, A(1), B(1)), shot);
            play.Put(A(1), "5.4", "2");
            var fight = play.Do(new FightModel(Seat.One, A(1), B(1)), blow);
            return fight.Events.OfType<MeleeSuccessRolled>().Single().Check.NetDice;
        }

        Assert.Equal(1, Dice([4, 4, 1, 1], [1, 1, 1]));
        Assert.Equal(0, Dice([1, 2], [1, 1]));
    }

    [Fact]
    [Trait("Rule", "U207: Viscera Cannon: after its hit, up to 3 BLOOD MARKERS for as many INFECTION MARKERS on the target")]
    public void TheCannonFeedsOnItsBearer()
    {
        var feed = new UseRite(Seat.One, A(1), Rites.SelfSacrifice);
        var play = Table(Rifle with { RangedWeaponKeywords = WeaponKeywords.Feeds, Rites = Rites.SelfSacrifice }, Rifle);
        play.Refused(feed, ReasonCode.NotACandidate);
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1);
        play.Do(feed);
        play.Do(feed);
        play.Do(feed);
        Assert.Equal((3, 3), (play.M(A(1)).BloodMarkers, play.M(B(1)).InfectionMarkers));
        play.Refused(feed, ReasonCode.NotACandidate);
    }

    [Fact]
    [Trait("Rule", "U207: Assassin's Dagger: once it has placed a BLOOD MARKER its bearer Retreats with no free attacks")]
    public void TheDaggerCoversARetreat()
    {
        bool Struck(WeaponKeywords k)
        {
            var play = Table(Blade with { MeleeWeaponKeywords = k }, Blade, "5.1");
            play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 1, 1);
            return Board(play);
        }

        static bool Board(BoardPlay play) => Engagement.FreeAttackersIfRetreating(play.State, A(1)).Count > 0;

        Assert.True(Struck(WeaponKeywords.None));
        Assert.False(Struck(WeaponKeywords.Covers));
    }

    [Fact]
    [Trait("Rule", "U207: Hold Your Fire! ends the activation; that enemy must activate next")]
    public void AnEnemyIsMadeToActivate()
    {
        var play = Table(Rifle with { Rites = Rites.HoldFire }, Rifle);
        play.Refused(new UseRite(Seat.One, A(1), Rites.HoldFire) { Target = A(2) }, ReasonCode.NotACandidate);
        play.Do(new UseRite(Seat.One, A(1), Rites.HoldFire) { Target = B(1) });
        Assert.Null(play.State.ActiveModel);
        Assert.Equal([new ActivateModel(Seat.Two, B(1))], TurnSequence.LegalCommands(play.State));
        play.Refused(new ActivateModel(Seat.Two, B(2)), ReasonCode.NotACandidate);
        play.Do(new ActivateModel(Seat.Two, B(1)));
        Assert.Null(play.State.Called);
    }

    [Fact]
    [Trait("Rule", "U207: Demonic Aura Grenade: its Injury Roll places twice the BLOOD MARKERS")]
    public void TheAuraDoublesTheMarkers()
    {
        var play = Table(Rifle with { RangedWeaponKeywords = WeaponKeywords.Doubles }, Rifle);
        var rolled = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1).Events.OfType<InjuryRolled>().Single();
        Assert.True(rolled.Doubled);
        Assert.Equal(2, play.M(B(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U207: Tenderiser Maul: one attack at each enemy within 1\"")]
    public void TheMaulSwingsAtEveryone()
    {
        var play = new BoardPlay(3, id => id == A(1) ? Blade with { MeleeWeaponKeywords = WeaponKeywords.Sweeps } : Rifle).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5.1", "2").Put(B(2), "4", "3.1").Put(A(2), "24", "44").Put(A(3), "24", "46").Put(B(3), "44", "46");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 2);
        play.Refused(new FightModel(Seat.One, A(1), B(1)), ReasonCode.NotACandidate);
        play.Do(new FightModel(Seat.One, A(1), B(2)), 1, 2);
        play.Refused(new FightModel(Seat.One, A(1), B(2)), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "U207: whole bot matches with this kit spread over both warbands")]
    public void BotMatchesWithThisKitEnd()
    {
        var warbands = Content.Load(Content.DefaultPath()).ToList();
        var failures = new List<string>();
        var seen = new HashSet<string>();
        (WeaponKeywords Keywords, Rites Rites)[] guns =
        [
            (WeaponKeywords.FullAuto | WeaponKeywords.Automatic3, Rites.Overdrive), (WeaponKeywords.Excruciates, Rites.Overdrive), (WeaponKeywords.Overcharges, Rites.Overdrive), (Arsenal, Rites.Overdrive),
            (WeaponKeywords.Feeds, Rites.SelfSacrifice), (WeaponKeywords.Snaps | WeaponKeywords.Assault, Rites.HoldFire), (WeaponKeywords.Doubles, Rites.HoldFire),
        ];
        for (var seed = 1; seed <= 60; seed++)
        {
            var mixed = warbands.Select((w, wi) => w with
            {
                Models = [.. w.Models.Select((m, i) => guns[(i + seed + wi) % guns.Length] is var gun && m.Profile.HasRangedWeapon
                    ? m with { Profile = m.Profile with { RangedWeaponKeywords = gun.Keywords, Rites = gun.Rites, Traits = m.Profile.Traits | ModelTraits.NegateHeavy, Perks = Perks.Levitates } } : m)],
            }).ToList();
            var result = Runner.Run(seed, mixed);
            if (!result.Terminal)
            {
                failures.Add(result.Describe());
            }
            seen.UnionWith(result.Log.Select(e => e switch { RiteUsed r => $"{r.Rite}", InjuryRolled { Doubled: true } => "Doubled", _ => "" }));
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.All(new[] { "Overdrive", "SelfSacrifice", "HoldFire", "Doubled" }, e => Assert.Contains(e, seen));
    }
}
