using Rules.Core.Events;
using Rules.Core.State;

namespace Client.Core;

// Animation suite (docs/animation-suite.md): what each model an event names is really doing, and with what kind of weapon, so
// the battlefield can pick the right motion for a beat of the Choreography (a dash is not a walk, a spell not a shot, a hammer
// not a knife). Read only from the server's events and setup. Display only: nothing here decides or times anything.
public enum StageAct
{
    // Getting about.
    Move,
    Dash,
    Climb,
    Jump,
    Retreat,
    Charge,
    Dive,
    Plunge,     // drops: a jump that fell short, a grip on a ledge that gave
    Vanish,
    Driven,     // moved by another's power: a puppet, a lure
    StandUp,

    // ACTIONS and attacks.
    Aim,
    Hide,
    Fortify,
    Ram,
    SetMine,
    Defuse,
    Treat,
    LayHands,
    Command,    // calls its friends, or drives another on
    Pray,
    Work,       // at a relic, a wagon's door, supplies
    Reload,
    Cast,
    Falter,     // a RISKY roll failed: the activation is over
    Sanctify,   // over a friend's weapon
    Torture,    // on a friend
    Barricade,  // sets one up
    Detonate,   // sets off what it carries
    Broken,     // a prayer or a rite that failed

    // What is done to it, and how the day goes.
    Guard,      // takes a hit meant for another
    Hexed,
    Blessed,
    Mended,     // a wound tended, with success
    Warded,     // saved by a charm
    Bled,       // rained on with blood
    Scorched,   // struck by a burning light
    Shaken,
    Steadied,
    Flee,
    Victory,
    Defeat,
}

public enum WeaponClass
{
    Unarmed,
    Blade,
    HeavyMelee,
    Pistol,
    Rifle,
    Automatic,
    Shotgun,
    Heavy,
    Launcher,
    Flamethrower,
    Grenade,
    Rite,       // an attack spoken, not fired
}

// Other: the model it is done to or with, when the event names one.
// From and To: the places of a model that is suddenly elsewhere (it did not travel a path), else null.
public sealed record StageCue(ModelId Model, StageAct Act, ModelId? Other = null, TablePoint? From = null, TablePoint? To = null);

public sealed class StageCues
{
    // A climb or a jump is declared, then rolled, and only then travelled: what each move under way began as.
    private readonly Dictionary<ModelId, StageAct> _under = [];

    // What the last to travel did, for a move a mine halted and that goes on; and the last weapon fired, for its reload.
    private StageAct _going;
    private WeaponClass? _fired;

    // Whose prayer or rite has just failed: the end of its activation that follows says nothing new.
    private ModelId? _broken;

    public void Clear()
    {
        _under.Clear();
        _going = StageAct.Move;
        _fired = null;
        _broken = null;
    }

