using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U204, U205): battlekit used once, and the ACTIONs and attacks that abilities give (Rites, RiteRules).
public class RiteTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("24"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Rules.Core.Geometry.Length.Zero, hasMeleeWeapon: true);

    private static BoardPlay Table(ModelProfile one, ModelProfile two, string bx = "12", ModelProfile? friends = null, Action<BoardPlay>? before = null)
    {
        var play = new BoardPlay(3, id => id == A(1) ? one : id.Value.StartsWith('A') ? friends ?? one : two).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), bx, "2").Put(A(2), "4", "5").Put(A(3), "24", "46").Put(B(2), "40", "46").Put(B(3), "44", "46");
        before?.Invoke(play);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    private static IReadOnlyList<GameEvent> Try(BoardPlay play, Command command) =>
        TurnSequence.Decide(play.State, command, new FixedDice([4, 4, 4, 4, 1, 1, 1, 1, .. Enumerable.Repeat(1, 20)])).Events;

    private static TakeSelfAction Rite(SelfActionKind kind, ModelId target) => new(Seat.One, A(1), kind) { Target = target };

    [Fact]
    [Trait("Rule", "U204: Speak a Blessing, God is With Us!: 1 BLESSING MARKER on a friend")]
    public void ABlessingIsSpoken()
    {
        var play = Table(Rifle with { Rites = Rites.SpeakBlessing | Rites.GodIsWithUs }, Rifle);
        play.Refused(Rite(SelfActionKind.SpeakBlessing, B(1)), ReasonCode.NotACandidate);
        play.Refused(Rite(SelfActionKind.SpeakBlessing, A(3)), ReasonCode.NotACandidate);
        play.Do(Rite(SelfActionKind.SpeakBlessing, A(2)), 4, 4);
        Assert.Equal(1, play.M(A(2)).BlessingMarkers);
        play.Refused(Rite(SelfActionKind.SpeakBlessing, A(2)), ReasonCode.ActionAlreadyTaken);
        // God is With Us! may bless the model itself; it is Risky.
        play.Do(Rite(SelfActionKind.GodIsWithUs, A(1)), 1, 2);
        Assert.Null(play.State.ActiveModel);
        Assert.Equal(0, play.M(A(1)).BlessingMarkers);
    }

    [Fact]
    [Trait("Rule", "U204: Arise and be Healed!: a Down friend within 3\" stands and loses up to D3 markers")]
    public void ADownFriendRises()
    {
        var play = Table(Rifle with { Rites = Rites.Arise }, Rifle, before: p => p.Mark(A(2), 1).SetStatus(A(2), ModelStatus.Down));
        var rolled = play.Do(Rite(SelfActionKind.Arise, A(2)), 4, 4, 6).Events.OfType<SelfActionRolled>().Single();
        Assert.Equal(A(2), Assert.Single(rolled.StoodUp));
        Assert.Equal(1, rolled.Removed);
        Assert.Equal(ModelStatus.Standing, play.M(A(2)).Status);
        Assert.Equal(0, play.M(A(2)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U204: Away, Serpents! takes an enemy within 12\" Down, -1 DICE against a 40 mm base")]
    public void SerpentsAreSentAway()
    {
        var play = Table(Rifle with { Rites = Rites.AwaySerpents }, Rifle);
        Assert.Equal(0, play.Do(Rite(SelfActionKind.AwaySerpents, B(1)), 4, 4).Events.OfType<SelfActionRolled>().Single().Check.NetDice);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        var large = new ModelProfile(L("6"), L("0.8"), L("24"));
        Assert.Equal(-1, Table(Rifle with { Rites = Rites.AwaySerpents }, large).Do(Rite(SelfActionKind.AwaySerpents, B(1)), 4, 4, 4).Events.OfType<SelfActionRolled>().Single().Check.NetDice);
    }

    [Fact]
    [Trait("Rule", "U204: Goetic Gaze: 1 BLOOD MARKER, 2 on a Critical")]
    public void TheGazeDrawsBlood()
    {
        int Blood(params int[] dice)
        {
            var play = Table(Rifle with { Rites = Rites.GoeticGaze }, Rifle);
            play.Do(Rite(SelfActionKind.GoeticGaze, B(1)), dice);
            return play.M(B(1)).BloodMarkers;
        }

        Assert.Equal(0, Blood(1, 2));
        Assert.Equal(1, Blood(4, 4));
        Assert.Equal(2, Blood(6, 6));
    }

    [Fact]
    [Trait("Rule", "U204: Blessed Psalm, Sin Vessel, Wind Amulet, Holy Diesel Engine: used with no roll")]
    public void KitIsUsedWithNoRoll()
    {
        var play = Table(Rifle with { Rites = Rites.BlessedPsalm | Rites.BreakVessel | Rites.WindAmulet | Rites.DieselEngine }, Rifle, before: p => p.Bless(A(1), 1));
        UseRite Use(Rites r) => new(Seat.One, A(1), r);
        play.Do(Use(Rites.WindAmulet));
        Assert.Equal(L("9"), RiteRules.MovementOf(play.State, A(1)));
        play.Refused(Use(Rites.WindAmulet), ReasonCode.NotACandidate);
        play.Do(new MoveModel(Seat.One, A(1), Path(("4", "11"))));
        play.Do(Use(Rites.BlessedPsalm) with { Target = A(3) });
        Assert.Equal((0, 1), (play.M(A(1)).BlessingMarkers, play.M(A(3)).BlessingMarkers));
        play.Do(Use(Rites.BreakVessel));
        Assert.Equal(2, play.M(A(1)).SinMarkers);
        play.Refused(Use(Rites.BreakVessel), ReasonCode.NotACandidate);
        play.Do(Use(Rites.DieselEngine));
        Assert.Equal(0, play.M(A(1)).BloodMarkers);
        play.Do(new DashModel(Seat.One, A(1), Path(("4", "13"))));
        Assert.Equal(1, play.M(A(1)).BloodMarkers);
        var dash = play.Do(new SpendMarkers(Seat.Two, 0), 4, 4, 1, 1).Events.OfType<DashRolled>().Single();
        Assert.Equal(2, dash.Check.NetDice);
    }

    [Fact]
    [Trait("Rule", "U204: Bestial Skin Cloak: +1 DICE on its first Melee Attack or Dash of the Turn")]
    public void TheCloakHelpsOnce()
    {
        var play = Table(Blade with { Perks = Perks.BeastCloak }, Blade, "5.1");
        Assert.Equal(1, play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 4, 1, 1).Events.OfType<MeleeSuccessRolled>().Single().Check.NetDice);
        Assert.Equal(KitUses.BeastCloak, play.M(A(1)).KitSpent);
    }

    [Fact]
    [Trait("Rule", "U204: Piece of Silver: a 6 in its side's first three attack rolls")]
    public void SilverBuysSixes()
    {
        var play = Table(Rifle with { Perks = Perks.LuckySilver }, Rifle);
        // The first die is a 6, not rolled: with a 2 it makes 8.
        var rolled = play.Do(new Shoot(Seat.One, A(1), B(1)), 2, 1, 1).Events.OfType<RangedSuccessRolled>().Single();
        Assert.Equal(8, rolled.Check.Dice.Total);
        Assert.Equal(1, play.M(A(1)).LuckSpent);
    }

    [Fact]
    [Trait("Rule", "U204: Golden Calf Altar, Banner of Desert Wind: slower enemies")]
    public void SomeKitSlowsEnemies()
    {
        var altar = Table(Rifle, Rifle with { Perks = Perks.AltarBearer }, "7");
        altar.Refused(new MoveModel(Seat.One, A(1), Path(("4", "7.9"))), ReasonCode.MoveIllegal);
        var wind = Table(Rifle, Rifle with { Perks = Perks.DesertWind });
        Assert.Equal(L("5"), RiteRules.MovementOf(wind.State, A(1)));
        wind.Do(new EndActivation(Seat.One));
        Assert.Null(wind.State.Boost);
    }

    [Fact]
    [Trait("Rule", "U204: Wrathful Cherub Face: beside it an enemy can only Retreat, unless it has FEAR")]
    public void TheCherubOverawes()
    {
        var play = Table(Blade, Blade with { Perks = Perks.CherubFace }, "5.1");
        play.Refused(new FightModel(Seat.One, A(1), B(1)), ReasonCode.ActionExcluded);
        play.Do(new EndActivation(Seat.One));
        Assert.NotEmpty(Try(Table(Blade with { Traits = ModelTraits.Fear }, Blade with { Perks = Perks.CherubFace }, "5.1"), new FightModel(Seat.One, A(1), B(1))));
    }

    [Fact]
    [Trait("Rule", "U204: Cruel Helmet: set up Down; Smokescreen: -1 DICE across its quarter; both set as the match begins")]
    public void SomeKitActsAsTheMatchBegins()
    {
        var play = new BoardPlay(3, id => Rifle with { Perks = id == A(1) || id == B(1) ? Perks.StartsDown | Perks.Smokescreen : Perks.None }).ToActivation();
        Assert.Equal(ModelStatus.Down, play.M(A(1)).Status);
        Assert.NotEqual(0, play.State.SmokeQuarters);
    }

    [Fact]
    [Trait("Rule", "U205: Vengeful Scripture is an ACTION of its own: made while engaged, beside a Shoot ACTION; +1 per BLOOD MARKER")]
    public void ScriptureIsRead()
    {
        var word = new Shoot(Seat.One, A(1), B(1)) { Weapon = ModelProfile.WordWeapon };
        var play = Table(Rifle with { Rites = Rites.VengefulScripture, RangedDice = 2 }, Rifle, "5.1", before: p => p.Mark(B(1), 2));
        play.Refused(new Shoot(Seat.One, A(1), B(1)), ReasonCode.AttackerEngaged);
        play.Do(word, 4, 4, 1, 1);
        var events = play.Do(new SpendMarkers(Seat.One, 0), 1, 1).Events;
        // +1 DICE of its own and +1 within 9"; its Ranged +2 is not used.
        Assert.Equal(2, play.Log.OfType<RangedSuccessRolled>().Single().Check.NetDice);
        Assert.Equal(2, events.OfType<InjuryRolled>().Single().Injury.Modifier);
        Table(Rifle, Rifle).Refused(word, ReasonCode.NoRangedWeapon);
    }

    [Fact]
    [Trait("Rule", "U205: Divine Judgement: Out of Action is Down; Price of Greed: +1 INJURY DICE for each -1 of Armour")]
    public void WordsThatWound()
    {
        var word = new Shoot(Seat.One, A(1), B(1)) { Weapon = ModelProfile.WordWeapon };
        var judged = Table(Rifle with { Rites = Rites.DivineJudgement }, Rifle);
        Assert.Equal(InjuryOutcome.Down, judged.Do(word, 4, 4, 6, 6).Events.OfType<InjuryRolled>().Single().Result);
        judged.Do(new Shoot(Seat.One, A(1), B(1)), 1, 2);
        var greed = Try(Table(Rifle with { Rites = Rites.PriceOfGreed }, new ModelProfile(L("6"), L("0.5"), L("24"), armour: -2)), word);
        Assert.True(greed.OfType<RangedSuccessRolled>().Single().Check.Risky);
        Assert.Equal(2, greed.OfType<InjuryRolled>().Single().Injury.NetDice);
    }

    [Fact]
    [Trait("Rule", "U204, U205: whole bot matches with the battlekit and ACTIONs spread over both warbands")]
    public void BotMatchesWithTheNewKitEnd()
    {
        var warbands = Content.Load(Content.MeleePath()).ToList();
        var failures = new List<string>();
        var seen = new HashSet<string>();
        Rites[] rites = [Rites.SpeakBlessing, Rites.GodIsWithUs | Rites.BlessedPsalm, Rites.Arise | Rites.WindAmulet, Rites.AwaySerpents | Rites.PriceOfGreed, Rites.GoeticGaze | Rites.DivineJudgement, Rites.BreakVessel | Rites.VengefulScripture, Rites.DieselEngine | Rites.DayOfHisWrath];
        Perks[] perks = [Perks.AltarBearer, Perks.StartsDown, Perks.GreatBanner, Perks.BeastCloak, Perks.DesertWind, Perks.Smokescreen, Perks.LuckySilver, Perks.CherubFace, Perks.Companion];
        for (var seed = 1; seed <= 60; seed++)
        {
            var mixed = warbands.Select((w, wi) => w with
            {
                Models = [.. w.Models.Select((m, i) => m with { Profile = m.Profile with { Rites = rites[(i + seed + wi) % rites.Length], Perks = perks[(i * 2 + seed + wi) % perks.Length] } })],
            }).ToList();
            var result = Runner.Run(seed, mixed);
            if (!result.Terminal)
            {
                failures.Add(result.Describe());
            }
            seen.UnionWith(result.Log.Select(e => e switch
            {
                SelfActionRolled { Succeeded: true } s => $"{s.Action}",
                RiteUsed r => $"{r.Rite}",
                RangedAttackDeclared { Weapon: ModelProfile.WordWeapon } => "Word",
                MoraleCheckRolled { Check.Automatic: true } => "Banner",
                _ => "",
            }));
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        string[] expected = ["SpeakBlessing", "GodIsWithUs", "Arise", "AwaySerpents", "GoeticGaze", "BlessedPsalm", "BreakVessel", "WindAmulet", "DieselEngine", "Word", "Banner"];
        Assert.All(expected, e => Assert.Contains(e, seen));
    }
}
