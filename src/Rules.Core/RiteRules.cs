using System.Collections.Immutable;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// Rules 1.1 (U204, U205): the ACTIONs and one-off uses that abilities and battlekit give (Rites): when they may be taken
// and what they do. The reducer and Decide's checks ask here.
public static class RiteRules
{
    public const string Ref = "1.1";

    public static bool Has(MatchState state, ModelId model, Rites rite) => state.Setup?.ProfileOf(model) is { } p && ((p.Rites & rite) != 0 || rite == Rites.Together && GearRules.Follows(state, model));

    // ---- Rolled ACTIONs with a target (SelfActionKind) ----

    public static Rites RiteOf(SelfActionKind action) => action switch
    {
        SelfActionKind.SpeakBlessing => Rites.SpeakBlessing,
        SelfActionKind.GodIsWithUs => Rites.GodIsWithUs,
        SelfActionKind.Arise => Rites.Arise,
        SelfActionKind.AwaySerpents => Rites.AwaySerpents,
        SelfActionKind.GoeticGaze => Rites.GoeticGaze,
        SelfActionKind.Torture => Rites.Torture,
        SelfActionKind.TriggerMine => Rites.TriggerMine,
        SelfActionKind.SetBarricade => Rites.SetBarricade,
        SelfActionKind.SacramentHit or SelfActionKind.SacramentBurst or SelfActionKind.SacramentWound => Rites.Sacrament,
        SelfActionKind.Medicine or SelfActionKind.Cure or SelfActionKind.Revive => Rites.Medicine,
        SelfActionKind.VoiceOfGod => Rites.VoiceOfGod,
        SelfActionKind.GoeticPortal => Rites.GoeticPortal,
        _ => Rites.None,
    };

    internal static ActionsTaken FlagOf(SelfActionKind action) => action switch
    {
        SelfActionKind.SpeakBlessing => ActionsTaken.SpeakBlessing,
        SelfActionKind.GodIsWithUs => ActionsTaken.GodIsWithUs,
        SelfActionKind.Arise => ActionsTaken.Arise,
        SelfActionKind.AwaySerpents => ActionsTaken.AwaySerpents,
        SelfActionKind.Torture => ActionsTaken.Fight,
        SelfActionKind.TriggerMine => ActionsTaken.TriggerMine,
        SelfActionKind.SetBarricade => ActionsTaken.SetBarricade,
        SelfActionKind.SacramentHit or SelfActionKind.SacramentBurst or SelfActionKind.SacramentWound => ActionsTaken.Sacrament,
        SelfActionKind.Medicine or SelfActionKind.Cure or SelfActionKind.Revive => ActionsTaken.Medicine,
        SelfActionKind.VoiceOfGod => ActionsTaken.VoiceOfGod,
        SelfActionKind.GoeticPortal => ActionsTaken.GoeticPortal,
        _ => ActionsTaken.GoeticGaze,
    };

    internal static bool IsRisky(SelfActionKind action) => action is SelfActionKind.GodIsWithUs or SelfActionKind.Arise or SelfActionKind.AwaySerpents or SelfActionKind.TriggerMine or SelfActionKind.SetBarricade
        or SelfActionKind.SacramentHit or SelfActionKind.SacramentBurst or SelfActionKind.SacramentWound or SelfActionKind.VoiceOfGod or SelfActionKind.GoeticPortal;

    // Away, Serpents! is harder against a base of 40 mm or larger.
    internal static int Penalty(MatchState state, SelfActionKind action, ModelId? target) =>
        action == SelfActionKind.AwaySerpents && target is { } t && Reducer.LargeBase(state, t) ? 1
        : GearRules.ActionPenalty(state, action);

