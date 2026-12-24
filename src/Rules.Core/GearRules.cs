using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// Rules 1.1 (U208 on): what the battlekit and abilities named by Gear do. A roll they ask for goes through RollInProgress
// (RollStage.GearRoll), so markers, Blessings and spells count on it as on any Success Roll; a question
// goes through DecisionKind.Gear and UseGear.
public static partial class GearRules
{
    public const string Ref = "1.1";

    private static readonly Length Touch = Length.Inch;

    public static bool Has(MatchState state, ModelId model, Gear gear) => state.Setup?.ProfileOf(model) is { } p && (p.Gear & gear) != 0;

    internal static bool Any(MatchState state, Gear gear) => state.Setup is { } setup && setup.Models.Any(m => m.Profile is { } p && (p.Gear & gear) != 0);

    // The nearest-listed enemy of the model with that gear on the battlefield within reach of it, or null.
    private static ModelState? EnemyNear(MatchState state, ModelState model, Gear gear, Length reach) =>
        Board.BodyOf(state, model) is { } body
            ? state.Models.FirstOrDefault(m => m.Seat != model.Seat && Has(state, m.Id, gear) && Board.BodyOf(state, m) is { } other && Measure.IsWithin(body, other, reach))
            : null;

    // ---- Rolls ----

    internal static bool IsRisky(Gear what) => what is Gear.BirdHeld;

    // After every event: the rolls it makes models take, then the next of them is brought up once nothing
    // else is under way.
    internal static MatchState After(MatchState before, GameEvent e, MatchState next)
    {
        if (next.Setup is null)
        {
            return next;
        }
        if (Reducer.CheckOf(e) is { Felled: true } && before.InProgress is { } cursed && next.FindModel(cursed.Actor) is { Status: ModelStatus.Standing } struck)
        {
            next = TurnRules.WithModel(next, struck with { Status = ModelStatus.Down });
            // Its attacks still to come are lost.
            next = next.AttacksLeft?.Attacker == struck.Id ? next with { AttacksLeft = null } : next;
        }
        if (!next.Wheeled.IsEmpty)
        {
            next = Unbroken(next);
        }
        switch (e)
        {
            // Rules 1.1 (U229): from Turn 2 a model with Secret Paths may enter.
            case TurnStarted { Turn: > 1 } when Any(next, Gear.SecretPaths):
                next = next with { GearChoices = next.GearChoices.AddRange(next.Models.Where(m => Waiting(next, m)).Select(m => new GearChoice(m.Id, Gear.SecretPaths))) };
                break;
            // Rules 1.1 (U233): a friend taken Out of Action by a Whip of God.
            case InjuryRolled w when before.InProgress is { Kind: AttackKind.Melee, FriendlyFire: true, Martyrdom: false } && Has(next, w.Attacker, Gear.Whip) && next.FindModel(w.Target) is { Status: ModelStatus.OutOfAction } whipped
                && before.FindModel(w.Target)!.Status != ModelStatus.OutOfAction && next.FindModel(w.Attacker)!.Seat == whipped.Seat:
                next = TurnRules.WithSeat(next, whipped.Seat, next.SeatFor(whipped.Seat) with { MoraleDice = next.SeatFor(whipped.Seat).MoraleDice + 1 });
                break;
            // Rules 1.1 (U234): the friend a Mercy Dog drags comes along with its Move.
            case ModelMoved { Kind: MoveKind.Move } dragged when next.Dragging is { } friend && next.ActiveModel == dragged.Model:
                next = next with { Dragging = null, GearChoices = next.GearChoices.Add(new(dragged.Model, Gear.Drags, friend, 1)) };
                break;
            case RetreatDeclared r when Any(next, Gear.BirdHeld) && EnemyNear(before, before.FindModel(r.Model)!, Gear.BirdHeld, Touch) is { } bird:
                next = next with { GearChecks = next.GearChecks.Add(new(r.Model, Gear.BirdHeld, bird.Id)) };
                break;
            case ChargeMoved or ChargeCarriedOn or ChargeStopped when Any(next, Gear.GreedFells):
                var charger = e switch { ChargeMoved c => c.Model, ChargeCarriedOn c => c.Model, _ => ((ChargeStopped)e).Model };
                // A charge that may still carry on has not finished; one a mine halted is asked once it is over (Settle).
                if (next.InProgress is null && next.FindModel(charger) is { Position: not null } arrived
                    && (next.MineStop is null ? EnemyNear(next, arrived, Gear.GreedFells, Touch) : EnemyNear(next, arrived, Gear.GreedFells, Length.FromInches(12))) is { } standard)
                {
                    next = next with { GearChecks = next.GearChecks.Add(new(charger, Gear.GreedFells, standard.Id)) };
                }
                break;
            // Rules 1.1 (U215): a Plague Shield's roll comes before the shot's.
            case RangedAttackDeclared d when next.InProgress is { } shot && d.Weapon != ModelProfile.WordWeapon && Has(next, d.Target, Gear.PlagueShield):
                return next with { HeldShot = shot, InProgress = new RollInProgress(RollStage.GearRoll, d.Target, Gear: Gear.PlagueShield) };
            case InjuryRolled i when before.InProgress is { Martyrdom: false } hit && hit.Kind == AttackKind.Ranged && next.FindModel(i.Target) is { Position: not null, Status: not ModelStatus.OutOfAction }
                && Reducer.OwnAttackProfile(before, hit).RangedWeaponKeywords.HasFlag(WeaponKeywords.Geared):
                var gear = WeaponOf(before, hit);
                if (gear == Gear.Parasites || gear == Gear.MountainBow && i.PlacedMarkers > 0 && next.FindModel(i.Attacker) is { Status: ModelStatus.Standing } && i.Target != i.Attacker)
                {
                    next = next with { GearChoices = next.GearChoices.Add(new(i.Attacker, gear, i.Target, gear == Gear.Parasites ? 3 : 1)) };
                }
                break;
            case MeleeSuccessRolled m when m.Check.Outcome != SuccessOutcome.Failure && Any(next, Gear.IronMaiden) && next.FindModel(m.Attacker) is { SinMarkers: < BloodMarkers.Max } crusher
                && crusher.GearOn.HasFlag(Gear.IronMaiden) && before.InProgress is { } blow && Reducer.OwnAttackProfile(before, blow).AttackKeywords(AttackKind.Melee).HasFlag(WeaponKeywords.Geared):
                next = TurnRules.WithModel(next, crusher with { SinMarkers = crusher.SinMarkers + 1 });
                break;
        }
        return Settle(next);
    }