    // The cues of one event; every event must come, in the server's order. after: the state just after it.
    public IReadOnlyList<StageCue> Next(GameEvent e, MatchState after)
    {
        ArgumentNullException.ThrowIfNull(e);
        ArgumentNullException.ThrowIfNull(after);
        switch (e)
        {
            case SideClimbDeclared c:
                _under[c.Model] = c.Jump ? StageAct.Jump : StageAct.Climb;
                return [];
            case DiveDeclared d:
                _under[d.Model] = StageAct.Dive;
                return [];
            case ModelMoved m:
                return [new(m.Model, _going = _under.Remove(m.Model, out var how) ? how : m.Kind == MoveKind.Dash ? StageAct.Dash : StageAct.Move)];
            case ChargeMoved c:
                return [new(c.Model, _going = _under.Remove(c.Model, out var way) ? way : StageAct.Charge, c.Target)];
            case ChargeCarriedOn c:
                return [new(c.Model, _going = StageAct.Charge, c.Target)];
            case MoveResumed m:
                return [new(m.Model, _going)];
            case ActivationEnded a:
                _under.Remove(a.Model);
                return a.Reason switch
                {
                    ActivationEndReason.Reload => [new(a.Model, StageAct.Reload)],
                    ActivationEndReason.RiskyFailure when !Silent(a.Model) => [new(a.Model, StageAct.Falter)],
                    _ => [],
                };
            case RetreatResolved { Moved: true } r:
                return [new(r.Model, _going = StageAct.Retreat)];
            case JumpMissed j:
                _under.Remove(j.Model);
                return [new(j.Model, StageAct.Plunge)];
            case LedgeRolled { Landing: not null } l:
                return [new(l.Model, StageAct.Plunge)];
            case ModelVanished v:
                return [new(v.Model, StageAct.Vanish, From: TablePoint.Of(v.From), To: TablePoint.Of(v.At))];
            case TimeSlipped t:
                return [new(t.Model, StageAct.Vanish, From: TablePoint.Of(t.From), To: TablePoint.Of(t.At))];
            case TimeSplit t:
                return [new(t.Model, StageAct.Vanish, From: TablePoint.Of(t.From), To: TablePoint.Of(t.At))];
            case PuppetMoved p when p.At != p.From:
                return [new(p.Model, StageAct.Driven, From: TablePoint.Of(p.From), To: TablePoint.Of(p.At))];
            case LureMoved l when l.At != l.From:
                return [new(l.Model, StageAct.Driven, l.Caster, TablePoint.Of(l.From), TablePoint.Of(l.At))];
            case HitTakenByGuard g:
                return [new(g.Guard, StageAct.Guard, g.Target)];
            case ModelStoodUp s:
                return [new(s.Model, StageAct.StandUp)];
            case SelfActionDeclared s when Of(s.Action) is { } act:
                return [new(s.Model, act, s.Target == s.Model ? null : s.Target)];
            case TreatDeclared t:
                return [new(t.Model, StageAct.Treat, t.Target == t.Model ? null : t.Target)];
            case TreatRolled { Treated: true } t:
                return [new(t.Target, StageAct.Mended, t.Model == t.Target ? null : t.Model)];
            case SelfActionRolled r:
                return Outcome(r);
            case TalismanUsed t:
                return [new(t.Model, StageAct.Warded)];
            case CharmUsed c:
                return [new(c.Model, StageAct.Warded)];
            case FiendChosen f:
                return [new(f.Caster, StageAct.Command, f.Fiend)];
            case RiteUsed { At: null } r:
                return [new(r.Model, r.Rite == Rites.BlessedPsalm ? StageAct.Pray : StageAct.Work)];
            case BloodRained b:
                return [.. b.Targets.Except(b.Warded).Distinct().Select(t => new StageCue(t, StageAct.Bled, b.Caster))];
            case SamaelBurned s:
                return [new(s.Target, StageAct.Scorched, s.Caster)];
            case SpellCast s:
                return [new(s.Caster, StageAct.Cast)];
            case HexTaken h:
                return [new(h.Target, h.Blessing ? StageAct.Blessed : StageAct.Hexed, h.Caster)];
            case WarbandShaken w:
                return All(after, w.Seat, StageAct.Shaken);
            case WarbandRecovered w:
                return All(after, w.Seat, StageAct.Steadied);
            case WarbandFled w:
                return All(after, w.Seat, StageAct.Flee);
            case MatchEnded { Winner: { } winner }:
                return [.. All(after, winner, StageAct.Victory), .. All(after, winner == Seat.One ? Seat.Two : Seat.One, StageAct.Defeat)];
            default:
                return [];
        }
    }

    // Seconds the battlefield waits for something a model does that has no beat of its own (0: it plays beside what follows).
    // Give an act a hold only together with a motion worth watching: Choreography lays it before the next line.
    public static double HoldOf(StageAct act) => act switch
    {
        StageAct.Cast => 0.55,
        StageAct.Plunge => 0.35,
        StageAct.Pray or StageAct.Command or StageAct.Sanctify or StageAct.Torture or StageAct.Work => 0.6,
        StageAct.Treat or StageAct.LayHands => 0.55,
        StageAct.Barricade => 0.7,
        StageAct.Detonate or StageAct.Vanish or StageAct.Driven => 0.5,
        StageAct.Guard or StageAct.Hexed => 0.3,
        _ => 0,
    };

    // Whether a model turns to the other one before it does this (it does something to them, not they to it).
    public static bool Faces(StageAct act) => act is StageAct.Cast or StageAct.Pray or StageAct.Command or StageAct.Sanctify or StageAct.Torture or StageAct.Treat or StageAct.LayHands;

    // What an ACTION's roll shows: on the one it was for when it worked, on the one who tried when a prayer or a rite did not.
    private List<StageCue> Outcome(SelfActionRolled r)
    {
        var act = Of(r.Action);
        if (!r.Succeeded)
        {
            if (act is not (StageAct.Cast or StageAct.Pray or StageAct.LayHands or StageAct.Sanctify or StageAct.Command))
            {
                return [];
            }
            _broken = r.Model;
            return [new(r.Model, StageAct.Broken)];
        }
        return r.Target is not { } target ? [] : r.Action switch
        {
            SelfActionKind.LayingOnHands or SelfActionKind.Mend or SelfActionKind.Medicine or SelfActionKind.Cure or SelfActionKind.Revive or SelfActionKind.Arise => [new(target, StageAct.Mended, target == r.Model ? null : r.Model)],
            SelfActionKind.SpeakBlessing or SelfActionKind.GodIsWithUs or SelfActionKind.SacramentHit or SelfActionKind.SacramentBurst or SelfActionKind.SacramentWound => [new(target, StageAct.Blessed, r.Model)],
            SelfActionKind.GoeticGaze or SelfActionKind.AwaySerpents => [new(target, StageAct.Hexed, r.Model)],
            _ => [],
        };
    }

    private bool Silent(ModelId model)
    {
        var said = _broken == model;
        _broken = null;
        return said;
    }