    // Why that ACTION cannot be taken at that model now, or null.
    public static string? Refusal(MatchState state, ModelState model, SelfActionKind action, ModelId? targetId)
    {
        if (Untargeted(action))
        {
            return targetId is not null ? "That has no target." : GearRules.ActionRefusal(state, model, action, model);
        }
        if (targetId is not { } id || state.FindModel(id) is not { Position: not null } target || target.Status == ModelStatus.OutOfAction)
        {
            return "That ACTION needs a target on the battlefield.";
        }
        var self = target.Id == model.Id;
        if (!self && target.Seat == model.Seat && action != SelfActionKind.VoiceOfGod && PerkRules.Shunned(state, target))
        {
            return GearRules.ShunnedText;
        }
        switch (action)
        {
            case SelfActionKind.Torture or SelfActionKind.SacramentHit or SelfActionKind.SacramentBurst or SelfActionKind.SacramentWound
                or SelfActionKind.Medicine or SelfActionKind.Cure or SelfActionKind.Revive or SelfActionKind.VoiceOfGod:
                return GearRules.ActionRefusal(state, model, action, target);
            case SelfActionKind.SpeakBlessing or SelfActionKind.GodIsWithUs:
                var reach = action == SelfActionKind.SpeakBlessing ? 12 : 6;
                return target.Seat != model.Seat || self && action == SelfActionKind.SpeakBlessing ? "The target must be a friendly model."
                    : target.BlessingMarkers >= BloodMarkers.Max ? "That model has all the BLESSING MARKERS it can hold."
                    : Within(state, model, target, reach) ? null : $"The target must be within {reach}\".";
            case SelfActionKind.Arise:
                return target.Seat != model.Seat ? "The target must be a friendly model."
                    : target.Status != ModelStatus.Down && Removable(state, model, target) == 0 ? "That model is standing and has no marker to remove."
                    : Within(state, model, target, 3) ? null : "The target must be within 3\".";
            case SelfActionKind.AwaySerpents:
                return target.Seat == model.Seat ? "The target must be an enemy model."
                    : target.Status != ModelStatus.Standing ? "That model is Down already."
                    : Within(state, model, target, 12) ? null : "The target must be within 12\".";
            default:
                return target.Seat == model.Seat ? "The target must be an enemy model."
                    : target.BloodMarkers >= BloodMarkers.Max ? "That model has all the BLOOD MARKERS it can hold."
                    : !Within(state, model, target, 24) ? "The target must be within 24\"."
                    : Sees(state, model, target) ? null : "The target is not in the model's Line of Sight.";
        }
    }

    internal static bool Untargeted(SelfActionKind action) => action is SelfActionKind.TriggerMine or SelfActionKind.SetBarricade or SelfActionKind.GoeticPortal;

    internal static bool Within(MatchState state, ModelState a, ModelState b, int inches) =>
        a.Id == b.Id || Board.BodyOf(state, a) is { } from && Board.BodyOf(state, b) is { } to && Measure.IsWithin(from, to, Length.FromInches(inches));

    internal static bool Sees(MatchState state, ModelState a, ModelState b) =>
        Cover.Of(Board.ScenarioOf(state)!.Battlefield, Board.BodyOf(state, a)!, Board.BodyOf(state, b)!).Sight.Visibility != Visibility.None;

    // How many markers Arise and be Healed! could take off the model (at most a D3's 3).
    internal static int Removable(MatchState state, ModelState healer, ModelState target) =>
        Math.Min(3, (Reducer.MarkersLocked(state, target, healer.Seat) ? 0 : target.BloodMarkers) + target.InfectionMarkers);

    // What a Success does. `removed`: the D3 of an Arise and be Healed!, never more than the model has.
    internal static MatchState Succeed(MatchState state, SelfActionRolled e)
    {
        if (GearRules.ActionDone(state, e) is { } done)
        {
            return done;
        }
        var target = state.FindModel(e.Target!.Value)!;
        switch (e.Action)
        {
            case SelfActionKind.SpeakBlessing or SelfActionKind.GodIsWithUs:
                return PerkRules.Bless(state, target.Id);
            case SelfActionKind.Arise:
                var blood = Reducer.MarkersLocked(state, target, state.FindModel(e.Model)!.Seat) ? 0 : Math.Min(target.BloodMarkers, e.Removed);
                return TurnRules.WithModel(state, target with
                {
                    Status = ModelStatus.Standing,
                    BloodMarkers = target.BloodMarkers - blood,
                    InfectionMarkers = target.InfectionMarkers - (e.Removed - blood),
                });
            case SelfActionKind.AwaySerpents:
                return TurnRules.WithModel(state, target with { Status = ModelStatus.Down });
            default:
                return Reducer.BleedFrom(state, target, e.Check.Outcome == SuccessOutcome.CriticalSuccess ? 2 : 1);
        }
    }