    private static bool Idle(MatchState state) =>
        state.InProgress is null && state.Pending is null && state.MineStop is null && state.PushOwed is null && state.Phase is not (Phase.Ended or Phase.None);

    private static MatchState Settle(MatchState state)
    {
        while (!state.GearChecks.IsEmpty && Idle(state))
        {
            var check = state.GearChecks[0];
            state = state with { GearChecks = state.GearChecks.RemoveAt(0) };
            if (state.FindModel(check.Model) is { Status: ModelStatus.Standing, Position: not null } model && (check.What != Gear.GreedFells || EnemyNear(state, model, Gear.GreedFells, Touch) is not null))
            {
                return state with { InProgress = new RollInProgress(RollStage.GearRoll, check.Model, Gear: check.What) };
            }
        }
        // A question with nothing left to answer is not asked.
        while (state.GearChoices.Length > 0 && Idle(state) && !Answers(state, state.GearChoices[0]).Any())
        {
            state = state with { GearChoices = state.GearChoices.RemoveAt(0) };
        }
        return state;
    }

    internal static MatchState Tested(MatchState state, GearTested e)
    {
        var next = state with { InProgress = null };
        if (e.What == Gear.PlagueShield)
        {
            var shot = state.HeldShot!;
            next = next with { HeldShot = null };
            return e.Check.Outcome switch
            {
                SuccessOutcome.CriticalSuccess => Reducer.AttackOver(next, shot),
                SuccessOutcome.Success => next with { InProgress = shot with { PenaltyDice = shot.PenaltyDice + 2 } },
                _ => next with { InProgress = shot },
            };
        }
        if (e.Check.Outcome != SuccessOutcome.Failure)
        {
            return next;
        }
        return e.What switch
        {
            Gear.BirdHeld => next with { Retreat = null, MustEndActivation = Reducer.RiskyEnds(next, e.Model) },
            _ => TurnRules.WithModel(next, next.FindModel(e.Model)! with { Status = ModelStatus.Down }),
        };
    }

    // ---- Questions ----

    // The question being asked, or the next.
    internal static GearChoice? Asked(MatchState state) => state.GearChoices.IsEmpty ? null : state.GearChoices[0];

    // The next question to ask before anything is deployed, or once a model has been; each is asked once.
    internal static GearChoice? Preparing(MatchState state)
    {
        if (state.Phase != Phase.Deployment || state.Setup is null || !state.GearChoices.IsEmpty)
        {
            return null;
        }
        var early = state.DeploymentFirst is null;
        var done = !early && TurnRules.DeploymentDone(state);
        foreach (var model in state.Models)
        {
            foreach (var what in early ? Early : done ? [.. Late, .. Last] : Late)
            {
                if ((early || model is { Deployed: true, Position: not null }) && Has(state, model.Id, what) && !state.GearAsked.Any(a => a.Model == model.Id && a.What == what)
                    && new GearChoice(model.Id, what) is var choice && Answers(state, choice).Any())
                {
                    return choice;
                }
            }
        }
        return null;
    }

