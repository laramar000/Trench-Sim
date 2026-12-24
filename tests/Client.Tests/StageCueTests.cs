using Client.Core;
using Rules.Core;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Client.Tests;

// Animation suite (docs/animation-suite.md): what a model is really doing and with what class of weapon, for the page's motions.
public class StageCueTests
{
    private static readonly ModelId A = new("a1");
    private static readonly ModelId B = new("b1");

    private static StageAct? Act(GameEvent e, params GameEvent[] before)
    {
        var cues = new StageCues();
        foreach (var b in before)
        {
            Assert.Empty(cues.Next(b, MatchState.None));
        }
        return cues.Next(e, MatchState.None).SingleOrDefault()?.Act;
    }

    private static ModelMoved Moved(MoveKind kind) => new(A, kind, [new Point2(Length.Parse("1"), Length.Parse("1"))], Length.Parse("1"));
    private static SideClimbDeclared Side(bool jump) => new(A, MoveKind.Move, [new Point2(Length.Parse("1"), Length.Parse("1"))]) { Jump = jump };

    [Fact]
    public void AMoveIsWhatItWasDeclaredAs()
    {
        Assert.Equal(StageAct.Move, Act(Moved(MoveKind.Move)));
        Assert.Equal(StageAct.Dash, Act(Moved(MoveKind.Dash)));
        Assert.Equal(StageAct.Climb, Act(Moved(MoveKind.Move), Side(jump: false)));
        Assert.Equal(StageAct.Jump, Act(Moved(MoveKind.Dash), Side(jump: true)));
        // A climb that failed is over with the activation: the next move is a move.
        Assert.Equal(StageAct.Move, Act(Moved(MoveKind.Move), Side(jump: false), new ActivationEnded(A, ActivationEndReason.Voluntary)));
    }

    [Fact]
    public void ActionsAndTheEndOfAnActivationHaveTheirOwn()
    {
        Assert.Equal(StageAct.Reload, Act(new ActivationEnded(A, ActivationEndReason.Reload)));
        Assert.Equal(StageAct.Falter, Act(new ActivationEnded(A, ActivationEndReason.RiskyFailure)));
        Assert.Null(Act(new ActivationEnded(A, ActivationEndReason.Voluntary)));
        Assert.Equal(StageAct.Aim, Act(new SelfActionDeclared(A, SelfActionKind.Aim)));
        Assert.Equal(StageAct.Hide, Act(new SelfActionDeclared(A, SelfActionKind.Hide)));
        Assert.Equal(StageAct.Cast, Act(new SpellCast(A, SpellKind.BlackHeart, 1, [])));
        Assert.Equal(new StageCue(B, StageAct.Hexed, A), Assert.Single(new StageCues().Next(new HexTaken(A, SpellKind.ExquisitePain, B, false), MatchState.None)));
    }

    [Fact]
    public void ADropIsCuedOnlyWhenItFalls()
    {
        Assert.Equal(StageAct.Plunge, Act(new JumpMissed(A, "x", new Point2(Length.Parse("1"), Length.Parse("1")), Length.Parse("4")), Side(jump: true)));
        Assert.True(StageCues.HoldOf(StageAct.Plunge) > 0);
        var roll = new SuccessRollResult(new RollRecord([4, 3], [4, 3]), 0, risky: false);
        Assert.Null(Act(new LedgeRolled(A, roll)));
        Assert.Equal(StageAct.Plunge, Act(new LedgeRolled(A, roll) { Landing = new Point2(Length.Parse("1"), Length.Parse("1")) }));
    }

    private static ModelProfile Gun(WeaponKeywords keywords = WeaponKeywords.None) =>
        new(Length.Parse("6"), Length.Parse("0.5"), Length.Parse("24")) { RangedWeaponKeywords = keywords };

    [Fact]
    public void AWeaponIsClassedByWhatItDoes()
    {
        WeaponClass Shot(WeaponKeywords k) => StageCues.OfWeapon(Gun(k), AttackKind.Ranged);
        Assert.Equal(WeaponClass.Rifle, Shot(WeaponKeywords.None));
        Assert.Equal(WeaponClass.Pistol, Shot(WeaponKeywords.Pistol));
        Assert.Equal(WeaponClass.Shotgun, Shot(WeaponKeywords.Shotgun));
        Assert.Equal(WeaponClass.Heavy, Shot(WeaponKeywords.Heavy));
        Assert.Equal(WeaponClass.Automatic, Shot(WeaponKeywords.Heavy | WeaponKeywords.Automatic3));
        Assert.Equal(WeaponClass.Flamethrower, Shot(WeaponKeywords.Fire));
        Assert.Equal(WeaponClass.Launcher, StageCues.OfWeapon(Gun() with { RangedWeaponBlast = 2 }, AttackKind.Ranged));
        Assert.Equal(WeaponClass.Grenade, StageCues.OfWeapon(Gun(), AttackKind.Ranged, ModelProfile.GrenadeWeapon));
        Assert.Equal(WeaponClass.Unarmed, StageCues.OfWeapon(Gun(), AttackKind.Melee));
        ModelProfile Club(WeaponKeywords k) => new(Length.Parse("6"), Length.Parse("0.5"), Length.Parse("0"), hasMeleeWeapon: true) { MeleeWeaponKeywords = k };
        Assert.Equal(WeaponClass.Blade, StageCues.OfWeapon(Club(WeaponKeywords.None), AttackKind.Melee));
        Assert.Equal(WeaponClass.HeavyMelee, StageCues.OfWeapon(Club(WeaponKeywords.Heavy), AttackKind.Melee));
    }

    // In the simulated matches every model that travels has a cue, and a match that is won is won by someone.
    [Fact]
    public void RealMatchesAreCuedAllTheWay()
    {
        var weapons = new HashSet<WeaponClass>();
        foreach (var (_, log) in ClientCoreTests.Matches.Value.Take(8))
        {
            var cues = new StageCues();
            var resolutions = new ResolutionLog();
            var seq = 0;
            var state = MatchState.None;
            foreach (var e in log)
            {
                state = Reducer.Apply(state, e);
                var now = cues.Next(e, state);
                resolutions.Add(++seq, e, state.Setup);
                var weapon = cues.WeaponOf(e, state.Setup, resolutions.ActionAt(seq)?.Actor, resolutions.AttackAt(seq).Kind, resolutions.AttackAt(seq).Weapon);
                if (weapon is { } w)
                {
                    weapons.Add(w);
                }
                // An attack has a weapon, and a move after it does not.
                Assert.True(e is not (RangedAttackDeclared or MeleeAttackDeclared) || weapon is not null);
                Assert.True(e is not ModelMoved || weapon is null);
                Assert.Equal(now.Count, now.Select(c => c.Model).Distinct().Count());
                if (e is ModelMoved or ChargeMoved)
                {
                    Assert.Single(now);
                }
                if (e is MatchEnded { Winner: { } winner })
                {
                    Assert.Equal(state.Models.Count(m => m.Seat == winner && m.Status == ModelStatus.Standing && m.Position is not null), now.Count(c => c.Act == StageAct.Victory));
                }
            }
        }
        Assert.NotEmpty(weapons);
    }
}