    // Every use of the active model's rites the rules accept now, each kind's targets nearest first (the client's buttons,
    // the bot, and whether an activation has anything left to do).
    public static IEnumerable<Command> Open(MatchState state, Seat seat, ModelId active)
    {
        if (state.Setup?.ProfileOf(active) is not { } profile || profile is { Rites: Rites.None, Gear: Gear.None } && !GearRules.Follows(state, active) || state.FindModel(active)?.Position is not { } at)
        {
            yield break;
        }
        var near = state.Models.Where(m => m.Position is not null).OrderBy(m => Away(m.Position!.Value, at)).ThenBy(m => m.Id.Value, StringComparer.Ordinal).ToList();
        // Rules 1.1 (U213): a Gas Censer's Cloud of Gas.
        if (GearRules.CloudWeapon(profile) is { } censer
            && new ShootPoint(seat, active, at) { Weapon = censer } is var cloud && TurnSequence.Check(state, cloud) is null)
        {
            yield return cloud;
        }
        foreach (var action in Rolled.Where(a => profile.Rites.HasFlag(RiteOf(a))))
        {
            foreach (var target in Untargeted(action) ? [null] : near.Select(m => (ModelId?)m.Id))
            {
                if (new TakeSelfAction(seat, active, action) { Target = target } is var command && TurnSequence.Check(state, command) is null)
                {
                    yield return command;
                }
            }
        }
        foreach (var rite in Unrolled.Where(r => Has(state, active, r)))
        {
            foreach (var target in Aimed(rite) ? near.Select(m => (ModelId?)m.Id) : [null])
            {
                if (new UseRite(seat, active, rite) { Target = target } is var command && TurnSequence.Check(state, command) is null)
                {
                    yield return command;
                }
            }
        }
        if (WordOf(profile.Rites) is not null)
        {
            foreach (var target in near)
            {
                if (new Shoot(seat, active, target.Id) { Weapon = ModelProfile.WordWeapon } is var command && TurnSequence.Check(state, command) is null)
                {
                    yield return command;
                }
            }
        }
    }

    private static readonly SelfActionKind[] Rolled = [SelfActionKind.SpeakBlessing, SelfActionKind.GodIsWithUs, SelfActionKind.Arise, SelfActionKind.AwaySerpents, SelfActionKind.GoeticGaze,
        SelfActionKind.Torture, SelfActionKind.TriggerMine, SelfActionKind.SetBarricade, SelfActionKind.SacramentHit, SelfActionKind.SacramentWound, SelfActionKind.SacramentBurst,
        SelfActionKind.Revive, SelfActionKind.Medicine, SelfActionKind.Cure, SelfActionKind.VoiceOfGod, SelfActionKind.GoeticPortal];
    private static readonly Rites[] Unrolled = [Rites.BlessedPsalm, Rites.BreakVessel, Rites.DieselEngine, Rites.WindAmulet, Rites.Overdrive, Rites.SelfSacrifice, Rites.HoldFire,
        Rites.PlaceAltar, Rites.Detonate, Rites.Shove, Rites.Together, Rites.Drag];

    private static double Away(Point2 a, Point2 b) => Math.Pow(a.X.Thousandths - b.X.Thousandths, 2) + Math.Pow(a.Y.Thousandths - b.Y.Thousandths, 2);

    // ---- Not rolled (UseRite) ----

    // Whether that use has a target.
    private static bool Aimed(Rites rite) => rite is Rites.BlessedPsalm or Rites.HoldFire or Rites.Shove or Rites.Together or Rites.Drag;