    private static readonly Gear[] Early = [Gear.IronMaiden, Gear.Maps, Gear.Wheel];
    private static readonly Gear[] Late = [Gear.Barricade];
    private static readonly Gear[] Last = [Gear.Charges];

    // The question is put to its player.
    internal static MatchState Ask(MatchState state) =>
        Asked(state) is not null ? state
            : Preparing(state) is { } choice ? state with { GearChoices = [choice], GearAsked = state.GearAsked.Add(new(choice.Model, choice.What, choice.Model)) } : state;

    internal static IEnumerable<Command> Commands(MatchState state, Seat seat) => Asked(state) is not { } choice ? []
        : Answers(state, choice).Select(a => (Command)new UseGear(seat, true) { At = a.At, Target = a.Target, Terrain = a.Terrain }).Append(new UseGear(seat, false));

    // The ways it can be used, a spread of them where it may go anywhere.
    internal static IEnumerable<GearAnswer> Answers(MatchState state, GearChoice choice)
    {
        IEnumerable<GearAnswer> all = choice.What switch
        {
            Gear.IronMaiden => state.Models.Select(m => new GearAnswer(Target: m.Id)),
            // Every 45 degrees, as far as it goes.
            Gear.Parasites => state.FindModel(choice.Subject!.Value) is { Position: not null } hit
                ? Ways.Select(d => Board.FurthestStraight(state, hit, d, Length.FromInches(choice.Reach))).OfType<Point2>().Select(at => new GearAnswer(at)) : [],
            Gear.MountainBow => Around(state, choice.Model, choice.Subject!.Value),
            Gear.Barricade or Gear.Altar => Beside(state, choice.Model, choice.What),
            Gear.Charges => ToPlant(state),
            Gear.EyeOfGod => [new()],
            Gear.Maps or Gear.Wheel => state.Models.Select(m => new GearAnswer(Target: m.Id)),
            Gear.SecretPaths => EdgeSpots(state, choice.Model).Select(at => new GearAnswer(at)),
            Gear.Portal => state.FindModel(choice.Model) is { Position: { } gate }
                ? new[] { 6, 3 }.SelectMany(r => Ways.Select(d => new GearAnswer(Blast.RayPoint(gate, Length.FromInches(r), d)))) : [],
            Gear.PortalPull or Gear.Drags => Around(state, choice.Subject!.Value, choice.Model),
            _ => [],
        };
        return all.Where(a => Refusal(state, choice, a) is null);
    }

    // Why it cannot be used so, or null.
    public static string? Refusal(MatchState state, GearChoice choice, GearAnswer a)
    {
        var own = state.FindModel(choice.Model)!;
        switch (choice.What)
        {
            case Gear.IronMaiden:
                return a is { Target: { } fodder, At: null, Terrain: null } && Has(state, fodder, Gear.Fodder) && state.FindModel(fodder)!.Seat == own.Seat && fodder != own.Id
                    && state.Models.Count(m => m.Seat == own.Seat) > 1 ? null : "Pick a Wretched of your warband.";
            case Gear.Parasites:
                return a is { At: { } to, Target: null, Terrain: null } && state.FindModel(choice.Subject!.Value) is { Position: { } stands } hit && to != stands
                    ? Board.StraightRefusal(state, hit, to, Length.FromInches(choice.Reach)) : "Pick where it is moved.";
            case Gear.MountainBow:
                return a is { At: { } lands, Target: null, Terrain: null } ? PlaceRefusal(state, own, lands) ?? (Board.BodyOf(state, state.FindModel(choice.Subject!.Value)!) is { } prey
                    && Measure.IsWithin(BodyAt(state, own, lands), prey, Length.FromInches(choice.Reach)) ? null : "It must end within 1\" of the model it hit.") : "Pick where it is redeployed.";
            case Gear.SecretPaths:
                return a is { At: { } entry, Target: null, Terrain: null } && Waiting(state, own) ? EdgeRefusal(state, own, entry, strict: false) : "Pick a point at the battlefield's edge.";
            case Gear.Maps:
                return a is { Target: { } guided, At: null, Terrain: null } && state.FindModel(guided)?.Seat == own.Seat && state.Setup!.ProfileOf(guided) is { } plain && plain.BaseRadius <= PullRadius
                    && !plain.Traits.HasFlag(ModelTraits.Infiltrator) ? null : "Pick a model of your warband on a base of 32 mm or less without INFILTRATOR.";
            case Gear.Wheel:
                return a is { Target: { } broken, At: null, Terrain: null } && Has(state, broken, Gear.Breakable) && state.FindModel(broken)!.Seat == own.Seat ? null : "Pick a model of your warband that can be Broken on the Wheel.";
            case Gear.EyeOfGod:
                return state.EyeRoll is not null && a == default ? null : "There is no failed roll to make again.";
            case Gear.Portal:
                return a is { At: { } through, Target: null, Terrain: null } && own.Position is { } left && through != left
                    ? !ExactMath.Near(left, through, Length.FromInches(choice.Reach), strict: false) ? "It reappears within 6\"." : PlaceRefusal(state, own, through) : "Pick where it reappears.";
            case Gear.PortalPull or Gear.Drags:
                return a is { At: { } drawn, Target: null, Terrain: null } && state.FindModel(choice.Subject!.Value) is { Position: not null } taken
                    ? PlaceRefusal(state, taken, drawn) ?? (Board.BodyOf(state, own) is { } by && Measure.IsWithin(BodyAt(state, taken, drawn), by, Touch) ? null : "It must end within 1\" of the model that takes it along.")
                    : "Pick where it is set down.";
            case Gear.Barricade or Gear.Altar:
                return a is { At: { } stood, Target: null, Terrain: null } && Carried(state, own, choice.What) ? PieceRefusal(state, choice.What, own, stood) : "Pick where it stands.";
            case Gear.Charges:
                return a is { Terrain: { } planted, At: null, Target: null } && Blowable(state).Any(t => t.Id == planted) ? null : "Pick a terrain piece up to 8\" by 8\".";
            default:
                return "It cannot be used so.";
        }
    }