    private static List<StageCue> All(MatchState state, Seat seat, StageAct act) =>
        [.. state.Models.Where(m => m.Seat == seat && m.Status == ModelStatus.Standing && m.Position is not null).Select(m => new StageCue(m.Id, act))];

    // Every ACTION a model takes on its own; one this does not know has no cue of its own (it plays as its beat says).
    private static StageAct? Of(SelfActionKind action) => action switch
    {
        SelfActionKind.Aim => StageAct.Aim,
        SelfActionKind.Hide => StageAct.Hide,
        SelfActionKind.Fortify => StageAct.Fortify,
        SelfActionKind.Ram => StageAct.Ram,
        SelfActionKind.SetMine => StageAct.SetMine,
        SelfActionKind.Defuse => StageAct.Defuse,
        SelfActionKind.Mend or SelfActionKind.Medicine or SelfActionKind.Cure or SelfActionKind.Revive => StageAct.Treat,
        SelfActionKind.LayingOnHands => StageAct.LayHands,
        SelfActionKind.EnforcedOrthodoxy or SelfActionKind.PuppetMaster or SelfActionKind.Loudspeakers or SelfActionKind.VoiceOfGod => StageAct.Command,
        SelfActionKind.SpeakBlessing or SelfActionKind.GodIsWithUs or SelfActionKind.Arise or SelfActionKind.AwaySerpents => StageAct.Pray,
        SelfActionKind.ElementFire or SelfActionKind.ElementGas or SelfActionKind.ElementShrapnel or SelfActionKind.GoeticGaze or SelfActionKind.GoeticPortal => StageAct.Cast,
        SelfActionKind.ClaimRelic or SelfActionKind.UnlockWagon or SelfActionKind.DrawSupplies => StageAct.Work,
        SelfActionKind.SacramentHit or SelfActionKind.SacramentBurst or SelfActionKind.SacramentWound => StageAct.Sanctify,
        SelfActionKind.Torture => StageAct.Torture,
        SelfActionKind.SetBarricade => StageAct.Barricade,
        SelfActionKind.TriggerMine => StageAct.Detonate,
        _ => null,
    };

    // The class of the weapon an event is about, by what the setup says it does (no names are kept): an attack's own events
    // have the attack's, a RELOAD that of the last shot; null for everything else (a move after a shot, a mine). attacker, kind
    // and weapon: the attack's (ResolutionLog). Every event must come, in the server's order.
    public WeaponClass? WeaponOf(GameEvent e, MatchSetup? setup, ModelId? attacker, AttackKind? kind, int weapon)
    {
        if (e is ActivationEnded { Reason: ActivationEndReason.Reload })
        {
            return _fired;
        }
        if (e is not (RangedAttackDeclared or RangedSuccessRolled or PointAttackDeclared or PointSuccessRolled or AttackScattered or ScatterMissed or BlastHit or PointBlastHit
                or MeleeAttackDeclared or MeleeSuccessRolled or InjuryRolled)
            || kind is not { } attack || attacker is not { } by || setup?.ProfileOf(by) is not { } profile)
        {
            return null;
        }
        var made = OfWeapon(weapon > 0 && profile.Has(attack, weapon) ? profile.Using(attack, weapon) : profile, attack, weapon);
        _fired = attack == AttackKind.Ranged ? made : _fired;
        return made;
    }

    public static WeaponClass OfWeapon(ModelProfile armed, AttackKind kind, int weapon = 0)
    {
        ArgumentNullException.ThrowIfNull(armed);
        var keywords = armed.AttackKeywords(kind);
        bool Has(WeaponKeywords any) => (keywords & any) != 0;
        if (kind == AttackKind.Melee)
        {
            return Has(WeaponKeywords.Heavy) || armed.MeleeWeaponInjuryDice + armed.MeleeInjuryModifier >= 2 ? WeaponClass.HeavyMelee
                : armed.HasMeleeWeapon || armed.RangedAlsoMelee ? WeaponClass.Blade
                : WeaponClass.Unarmed;
        }
        return weapon == ModelProfile.GrenadeWeapon ? WeaponClass.Grenade
            : Has(WeaponKeywords.Spoken) ? WeaponClass.Rite
            : Has(WeaponKeywords.Fire | WeaponKeywords.Flamethrower) && armed.RangedWeaponBlast == 0 ? WeaponClass.Flamethrower
            : armed.RangedWeaponBlast > 0 ? WeaponClass.Launcher
            : Has(WeaponKeywords.Shotgun) ? WeaponClass.Shotgun
            : Has(WeaponKeywords.Pistol) ? WeaponClass.Pistol
            : Has(WeaponKeywords.Automatic2 | WeaponKeywords.Automatic3 | WeaponKeywords.Twice | WeaponKeywords.FullAuto) ? WeaponClass.Automatic
            : Has(WeaponKeywords.Heavy) ? WeaponClass.Heavy
            : WeaponClass.Rifle;
    }
}