    // Why that use is not possible now, or null.
    public static string? UseRefusal(MatchState state, ModelState model, Rites rite, ModelId? targetId)
    {
        if (!Aimed(rite) && targetId is not null)
        {
            return "That has no target.";
        }
        if (targetId is { } friendly && state.FindModel(friendly) is { } shunned && shunned.Seat == model.Seat && PerkRules.Shunned(state, shunned))
        {
            return GearRules.ShunnedText;
        }
        switch (rite)
        {
            case Rites.BlessedPsalm:
                return state.Actions.HasFlag(ActionsTaken.BlessedPsalm) ? "A Blessed Psalm ACTION can be taken only once per activation."
                    : model.BlessingMarkers == 0 ? "This model has no BLESSING MARKER to give."
                    : targetId is not { } id || state.FindModel(id) is not { Position: not null } target || target.Seat != model.Seat || target.Id == model.Id || target.Status == ModelStatus.OutOfAction
                        ? "The target must be another friendly model on the battlefield."
                    : target.BlessingMarkers >= BloodMarkers.Max ? "That model has all the BLESSING MARKERS it can hold." : null;
            case Rites.BreakVessel:
                return model.KitSpent.HasFlag(KitUses.SinVessel) ? "The Sin Vessel is broken already."
                    : model.SinMarkers >= BloodMarkers.Max ? "This model has all the SIN MARKERS it can hold." : null;
            case Rites.WindAmulet:
                return model.KitSpent.HasFlag(KitUses.WindAmulet) ? "The Wind Amulet is used once per game."
                    : state.Actions != ActionsTaken.None ? "The Wind Amulet is used before the model's first ACTION." : null;
            case Rites.DieselEngine:
                return state.Actions.HasFlag(ActionsTaken.Dash) ? "The model has Dashed already."
                    : BoostOf(state, model.Id).HasFlag(Boosts.Fired) ? "The engine is running already."
                    : PerkRules.Has(state, model.Id, Perks.NoDash) ? "This model cannot Dash." : null;
            case Rites.Overdrive:
                return BoostOf(state, model.Id).HasFlag(Boosts.Driven) ? "It is ready to fire harder already."
                    : state.Actions.HasFlag(ActionsTaken.Shoot) ? "The model has shot already."
                    : Harder(state, model) is null ? "Only a STRONG model, or one touching a friendly model, can fire that weapon harder." : null;
            case Rites.SelfSacrifice:
                return state.Struck is not { How: WeaponKeywords.Feeds } fed || state.FindModel(fed.Target) is not { Position: not null } ? "It has not just hit a model with its Viscera Cannon."
                    : fed.Fed >= 3 ? "Up to 3 BLOOD MARKERS."
                    : model.BloodMarkers >= BloodMarkers.Max ? "This model has all the BLOOD MARKERS it can hold."
                    : state.FindModel(fed.Target)!.InfectionMarkers >= BloodMarkers.Max ? "That model has all the INFECTION MARKERS it can hold." : null;
            case Rites.HoldFire:
                return targetId is not { } aimed || state.FindModel(aimed) is not { Position: not null } called || called.Seat == model.Seat ? "The target must be an enemy model on the battlefield."
                    : !TurnRules.CanActivate(called) ? "That model has activated this Turn."
                    : Sees(state, model, called) ? null : "The target is not in the model's Line of Sight.";
            case Rites.PlaceAltar or Rites.Detonate or Rites.Shove or Rites.Together or Rites.Drag:
                return GearRules.UseRefusal(state, model, rite, targetId is { } on ? state.FindModel(on) : null);
            default:
                return "That is not one of the choices on offer.";
        }
    }

    internal static MatchState Use(MatchState state, RiteUsed e)
    {
        var model = state.FindModel(e.Model)!;
        switch (e.Rite)
        {
            case Rites.BlessedPsalm:
                return PerkRules.Bless(TurnRules.WithModel(state, model with { BlessingMarkers = model.BlessingMarkers - 1 }), e.Target!.Value) with { Actions = state.Actions | ActionsTaken.BlessedPsalm };
            case Rites.BreakVessel:
                return TurnRules.WithModel(state, model with { KitSpent = model.KitSpent | KitUses.SinVessel, SinMarkers = Math.Min(BloodMarkers.Max, model.SinMarkers + 2) }) with { Actions = state.Actions | ActionsTaken.BreakVessel };
            case Rites.WindAmulet:
                return TurnRules.WithModel(state, model with { KitSpent = model.KitSpent | KitUses.WindAmulet }) with { Boost = new(e.Model, BoostOf(state, e.Model) | Boosts.Swift) };
            case Rites.Overdrive:
                return state with { Boost = new(e.Model, BoostOf(state, e.Model) | Boosts.Driven) };
            case Rites.SelfSacrifice:
                var fed = state.Struck!;
                var victim = state.FindModel(fed.Target)!;
                return Reducer.BleedFrom(TurnRules.WithModel(state, victim with { InfectionMarkers = victim.InfectionMarkers + 1 }), model, 1) with { Struck = fed with { Fed = fed.Fed + 1 } };
            case Rites.HoldFire:
                return state with { Called = e.Target };
            case Rites.PlaceAltar or Rites.Detonate or Rites.Shove or Rites.Together or Rites.Drag:
                return GearRules.Use(state, e);
            default:
                return state with { Boost = new(e.Model, BoostOf(state, e.Model) | Boosts.Fired) };
        }
    }

    // ---- A weapon fired harder (U207) ----

    private const WeaponKeywords Drivable = WeaponKeywords.FullAuto | WeaponKeywords.Excruciates | WeaponKeywords.Overcharges | WeaponKeywords.Bombards;

    // The keyword of the ranged weapon the model could fire harder now, or null.
    public static WeaponKeywords? Harder(MatchState state, ModelState model)
    {
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var helped = profile.Traits.HasFlag(ModelTraits.NegateHeavy) || Board.BodyOf(state, model) is { } body
            && state.Models.Any(m => m.Seat == model.Seat && m.Id != model.Id && Board.BodyOf(state, m) is { } friend && Measure.IsWithin(body, friend, Length.Zero));
        for (var gun = 0; gun < profile.Weapons(AttackKind.Ranged); gun++)
        {
            if ((profile.Using(AttackKind.Ranged, gun).RangedWeaponKeywords & Drivable) is not WeaponKeywords.None and var how && (helped || how is WeaponKeywords.FullAuto or WeaponKeywords.Bombards))
            {
                return how;
            }
        }
        return null;
    }