    // The event for an answer (null: not used).
    internal static GearUsed Answered(MatchState state, GearChoice choice, GearAnswer? answer)
    {
        if (answer is not { } a)
        {
            return new GearUsed(choice.Model, choice.What, false);
        }
        var moved = Moves(choice, a);
        return new GearUsed(choice.Model, choice.What, true) { Only = choice.What == Gear.Charges ? state.FindModel(choice.Model)!.Seat : null, At = a.At, Target = a.Target, Terrain = a.Terrain, Moved = moved, From = moved is { } m ? state.FindModel(m)!.Position : null };
    }

    // The model an answer puts at its point, or null.
    private static ModelId? Moves(GearChoice choice, GearAnswer a) => a.At is null ? null : choice.What switch
    {
        Gear.Parasites or Gear.PortalPull or Gear.Drags => choice.Subject,
        Gear.Portal or Gear.SecretPaths => choice.Model,
        Gear.MountainBow => choice.Model,
        _ => null,
    };

    internal static MatchState Used(MatchState state, GearChoice choice, GearUsed e)
    {
        if (!e.Use)
        {
            return state;
        }
        var before = state;
        if (e is { Moved: { } moved, At: { } to })
        {
            state = TurnRules.WithModel(state, state.FindModel(moved)! with { Position = to });
        }
        switch (choice.What)
        {
            case Gear.IronMaiden:
                return On(state with { Setup = state.Setup!.Without(e.Target!.Value), Models = state.Models.RemoveAll(m => m.Id == e.Target) }, e.Model, Gear.IronMaiden);
            case Gear.Barricade or Gear.Altar:
                return On(state with { SetPieces = state.SetPieces.Add(new(PieceId(choice.What, e.Model), choice.What, e.Model, state.FindModel(e.Model)!.Seat, e.At!.Value)) }, e.Model, choice.What);
            case Gear.SecretPaths:
                var entered = state.FindModel(e.Model)!;
                return TurnRules.WithModel(state, entered with { Deployed = true, BlessingMarkers = Math.Max(entered.BlessingMarkers, state.Setup!.ProfileOf(e.Model)!.Blessed) });
            case Gear.Maps:
                var mapped = state.Setup!.ProfileOf(e.Target!.Value)!;
                state = state with { Setup = state.Setup.With(e.Target.Value, mapped with { Traits = mapped.Traits | ModelTraits.Infiltrator }) };
                // A second model, once.
                return choice.Reach > 0 ? state : state with { GearChoices = state.GearChoices.Insert(0, new(e.Model, Gear.Maps, Reach: 1)) };
            case Gear.Wheel:
                var walker = state.Setup!.ProfileOf(e.Model)!;
                return On(state with
                {
                    Setup = state.Setup.Without(e.Target!.Value).With(e.Model, walker with { ImperviousArmour = 0, Armour = 0, Traits = walker.Traits & ~ModelTraits.Tough, Negates = walker.Negates & ~WeaponKeywords.Shrapnel, MementoMori = true, Perks = walker.Perks | Perks.Steadfast }),
                    Models = state.Models.RemoveAll(m => m.Id == e.Target),
                    Wheeled = state.Wheeled.Add(new(e.Model, state.FindModel(e.Model)!.Seat, walker)),
                }, e.Model, Gear.Wheel);
            case Gear.EyeOfGod:
                return state with { EyeRoll = state.EyeRoll! with { Again = true } };
            case Gear.Portal:
                // It may take one enemy on a 32 mm base or smaller that was within 1" of it.
                var gate = before.FindModel(e.Model)!;
                return state with { GearChoices = [.. before.Models.Where(m => m.Seat != gate.Seat && m is { Position: not null, Status: not ModelStatus.OutOfAction }
                    && before.Setup!.ProfileOf(m.Id)!.BaseRadius <= PullRadius && RiteRules.Within(before, gate, m, 1)).Select(m => new GearChoice(e.Model, Gear.PortalPull, m.Id, 1)), .. state.GearChoices] };
            case Gear.PortalPull:
                return state with { GearChoices = state.GearChoices.RemoveAll(c => c.What == Gear.PortalPull) };
            case Gear.Charges:
                return state with { Planted = state.Planted.Add(new(e.Model, e.Terrain)) };
            default:
                return state;
        }
    }

    private static MatchState On(MatchState state, ModelId model, Gear what) =>
        TurnRules.WithModel(state, state.FindModel(model)! with { GearOn = state.FindModel(model)!.GearOn | what });

    // ---- The battlefield's edge: Secret Paths (U229), Flanking (U230) ----

    internal const string ShunnedText = "Aura of Sin: that model is no friend to this ability.";

    private static readonly Length EdgeGap = Length.FromInches(8);

    // Still off the battlefield, to enter by its Secret Paths.
    internal static bool Waiting(MatchState state, ModelState model) => !model.Deployed && model.Status != ModelStatus.OutOfAction && state.Setup?.Scenario is not null && Has(state, model.Id, Gear.SecretPaths);

    // Why the model cannot be set up there, touching the edge and 8" (strict: at least, else more than) from every enemy, or null.
    private static string? EdgeRefusal(MatchState state, ModelState model, Point2 at, bool strict)
    {
        var field = Board.ScenarioOf(state)!.Battlefield;
        var radius = state.Setup!.ProfileOf(model.Id)!.BaseRadius;
        return at.X != radius && at.Y != radius && at.X != field.Width - radius && at.Y != field.Height - radius ? "It must touch the edge of the battlefield."
            : PlaceRefusal(state, model, at) ?? (state.Models.Any(m => m.Seat != model.Seat && Board.BodyOf(state, m) is { } enemy && ExactMath.Near(enemy.Centre, at, enemy.Radius + radius + EdgeGap, strict))
                ? "It must be 8\" from every enemy model." : null);
    }

    internal static bool Outflanks(MatchState state, ModelState model, Point2 at) =>
        Has(state, model.Id, Gear.Flanks) && !Scenarios.RelicHunt.Is(state.Setup) && !Scenarios.ArmouredTrain.Is(state.Setup) && EdgeRefusal(state, model, at, strict: true) is null;

    // Three points along each edge of the battlefield.
    public static IEnumerable<Point2> EdgeSpots(MatchState state, ModelId model)
    {
        var field = state.Setup!.Scenario!.Battlefield;
        var radius = state.Setup.ProfileOf(model)!.BaseRadius;
        static Length Part(Length of, int quarters) => Length.FromThousandths(of.Thousandths * quarters / 4);
        foreach (var q in new[] { 1, 2, 3 })
        {
            yield return new(Part(field.Width, q), radius);
            yield return new(Part(field.Width, q), field.Height - radius);
            yield return new(radius, Part(field.Height, q));
            yield return new(field.Width - radius, Part(field.Height, q));
        }
    }

    // A walker Broken on the Wheel that has gone Out of Action once is itself again.
    private static MatchState Unbroken(MatchState state)
    {
        foreach (var was in state.Wheeled.Where(w => state.FindModel(w.Id)?.ToughSpent == true))
        {
            var walker = state.FindModel(was.Id)!;
            state = TurnRules.WithModel(state, walker with { ToughSpent = false, GearOn = walker.GearOn & ~Gear.Wheel }) with { Setup = state.Setup!.With(was.Id, was.Profile!), Wheeled = state.Wheeled.Remove(was) };
        }
        return state;
    }

    // ---- Weapons ----

    // What the attack being made is about: the Gear of its weapon (WeaponKeywords.Geared).
    private const Gear Melee = Gear.IronMaiden | Gear.Vivisects;
    private const Gear Thrown = Gear.Parasites;
    private const Gear Fired = Gear.MountainBow | Gear.GasCloud;

    internal static Gear WeaponOf(MatchState state, RollInProgress progress) =>
        state.Setup?.ProfileOf(progress.Actor) is not { } p ? Gear.None
            : p.Gear & (progress.Kind == AttackKind.Melee ? Melee : progress.Weapon == ModelProfile.GrenadeWeapon ? Thrown : Fired);

    // Rules 1.1 (U214) Vivisector.
    private static bool Vivisecting(MatchState state, RollInProgress progress) =>
        progress.Kind == AttackKind.Melee && !progress.Martyrdom && WeaponOf(state, progress).HasFlag(Gear.Vivisects) && Reducer.OwnAttackProfile(state, progress).AttackKeywords(AttackKind.Melee).HasFlag(WeaponKeywords.Geared);