    // The weapon as the model fires it in this activation.
    public static ModelProfile Drive(MatchState state, ModelId model, ModelProfile armed) =>
        Harden(state, model, GearRules.Blest(state, model, armed));

    private static ModelProfile Harden(MatchState state, ModelId model, ModelProfile armed) =>
        !BoostOf(state, model).HasFlag(Boosts.Driven) ? armed
        : (armed.RangedWeaponKeywords & Drivable) switch
        {
            WeaponKeywords.FullAuto => armed with { RangedWeaponKeywords = armed.RangedWeaponKeywords | WeaponKeywords.Driven | WeaponKeywords.Reload | WeaponKeywords.Risky, RangedWeaponInjuryDice = armed.RangedWeaponInjuryDice + 1 },
            WeaponKeywords.Excruciates => armed with { RangedWeaponKeywords = armed.RangedWeaponKeywords | WeaponKeywords.Driven | WeaponKeywords.Reload },
            WeaponKeywords.Overcharges => armed with { RangedWeaponKeywords = armed.RangedWeaponKeywords | WeaponKeywords.Driven | WeaponKeywords.Reload, RangedWeaponBlast = 3 },
            WeaponKeywords.Bombards => armed with { RangedWeaponKeywords = (armed.RangedWeaponKeywords & ~WeaponKeywords.Automatic3) | WeaponKeywords.Driven | WeaponKeywords.Scatter, RangedWeaponBlast = 3 },
            _ => armed,
        };

    // ---- Movement for the activation ----

    public static Boosts BoostOf(MatchState state, ModelId model) => state.Boost is { } b && b.Model == model ? b.What : Boosts.None;

    // The model's Movement now, before standing up halves it: the Wind Amulet's +3", the Desert Wind's -1".
    public static Length MovementOf(MatchState state, ModelId model)
    {
        var own = state.Setup!.ProfileOf(model)!.Movement;
        var boost = BoostOf(state, model);
        var inches = (boost.HasFlag(Boosts.Swift) ? 3 : 0) - (boost.HasFlag(Boosts.Slowed) ? 1 : 0);
        return inches == 0 ? own : Length.FromThousandths(Math.Max(1000, own.Thousandths + inches * 1000L));
    }

    // ---- Attacks that are ACTIONs of their own (U205) ----

    // The attack a model's rite makes, or null.
    public static Weapon? WordOf(Rites rites) =>
        rites.HasFlag(Rites.DivineJudgement) ? Judgement
        : rites.HasFlag(Rites.PriceOfGreed) ? Greed
        : rites.HasFlag(Rites.DayOfHisWrath) ? Wrath
        : rites.HasFlag(Rites.VengefulScripture) ? Scripture
        : null;

    public static string WordName(Rites rites) =>
        rites.HasFlag(Rites.DivineJudgement) ? "Divine Judgement"
        : rites.HasFlag(Rites.PriceOfGreed) ? "Price of Greed"
        : rites.HasFlag(Rites.DayOfHisWrath) ? "Day of His Wrath"
        : "Vengeful Scripture";

    private const WeaponKeywords Plain = WeaponKeywords.IgnoreCover | WeaponKeywords.IgnoreLongRange | WeaponKeywords.IgnoreElevatedPosition | WeaponKeywords.Spoken;

    private static readonly Weapon Judgement = new(Length.FromInches(18), keywords: WeaponKeywords.Fire | WeaponKeywords.IgnoreCover | WeaponKeywords.IgnoreLongRange | WeaponKeywords.Unseen | WeaponKeywords.Merciful);
    private static readonly Weapon Greed = new(Length.FromInches(12), keywords: Plain | WeaponKeywords.Risky | WeaponKeywords.Weighs);
    private static readonly Weapon Wrath = new(Length.FromInches(3), keywords: Plain | WeaponKeywords.Risky | WeaponKeywords.Unseen | WeaponKeywords.IgnoreArmour);
    private static readonly Weapon Scripture = new(Length.FromInches(18), dice: 1, keywords: Plain | WeaponKeywords.Nears | WeaponKeywords.Accuses | WeaponKeywords.CriticalPierces);
}