    internal static int Lowers(MatchState state, RollInProgress progress) =>
        progress.Target is { } target && Vivisecting(state, progress) ? state.FindModel(target)!.BloodMarkers : 0;

    internal static bool DrivesAway(MatchState state, RollInProgress progress, ModelId target) =>
        progress.Critical && Vivisecting(state, progress) && state.Setup!.ProfileOf(target)! is var struck && struck.BaseRadius <= SmallRadius && !struck.Traits.HasFlag(ModelTraits.Artificial);

    private static readonly Length PullRadius = Length.FromThousandths(Length.FromMillimetres(32).Thousandths / 2);

    // A base of 40 mm or smaller.
    private static readonly Length SmallRadius = Length.FromThousandths(Length.FromMillimetres(40).Thousandths / 2);

    // Rules 1.1 (U213) Gas Censer: the weapon's index, or null.
    internal static int? CloudWeapon(ModelProfile profile)
    {
        for (var weapon = 0; (profile.Gear & Gear.GasCloud) != 0 && weapon < 2; weapon++)
        {
            if (profile.Has(AttackKind.Ranged, weapon) && profile.Using(AttackKind.Ranged, weapon).RangedWeaponKeywords.HasFlag(WeaponKeywords.Geared))
            {
                return weapon;
            }
        }
        return null;
    }

    internal static bool Clouds(MatchState state, ModelId attacker, int weapon) => weapon < 2 && state.Setup?.ProfileOf(attacker) is { } p && CloudWeapon(p) == weapon;

    // Every other model within the censer's Range, seen or not.
    internal static List<ModelId> CloudHits(MatchState state, ModelState attacker, int weapon) =>
        Board.BodyOf(state, attacker) is not { } from ? []
            : [.. state.Models.Where(m => m.Id != attacker.Id && m.Status != ModelStatus.OutOfAction && Board.BodyOf(state, m) is { } to
                && Measure.IsWithin(from, to, Board.RangeOf(state, state.Setup!.ProfileOf(attacker.Id)!.Using(AttackKind.Ranged, weapon)))).Select(m => m.Id)];

    // Rules 1.1 (U212) Tarnished Armour: the enemy the charger must charge instead of target, or null: the nearest one it can charge
    // whose gap is no more than its Movement (no Charge Bonus needed).
    internal static ModelId? DrawnTo(MatchState state, ModelState charger, ModelId target)
    {
        if (!Any(state, Gear.Tarnished) || Has(state, target, Gear.Tarnished) || state.MustCharge is not null || Board.BodyOf(state, charger) is not { } from)
        {
            return null;
        }
        var reach = RiteRules.MovementOf(state, charger.Id);
        reach = state.MovementHalved ? Length.FromThousandths(reach.Thousandths / 2) : reach;
        return state.Models.Where(m => m.Seat != charger.Seat && Has(state, m.Id, Gear.Tarnished) && Board.BodyOf(state, m) is { } to && Measure.IsWithin(from, to, reach) && Board.AssessCharge(state, charger, m) is null)
            .OrderBy(m => Measure.Gap(from, Board.BodyOf(state, m)!).Thousandths).ThenBy(m => m.Id.Value, StringComparer.Ordinal).FirstOrDefault()?.Id;
    }

    // ---- Places ----

    private static readonly int[] Ways = [0, 45, 90, 135, 180, 225, 270, 315];

    private static ModelBody BodyAt(MatchState state, ModelState model, Point2 at) => new(model.Id.Value, at, state.Setup!.ProfileOf(model.Id)!.BaseRadius);

    // Why the model cannot be set down there, or null: clear of terrain and every base.
    private static string? PlaceRefusal(MatchState state, ModelState model, Point2 at) =>
        Placement.Check(Board.ScenarioOf(state)!.Battlefield, BodyAt(state, model, at), Board.AllBodies(state, model.Id)) is { IsLegal: false } why ? why.Text : null;

    // Places half an inch from the other model's base, all round it.
    private static IEnumerable<GearAnswer> Around(MatchState state, ModelId model, ModelId other) =>
        state.FindModel(other) is { Position: { } centre }
            ? Ways.Select(d => new GearAnswer(Blast.RayPoint(centre, state.Setup!.ProfileOf(model)!.BaseRadius + state.Setup.ProfileOf(other)!.BaseRadius + Length.FromThousandths(500), d))) : [];

    // The keywords a Geared weapon has in the attack being made (PerkRules.Situational).
    internal static WeaponKeywords Keywords(MatchState state, RollInProgress progress) =>
        WeaponOf(state, progress).HasFlag(Gear.IronMaiden) && state.FindModel(progress.Actor)!.GearOn.HasFlag(Gear.IronMaiden) ? WeaponKeywords.IgnoreArmour : WeaponKeywords.None;

    // ---- Ammunition Sacrament (U223), Goetic Portal (U226), Faithful Followers (U227) ----

    internal const Gear Sacraments = Gear.SacramentHit | Gear.SacramentBurst | Gear.SacramentWound;
    private const int PortalReach = 6;

    private static Gear GiftOf(SelfActionKind action) => action switch
    {
        SelfActionKind.SacramentHit => Gear.SacramentHit,
        SelfActionKind.SacramentBurst => Gear.SacramentBurst,
        _ => Gear.SacramentWound,
    };

    // The ranged weapon as an Ammunition Sacrament leaves it.
    internal static ModelProfile Blest(MatchState state, ModelId model, ModelProfile armed)
    {
        var on = (state.FindModel(model)?.GearOn ?? Gear.None) & Sacraments;
        if (on == Gear.None || !armed.HasRangedWeapon || armed.RangedWeaponKeywords.HasFlag(WeaponKeywords.Spoken) || armed.RangedWeaponKeywords.HasFlag(WeaponKeywords.Merciful))
        {
            return armed;
        }
        return armed with
        {
            RangedWeaponDice = armed.RangedWeaponDice + (on.HasFlag(Gear.SacramentHit) ? 1 : 0),
            RangedWeaponInjuryDice = armed.RangedWeaponInjuryDice + (on.HasFlag(Gear.SacramentWound) ? 1 : 0),
            RangedWeaponBlast = on.HasFlag(Gear.SacramentBurst) ? Math.Max(2, armed.RangedWeaponBlast) : armed.RangedWeaponBlast,
            RangedWeaponKeywords = armed.RangedWeaponKeywords | (on.HasFlag(Gear.SacramentBurst) ? WeaponKeywords.Shrapnel : WeaponKeywords.None),
        };
    }

    // Whether a friend within 1" of the model has Faithful Followers.
    internal static bool Follows(MatchState state, ModelId model) => AnyRite(state, Rites.Together) && state.FindModel(model) is { Position: not null } own
        && state.Models.Any(m => m.Seat == own.Seat && m.Id != model && m is { Position: not null, Status: not ModelStatus.OutOfAction } && Together(state, m.Id) && RiteRules.Within(state, own, m, 1));

    private static bool Together(MatchState state, ModelId model) => state.Setup!.ProfileOf(model)!.Rites.HasFlag(Rites.Together);

    private static bool AnyRite(MatchState state, Rites rite) => state.Setup is { } setup && setup.Models.Any(m => m.Profile is { } p && (p.Rites & rite) != 0);

    private static string? TogetherRefusal(MatchState state, ModelState model, ModelState? friend) =>
        state.Together is not null ? "A friend is following already."
        : friend is null || friend.Seat != model.Seat || friend.Id == model.Id || !TurnRules.CanActivate(friend) ? "The target must be another friendly model that has not activated this Turn."
        : !Together(state, model.Id) && !Together(state, friend.Id) ? "Neither has Faithful Followers."
        : RiteRules.Within(state, model, friend, 1) ? null : "The target must be within 1\".";

    // ---- ACTIONs (Rites, taken through RiteRules) ----

    // The melee weapon with that keyword, or null.
    private static int? WeaponWith(ModelProfile profile, WeaponKeywords keyword)
    {
        for (var weapon = 0; weapon < profile.Weapons(AttackKind.Melee); weapon++)
        {
            if (profile.Has(AttackKind.Melee, weapon) && profile.Using(AttackKind.Melee, weapon).AttackKeywords(AttackKind.Melee).HasFlag(keyword))
            {
                return weapon;
            }
        }
        return null;
    }

    // The +DICE of its Success Roll. A Torture ACTION is a Melee Attack: its weapon's and the model's own DICE.
    internal static int ActionBonus(ModelProfile profile, SelfActionKind action) => action switch
    {
        SelfActionKind.Torture => Math.Max(0, TortureDice(profile)),
        SelfActionKind.TriggerMine or SelfActionKind.Medicine or SelfActionKind.Cure or SelfActionKind.Revive or SelfActionKind.GoeticPortal => 1,
        SelfActionKind.SetBarricade => 2,
        _ => 0,
    };

    internal static int ActionPenalty(MatchState state, SelfActionKind action) =>
        action == SelfActionKind.Torture && state.ActiveModel is { } active ? Math.Max(0, -TortureDice(state.Setup!.ProfileOf(active)!)) : 0;

    private static int TortureDice(ModelProfile profile) =>
        WeaponWith(profile, WeaponKeywords.Tortures) is { } weapon ? AttackDice.OwnDice(profile.Using(AttackKind.Melee, weapon), AttackKind.Melee) : 0;

    // Why that ACTION cannot be taken (on that model) now, or null.
    internal static string? ActionRefusal(MatchState state, ModelState model, SelfActionKind action, ModelState target)
    {
        switch (action)
        {
            case SelfActionKind.Torture:
                return target.Seat != model.Seat || target.Id == model.Id || state.Setup!.ProfileOf(target.Id)!.Traits.HasFlag(ModelTraits.Demonic) ? "The target must be another friendly model without DEMONIC."
                    : target.Status != ModelStatus.Standing ? "That model is Down already."
                    : model.SinMarkers >= BloodMarkers.Max ? "This model has all the SIN MARKERS it can hold."
                    : ActionLimits.MeleeExcluded(state, model.Id, ActionsTaken.Fight) is { } excluded ? excluded
                    : RiteRules.Within(state, model, target, 1) ? null : "The target must be within 1\".";
            case SelfActionKind.SacramentHit or SelfActionKind.SacramentBurst or SelfActionKind.SacramentWound:
                return target.Seat != model.Seat || target.Id == model.Id || !state.Setup!.ProfileOf(target.Id)!.HasRangedWeapon ? "The target must be another friendly model with a Ranged Weapon."
                    : target.GearOn.HasFlag(GiftOf(action)) ? "That model has that already."
                    : !RiteRules.Within(state, model, target, 1) ? "The target must be within 1\"."
                    : RiteRules.Sees(state, model, target) ? null : "The target is not in the model's Line of Sight.";
            case SelfActionKind.Medicine or SelfActionKind.Cure or SelfActionKind.Revive:
                return target.Seat != model.Seat ? "The target must be this model or a friendly one."
                    : !RiteRules.Within(state, model, target, 1) ? "The target must be within 1\"."
                    : action == SelfActionKind.Revive ? target.Id != model.Id && target.Status == ModelStatus.Down ? null : "Only another friendly model that is Down can be stood up."
                    : action == SelfActionKind.Cure ? target.InfectionMarkers > 0 ? null : "That model has no INFECTION MARKER."
                    : target.BloodMarkers == 0 || Reducer.MarkersLocked(state, target, model.Seat) ? "That model has no BLOOD MARKER to remove." : null;
            case SelfActionKind.VoiceOfGod:
                return target.Id == model.Id || !TurnRules.CanActivate(target) ? "The target must be a model that has not activated this Turn." : null;
            case SelfActionKind.GoeticPortal:
                return Answers(state, new(model.Id, Gear.Portal, Reach: PortalReach)).Any() ? null : "There is no room for it within 6\".";
            case SelfActionKind.TriggerMine:
                return Reducer.MartyrdomRefusal(state, model);
            case SelfActionKind.SetBarricade:
                return !Carried(state, model, Gear.Barricade) ? "The barricade is set up already."
                    : Answers(state, new(model.Id, Gear.Barricade)).Any() ? null : "There is no room for the barricade within 1\".";
            default:
                return "That is not one of the choices on offer.";
        }
    }

    // What a Success does, or null when it is not one of these.
    internal static MatchState? ActionDone(MatchState state, SelfActionRolled e)
    {
        var model = state.FindModel(e.Model)!;
        switch (e.Action)
        {
            case SelfActionKind.Torture:
                state = TurnRules.WithModel(state, state.FindModel(e.Target!.Value)! with { Status = ModelStatus.Down });
                return TurnRules.WithModel(state, model with { SinMarkers = Math.Min(BloodMarkers.Max, model.SinMarkers + 1) });
            case SelfActionKind.SetBarricade:
                return state with { GearChoices = state.GearChoices.Add(new(model.Id, Gear.Barricade)) };
            case SelfActionKind.SacramentHit or SelfActionKind.SacramentBurst or SelfActionKind.SacramentWound:
                return On(state, e.Target!.Value, GiftOf(e.Action));
            case SelfActionKind.Medicine:
                var bled = state.FindModel(e.Target!.Value)!;
                return TurnRules.WithModel(state, bled with { BloodMarkers = Math.Max(0, bled.BloodMarkers - 2) });
            case SelfActionKind.Cure:
                var sick = state.FindModel(e.Target!.Value)!;
                return TurnRules.WithModel(state, sick with { InfectionMarkers = Math.Max(0, sick.InfectionMarkers - 1) });
            case SelfActionKind.Revive:
                return TurnRules.WithModel(state, state.FindModel(e.Target!.Value)! with { Status = ModelStatus.Standing });
            case SelfActionKind.VoiceOfGod:
                return state with { Called = e.Target, CalledNow = true };
            case SelfActionKind.GoeticPortal:
                return state with { GearChoices = state.GearChoices.Add(new(model.Id, Gear.Portal, Reach: PortalReach)) };
            case SelfActionKind.TriggerMine:
                return state with { GutsOwed = [model.Id, .. state.GutsOwed.IsDefault ? [] : state.GutsOwed] };
            default:
                return null;
        }
    }
}
