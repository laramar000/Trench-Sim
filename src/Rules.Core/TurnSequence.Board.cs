using System.Collections.Immutable;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// The part of the turn sequence that needs positions (M4): setting models up, Move, Dash, Shoot, Blood Marker
// decisions and the staged rolls behind them. The same contract as the rest of Decide: validation first with no dice,
// then events; the geometry itself is always asked of the M3 types.
public static partial class TurnSequence
{
    private const string RefActions = "1.0.2 p. 34";
    private const string RefMarkers = "1.0.2 pp. 27-28";
    private const string RefBloodbath = "1.0.2 p. 47";

    // ---- validation ----

    private static Rejection? ValidatePlace(MatchState state, PlaceModel c)
    {
        if (state.Setup!.Scenario is null)
        {
            return new(ReasonCode.NoBattlefield, "This match has no battlefield; use DeployModel.", RefDeployment);
        }
        if (state.Phase != Phase.Deployment)
        {
            return new(ReasonCode.WrongPhase, "Models are set up only during Deployment.", RefDeployment);
        }
        if (TurnRules.NextDeployer(state) != c.Seat)
        {
            return new(ReasonCode.NotYourTurn, "It is the other player's turn to deploy.", RefDeployment);
        }
        var model = state.FindModel(c.Model);
        if (model is null)
        {
            return new(ReasonCode.UnknownModel, "There is no such model.", RefDeployment);
        }
        if (model.Seat != c.Seat)
        {
            return new(ReasonCode.NotYourModel, "That model belongs to the other player.", RefDeployment);
        }
        if (model.Deployed)
        {
            return new(ReasonCode.ModelAlreadyDeployed, "That model is already deployed.", RefDeployment);
        }
        if (!Scenarios.Reinforcements.MayDeploy(state, model))
        {
            return new(ReasonCode.PlacementIllegal, "That would set up more models than the scenario allows; it comes later as a reinforcement.", Scenarios.RelicHunt.Ref);
        }
        var placement = Board.CheckPlacement(state, c.Seat, model, c.At);
        return placement.IsLegal ? null : new(ReasonCode.PlacementIllegal, placement.Text, placement.RuleRef);
    }

    // The checks every action of the active model shares. Returns the model when all is well.
    private static Rejection? ValidateActing(MatchState state, Seat seat, ModelId id, out ModelState? model)
    {
        model = null;
        if (state.Setup!.Scenario is null)
        {
            return new(ReasonCode.NoBattlefield, "This match has no battlefield.", RefActions);
        }
        if (state.Phase != Phase.Activation)
        {
            return new(ReasonCode.WrongPhase, "Actions are taken only during the Activation Phase.", RefActions);
        }
        if (state.ActiveModel is not { } active)
        {
            return new(ReasonCode.NoActivationInProgress, "No model is activating.", RefActions);
        }
        var found = state.FindModel(id);
        if (found is null)
        {
            return new(ReasonCode.UnknownModel, "There is no such model.", RefActions);
        }
        if (found.Seat != seat)
        {
            return new(ReasonCode.NotYourModel, "That model belongs to the other player.", RefActions);
        }
        if (active != id)
        {
            return new(ReasonCode.ActivationInProgress, "Only the activating model can take actions.", RefActions);
        }
        if (found.Status != ModelStatus.Standing)
        {
            return new(ReasonCode.ModelNotStanding, "A Down model cannot take that action.", RefActions);
        }
        if (found.Position is null)
        {
            return new(ReasonCode.ModelNotOnTable, "The model is not on the battlefield.", RefActions);
        }
        model = found;
        return null;
    }

    private static Rejection? ValidateMove(MatchState state, Seat seat, ModelId id, ImmutableArray<Point2> path, ActionsTaken action)
    {
        if (ValidateActing(state, seat, id, out var model) is { } rejection)
        {
            return rejection;
        }
        if (state.Actions.HasFlag(action))
        {
            return new(ReasonCode.ActionAlreadyTaken, $"A {action} ACTION can be taken only once per activation.", RefActions);
        }
        if (action == ActionsTaken.Move && (state.Actions & (ActionsTaken.Charge | ActionsTaken.Retreat)) != 0)
        {
            return new(ReasonCode.ActionAlreadyTaken, "A model can take a Move or a Charge or a Retreat ACTION, but not more than one.", RefActions);
        }
        if (ActionLimits.MoveExcluded(state, id) is { } heavy)
        {
            return new(ReasonCode.ActionExcluded, heavy, ActionLimits.Ref);
        }
        if (!path.IsDefault && path.Length > ModelMoved.MaxWaypoints)
        {
            return new(ReasonCode.TooManyWaypoints, $"A move has at most {ModelMoved.MaxWaypoints} waypoints.", Board.RefMove);
        }
        var result = Board.CheckMove(state, model!, path.IsDefault ? [] : path);
        if (!result.IsLegal)
        {
            return new(ReasonCode.MoveIllegal, result.Text, result.RuleRef);
        }
        if (action == ActionsTaken.Dash && PerkRules.DashRefusal(state, model!, result.Cost) is { } slow)
        {
            return new(ReasonCode.MoveIllegal, slow, PerkRules.Ref);
        }
        return action == ActionsTaken.Dash && PilgrimDashRefusal(state, id, path.IsDefault ? [] : path) is { } pilgrim
            ? new(ReasonCode.MoveIllegal, pilgrim, Board.RefPilgrim)
            : null;
    }

    public const string PilgrimDashText = Board.PilgrimDashText;

    // Rules 1.1 PILGRIM (U138): why this Dash breaks the PILGRIM keyword's limit, or null. For the client's preview too.
    public static string? PilgrimDashRefusal(MatchState state, ModelId model, IReadOnlyList<Point2> path)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(path);
        return state.FindModel(model) is { } m && state.Setup?.ProfileOf(model) is not null ? Board.PilgrimDashRefusal(state, m, path) : null;
    }

    // The limits on a Shoot ACTION, or (rules 1.1, U151) on a Burning Inferno, a Cast Spell ACTION of its own: once per
    // activation, its SIN MARKERS held by friendly DEMONIC models (Board.Assess also says why).
    private static Rejection? ShotLimit(MatchState state, ModelId attacker, int weapon)
    {
        if (ModelProfile.InfernoCost(weapon) > 0)
        {
            return state.Actions.HasFlag(ActionsTaken.Inferno)
                ? new(ReasonCode.ActionAlreadyTaken, "Burning Inferno has already been cast this activation.", Spells.Ref)
                : null;
        }
        if (weapon == ModelProfile.WordWeapon)
        {
            return state.Actions.HasFlag(ActionsTaken.Word) ? new(ReasonCode.ActionAlreadyTaken, "That ACTION can be taken only once per activation.", RefActions) : null;
        }
        if (ActionLimits.ShootTaken(state, weapon))
        {
            return new(ReasonCode.ActionAlreadyTaken, "A Shoot ACTION can be taken only once per activation.", RefActions);
        }
        return ActionLimits.ShootExcluded(state, attacker, weapon) is { } excluded ? new(ReasonCode.ActionExcluded, excluded, ActionLimits.Ref) : null;
    }

    private static Rejection? ValidateShoot(MatchState state, Shoot c)
    {
        if (ValidateActing(state, c.Seat, c.Attacker, out var attacker) is { } rejection)
        {
            return rejection;
        }
        if (ShotLimit(state, c.Attacker, c.Weapon) is { } limited)
        {
            return limited;
        }
        var target = state.FindModel(c.Target);
        if (target is null)
        {
            return new(ReasonCode.UnknownModel, "There is no such target.", Board.RefAttack);
        }
        var assessment = Board.Assess(state, attacker!, target, c.Weapon);
        return assessment.IsLegal ? null : new(assessment.Refusal!.Value, assessment.Text, assessment.RuleRef);
    }

    // Roster stage R5h (U113): a Medi-kit's Treat ACTION (p. 84).
    private static Rejection? ValidateTreat(MatchState state, TreatModel c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var medic) is { } rejection)
        {
            return rejection;
        }
        if (!Enum.IsDefined(c.Choice))
        {
            return new(ReasonCode.InvalidChoice, "That is not one of the choices on offer.", RefTreat);
        }
        if (state.Setup!.ProfileOf(c.Model) is not { Treats: true })
        {
            return new(ReasonCode.NoSuchAction, "Only a model with a Medi-kit can take a Treat ACTION.", RefTreat);
        }
        if (state.Actions.HasFlag(ActionsTaken.Treat))
        {
            return new(ReasonCode.ActionAlreadyTaken, "A Treat ACTION can be taken only once per activation.", RefActions);
        }
        return Reducer.TreatRefusal(state, medic!, c.Target, c.Choice) is { } why ? new(ReasonCode.NothingToTreat, why, RefTreat) : null;
    }

    public const string RefTreat = "1.0.2 p. 84";

    // Roster stage R6b (U118): an Aim or Fortify ACTION (Warbands pp. 28, 33, 85), once per activation each.
    // Rules 1.1 (U161): Left-Hand Path as the model's Move or Dash: its own limits on that ACTION, not engaged, and the spell.
    private static Rejection? ValidateVanish(MatchState state, VanishModel c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var model) is { } rejection)
        {
            return rejection;
        }
        var action = c.Dash ? ActionsTaken.Dash : ActionsTaken.Move;
        if (state.Actions.HasFlag(action))
        {
            return new(ReasonCode.ActionAlreadyTaken, $"A {action} ACTION can be taken only once per activation.", RefActions);
        }
        if (action == ActionsTaken.Move && (state.Actions & (ActionsTaken.Charge | ActionsTaken.Retreat)) != 0)
        {
            return new(ReasonCode.ActionAlreadyTaken, "A model can take a Move or a Charge or a Retreat ACTION, but not more than one.", RefActions);
        }
        if (ActionLimits.MoveExcluded(state, c.Model) is { } heavy)
        {
            return new(ReasonCode.ActionExcluded, heavy, ActionLimits.Ref);
        }
        if (model!.Status != ModelStatus.Standing)
        {
            return new(ReasonCode.ModelNotStanding, "A Down model cannot vanish.", Spells.Ref);
        }
        if (Board.IsEngaged(state, model))
        {
            return new(ReasonCode.MoveIllegal, "A model within 1\" of an enemy must Retreat; it cannot vanish.", Board.RefMove);
        }
        if (Board.VanishPoints(state, model).Count == 0)
        {
            return new(ReasonCode.MoveIllegal, "There is nowhere within 24\" for the model to reappear.", Spells.Ref);
        }
        return Reducer.SpellRefusal(state, c.Model, SpellKind.LeftHandPath, 2) is { } why ? new(ReasonCode.SpellNotReady, why, Spells.Ref) : null;
    }

    private static Rejection? ValidateSelfAction(MatchState state, TakeSelfAction c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var actor) is { } rejection)
        {
            return rejection;
        }
        if (!Enum.IsDefined(c.Action))
        {
            return new(ReasonCode.InvalidChoice, "That is not one of the choices on offer.", RefSelfAction);
        }
        if (!Reducer.MayTakeSelfAction(state, c.Model, c.Action))
        {
            return new(ReasonCode.NoSuchAction, $"Only a model whose unit has the {c.Action} ACTION can take it.", RefSelfAction);
        }
        if (state.Actions.HasFlag(Reducer.SelfActionFlag(c.Action)))
        {
            return new(ReasonCode.ActionAlreadyTaken, $"A {c.Action} ACTION can be taken only once per activation.", RefActions);
        }
        // U177: Claim Reliquary, by a standing model within 1" of a Reliquary nobody has claimed this Turn.
        if (c.Action == SelfActionKind.ClaimRelic && Scenarios.RelicHunt.ClaimRefusal(state, actor!) is { } relicWhy)
        {
            return new(ReasonCode.NotACandidate, relicWhy, Scenarios.RelicHunt.Ref);
        }
        // Armoured Train (U193): Unlock Wagon at a door, Draw Supplies at a crate.
        if (c.Action is SelfActionKind.UnlockWagon or SelfActionKind.DrawSupplies && Scenarios.ArmouredTrain.ActionRefusal(state, actor!, c.Action) is { } trainWhy)
        {
            return new(ReasonCode.NotACandidate, trainWhy, Scenarios.ArmouredTrain.Ref);
        }
        // Hide ACTION (U126): only in contact with terrain at least 1/2" high.
        if (c.Action == SelfActionKind.Ram && Reducer.RamRefusal(state, actor!) is { } ramWhy)
        {
            return new(ReasonCode.ActionExcluded, ramWhy, RefRam);
        }
        if (c.Action is SelfActionKind.SetMine or SelfActionKind.Defuse && Reducer.MineRefusal(state, actor!, c.Action) is { } mineWhy)
        {
            return new(ReasonCode.NotAgainstTerrain, mineWhy, Board.RefMine);
        }
        // Rules 1.1 (U157): an Elemental Change switches to one of the other two elements.
        if (Reducer.IsElementChange(c.Action) && Reducer.ElementRefusal(state, actor!, c.Action) is { } elementWhy)
        {
            return new(ReasonCode.InvalidChoice, elementWhy, RefElement);
        }
        if (c.Action == SelfActionKind.Hide && Reducer.HideRefusal(state, actor!) is { } hideWhy)
        {
            return new(ReasonCode.NotAgainstTerrain, hideWhy, Board.RefHide);
        }
        // Rules 1.1 (U148): Loudspeakers names the friends that move; no other ACTION does.
        if (!c.Movers.IsEmpty && (c.Action != SelfActionKind.Loudspeakers || c.Movers.Distinct().Count() != c.Movers.Length
            || !c.Movers.All(Board.RallyCandidates(state, actor!).Contains)))
        {
            return new(ReasonCode.NotACandidate, "Only Loudspeakers names movers: standing friends within 8\" of the model, each once.", Board.RefLoudspeakers);
        }
        // Rules 1.1 (U147): Puppet Master is taken on another model within 12" in sight.
        if (c.Action == SelfActionKind.PuppetMaster)
        {
            return c.Target is not { } puppet ? new(ReasonCode.UnknownModel, "A Puppet Master ACTION needs a target.", Board.RefPuppet)
                : Board.PuppetRefusal(state, actor!, puppet) is { } puppetWhy ? new(ReasonCode.TargetOutOfRange, puppetWhy, Board.RefPuppet) : null;
        }
        // Rules 1.1 (U204).
        if (RiteRules.RiteOf(c.Action) != Rites.None)
        {
            return RiteRules.Refusal(state, actor!, c.Action, c.Target) is { } riteWhy ? new(ReasonCode.NotACandidate, riteWhy, RiteRules.Ref) : null;
        }
        // Roster stage R6e (U121): a Laying on of Hands is taken on a friend with a BLOOD MARKER; no other ACTION has a target.
        // Rules 1.1 (U163): a Mend is taken on a friendly ARTIFICIAL model with markers.
        if (c.Action == SelfActionKind.Mend)
        {
            return c.Target is not { } mended ? new(ReasonCode.UnknownModel, "A Mend ACTION needs a target.", RefSelfAction)
                : Reducer.MendRefusal(state, actor!, mended) is { } mendWhy ? new(ReasonCode.NothingToTreat, mendWhy, RefSelfAction) : null;
        }
        if (c.Action != SelfActionKind.LayingOnHands)
        {
            return c.Target is null ? null : new(ReasonCode.InvalidChoice, $"A {c.Action} ACTION has no target.", RefSelfAction);
        }
        return c.Target is not { } target ? new(ReasonCode.UnknownModel, "A Laying on of Hands ACTION needs a target.", RefSelfAction)
            : Reducer.HandsRefusal(state, actor!, target) is { } why ? new(ReasonCode.NothingToTreat, why, RefSelfAction) : null;
    }

    public const string RefElement = "Warbands p. 82";
    public const string RefClaws = "Warbands p. 108";

    public const string RefSelfAction = "Warbands pp. 28, 33, 53, 55, 85, 110";

    // Rules 1.1 (U149): Temporal Assassin's split through time.
    // Rules 1.1 (U151): a Raining Blood ACTION, once per activation, paid with one SIN MARKER per target.
    private static Rejection? ValidateRain(MatchState state, RainBlood c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var caster) is { } rejection)
        {
            return rejection;
        }
        if (state.Setup!.ProfileOf(c.Model) is not { RainingBlood: true })
        {
            return new(ReasonCode.NoSuchAction, "Only a model with the Raining Blood spell can cast it.", Spells.Ref);
        }
        if (caster!.Status != ModelStatus.Standing)
        {
            return new(ReasonCode.ModelNotStanding, "A Down model cannot take a Cast Spell ACTION.", Spells.Ref);
        }
        if (Reducer.RainRefusal(state, caster, c.Targets) is { } why)
        {
            return new(ReasonCode.NotACandidate, why, Spells.Ref);
        }
        return Reducer.SpellRefusal(state, c.Model, SpellKind.RainingBlood, c.Targets.Length) is { } spellWhy
            ? new(ReasonCode.SpellNotReady, spellWhy, Spells.Ref) : null;
    }

    // Rules 1.1 Court variant spells (U166): a Cast Spell ACTION aimed at one model, once per activation each.
    private static Rejection? ValidateRite(MatchState state, UseRite c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var model) is { } rejection)
        {
            return rejection;
        }
        if (!RiteRules.Has(state, c.Model, c.Rite))
        {
            return new(ReasonCode.NoSuchAction, "This model has nothing of that kind to use.", RiteRules.Ref);
        }
        return RiteRules.UseRefusal(state, model!, c.Rite, c.Target) is { } why ? new(ReasonCode.NotACandidate, why, RiteRules.Ref) : null;
    }

    // Wrathful Cherub Face (U204): what the active model may not do beside it.
    private static Rejection? CherubRefusal(MatchState state, Command command)
    {
        if (state.Pending is not null || state.InProgress is not null || state.ActiveModel is not { } active || ActingSeat(command) != state.FindModel(active)!.Seat || command is EndActivation
            || PerkRules.Overawed(state, state.FindModel(active)!, command is RetreatModel, command is DashModel or TreatModel || command is TakeSelfAction s && Enum.IsDefined(s.Action) && Reducer.SelfActionRisky(state, state.FindModel(active)!, s.Action)) is not { } why)
        {
            return null;
        }
        return new(ReasonCode.ActionExcluded, why, PerkRules.Ref);
    }

    private static Rejection? ValidateHex(MatchState state, CastHex c)
    {
        if (ValidateActing(state, c.Seat, c.Caster, out var caster) is { } rejection)
        {
            return rejection;
        }
        if (c.Spell is not (SpellKind.WhatIsYours or SpellKind.ExquisitePain or SpellKind.CovetedPosition or SpellKind.LightOfSamael or SpellKind.CharmOfAcedia or SpellKind.CallOfTheFlesh or SpellKind.UncaringGluttony))
        {
            return new(ReasonCode.NoSuchAction, "That spell is not cast at a model this way.", Spells.Ref);
        }
        if (caster!.Status != ModelStatus.Standing)
        {
            return new(ReasonCode.ModelNotStanding, "A Down model cannot take a Cast Spell ACTION.", Spells.Ref);
        }
        if (Reducer.SpellRefusal(state, c.Caster, c.Spell, c.Cost) is { } spellWhy)
        {
            return new(ReasonCode.SpellNotReady, spellWhy, Spells.Ref);
        }
        if (state.Actions.HasFlag(Reducer.SpellAction(c.Spell)))
        {
            return new(ReasonCode.SpellNotReady, $"{Spells.Name(c.Spell)} has already been cast this activation.", Spells.Ref);
        }
        if (c.Spell is SpellKind.CharmOfAcedia or SpellKind.CallOfTheFlesh)
        {
            // Rules 1.1 (U184): cast on the caster itself (its next ACTION).
            return c.Target != c.Caster || c.Blessing ? new(ReasonCode.NotACandidate, $"{Spells.Name(c.Spell)} is cast with no target (send the caster itself).", Spells.Ref) : null;
        }
        return c.Blessing && c.Spell != SpellKind.WhatIsYours
            ? new(ReasonCode.NotACandidate, "Only What is Yours is Mine takes a BLESSING MARKER.", Spells.Ref)
            : Board.HexRefusal(state, caster, c.Spell, c.Target, c.Blessing, c.Piece) is { } why ? new(ReasonCode.NotACandidate, why, Spells.Ref) : null;
    }

    // Rules 1.1 (U153): a Slavemaster Cast Spell ACTION, once per activation, on a friendly Chain Fiend within 18".
    private static Rejection? ValidateCommandFiend(MatchState state, CommandFiend c)
    {
        if (ValidateActing(state, c.Seat, c.Caster, out var caster) is { } rejection)
        {
            return rejection;
        }
        if (state.Setup!.ProfileOf(c.Caster) is not { Slavemaster: true })
        {
            return new(ReasonCode.NoSuchAction, "Only a model with the Slavemaster spell can cast it.", Spells.Ref);
        }
        if (state.Actions.HasFlag(ActionsTaken.Slavemaster))
        {
            return new(ReasonCode.ActionAlreadyTaken, "Slavemaster is cast once per activation.", Spells.Ref);
        }
        if (Reducer.FiendRefusal(state, caster!, c.Fiend) is { } why)
        {
            return new(ReasonCode.NotACandidate, why, Spells.Ref);
        }
        return Reducer.SpellRefusal(state, c.Caster, SpellKind.Slavemaster, 1) is { } spellWhy
            ? new(ReasonCode.SpellNotReady, spellWhy, Spells.Ref) : null;
    }

    // Rules 1.1 (U149): the places a split by that model to that target may go to (for the client and the bot).
    public static IReadOnlyList<Point2> SplitPoints(MatchState state, ModelId model, ModelId target)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.FindModel(model) is { } m ? Board.SplitPoints(state, m, target) : [];
    }

    // Rules 1.1 (U148): the friends a Loudspeakers ACTION by that model would call now, in order.
    // Rules 1.1 (U157): the element a model's weapons have now (FIRE, GAS or SHRAPNEL; none without Mastery of the
    // Elements), and the one an Elemental Change ACTION switches to.
    public static WeaponKeywords ElementNow(MatchState state, ModelId model) => Reducer.ElementNow(state, model);

    public static WeaponKeywords ElementOf(SelfActionKind action) => Reducer.ElementOf(action);

    // Rules 1.1 (U160): the Flame Cannon's line aimed at a point (from, to; null when it cannot be drawn) and the models it
    // would hit, for previews and the bot.
    public static (Point2 From, Point2 To)? FlameLineAt(MatchState state, ModelId attacker, Point2 at, int weapon) =>
        state.FindModel(attacker) is { } model ? Board.FlameLine(state, model, at, weapon) : null;

    // Rules 1.1 (U213): what a Gas Censer's Cloud of Gas would hit now.
    public static IReadOnlyList<ModelId> CloudHits(MatchState state, ModelId attacker, int weapon) =>
        state.FindModel(attacker) is { } model ? GearRules.CloudHits(state, model, weapon) : [];

    public static IReadOnlyList<ModelId> FlameHitsAt(MatchState state, ModelId attacker, Point2 at, int weapon) =>
        state.FindModel(attacker) is { } model ? Board.FlameHits(state, model, at, weapon) : [];

    // Rules 1.1 (U158): whether Abyssal Claws' move to At would end within 1" of another enemy (it may fight again).
    public static bool ClawFightsAgainAt(MatchState state, ClawsDue due, Point2 at)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(due);
        return state.FindModel(due.Model) is { } model && Board.ClawFightsAgain(TurnRules.WithModel(state, Board.Placed(state, model, at)), due.Model, due.Target);
    }

    public static IReadOnlyList<ModelId> RallyCandidates(MatchState state, ModelId model)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.FindModel(model) is { } m ? Board.RallyCandidates(state, m) : [];
    }

    // Rules 1.1 (U147): the places offered for the Puppet Master's move now (empty when none is waiting).
    public static IReadOnlyList<Point2> PuppetPoints(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Puppet is { } pull ? Board.PuppetPoints(state, pull) : [];
    }
    public const string RefRam = "1.1, Brazen Bull";

    // Rules 1.1 (U139): the standing models a Living Battering Ram would roll against now, in order.
    public static IReadOnlyList<ModelId> RamTargets(MatchState state, ModelId model)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.FindModel(model) is { } m ? Reducer.RamTargets(state, m) : [];
    }

    // Where a move along this path by that model would halt: Mine Markers (p. 162) and MINED terrain pieces (rules 1.1, U146).
    public static System.Collections.Immutable.ImmutableArray<Geometry.MineStopPoint> MineStops(MatchState state, ModelId model, IReadOnlyList<Geometry.Point2> path)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(path);
        return state.FindModel(model) is { } m ? Board.MineStops(state, m, path) : [];
    }

    // Rules 1.1 (U146): the terrain piece a Set Mine ACTION or Defuse Mine by that model would work on now, or null.
    public static string? MinePiece(MatchState state, ModelId model, SelfActionKind action)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.FindModel(model) is { } m ? Reducer.MinePiece(state, m, action) : null;
    }

    // Roster stage R6b: the bonus dice of an Aim or Fortify roll, and what a successful Aim adds to the model's shots now.
    public static int SelfActionDice(SelfActionKind action) => action == SelfActionKind.Aim ? Reducer.AimDice : 0;

    // Roster stage R6e (U121): the bonus dice of any of these ACTIONS' rolls for this model, whether that roll is Risky,
    // the friends an Enforced Orthodoxy would stand up now, and the BLOOD MARKERS a Laying on of Hands' target has.
    public static int SelfActionBonus(MatchState state, ModelId model, SelfActionKind action) =>
        state.Setup?.ProfileOf(model) is { } profile ? Reducer.SelfActionBonus(profile, action) : 0;

    // The battlefield as it is now, for the client's previews: with the shrines, craters and the Dragon added to the
    // scenario's own (TableNow), and as this model moves over it (MoveTable).
    // Whether the model is under a bridge there (U197).
    public static bool UnderAt(MatchState state, ModelState model, Point2 at) => Board.UnderAt(state, model, at);

    // The model's base there (as it stands, or as it would lie there), on its set-up place, and the way an oval base points
    // after that move (U235; null for a round one).
    public static ModelBody? BodyAt(MatchState state, ModelState model, Point2 at) => Board.BodyAt(state, model, at);

    public static ModelBody SetUpBody(MatchState state, ModelState model, Point2 at) => Board.BodyFor(state, model, at);

    public static Point2? FacingAfter(MatchState state, ModelState model, System.Collections.Immutable.ImmutableArray<Point2> path) =>
        path.IsDefaultOrEmpty || model.Position is null ? model.Facing : Board.Placed(state, model, path, path[^1]).Facing;

    public static Battlefield? TableNow(MatchState state) => Board.ScenarioOf(state)?.Battlefield;

    // The scenario's own table without the pieces Explosive Charges have brought down (U218).
    public static Battlefield? FieldLeft(MatchState state) => state.Setup?.Scenario is not { } scenario ? null
        : state.Razed.IsEmpty ? scenario.Battlefield : Board.ScenarioOf(state with { Shrines = [], Craters = [], SetPieces = [], Dragon = null })!.Battlefield;

    public static Battlefield? MoveTable(MatchState state, ModelId model) =>
        state.Setup?.Scenario is not null && state.FindModel(model) is { } m ? Board.MoveField(state, m) : null;

    // U196: the model stands on the Dragon: its Success Rolls are Risky.
    public static bool OnDragon(MatchState state, ModelId model) => state.FindModel(model) is { } m && Scenarios.DragonHunt.Rides(state, m);

    public static bool SelfActionRisky(MatchState state, ModelId model, SelfActionKind action) =>
        state.FindModel(model) is { } m && Reducer.SelfActionRisky(state, m, action);

    public static IReadOnlyList<ModelId> OrthodoxyStands(MatchState state, ModelId model) =>
        state.FindModel(model) is { } m ? Reducer.OrthodoxyStands(state, m) : [];

    // Rules 1.1 Forbidden Pleasures (U185): the model whose pick is asked for now, if any.
    public static ModelId? PleasureGiver(MatchState state) => Reducer.PleasureGiver(state)?.Id;

    // Rules 1.1 Field Shrine (U189): the model whose shrine's place is asked for now, if any.
    public static GearChoice? GearAsked(MatchState state) => GearRules.Asked(state);

    public static ModelId? ShrineOwner(MatchState state) => Reducer.ShrineOwed(state)?.Id;

    public static string? HandsRefusal(MatchState state, ModelId model, ModelId target) =>
        state.FindModel(model) is { } m ? Reducer.HandsRefusal(state, m, target) : "There is no such model.";

    public static int AimedDice(MatchState state, ModelId shooter) => Reducer.AimedDice(state, shooter);

    // Roster stage R6c (U119): the Dash roll's die from a Musical Instrument within 4" alone, and Counter-Charge's die on
    // the active model's Melee Attacks now.
    public static int FanfareDice(MatchState state, ModelId model) => state.FindModel(model) is { } m ? Reducer.FanfareDice(state, m) : 0;

    public static int CounterDice(MatchState state, ModelId attacker) => Reducer.CounterDice(state, attacker);

    public static int DiveDice(MatchState state, ModelId attacker) => Reducer.DiveDice(state, attacker);

    // Roster stage R6d (U120): Overwhelming Horde's DICE on a Melee Attack with that weapon now.
    public static int HordeDice(MatchState state, ModelId attacker, int weapon) => Reducer.HordeDice(state, attacker, weapon);

    // Roster stage R5j (U115): a Trigger Martyrdom Device ACTION (Warbands p. 58), once per game.
    private static Rejection? ValidateTrigger(MatchState state, TriggerMartyrdom c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var bearer) is { } rejection)
        {
            return rejection;
        }
        if (state.Setup!.ProfileOf(c.Model) is not ({ Martyrdom: true } or { BurstingGut: true }))
        {
            return new(ReasonCode.NoSuchAction, "Only a model with a Martyrdom Device can take a Trigger Martyrdom Device ACTION.", Board.RefMartyrdom);
        }
        return Reducer.MartyrdomRefusal(state, bearer!) is { } why
            ? new(bearer!.MartyrdomSpent ? ReasonCode.ActionAlreadyTaken : ReasonCode.ModelNotStanding, why, Board.RefMartyrdom)
            : null;
    }

    // Roster stage R5j: the models a Martyrdom Device would hit now (its bearer last) and those within 1" of it, for the
    // client's preview.
    public static (IReadOnlyList<ModelId> Hit, IReadOnlyList<ModelId> Close) MartyrdomHits(MatchState state, ModelId bearer) =>
        state.FindModel(bearer) is { } m ? Board.MartyrdomHits(state, m) : ([], []);

    // Roster stage R5h: the bonus dice of a Treat roll (Holy Water of Lalibela).
    public static int TreatDice(MatchState state, ModelId model) => Reducer.TreatDice(state, model);

    // Roster stage R5a (U105): a Shoot ACTION with a BLAST weapon aimed at a point (p. 53).
    private static Rejection? ValidateShootPoint(MatchState state, ShootPoint c)
    {
        if (ValidateActing(state, c.Seat, c.Attacker, out var attacker) is { } rejection)
        {
            return rejection;
        }
        if (ShotLimit(state, c.Attacker, c.Weapon) is { } limited)
        {
            return limited;
        }
        var assessment = Board.AssessPoint(state, attacker!, c.At, c.Weapon);
        return assessment.IsLegal ? null : new(assessment.Refusal!.Value, assessment.Text, assessment.RuleRef);
    }

    private static Rejection? ValidateCharge(MatchState state, ChargeModel c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var charger) is { } rejection)
        {
            return rejection;
        }
        if ((state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat)) != 0)
        {
            return new(ReasonCode.ActionAlreadyTaken, "A model can take a Move or a Charge or a Retreat ACTION, but not more than one.", RefActions);
        }
        if (ActionLimits.MeleeExcluded(state, c.Model, ActionsTaken.Charge) is { } excluded)
        {
            return new(ReasonCode.ActionExcluded, excluded, ActionLimits.Ref);
        }
        var target = state.FindModel(c.Target);
        if (target is null)
        {
            return new(ReasonCode.UnknownModel, "There is no such target.", Board.RefCharge);
        }
        // Rules 1.1 (U212).
        if (GearRules.DrawnTo(state, charger!, c.Target) is { } drawn)
        {
            return new(ReasonCode.MustCharge, $"Tarnished Armour: it can reach {drawn} with its Movement alone, so it must charge it.", Board.RefCharge);
        }
        // Rules 1.1 (U129): a charge only an interposing enemy prevents is turned on that enemy (Execute).
        var refusal = Board.AssessCharge(state, charger!, target);
        return refusal is not null && Board.Interposer(state, charger!, target) is not null ? null : refusal;
    }

    private static Rejection? ValidateRetreat(MatchState state, RetreatModel c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var model) is { } rejection)
        {
            return rejection;
        }
        if ((state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat)) != 0)
        {
            return new(ReasonCode.ActionAlreadyTaken, "A model can take a Move or a Charge or a Retreat ACTION, but not more than one.", RefActions);
        }
        if (ActionLimits.MoveExcluded(state, c.Model) is { } heavy)
        {
            return new(ReasonCode.ActionExcluded, heavy, ActionLimits.Ref);
        }
        if (c.Path.IsDefaultOrEmpty)
        {
            return new(ReasonCode.MoveIllegal, "A retreat needs at least one point to move to.", Board.RefRetreat);
        }
        if (c.Path.Length > ModelMoved.MaxWaypoints)
        {
            return new(ReasonCode.TooManyWaypoints, $"A move has at most {ModelMoved.MaxWaypoints} waypoints.", Board.RefMove);
        }
        return Board.CheckRetreat(state, model!, c.Path);
    }

    // Supply Raid (U176): an attack at a Supply Cache is the model's Shoot ACTION (HEAVY only) or its Fight ACTION.
    private static Rejection? ValidateAttackCache(MatchState state, AttackCache c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var attacker) is { } rejection)
        {
            return rejection;
        }
        if (!Scenarios.SupplyRaid.Is(state.Setup) || state.Raid is null)
        {
            return new(ReasonCode.NoSuchAction, "Supply Caches are only in the Supply Raid scenario.", Scenarios.SupplyRaid.Ref);
        }
        if (!Enum.IsDefined(c.Kind))
        {
            return new(ReasonCode.InvalidChoice, "That is not an attack kind.", Scenarios.SupplyRaid.Ref);
        }
        if (c.Kind == AttackKind.Ranged)
        {
            if (ShotLimit(state, c.Model, c.Weapon) is { } limited)
            {
                return limited;
            }
        }
        else
        {
            if (ActionLimits.FightTaken(state, c.Model, c.Weapon) || NextFightAttack(state, c.Model) is not null)
            {
                return new(ReasonCode.ActionAlreadyTaken, "A Fight ACTION can be taken only once per activation.", RefActions);
            }
            if (ActionLimits.MeleeExcluded(state, c.Model, ActionsTaken.Fight) is { } excluded)
            {
                return new(ReasonCode.ActionExcluded, excluded, ActionLimits.Ref);
            }
        }
        return Scenarios.SupplyRaid.AttackRefusal(state, attacker!, c.Cache, c.Kind, c.Weapon) is { } why
            ? new(ReasonCode.NotACandidate, why, Scenarios.SupplyRaid.Ref) : null;
    }

    // Rules 1.1 Field Shrine (U189): an attack at an enemy Field Shrine is the model's Shoot or Fight ACTION.
    private static Rejection? ValidateAttackShrine(MatchState state, AttackShrine c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var attacker) is { } rejection)
        {
            return rejection;
        }
        if (!Enum.IsDefined(c.Kind))
        {
            return new(ReasonCode.InvalidChoice, "That is not an attack kind.", Board.RefShrine);
        }
        if (c.Kind == AttackKind.Ranged)
        {
            if (ShotLimit(state, c.Model, c.Weapon) is { } limited)
            {
                return limited;
            }
        }
        else
        {
            if (ActionLimits.FightTaken(state, c.Model, c.Weapon) || NextFightAttack(state, c.Model) is not null)
            {
                return new(ReasonCode.ActionAlreadyTaken, "A Fight ACTION can be taken only once per activation.", RefActions);
            }
            if (ActionLimits.MeleeExcluded(state, c.Model, ActionsTaken.Fight) is { } excluded)
            {
                return new(ReasonCode.ActionExcluded, excluded, ActionLimits.Ref);
            }
        }
        return Board.ShrineAttackRefusal(state, attacker!, c.Shrine, c.Kind, c.Weapon) is { } why ? new(ReasonCode.NotACandidate, why, Board.RefShrine) : null;
    }

    private static void ExecuteAttackShrine(Run run, AttackShrine c, IDiceSource dice)
    {
        var state = run.State;
        var net = Board.ShrineAttackDice(state, state.FindModel(c.Model)!, c.Shrine, c.Kind, c.Weapon);
        var (bonus, penalty) = Dice.AttackDice.With(0, 0, net);
        run.Emit(new ShrineAttacked(c.Model, c.Shrine, c.Kind, c.Weapon, SuccessRoll.Roll(dice, bonus, penalty)));
    }

    // Don't Breathe (U179): a shot at a Gas Cloud is the model's Shoot ACTION.
    private static Rejection? ValidateShootCloud(MatchState state, ShootCloud c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var attacker) is { } rejection)
        {
            return rejection;
        }
        if (ShotLimit(state, c.Model, c.Weapon) is { } limited)
        {
            return limited;
        }
        return Scenarios.DontBreathe.CloudShotRefusal(state, attacker!, c.Cloud, c.Weapon) is { } why
            ? new(ReasonCode.NotACandidate, why, Scenarios.DontBreathe.Ref) : null;
    }

    private static void ExecuteShootCloud(Run run, ShootCloud c, IDiceSource dice)
    {
        var state = run.State;
        var net = Scenarios.DontBreathe.CloudShotDice(state, state.FindModel(c.Model)!, c.Cloud, c.Weapon);
        var (bonus, penalty) = Dice.AttackDice.With(0, 0, net);
        run.Emit(new CloudShot(c.Model, c.Cloud, c.Weapon, SuccessRoll.Roll(dice, bonus, penalty)));
    }

    private static void ExecuteAttackCache(Run run, AttackCache c, IDiceSource dice)
    {
        var state = run.State;
        var net = Scenarios.SupplyRaid.AttackDice(state, state.FindModel(c.Model)!, c.Cache, c.Kind, c.Weapon);
        var (bonus, penalty) = Dice.AttackDice.With(0, 0, net);
        run.Emit(new CacheAttacked(c.Model, c.Cache, c.Kind, c.Weapon, SuccessRoll.Roll(dice, bonus, penalty)));
    }

    private static Rejection? ValidateFight(MatchState state, FightModel c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var attacker) is { } rejection)
        {
            return rejection;
        }
        // Roster stage R5i (U114): a Grind to Dust ACTION (weapon GrindWeapon) is its own ACTION, once per activation; it
        // is not a Fight ACTION, so the Shoot/Fight limits do not apply, and it ends a Fight's attacks still to come.
        if (c.Weapon == ModelProfile.GrindWeapon)
        {
            if (state.Setup!.ProfileOf(c.Model) is not { GrindsToDust: true })
            {
                return new(ReasonCode.NoSuchAction, "Only a model with Piston Legs can take a Grind to Dust ACTION.", Board.RefGrind);
            }
            if (state.Actions.HasFlag(ActionsTaken.Grind))
            {
                return new(ReasonCode.ActionAlreadyTaken, "A Grind to Dust ACTION can be taken only once per activation.", RefActions);
            }
            return state.FindModel(c.Target) is { } prey ? Board.AssessMelee(state, attacker!, prey, c.Weapon).Refusal
                : new(ReasonCode.UnknownModel, "There is no such target.", Board.RefMelee);
        }
        // Roster stage R6d (U120): a Trample ACTION (weapon TrampleWeapon), the same kind of ACTION.
        if (c.Weapon == ModelProfile.TrampleWeapon)
        {
            if (state.Setup!.ProfileOf(c.Model) is not { Tramples: true })
            {
                return new(ReasonCode.NoSuchAction, "Only a model whose unit has it can take a Trample ACTION.", Board.RefTrample);
            }
            if (state.Actions.HasFlag(ActionsTaken.Trample))
            {
                return new(ReasonCode.ActionAlreadyTaken, "A Trample ACTION can be taken only once per activation.", RefActions);
            }
            return state.FindModel(c.Target) is { } trampled ? Board.AssessMelee(state, attacker!, trampled, c.Weapon).Refusal
                : new(ReasonCode.UnknownModel, "There is no such target.", Board.RefMelee);
        }
        // Roster stage R3 (U100): a Fight with attacks still to come (a second weapon, CLEAVE) goes on with the next one.
        if (NextFightAttack(state, c.Model) is { } next)
        {
            if (c.Weapon != next.Weapon)
            {
                return new(ReasonCode.WrongWeapon, next.OffHand
                    ? "The Fight goes on with the Off-Hand weapon's attack."
                    : "The Fight goes on with the same weapon's next CLEAVE attack.", Board.RefMelee);
            }
        }
        else
        {
            if (ActionLimits.FightTaken(state, c.Model, c.Weapon))
            {
                return new(ReasonCode.ActionAlreadyTaken, "A Fight ACTION can be taken only once per activation.", RefActions);
            }
            if (Reducer.SplitFightRefusal(state, c.Model, c.Target, c.Weapon) is { } splitWhy)
            {
                return new(ReasonCode.WrongWeapon, splitWhy, Board.RefSplit);
            }
            if (ActionLimits.MeleeExcluded(state, c.Model, ActionsTaken.Fight) is { } excluded)
            {
                return new(ReasonCode.ActionExcluded, excluded, ActionLimits.Ref);
            }
        }
        var target = state.FindModel(c.Target);
        return target is null ? new(ReasonCode.UnknownModel, "There is no such target.", Board.RefMelee) : Board.AssessMelee(state, attacker!, target, c.Weapon).Refusal;
    }

    // Roster stage R3: the next attack of the active model's Fight ACTION, when it has attacks still to come.
    public static MeleeAttackSlot? NextFightAttack(MatchState state, ModelId model) =>
        state.AttacksLeft is { Free: false, Next.Length: > 0 } left && left.Attacker == model && state.ActiveModel == model ? left.Next[0] : null;

    // Roster stage R4a: why a Shoot ACTION is refused for a weapon the model does not have (the server's words).
    public static string NoSuchGun(int weapon) => Board.NoSuchGun(weapon);

    // Rules 1.1 (U151): why a Burning Inferno at that weapon's cost cannot be cast now, or null (also null for other weapons).
    public static string? InfernoUnpaid(MatchState state, ModelId caster, int weapon) => Board.InfernoUnpaid(state, caster, weapon);

    // Roster stage R4b: the models a BLAST attack by attacker at target with that weapon would hit, the target first
    // (empty without BLAST), for the client's previews.
    public static IReadOnlyList<ModelId> BlastHits(MatchState state, ModelId attacker, ModelId target, int weapon = 0) =>
        state.FindModel(attacker) is { } a && state.FindModel(target) is { } t ? Board.BlastHits(state, a, t, weapon) : [];

    // Roster stage R4c: where a missed SCATTER attack may land (the 360 one-degree directions that are possible), and the
    // models a blast landing at a point would hit, for the client's decision bar and board.
    public static IReadOnlyList<Point2> ScatterPoints(MatchState state) =>
        state.InProgress is { Stage: RollStage.Scatter } progress ? Board.ScatterPoints(state, progress).Select(p => p.At).ToList() : [];

    // The first of them, without looking for the rest.
    public static Point2? FirstScatterPoint(MatchState state) =>
        state.InProgress is { Stage: RollStage.Scatter } progress ? Board.ScatterSweep(state, progress).Select(p => (Point2?)p.At).FirstOrDefault() : null;

    public static bool CanScatterTo(MatchState state, Point2 at) =>
        state.InProgress is { Stage: RollStage.Scatter } progress && Board.CanScatterTo(state, progress, at);

    // Roster stage R5a (U105): whether a BLAST attack may be aimed at that point, with its Long Range (for previews).
    public static (Rejection? Refusal, bool LongRange) CheckPoint(MatchState state, ModelId attacker, Point2 at, int weapon = 0)
    {
        if (state.FindModel(attacker) is not { } a)
        {
            return (new(ReasonCode.UnknownModel, "There is no such model.", Board.RefBlast), false);
        }
        var facts = Board.AssessPoint(state, a, at, weapon);
        return (facts.IsLegal ? null : new(facts.Refusal!.Value, facts.Text, facts.RuleRef), facts.LongRange);
    }

    // Roster stage R4c/R5a: the centre a scattering attack in progress scatters from (its target's, or its aimed
    // point), or null.
    public static Point2? ScatterOrigin(MatchState state) =>
        state.InProgress is { Stage: RollStage.Scatter } progress ? Board.ScatterCentre(state, progress) : null;

    public static IReadOnlyList<ModelId> BlastHitsAt(MatchState state, ModelId attacker, Point2 at, int weapon = 0) =>
        state.FindModel(attacker) is { } a ? Board.BlastHitsAt(state, a, at, weapon) : [];

    // Roster stage R3: whether BLOCK gives this Melee Attack a penalty die (the target blocks a model that charged this turn).
    public static bool Blocks(MatchState state, ModelId attacker, ModelId target, int weapon = 0) => Board.Blocks(state, attacker, target, weapon);

    public static bool Fears(MatchState state, ModelId attacker, ModelId target, int weapon = 0) => Board.Fears(state, attacker, target, weapon);

    // Roster stage R5d (U108): the bonus dice a Dash roll (Musical Instrument within 4") and a climb roll (Mountaineer
    // Kit) would start with now, and whether a failed Risky roll ends the model's activation (not with a Crucifix).
    public static int DashDice(MatchState state, ModelId model) => state.FindModel(model) is { } m ? Reducer.DashDice(state, m) + PerkRules.DashParts(state, model).Sum(p => p.Value) : 0;

    public static int ClimbDice(MatchState state, ModelId model, bool jump = false) => Reducer.ClimbDice(state, model, jump);

    public static bool RiskyEnds(MatchState state, ModelId model) => Reducer.RiskyEnds(state, model);

    // Rules 1.1 (U142): the Bodyguard question, then the offer to spend the hit model's Blood Markers, when either is owed.
    private static void OfferBeforeInjury(Run run) => Offer(run);

    // Rules 1.1 (U151): a Burning Inferno is paid for just before its attack is declared.
    private static void CastInferno(Run run, ModelId caster, int weapon)
    {
        if (ModelProfile.InfernoCost(weapon) is > 0 and var cost)
        {
            run.Emit(new SpellCast(caster, SpellKind.BurningInferno, cost, Reducer.SinsFor(run.State, caster, cost)!.Value));
        }
    }

    // Rules 1.1 (U142, U145): whatever is asked before a roll now: a Bodyguard, the model's own Blessing Markers, then the
    // opponent's Blood Markers (Reducer.OfferOwed).
    private static void Offer(Run run)
    {
        if (Reducer.OfferOwed(run.State) is { } owed)
        {
            run.Emit(new DecisionRequested(owed.Kind, owed.Seat));
        }
    }

    // Rules 1.1 (U142, U143): the friends that may take the hit now waiting, and the rule references.
    public static ImmutableArray<ModelId> Guards(MatchState state) => Reducer.Guards(state);
    public static ModelId? BlessedModel(MatchState state) => Reducer.BlessedModel(state)?.Id;

    // Who sets up the next model during Deployment (null when nobody may): alternate from DeploymentFirst, a side with
    // nothing left (or at its Supply Raid cap, U176) lets the other go on. For the bot and the client's display.
    public static Seat? NextDeployer(MatchState state) => TurnRules.NextDeployer(state);

    // Rules 1.1 (U151): the spell offered before the roll now waiting, the SIN MARKERS a spell would take, Glory Lost's
    // dice and why a Raining Blood is refused, for the client.
    public static SpellKind? OfferedSpell(MatchState state) => Reducer.OfferedSpell(state);
    public static ImmutableArray<SinPayment>? SinsFor(MatchState state, ModelId caster, int cost) => Reducer.SinsFor(state, caster, cost);
    public static int GloryDice(MatchState state, ModelId attacker) => Reducer.GloryDice(state, attacker);
    public static string? SpellRefusal(MatchState state, ModelId caster, SpellKind spell, int cost) => Reducer.SpellRefusal(state, caster, spell, cost);
    internal const string RefGuard = "rules 1.1, Bodyguard";
    internal const string RefSlip = "rules 1.1, Time Slip";
    internal const string RefSin = "rules 1.1, SIN MARKERS";
    internal const string RefBlessing = "rules 1.1, BLESSING MARKERS";

    // Roster stage R5k (U116): whether the model's player would be asked to use a Talisman after a failed Risky roll now.
    public static bool TalismanReady(MatchState state, ModelId model) => Reducer.TalismanReady(state, model);

    // Roster stage R6a (U117): a Trench Cleric's aura gives this model NEGATE FEAR now.
    public static bool Inspired(MatchState state, ModelId model) => Board.Inspired(state, model);

    // A failed Risky roll ends the activation, unless the model has a Talisman left: then its player is asked first.
    private static void EndForRisky(Run run, ModelId model)
    {
        // Rules 1.1 (U143): a missed attack at a model with Time Slip asks its player first; the activation still has to
        // end (MustEndActivation), and Advance ends it once that is answered. A commanded model's ACTION ends instead
        // (CommandEnded), and the activation it was lent goes on.
        if (run.State.SlipOwed is not null || run.State.Commanded is not null)
        {
            return;
        }
        if (Reducer.TalismanReady(run.State, model))
        {
            run.Emit(new DecisionRequested(DecisionKind.UseTalisman, run.State.FindModel(model)!.Seat));
        }
        else
        {
            run.Emit(new ActivationEnded(model, ActivationEndReason.RiskyFailure));
        }
    }

    // Roster stage R5e (U109): a Ranged Attack at this model now would have the Urn of the Bitter Ashes' -1 DICE.
    public static bool Whispers(MatchState state, ModelId target) => state.FindModel(target) is { } m && Reducer.Whispers(state, m);

    // Roster stage R5f (U110): the model has the COVER keyword now (a shield, or dug in with a Shovel), and the cover id
    // events name for it.
    public static bool HasCover(MatchState state, ModelId model) => state.FindModel(model) is { } m && Board.HasCover(state, m);

    public const string CoverKeyword = Board.CoverKeyword;

    // The answers that are not Blood Marker spends: free attacks on a retreating model, the friendly model a shot into
    // melee was forced onto, and where a missed SCATTER attack lands (roster stage R4c).
    private static Rejection? ValidateChoice(MatchState state, Command command)
    {
        var (kind, seat) = command switch
        {
            UseGear c => (DecisionKind.Gear, c.Seat),
            FreeFight c => (DecisionKind.FreeFight, c.Seat),
            DeclineFreeFights c => (DecisionKind.FreeFight, c.Seat),
            ChooseFriendlyTarget c => (DecisionKind.ChooseFriendlyTarget, c.Seat),
            ScatterAttack c => (DecisionKind.ChooseScatterPoint, c.Seat),
            UseTalisman c => (DecisionKind.UseTalisman, c.Seat),
            DeclineTalisman c => (DecisionKind.UseTalisman, c.Seat),
            CarryOnCharge c => (DecisionKind.CarryOnCharge, c.Seat),
            StopCharge c => (DecisionKind.CarryOnCharge, c.Seat),
            GuardHit c => (DecisionKind.Bodyguard, c.Seat),
            DeclineGuard c => (DecisionKind.Bodyguard, c.Seat),
            SlipAway c => (DecisionKind.TimeSlip, c.Seat),
            PullStrings c => (DecisionKind.PuppetMove, c.Seat),
            StayPut c => (DecisionKind.TimeSlip, c.Seat),
            ClawStep c => (DecisionKind.ClawMove, c.Seat),
            HoldClaws c => (DecisionKind.ClawMove, c.Seat),
            BurstGut c => (DecisionKind.Burst, c.Seat),
            HoldGut c => (DecisionKind.Burst, c.Seat),
            DiveCharge c => (DecisionKind.DivingCharge, c.Seat),
            JumpCharge c => (DecisionKind.DivingCharge, c.Seat),
            NameSplitTarget c => (DecisionKind.SplitTarget, c.Seat),
            DeclineSplit c => (DecisionKind.SplitTarget, c.Seat),
            SplitThroughTime c => (DecisionKind.SplitPlace, c.Seat),
            CloakInjury c => (DecisionKind.OracleCloak, c.Seat),
            KeepInjury c => (DecisionKind.OracleCloak, c.Seat),
            StandProud c => (DecisionKind.TooProud, c.Seat),
            FallDown c => (DecisionKind.TooProud, c.Seat),
            VanishTo c => (DecisionKind.VanishTo, c.Seat),
            SpendBlessings c => (DecisionKind.SpendBlessings, c.Seat),
            PervertLaw c => (DecisionKind.Perversion, c.Seat),
            CastSpell c => (DecisionKind.CastSpell, c.Seat),
            DeclineSpell c => (DecisionKind.CastSpell, c.Seat),
            InvokeSerpentMoon c => (DecisionKind.SerpentMoon, c.Seat),
            OrderFiend c => (DecisionKind.FiendOrder, c.Seat),
            _ => throw new ArgumentException("Not a choice."),
        };
        if (state.Pending is not { } pending)
        {
            return new(ReasonCode.NoDecisionPending, "There is no decision to make right now.", Board.RefRetreat);
        }
        if (pending.Kind != kind)
        {
            return new(ReasonCode.WrongDecision, $"A different decision is pending ({pending.Kind}).", Board.RefRetreat);
        }
        if (pending.Seat != seat)
        {
            return new(ReasonCode.NotYourTurn, "That decision belongs to the other player.", Board.RefRetreat);
        }
        switch (command)
        {
            case UseGear c:
                return c.Use && GearRules.Refusal(state, GearRules.Asked(state)!, new(c.At, c.Target, c.Terrain)) is { } gearWhy ? new(ReasonCode.InvalidChoice, gearWhy, GearRules.Ref) : null;
            case VanishTo c:
                return Board.VanishRefusal(state, state.FindModel(state.Vanishing!.Value)!, c.At) is { } vanishWhy
                    ? new(ReasonCode.MoveIllegal, vanishWhy, Spells.Ref) : null;
            case InvokeSerpentMoon c:
                return c.Cost == 0 ? null
                    : Reducer.SpellRefusal(state, Reducer.MoonOffered(state)!.Id, SpellKind.SerpentMoon, c.Cost) is { } moonWhy
                        ? new(ReasonCode.SpellNotReady, moonWhy, Spells.Ref) : null;
            case OrderFiend c:
                return !Enum.IsDefined(c.Order) ? new(ReasonCode.InvalidChoice, "That is not one of the Slavemaster's commands.", Spells.Ref)
                    : c.Order != FiendOrder.Sacrifice && state.FindModel(state.Commanded!.Fiend) is not { Status: ModelStatus.Standing }
                        ? new(ReasonCode.ModelNotStanding, "A Down Chain Fiend can only be sacrificed.", Spells.Ref) : null;
            case PervertLaw c:
                return c.Count >= 0 && c.Count <= state.PervertOwed!.Most ? null
                    : new(ReasonCode.InvalidMarkerCount, $"At most {state.PervertOwed!.Most} SIN MARKER{(state.PervertOwed.Most == 1 ? "" : "s")} can come off instead.", RefSin);
            case SpendBlessings c:
                return c.Count >= 0 && c.Count <= Reducer.BlessedModel(state)!.BlessingMarkers ? null
                    : new(ReasonCode.InvalidMarkerCount, "A model cannot spend more BLESSING MARKERS than it has.", RefBlessing);
            case GuardHit c:
                return Reducer.Guards(state).Contains(c.Guard) ? null
                    : new(ReasonCode.NotACandidate, "That model cannot take the hit: it must be a standing friend with Bodyguard and the same faction keyword within 1\" of the model hit.", RefGuard);
            case PullStrings c:
                return Board.StraightRefusal(state, state.FindModel(state.Puppet!.Model)!, c.At, Length.FromInches(state.Puppet.Die)) is { } pullText
                    ? new(ReasonCode.MoveIllegal, pullText, Board.RefPuppet) : null;
            case ClawStep c:
            {
                var clawer = state.FindModel(state.ClawsOwed!.Model)!;
                return c.At == clawer.Position ? new(ReasonCode.MoveIllegal, "Abyssal Claws' move goes somewhere: answer Stay to keep the model where it is.", RefClaws)
                    : Board.StraightRefusal(state, clawer, c.At, Board.ClawReach) is { } clawText ? new(ReasonCode.MoveIllegal, clawText, RefClaws) : null;
            }
            case NameSplitTarget c:
                return Board.SplitTargets(state, state.FindModel(state.InProgress!.Actor)!, state.InProgress.Target!.Value).Contains(c.Target) ? null
                    : new(ReasonCode.NotACandidate, "The second target must be another enemy model the Temporal Assassin could have chosen for this Charge.", Board.RefSplit);
            case SplitThroughTime c:
                return c.Model != state.Split!.Model ? new(ReasonCode.NotACandidate, $"Only {state.Split.Model} is redeployed.", Board.RefSplit)
                    : Board.SplitRefusal(state, state.FindModel(c.Model)!, c.Target, c.At) is { } splitText ? new(ReasonCode.PlacementIllegal, splitText, Board.RefSplit) : null;
            case SlipAway c:
                return Board.SlipRefusal(state, state.FindModel(state.SlipOwed!.Value)!, c.At) is { } slipText
                    ? new(ReasonCode.PlacementIllegal, slipText, RefSlip) : null;
            case FreeFight c:
                if (!Board.FreeFighters(state, state.Retreat!).Any(m => m.Id == c.Attacker))
                {
                    return new(ReasonCode.NotAFreeFighter, "That model cannot attack the retreating model: it must be a standing enemy with a Melee Weapon within 1\" that has not attacked yet.", "1.0.2 p. 37");
                }
                // Rules 1.1 (U130): free strikes come as the model gets just outside each enemy's 1", in that order.
                if (Board.FreeFighters(state, state.Retreat!)[0].Id != c.Attacker)
                {
                    return new(ReasonCode.NotAFreeFighter, $"The retreating model leaves {Board.FreeFighters(state, state.Retreat!)[0].Id}'s 1\" first: that free strike comes first (rules 1.1).", "rules 1.1");
                }
                return c.Weapon != 0 && (c.Weapon < 0 || state.Setup!.ProfileOf(c.Attacker)!.Weapons(AttackKind.Melee) <= c.Weapon)
                    ? new(ReasonCode.NoMeleeWeapon, "That model has no second Melee Weapon.", Board.RefMelee)
                    : null;
            case ChooseFriendlyTarget c:
                var progress = state.InProgress!;
                var shooter = state.FindModel(progress.Actor)!;
                var intended = Board.BodyOf(state, state.FindModel(progress.Target!.Value)!)!;
                return Board.FriendsNear(state, shooter, intended).Any(m => m.Id == c.Victim)
                    ? null
                    : new(ReasonCode.NotACandidate, "The shot must be aimed at one of your own models within 1\" of the target.", Board.RefIntoMelee);
            case ScatterAttack c:
                var scattering = state.InProgress!;
                return Board.CanScatterTo(state, scattering, c.At)
                    ? null
                    : new(ReasonCode.NotACandidate, $"The attack must scatter exactly {scattering.ScatterInches}\" from its target, to a point on the battlefield in Line of Sight of the target.", Board.RefScatter);
            default:
                return null;
        }
    }

    private static int MarkersAvailable(MatchState state, DecisionKind kind)
    {
        var progress = state.InProgress;
        if (progress is null)
        {
            return 0;
        }
        var holder = kind == DecisionKind.SpendMarkersOnSuccessRoll ? progress.Actor : progress.Target;
        var markers = holder is { } id ? state.FindModel(id)?.Markers ?? 0 : 0;
        // Rules 1.1 Morphean Mind (U165): at most 1 against its Success Rolls.
        return kind == DecisionKind.SpendMarkersOnSuccessRoll && holder is { } actor && state.Setup?.ProfileOf(actor) is { MorpheanMind: true }
            ? Math.Min(markers, 1) : markers;
    }

    private static Rejection? ValidateSpend(MatchState state, SpendMarkers c)
    {
        if (state.Pending is not { } pending)
        {
            return new(ReasonCode.NoDecisionPending, "There is no decision to make right now.", RefMarkers);
        }
        if (pending.Kind is not (DecisionKind.SpendMarkersOnSuccessRoll or DecisionKind.SpendMarkersOnInjuryRoll))
        {
            return new(ReasonCode.WrongDecision, $"A different decision is pending ({pending.Kind}).", RefMarkers);
        }
        if (pending.Seat != c.Seat)
        {
            return new(ReasonCode.NotYourTurn, "That decision belongs to the other player.", RefMarkers);
        }
        if (c.Bloodbath)
        {
            return BloodbathCost(state) is not { } cost
                ? new(ReasonCode.InvalidMarkerCount, "A Bloodbath Roll needs 6 Blood Markers on the target (3 if it is Down), before an Injury Roll against it.", RefBloodbath)
                : c.Count != cost
                    ? new(ReasonCode.InvalidMarkerCount, $"A Bloodbath Roll spends exactly {cost} Blood Markers.", RefBloodbath)
                    : null;
        }
        return c.Count < 0 || c.Count > MarkersAvailable(state, pending.Kind)
            ? new(ReasonCode.InvalidMarkerCount, "You can spend from none up to all of the model's Blood Markers.", RefMarkers)
            : null;
    }

    // Bloodbath Rolls (p. 47, U123): the markers a Bloodbath Roll costs before this Injury Roll (6, or 3 if the target is
    // Down), or null when one cannot be made: no Injury Roll decision, too few markers, or a Martyrdom Device's bearer
    // rolling 4D6 for itself.
    internal static int? BloodbathCost(MatchState state)
    {
        if (state.Pending?.Kind != DecisionKind.SpendMarkersOnInjuryRoll || state.InProgress is not { Target: { } id } progress
            || progress.Wears(id) || state.FindModel(id) is not { } target)
        {
            return null;
        }
        var cost = Math.Max((target.Status == ModelStatus.Down ? BloodbathDownCost : BloodbathStandingCost) - (!progress.Martyrdom && PerkRules.Has(state, progress.Actor, Perks.Almoner) ? 1 : 0), BloodbathLeast);
        return target.Markers >= cost ? cost : null;
    }

    internal const int BloodbathStandingCost = 6;
    internal const int BloodbathDownCost = 3;
    // Rules 1.1: whatever lowers it, a Bloodbath Roll never costs fewer than 2 BLOOD MARKERS (Plague Almoner lowers it by 1, U200).
    internal const int BloodbathLeast = 2;

    // ---- executing ----

    private static void ExecuteBoard(Run run, Command command)
    {
        var state = run.State;
        switch (command)
        {
            case PlaceModel c:
                run.Emit(new ModelDeployed(c.Seat, c.Model, c.At));
                break;
            case MoveModel c:
                var move = Board.CheckMove(state, state.FindModel(c.Model)!, c.Path);
                if (move.SideClimb is not null)
                {
                    DeclareClimb(run, c.Model, MoveKind.Move, c.Path);
                }
                else
                {
                    run.Emit(new ModelMoved(c.Model, MoveKind.Move, c.Path, move.Cost));
                }
                break;
            case TriggerMartyrdom c:
            {
                var (hit, close) = Board.MartyrdomHits(state, state.FindModel(c.Model)!);
                run.Emit(new MartyrdomTriggered(c.Model, hit, close));
                break;
            }
            case HandleCrate c:
                run.Emit(new CrateHandled(c.Model, c.Kind, c.Kind == CrateKind.Carry
                    ? Scenarios.ArmouredTrain.CrateNear(run.State, run.State.FindModel(c.Model)!)!.Value.Id
                    : Scenarios.ArmouredTrain.CarriedBy(run.State, c.Model)!));
                // Setting a crate down, or carrying it off, ends the activation.
                if (c.Kind != CrateKind.Carry && run.State.Phase == Phase.Activation && run.State.ActiveModel == c.Model)
                {
                    run.Emit(new ActivationEnded(c.Model, ActivationEndReason.Voluntary));
                }
                break;
            case HandleSamples c:
                ExecuteSample(run, c);
                break;
            case TakeSelfAction c:
                run.Emit(new SelfActionDeclared(c.Model, c.Action) { Target = c.Target, Movers = c.Movers });
                Offer(run);
                break;
            case TreatModel c:
                run.Emit(new TreatDeclared(c.Model, c.Target, c.Choice));
                Offer(run);
                break;
            case DashModel c:
                run.Emit(new DashDeclared(c.Model, c.Path));
                Offer(run);
                break;
            case Shoot c:
                var attacker = state.FindModel(c.Attacker)!;
                var facts = Board.Assess(state, attacker, state.FindModel(c.Target)!, c.Weapon);
                CastInferno(run, c.Attacker, c.Weapon);
                run.Emit(new RangedAttackDeclared(
                    c.Attacker,
                    c.Target,
                    facts.LongRange,
                    facts.InCover,
                    facts.CoverTerrainId,
                    facts.AttackerLevel,
                    facts.TargetLevel,
                    AttackDice.ShotPenalty(facts.LongRange, facts.InCover))
                { IntoMelee = facts.IntoMelee, Elevated = facts.Elevated, Weapon = c.Weapon });
                // A shot into melee asks about markers only once the D6 has settled who is shot (p. 42).
                Offer(run);
                break;
            case ShootPoint c:
            {
                var aiming = state.FindModel(c.Attacker)!;
                var point = Board.AssessPoint(state, aiming, c.At, c.Weapon);
                CastInferno(run, c.Attacker, c.Weapon);
                run.Emit(new PointAttackDeclared(c.Attacker, c.At, point.LongRange) { Weapon = c.Weapon });
                Offer(run);
                break;
            }
            case ChargeModel c:
            {
                var charger = state.FindModel(c.Model)!;
                var target = state.FindModel(c.Target)!;
                run.Emit(Board.AssessCharge(state, charger, target) is null
                    ? new ChargeDeclared(c.Model, c.Target)
                    : new ChargeDeclared(c.Model, Board.Interposer(state, charger, target)!.Value) { RedirectedFrom = c.Target });
                break;
            }
            case RetreatModel c:
                run.Emit(new RetreatDeclared(c.Model, c.Path));
                break;
            case FightModel c:
                DeclareMelee(run, state.FindModel(c.Model)!, state.FindModel(c.Target)!, free: false, c.Weapon, !ModelProfile.IsActionAttack(c.Weapon) && (NextFightAttack(state, c.Model)?.OffHand ?? false));
                break;
            case FreeFight c:
                DeclareMelee(run, state.FindModel(c.Attacker)!, state.FindModel(state.Retreat!.Model)!, free: true, c.Weapon, offHand: false);
                break;
            case DeclineFreeFights c:
                run.Emit(new FreeFightsDeclined(c.Seat));
                break;
            case UseTalisman:
                run.Emit(new TalismanUsed(state.ActiveModel!.Value));
                break;
            case DeclineTalisman:
                run.Emit(new ActivationEnded(state.ActiveModel!.Value, ActivationEndReason.RiskyFailure));
                break;
            case CarryOnCharge:
            {
                var carrying = state.InProgress!;
                var charger = state.FindModel(carrying.Actor)!;
                run.Emit(new ChargeCarriedOn(charger.Id, carrying.Target!.Value, carrying.DashPath, Reducer.CarryOnCost(state, charger, carrying.DashPath)));
                break;
            }
            case StopCharge:
                run.Emit(new ChargeStopped(state.InProgress!.Actor));
                break;
            case GuardHit c:
                run.Emit(new HitTakenByGuard(c.Guard, state.InProgress!.Target!.Value));
                break;
            case DeclineGuard:
                run.Emit(new GuardDeclined(state.InProgress!.Target!.Value));
                break;
            case SlipAway c:
            {
                var slipper = state.FindModel(state.SlipOwed!.Value)!;
                run.Emit(new TimeSlipped(slipper.Id, slipper.Position!.Value, c.At));
                break;
            }
            case StayPut:
                run.Emit(new TimeSlipDeclined(state.SlipOwed!.Value));
                break;
            case ClawStep c:
            {
                var clawer = state.FindModel(state.ClawsOwed!.Model)!;
                var moved = TurnRules.WithModel(state, Board.Placed(state, clawer, c.At));
                run.Emit(new ClawMoved(clawer.Id, clawer.Position!.Value, c.At) { FightsAgain = Board.ClawFightsAgain(moved, clawer.Id, state.ClawsOwed.Target) });
                break;
            }
            case HoldClaws:
                run.Emit(new ClawsHeld(state.ClawsOwed!.Model));
                break;
            case BurstGut:
            {
                var (hit, close) = Board.MartyrdomHits(state, state.FindModel(state.GutsOwed[0])!);
                run.Emit(new MartyrdomTriggered(state.GutsOwed[0], hit, close));
                break;
            }
            case HoldGut:
                run.Emit(new GutHeld(state.GutsOwed[0]));
                break;
            case NameSplitTarget c:
                run.Emit(new SplitDeclared(state.InProgress!.Actor, state.InProgress.Target!.Value, c.Target));
                break;
            case DeclineSplit:
                run.Emit(new SplitDeclined(state.InProgress!.Actor));
                break;
            case DiveCharge:
                run.Emit(new DiveDeclared(state.InProgress!.Actor));
                // The opponent may spend the diver's BLOOD MARKERS on its Risky roll, as on any Success Roll.
                Offer(run);
                break;
            case JumpCharge:
                run.Emit(new DiveDeclined(state.InProgress!.Actor));
                break;
            case CloakInjury:
            {
                var cloaked = state.Foreseen!.Target;
                run.Emit(new SpellCast(cloaked, SpellKind.OracleCloak, 3, Reducer.SinsFor(state, cloaked, 3)!.Value));
                break;
            }
            case KeepInjury:
                run.Emit(new SpellDeclined(state.Foreseen!.Target, SpellKind.OracleCloak));
                break;
            case StandProud:
            {
                var proud = state.Foreseen!.Target;
                run.Emit(new SpellCast(proud, SpellKind.TooProud, 2, Reducer.SinsFor(state, proud, 2)!.Value));
                break;
            }
            case FallDown:
                run.Emit(new SpellDeclined(state.Foreseen!.Target, SpellKind.TooProud));
                break;
            case VanishTo c:
            {
                var vanisher = state.FindModel(state.Vanishing!.Value)!;
                run.Emit(new ModelVanished(vanisher.Id, vanisher.Position!.Value, c.At));
                break;
            }
            case VanishModel c:
                run.Emit(new SpellCast(c.Model, SpellKind.LeftHandPath, 2, Reducer.SinsFor(state, c.Model, 2)!.Value));
                run.Emit(new VanishDeclared(c.Model, c.Dash));
                break;
            case PullStrings c:
            {
                var puppet = state.FindModel(state.Puppet!.Model)!;
                run.Emit(new PuppetMoved(puppet.Id, puppet.Position!.Value, c.At));
                break;
            }
            case SplitThroughTime c:
                run.Emit(new TimeSplit(c.Model, c.Target, state.FindModel(c.Model)!.Position!.Value, c.At));
                break;
            case SpendBlessings c:
                run.Emit(new BlessingsSpent(Reducer.BlessedModel(state)!.Id, c.Count));
                Offer(run);
                break;
            case PervertLaw c:
                run.Emit(new LawPerverted(state.PervertOwed!.Model, c.Count));
                break;
            case CastSpell:
            {
                var caster = Reducer.OfferedCaster(state)!.Value;
                var spell = Reducer.OfferedSpell(state)!.Value;
                var cost = Reducer.OfferedCost(spell);
                run.Emit(new SpellCast(caster, spell, cost, Reducer.SinsFor(state, caster, cost)!.Value));
                Offer(run);
                break;
            }
            case DeclineSpell:
                run.Emit(new SpellDeclined(Reducer.OfferedCaster(state)!.Value, Reducer.OfferedSpell(state)!.Value));
                Offer(run);
                break;
            case InvokeSerpentMoon { Cost: 0 }:
                run.Emit(new SpellDeclined(Reducer.MoonOffered(state)!.Id, SpellKind.SerpentMoon));
                Offer(run);
                break;
            case InvokeSerpentMoon c:
            {
                var moonlit = Reducer.MoonOffered(state)!.Id;
                run.Emit(new SpellCast(moonlit, SpellKind.SerpentMoon, c.Cost, Reducer.SinsFor(state, moonlit, c.Cost)!.Value));
                Offer(run);
                break;
            }
            case CommandFiend c:
                run.Emit(new SpellCast(c.Caster, SpellKind.Slavemaster, 1, Reducer.SinsFor(state, c.Caster, 1)!.Value));
                run.Emit(new FiendChosen(c.Caster, c.Fiend));
                break;
            case OrderFiend c:
                run.Emit(new FiendOrdered(state.Commanded!.Fiend, c.Order));
                break;
            case CastHex c:
                run.Emit(new SpellCast(c.Caster, c.Spell, c.Cost, Reducer.SinsFor(state, c.Caster, c.Cost)!.Value));
                run.Emit(new HexTaken(c.Caster, c.Spell, c.Target, c.Blessing) { Piece = c.Spell == SpellKind.UncaringGluttony ? c.Piece : null });
                if (c.Spell == SpellKind.CallOfTheFlesh)
                {
                    // Rules 1.1 (U187): the caster's activation ends at once.
                    run.Emit(new ActivationEnded(c.Caster, ActivationEndReason.Spell));
                }
                break;
            case RainBlood c:
            {
                var caster = state.FindModel(c.Model)!;
                run.Emit(new SpellCast(c.Model, SpellKind.RainingBlood, c.Targets.Length, Reducer.SinsFor(state, c.Model, c.Targets.Length)!.Value));
                run.Emit(new BloodRained(c.Model, c.Targets, c.Targets.Where(t => Reducer.Wards(run.State, run.State.FindModel(t)!, 1)).ToImmutableArray()));
                break;
            }
            case ScatterAttack c:
            {
                var scattering = state.InProgress!;
                var thrower = state.FindModel(scattering.Actor)!;
                run.Emit(new AttackScattered(thrower.Id, scattering.Target, c.At, scattering.ScatterInches, Board.BlastHitsAt(state, thrower, c.At, scattering.Weapon).ToImmutableArray()));
                break;
            }
            case ChooseFriendlyTarget c:
                var shooter = state.FindModel(state.InProgress!.Actor)!;
                var forced = Board.ForcedShotFacts(state, shooter, state.FindModel(c.Victim)!, state.InProgress.Weapon);
                run.Emit(new FriendlyTargetChosen(shooter.Id, c.Victim, forced.LongRange, forced.InCover, forced.CoverTerrainId) { Elevated = forced.Elevated });
                Offer(run);
                break;
            case SpendMarkers c:
                var pending = state.Pending!;
                var progress = state.InProgress!;
                var success = pending.Kind == DecisionKind.SpendMarkersOnSuccessRoll;
                run.Emit(new MarkersSpent(
                    c.Seat,
                    success ? progress.Actor : progress.Target!.Value,
                    c.Count,
                    success ? MarkerSpendPurpose.ReduceSuccessRoll : c.Bloodbath ? MarkerSpendPurpose.Bloodbath : MarkerSpendPurpose.RaiseInjuryRoll));
                break;
        }
    }

    // A Melee Attack with its facts (roster stage R3: the weapon, Off-Hand and BLOCK), then the offer to spend the
    // attacker's Blood Markers.
    private static void DeclareMelee(Run run, ModelState attacker, ModelState target, bool free, int weapon, bool offHand)
    {
        var state = run.State;
        run.Emit(new MeleeAttackDeclared(attacker.Id, target.Id, free, Board.AssessMelee(state, attacker, target, weapon).CoverTerrainId)
        {
            Weapon = weapon,
            OffHand = offHand,
            Block = Board.Blocks(state, attacker.Id, target.Id, weapon),
            Fear = Board.Fears(state, attacker.Id, target.Id, weapon),
            Mud = Scenarios.HuntForHeroes.Muddy(state),
        });
        Offer(run);
    }

    // A free attack's next CLEAVE attack, at once against the retreating model (p. 37 with p. 53).
    private static bool AdvanceFreeAttack(Run run, MatchState s, MeleeAttacksLeft due)
    {
        DeclareMelee(run, s.FindModel(due.Attacker)!, s.FindModel(s.Retreat!.Model)!, free: true, due.Next[0].Weapon, offHand: false);
        return true;
    }

    // ---- the staged rolls: each die is rolled only when its stage is reached with no decision pending ----

    private static bool AdvanceRoll(Run run, MatchState s, IDiceSource dice)
    {
        var progress = s.InProgress!;
        var actor = s.FindModel(progress.Actor)!;
        switch (progress.Stage)
        {
            case RollStage.DashRoll:
            {
                // A Dash is always a Risky Success Roll (p. 34); spent markers are penalty dice.
                var check = Rolled(run, progress.Actor, dice, progress.BonusDice, progress.PenaltyDice, risky: true);
                if (check is null)
                {
                    return true;
                }
                run.Emit(new DashRolled(progress.Actor, check));
                // Roster stage R5d (U108): unless the model keeps going after a failed Risky roll.
                if (run.State.MustEndActivation)
                {
                    EndForRisky(run, progress.Actor);
                }
                return true;
            }
            case RollStage.SelfRoll when progress.SelfAction == SelfActionKind.Ram:
            {
                // Rules 1.1 (U139): the next model within 1"; -1 DICE against a base of 40 mm or larger.
                var target = progress.BlastQueue[0];
                var roll = Rolled(run, progress.Actor, dice, progress.BonusDice, progress.PenaltyDice + Reducer.RamPenalty(s, target), risky: Scenarios.DragonHunt.Rides(s, actor) || PerkRules.Buzzed(s, actor.Id));
                if (roll is null)
                {
                    return true;
                }
                run.Emit(new SelfActionRolled(progress.Actor, SelfActionKind.Ram, roll) { Target = target });
                return true;
            }
            case RollStage.SelfRoll:
            {
                // Roster stage R6b (U118): an Aim or Fortify ACTION is a Risky Success Roll; spent markers are penalty dice.
                // Roster stage R6e (U121): Laying on of Hands never Risky (1.1, U127); Enforced Orthodoxy stands up the Down
                // friends within 8", Laying on of Hands removes 1 BLOOD MARKER (3 on a Critical).
                var roll = Rolled(run, progress.Actor, dice, progress.BonusDice, progress.PenaltyDice, risky: Reducer.SelfActionRisky(s, actor, progress.SelfAction));
                if (roll is null)
                {
                    return true;
                }
                var helped = roll.Outcome != SuccessOutcome.Failure;
                run.Emit(new SelfActionRolled(progress.Actor, progress.SelfAction, roll)
                {
                    Target = progress.Target,
                    StoodUp = helped && progress.SelfAction == SelfActionKind.EnforcedOrthodoxy ? Reducer.OrthodoxyStands(s, actor) : Reducer.RisesNow(s, progress.SelfAction, progress.Target, helped),
                    Removed = !helped ? 0 : progress.SelfAction == SelfActionKind.LayingOnHands ? Reducer.HandsRemove(s, progress.Target!.Value, roll)
                        : progress.SelfAction == SelfActionKind.Mend ? Math.Min((dice.RollD6() + 1) / 2, s.FindModel(progress.Target!.Value)!.Markers)
                        : progress.SelfAction == SelfActionKind.Arise ? Math.Min((dice.RollD6() + 1) / 2, RiteRules.Removable(s, actor, s.FindModel(progress.Target!.Value)!)) : 0,
                });
                // Rules 1.1 (U225): a heard Voice of God ends the activation.
                if (helped && progress.SelfAction == SelfActionKind.VoiceOfGod)
                {
                    run.Emit(new ActivationEnded(progress.Actor, ActivationEndReason.Spell));
                }
                if (run.State.MustEndActivation)
                {
                    EndForRisky(run, progress.Actor);
                }
                return true;
            }
            case RollStage.TreatRoll:
            {
                // Roster stage R5h (U113): a Treat is a Risky Success Roll (p. 84); spent markers are penalty dice.
                var check = Rolled(run, progress.Actor, dice, progress.BonusDice, progress.PenaltyDice, risky: true);
                if (check is null)
                {
                    return true;
                }
                var choice = progress.TreatStandUp ? TreatChoice.StandUp : TreatChoice.RemoveMarker;
                var treated = check.Outcome != SuccessOutcome.Failure && Reducer.TreatRefusal(s, actor, progress.Target!.Value, choice) is null;
                run.Emit(new TreatRolled(progress.Actor, progress.Target!.Value, choice, check, treated));
                if (run.State.MustEndActivation)
                {
                    EndForRisky(run, progress.Actor);
                }
                return true;
            }
            case RollStage.DashMove:
            {
                var dash = Board.CheckMove(s, actor, progress.DashPath);
                if (dash.SideClimb is not null)
                {
                    DeclareClimb(run, progress.Actor, MoveKind.Dash, progress.DashPath);
                }
                else
                {
                    run.Emit(new ModelMoved(progress.Actor, MoveKind.Dash, progress.DashPath, dash.Cost));
                }
                return true;
            }
            case RollStage.ClimbRoll:
            {
                // Climbing a sheer surface is always a Risky Success Roll (p. 39); spent markers are penalty dice.
                var check = PerkRules.Floats(s, progress) ? SuccessRoll.Automatic(progress.BonusDice, progress.PenaltyDice, risky: true) : Rolled(run, progress.Actor, dice, progress.BonusDice, progress.PenaltyDice, risky: true);
                if (check is null)
                {
                    return true;
                }
                run.Emit(new SideClimbRolled(progress.Actor, check) { Jump = Board.CheckMove(s, actor, progress.DashPath).Jump is not null });
                if (run.State.MustEndActivation && run.State.InProgress is null && run.State.JumpFall is null)
                {
                    EndForRisky(run, progress.Actor);
                }
                return true;
            }
            case RollStage.ClimbMove:
            {
                var kind = progress.ClimbAction == ActionsTaken.Move ? MoveKind.Move : MoveKind.Dash;
                run.Emit(new ModelMoved(progress.Actor, kind, progress.DashPath, Board.CheckMove(s, actor, progress.DashPath).Cost));
                return true;
            }
            case RollStage.ClimbStop:
            {
                var kind = progress.ClimbAction == ActionsTaken.Move ? MoveKind.Move : MoveKind.Dash;
                var stop = Reducer.ClimbStopPath(s, progress);
                run.Emit(new ModelMoved(progress.Actor, kind, stop, Board.CheckMove(s, actor, stop).Cost));
                // A Mine Marker on the way halts the move first; the activation ends once the move is over.
                if (run.State.MineStop is null && run.State.JumpFall is null && run.State.MustEndActivation)
                {
                    EndForRisky(run, progress.Actor);
                }
                return true;
            }
            case RollStage.ShotRoll:
            {
                // Rules 1.1 (U215): a shot that waited for a Plague Shield.
                if (Reducer.OfferOwed(s) is { } waiting)
                {
                    run.Emit(new DecisionRequested(waiting.Kind, waiting.Seat));
                    return true;
                }
                // A RISKY weapon's Success Roll is Risky (roster stage R2, p. 55); a Shaken warband's no longer is (1.1, U127).
                var gun = Reducer.AttackProfile(s, progress);
                var risky = Scenarios.DragonHunt.RiskyAttack(s, actor.Id, gun, AttackKind.Ranged);
                var check = PerkRules.Burning(s, progress)
                    ? SuccessRoll.Automatic(progress.BonusDice, progress.PenaltyDice, risky)
                    : Rolled(run, progress.Actor, PerkRules.Luck(s, dice), progress.BonusDice, progress.PenaltyDice, risky);
                if (check is null)
                {
                    return true;
                }
                run.Emit(progress.Target is { } shotAt
                    ? new RangedSuccessRolled(progress.Actor, shotAt, check) { Fumbled = AttackDice.Fumbles(gun, check) }
                    : new PointSuccessRolled(progress.Actor, progress.BlastAt!.Value, check));
                // A scattering attack (roster stage R4c) is resolved first; its activation ends once it is over.
                if (check.RiskyFailure && run.State.MustEndActivation && run.State.InProgress is null)
                {
                    EndForRisky(run, progress.Actor);
                }
                else if (check.Outcome != SuccessOutcome.Failure && run.State.InProgress is { Stage: RollStage.InjuryRoll })
                {
                    OfferBeforeInjury(run);
                }
                return true;
            }
            case RollStage.Blast:
            {
                // Roster stage R4b (U102): who the blast hits; each then has its Injury Roll.
                if (progress.Target is not { } aimed)
                {
                    // Roster stage R5a (U105): an attack aimed at a point hits what is around the point.
                    var point = progress.BlastAt!.Value;
                    run.Emit(new PointBlastHit(actor.Id, point, Board.PointHits(s, actor, point, progress.Weapon).ToImmutableArray()));
                    return true;
                }
                var aimedAt = s.FindModel(aimed)!;
                run.Emit(new BlastHit(actor.Id, aimedAt.Id, Board.BlastHits(s, actor, aimedAt, progress.Weapon).ToImmutableArray()));
                return true;
            }
            case RollStage.Scatter:
            {
                // Roster stage R4c (U103): the attacker's opponent picks where the missed attack lands, or it misses when
                // it has nowhere to land.
                if (!Board.HasScatterPoint(s, progress))
                {
                    run.Emit(new ScatterMissed(actor.Id, progress.Target, progress.ScatterInches));
                }
                else
                {
                    run.Emit(new DecisionRequested(DecisionKind.ChooseScatterPoint, actor.Seat.Opponent()));
                }
                return true;
            }
            case RollStage.TargetRoll:
            {
                var die = Roll(dice);
                run.Emit(new ShootingTargetRolled(progress.Actor, progress.Target!.Value, die));
                if (die <= 3)
                {
                    run.Emit(new DecisionRequested(DecisionKind.ChooseFriendlyTarget, actor.Seat));
                }
                else
                {
                    Offer(run);
                }
                return true;
            }
            case RollStage.FightRoll:
            {
                var check = Rolled(run, progress.Actor, PerkRules.Luck(s, dice), progress.BonusDice, progress.PenaltyDice,
                    risky: Scenarios.DragonHunt.RiskyAttack(s, actor.Id, Reducer.AttackProfile(s, progress), AttackKind.Melee));
                if (check is null)
                {
                    return true;
                }
                check = check with { Lowered = GearRules.Lowers(s, progress) };
                run.Emit(new MeleeSuccessRolled(progress.Actor, progress.Target!.Value, check));
                if (check.RiskyFailure)
                {
                    // Only the active model has an activation to lose; a free attack that fails simply misses (U49).
                    if (run.State.MustEndActivation)
                    {
                        EndForRisky(run, progress.Actor);
                    }
                }
                else if (check.Outcome != SuccessOutcome.Failure)
                {
                    OfferBeforeInjury(run);
                }
                return true;
            }
            case RollStage.ChargeRoll:
            {
                // Roster stage R6a (U117): Shock Charge rolls 1 extra D6 and keeps the highest.
                var bonus = PerkRules.Has(s, progress.Actor, Perks.HeavyTread) ? (Roll(dice) + 1) / 2 : Roll(dice);
                if (s.Setup!.ProfileOf(progress.Actor)!.ExtraChargeDie)
                {
                    var extra = Roll(dice);
                    run.Emit(new ChargeRolled(progress.Actor, progress.Target!.Value, Math.Max(bonus, extra)) { Dropped = Math.Min(bonus, extra) });
                }
                else
                {
                    run.Emit(new ChargeRolled(progress.Actor, progress.Target!.Value, bonus));
                }
                return true;
            }
            case RollStage.ChargeMove:
            {
                // Rules 1.1 (U149): once the Charge Bonus is rolled, before the move, a Temporal Assassin's player says
                // whether it splits through time.
                if (Reducer.SplitOffered(s))
                {
                    run.Emit(new DecisionRequested(DecisionKind.SplitTarget, actor.Seat));
                    return true;
                }
                var plan = Board.PlanCharge(s, actor, s.FindModel(progress.Target!.Value)!, progress.ChargeDie);
                if (!progress.DiveAsked && plan.Reached && Board.DiveLanding(s, actor, s.FindModel(progress.Target.Value)!) is not null)
                {
                    // U173: a charge jumping down 3" or more into contact: its player chooses whether it is a Diving Charge.
                    run.Emit(new DecisionRequested(DecisionKind.DivingCharge, actor.Seat));
                    return true;
                }
                run.Emit(new ChargeMoved(progress.Actor, progress.Target.Value, plan.Path, plan.Cost, plan.Reached));
                return true;
            }
            case RollStage.DiveRoll:
                // U173: a Diving Charge is a Risky Success Roll (p. 41); spent markers are penalty dice.
                if (Rolled(run, progress.Actor, dice, progress.BonusDice, progress.PenaltyDice, risky: true) is { } dived)
                {
                    run.Emit(new DiveRolled(progress.Actor, dived));
                }
                return true;
            case RollStage.GearRoll:
            {
                // Rules 1.1 (U208): a roll a piece of battlekit asks for.
                if (Reducer.OfferOwed(s) is { } asked)
                {
                    run.Emit(new DecisionRequested(asked.Kind, asked.Seat));
                    return true;
                }
                if (Rolled(run, progress.Actor, dice, progress.BonusDice, progress.PenaltyDice, risky: GearRules.IsRisky(progress.Gear) || PerkRules.Buzzed(s, actor.Id)) is not { } tested)
                {
                    return true;
                }
                run.Emit(new GearTested(progress.Actor, progress.Gear, tested));
                if (run.State.MustEndActivation)
                {
                    EndForRisky(run, progress.Actor);
                }
                return true;
            }
            case RollStage.HatredRoll:
            {
                var check = Rolled(run, progress.Actor, dice, progress.BonusDice, progress.PenaltyDice, risky: true);
                if (check is null)
                {
                    return true;
                }
                run.Emit(new HatredRolled(progress.Actor, check));
                if (run.State.MustEndActivation)
                {
                    EndForRisky(run, progress.Actor);
                }
                return true;
            }
            case RollStage.ChargeCarryOn:
                // U124: the charging model's player chooses whether it carries on.
                run.Emit(new DecisionRequested(DecisionKind.CarryOnCharge, actor.Seat));
                return true;
            case RollStage.InjuryRoll:
            {
                var target = s.FindModel(progress.Target!.Value)!;
                // Rules 1.1 (U156): a Bursting Gut's Thrall has no roll: it is taken Out of Action.
                if (Reducer.BearerTakenOut(s, progress) && target.Id == actor.Id)
                {
                    run.Emit(new GutSpent(actor.Id));
                    if (!Reducer.HasModelOnBattlefield(run.State, actor.Seat))
                    {
                        run.Emit(new MatchEnded(actor.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
                    }
                    else if (run.State.ActiveModel == actor.Id)
                    {
                        run.Emit(new ActivationEnded(actor.Id, ActivationEndReason.TakenDown));
                    }
                    return true;
                }
                // A blast's later models (U102): the offer to spend their Blood Markers comes before each roll; a
                // Bodyguard's (U142) before that.
                if (Reducer.OfferOwed(s) is { } owed)
                {
                    run.Emit(new DecisionRequested(owed.Kind, owed.Seat));
                    return true;
                }
                var weapon = Reducer.AttackProfile(s, progress);
                var modifiers = Reducer.InjuryModifiers(s, progress, target.Id);
                // Roster stage R5j (U115): a Martyrdom Device's bearer rolls 4D6 added together.
                // Rules 1.1 (U159): a roll already shown for Oracle Beast Cloak keeps its dice.
                var injury = s.Foreseen?.Injury ?? InjuryRoll.Roll(PerkRules.SplitsArmour(s, progress) ? new FirstSix(dice) : dice, progress.BonusDice, progress.PenaltyDice, modifiers, target.Status == ModelStatus.Down,
                    deadly: (weapon.AttackKeywords(progress.Kind) & WeaponKeywords.Deadly) != 0, allFour: progress.Wears(target.Id),
                    bloodbath: progress.Bloodbath, single: weapon.AttackKeywords(progress.Kind).HasFlag(WeaponKeywords.Tortures));
                if (s.Foreseen is null && injury.Outcome != InjuryOutcome.NoEffect && Reducer.CloakReady(s, target.Id))
                {
                    run.Emit(new InjuryForeseen(target.Id, injury));
                    run.Emit(new DecisionRequested(DecisionKind.OracleCloak, target.Seat));
                    return true;
                }
                // Rules 1.1 (U181): a roll that would take a Too Proud to Fall caster Down is shown, then its player chooses.
                if (s.Foreseen is not ({ Cloaked: true } or { ProudAsked: true }) && Reducer.ProudReady(s, target, injury, progress.Bloodbath))
                {
                    if (s.Foreseen is null)
                    {
                        run.Emit(new InjuryForeseen(target.Id, injury));
                    }
                    run.Emit(new DecisionRequested(DecisionKind.TooProud, target.Seat));
                    return true;
                }
                var cloak = s.Foreseen is { Cloaked: true };
                var rolled = new InjuryRolled(actor.Id, target.Id, injury)
                {
                    Bloodbath = progress.Bloodbath,
                    Doubled = PerkRules.Doubles(s, progress),
                    ExtraMarkers = AttackDice.ExtraMarkers(weapon, progress.Kind, s.Setup!.ProfileOf(target.Id)!),
                    Tough = !cloak && Reducer.ToughSaves(s, target, injury.Outcome, progress.Bloodbath),
                    Spared = !cloak && Reducer.MementoSaves(s, target, injury.Outcome),
                    Cloaked = cloak,
                    Proud = s.Foreseen is { Proud: true },
                    Flattened = PerkRules.Flattens(s, progress) || PerkRules.Spares(s, progress, injury.Outcome) && !cloak,
                    Steadied = PerkRules.Steadies(s, target.Id, injury.Outcome) && !cloak && s.Foreseen is not { Proud: true },
                };
                rolled = rolled with { Warded = Reducer.Wards(s, target, Reducer.BloodFromHit(s, progress, rolled.ResultMarkers + rolled.ExtraMarkers)) };
                // Rules 1.1 (U150): Mortal Suffering.
                rolled = rolled with { Suffering = !Reducer.Infects(s, progress) && Reducer.Suffers(s, progress) && rolled.PlacedMarkers > 0 };
                run.Emit(rolled);
                // Hunt for Heroes (U190): Unstoppable Object, at once.
                if (run.State.PushOwed is { } push)
                {
                    var die = push.Far ? dice.RollD6() : (dice.RollD6() + 1) / 2;
                    run.Emit(new CannonPushed(push.Model, die, Scenarios.DontBreathe.BlownTo(run.State, run.State.FindModel(push.Model)!, push.From, die)));
                }
                if (rolled.Result == InjuryOutcome.OutOfAction && !Reducer.HasModelOnBattlefield(run.State, target.Seat))
                {
                    run.Emit(new MatchEnded(target.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
                }
                else if (run.State.ActiveModel == actor.Id && !progress.Martyrdom && run.State is { InProgress: null, Commanded: null, ReloadEnds: false, MustEndActivation: false } && run.State.FindModel(actor.Id)!.Status == ModelStatus.OutOfAction && actor.Id != target.Id)
                {
                    // Rules 1.1 (U200) Law of Hell: it has gone free, so its activation is over.
                    run.Emit(new ActivationEnded(actor.Id, ActivationEndReason.TakenDown));
                }
                else if (progress.Martyrdom && target.Id == actor.Id && run.State.FindModel(actor.Id)!.Status != ModelStatus.Standing
                    && run.State.ActiveModel == actor.Id)
                {
                    // Roster stage R5j (U115): the bearer taken Down or Out of Action by its own device: its activation ends (p. 49).
                    run.Emit(new ActivationEnded(actor.Id, ActivationEndReason.TakenDown));
                }
                return true;
            }
            default:
                throw new InvalidOperationException("Unknown roll stage.");
        }
    }

    // ---- Trench Warfare's Mine Markers (p. 162, U93) ----

    private const string RefMines = "1.0.2 pp. 161-162";

    private static Rejection? ValidateMines(MatchState state, LayMines c)
    {
        if (Board.MinePlacementArea(state) is not { } area)
        {
            return new(ReasonCode.MinesIllegal, "This battlefield has no Mine Placement Area.", RefMines);
        }
        if (c.Markers.IsDefault)
        {
            return new(ReasonCode.MinesIllegal, $"The defender sets up {Mines.Count} Mine Markers.", RefMines);
        }
        var gas = Scenarios.DontBreathe.Is(state.Setup);
        if ((gas ? Scenarios.DontBreathe.MineProblem(state, c.Markers) : Mines.Problem(Board.ScenarioOf(state)!.Battlefield, area, c.Markers)) is { } problem)
        {
            return new(ReasonCode.MinesIllegal, problem, gas ? Scenarios.DontBreathe.Ref : RefMines);
        }
        var ids = Enumerable.Range(0, Mines.Count).Select(Mines.IdOf).ToHashSet(StringComparer.Ordinal);
        var duds = Mines.DudsFor(state.Setup);
        if (c.Duds.IsDefault || c.Duds.Length != duds || c.Duds.Distinct(StringComparer.Ordinal).Count() != duds || c.Duds.Any(d => d is null || !ids.Contains(d)))
        {
            return new(ReasonCode.MinesIllegal, $"Name {duds} different Mine Markers as the duds.", RefMines);
        }
        return null;
    }

    // A legal layout spread across the Mine Placement Area: every so many points of Mines.Grid.
    private static ImmutableArray<Point2> SuggestedMines(MatchState state)
    {
        var grid = Mines.Grid(Board.ScenarioOf(state)!.Battlefield, Board.MinePlacementArea(state)!.Value);
        return grid.Length < Mines.Count ? [] : [.. Enumerable.Range(0, Mines.Count).Select(i => grid[(int)((long)i * grid.Length / Mines.Count)])];
    }

    // A move halted at a Mine Marker: reveal it, detonate a live one, then carry on (p. 162). Only a view that knows the
    // duds (the server's) can decide this.
    private static bool AdvanceMine(Run run, MatchState s, MineStop stop, IDiceSource dice)
    {
        var model = s.FindModel(stop.Model)!;
        if (!stop.Revealed)
        {
            if (!s.DudsKnown)
            {
                throw new InvalidOperationException("Only a view of the match that knows the duds can reveal a Mine Marker.");
            }
            run.Emit(new MineRevealed(stop.Current.Marker, stop.Model, live: !s.Duds.Contains(stop.Current.Marker)));
            return true;
        }
        if (stop.Live && stop.Current.Fall > Length.Zero)
        {
            // U172: the Fall where a jump down of 3" or more lands.
            var fallArmour = s.Setup!.ProfileOf(model.Id)!.Armour;
            var fallInjury = InjuryRoll.Roll(dice, Towers.FallDice(stop.Current.Fall), 0, [fallArmour], model.Status == ModelStatus.Down);
            var fell = new ModelFell(model.Id, stop.Current.Marker, stop.Current.Fall, fallInjury)
            {
                Tough = Reducer.ToughSaves(s, model, fallInjury.Outcome),
                Spared = Reducer.MementoSaves(s, model, fallInjury.Outcome),
            };
            run.Emit(fell with { Warded = Reducer.Wards(s, model, fell.ResultMarkers) });
            EndIfFallen(run, model);
            return true;
        }
        if (stop.Live)
        {
            var armour = s.Setup!.ProfileOf(model.Id)!.Armour;
            var injury = InjuryRoll.Roll(dice, 0, 0, [armour], model.Status == ModelStatus.Down);
            var exploded = new MineExploded(model.Id, stop.Current.Marker, injury)
            {
                Terrain = stop.Current.Terrain,
                Negated = s.Setup.ProfileOf(model.Id)!.Negates.HasFlag(WeaponKeywords.Shrapnel),
                Tough = Reducer.ToughSaves(s, model, injury.Outcome),
                Spared = Reducer.MementoSaves(s, model, injury.Outcome),
                Steadied = PerkRules.Steadies(s, model.Id, injury.Outcome),
            };
            // Roster stage R5e (U109): the Sacrificial Lamb's blood keeps off the first BLOOD MARKER.
            run.Emit(exploded with { Warded = Reducer.Wards(s, model, exploded.ResultMarkers + exploded.ExtraMarkers()) });
            if (run.State.GasOwed is { } gas)
            {
                // Don't Breathe (U179): a Gas Cloud Marker takes the mine's place.
                run.Emit(new GasCloudRose(Scenarios.DontBreathe.GasId(gas.Id), gas.Id, gas.At, Scenarios.DontBreathe.InGas(run.State, gas.At)));
            }
            var hurt = run.State.FindModel(model.Id)!;
            if (hurt.Status == ModelStatus.OutOfAction && !Reducer.HasModelOnBattlefield(run.State, model.Seat))
            {
                run.Emit(new MatchEnded(model.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
            }
            else if (hurt.Status != ModelStatus.Standing)
            {
                // Taken Down or Out of Action during its own activation: the activation ends (p. 49).
                EndTakenDown(run, model.Id);
            }
            return true;
        }
        var next = stop.Index + 1 < stop.Stops.Length ? stop.Stops[stop.Index + 1] : null;
        run.Emit(new MoveResumed(model.Id, Mines.Between(stop.Path, stop.Current, next)));
        if (run.State.MustEndActivation)
        {
            // The move was a failed side climb's (U75): its activation ends now the move is over.
            EndForRisky(run, model.Id);
        }
        return true;
    }

    // After a mid-move injury: the match ends when the warband has no model left, or the activation ends when the model
    // was taken Down or Out of Action (p. 49).
    // U175 (core rules p. 42): the ledge Success Roll of the next model owed one, or the Injury Roll of a ledge Fall of 3"
    // or more (made as against a model not yet Down: it Falls, then is Down).
    private static void AdvanceLedge(Run run, MatchState s, IDiceSource dice)
    {
        if (s.LedgeFall is { } falling)
        {
            var faller = s.FindModel(falling.Model)!;
            var armour = s.Setup!.ProfileOf(faller.Id)!.Armour;
            var injury = InjuryRoll.Roll(dice, Towers.FallDice(falling.Drop), 0, [armour], targetAlreadyDown: false);
            var fell = new ModelFell(faller.Id, falling.Tower, falling.Drop, injury)
            {
                Tough = Reducer.ToughSaves(s, faller, injury.Outcome),
                Spared = Reducer.MementoSaves(s, faller, injury.Outcome),
            };
            run.Emit(fell with { Warded = Reducer.Wards(s, faller, fell.ResultMarkers) });
            if (run.State.FindModel(faller.Id)!.Status == ModelStatus.OutOfAction && !Reducer.HasModelOnBattlefield(run.State, faller.Seat)
                && run.State.Phase != Phase.Ended)
            {
                run.Emit(new MatchEnded(faller.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
            }
            return;
        }
        var model = s.FindModel(s.LedgesOwed[0].Model)!;
        var check = SuccessRoll.Roll(dice);
        run.Emit(new LedgeRolled(model.Id, check)
        {
            Landing = check.Outcome == SuccessOutcome.Failure ? Board.LedgeOf(s, model)?.Landing : null,
        });
    }

    // Don't Breathe (U179): an attacking ELITE model's Demo Charge, placed on a Bunker it touches, then detonated (each an
    // ACTION with no roll; one Demolition ACTION per activation).
    private static Rejection? ValidateDemo(MatchState state, Seat seat, ModelId id, bool place)
    {
        if (ValidateActing(state, seat, id, out var model) is { } rejection)
        {
            return rejection;
        }
        if (!Scenarios.DontBreathe.Is(state.Setup))
        {
            return new(ReasonCode.NoSuchAction, "Demo Charges are only in the Don't Breathe scenario.", Scenarios.DontBreathe.Ref);
        }
        if (state.Actions.HasFlag(ActionsTaken.Demolition))
        {
            return new(ReasonCode.ActionAlreadyTaken, "A model places or detonates a Demo Charge once per activation.", RefActions);
        }
        if (state.Pending is not null || state.InProgress is not null || !state.Explosions.IsEmpty)
        {
            return new(ReasonCode.DecisionPending, "Finish what is in progress first.", RefActions);
        }
        var why = place ? Scenarios.DontBreathe.PlaceRefusal(state, model!) : Scenarios.DontBreathe.DetonateRefusal(state, model!);
        return why is null ? null : new(ReasonCode.NotACandidate, why, Scenarios.DontBreathe.Ref);
    }

    private static void ExecuteDetonate(Run run, DetonateDemo c)
    {
        var state = run.State;
        var charge = Scenarios.DontBreathe.ChargeOf(state, c.Model)!;
        var bunker = Scenarios.DontBreathe.Bunkers(state).First(b => b.Id == charge.Bunker);
        run.Emit(new DemoDetonated(c.Model, charge.Bunker, Scenarios.DontBreathe.NearBunker(state, bunker)));
    }

    private static void ExecuteAttackDragon(Run run, AttackDragon c, IDiceSource dice)
    {
        var state = run.State;
        var attacker = state.FindModel(c.Model)!;
        var (bonus, penalty) = Dice.AttackDice.With(0, 0, Scenarios.DragonHunt.AttackDiceFor(state, attacker, c.Kind, c.Weapon));
        var check = SuccessRoll.Roll(dice, bonus, penalty, Scenarios.DragonHunt.RiskyAttack(state, c.Model, state.Setup!.ProfileOf(c.Model)!.Using(c.Kind, c.Weapon), c.Kind));
        Dice.InjuryRollResult? injury = null;
        var extra = 0;
        if (check.Outcome != Dice.SuccessOutcome.Failure)
        {
            var (ib, ip, modifier) = Scenarios.DragonHunt.WoundOf(state, attacker, c.Kind, c.Weapon, check.Outcome == Dice.SuccessOutcome.CriticalSuccess);
            injury = Dice.InjuryRoll.Roll(dice, ib, ip, [modifier], state.Dragon!.Down);
            extra = Scenarios.DragonHunt.WoundMarkers(state, attacker, c.Kind, c.Weapon);
        }
        run.Emit(new DragonAttacked(c.Model, c.Kind, c.Weapon, check, injury) { ExtraMarkers = extra });
    }

    private static Rejection? ValidateAttackDragon(MatchState state, AttackDragon c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var attacker) is { } rejection)
        {
            return rejection;
        }
        if (!Enum.IsDefined(c.Kind))
        {
            return new(ReasonCode.InvalidChoice, "That is not an attack kind.", Scenarios.DragonHunt.Ref);
        }
        if (c.Kind == AttackKind.Ranged)
        {
            if (ShotLimit(state, c.Model, c.Weapon) is { } limited)
            {
                return limited;
            }
        }
        else
        {
            if (ActionLimits.FightTaken(state, c.Model, c.Weapon) || NextFightAttack(state, c.Model) is not null)
            {
                return new(ReasonCode.ActionAlreadyTaken, "A Fight ACTION can be taken only once per activation.", RefActions);
            }
            if (ActionLimits.MeleeExcluded(state, c.Model, ActionsTaken.Fight) is { } excluded)
            {
                return new(ReasonCode.ActionExcluded, excluded, ActionLimits.Ref);
            }
        }
        return Scenarios.DragonHunt.AttackRefusal(state, attacker!, c.Kind, c.Weapon) is { } why ? new(ReasonCode.NotACandidate, why, Scenarios.DragonHunt.Ref) : null;
    }

    private static Rejection? ValidateCrate(MatchState state, HandleCrate c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var actor) is { } rejection)
        {
            return rejection;
        }
        if (Enum.IsDefined(c.Kind) && state.Actions.HasFlag(Reducer.CrateFlag(c.Kind)))
        {
            return new(ReasonCode.ActionAlreadyTaken, "That ACTION can be taken only once per activation.", RefActions);
        }
        return Scenarios.ArmouredTrain.CrateRefusal(state, actor!, c.Kind) is { } why ? new(ReasonCode.NotACandidate, why, Scenarios.ArmouredTrain.Ref) : null;
    }

    private static void AdvancePit(Run run, MatchState s, IDiceSource dice)
    {
        var owed = s.Below!.Injuries[0];
        var model = s.FindModel(owed.Model)!;
        var injury = InjuryRoll.Roll(dice, 0, 0, [s.Setup!.ProfileOf(model.Id)!.Armour], model.Status == ModelStatus.Down);
        var hit = new PitInjured(model.Id, injury)
        {
            Tough = Reducer.ToughSaves(s, model, injury.Outcome),
            Spared = Reducer.MementoSaves(s, model, injury.Outcome),
        };
        run.Emit(hit with { Warded = Reducer.Wards(s, model, hit.ResultMarkers) });
        var after = run.State;
        if (after.Phase != Phase.Ended && after.FindModel(model.Id)!.Status == ModelStatus.OutOfAction && !Reducer.HasModelOnBattlefield(after, model.Seat))
        {
            run.Emit(new MatchEnded(model.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
        }
    }

    private static Rejection? ValidateSample(MatchState state, HandleSamples c)
    {
        if (ValidateActing(state, c.Seat, c.Model, out var actor) is { } rejection)
        {
            return rejection;
        }
        if (!Enum.IsDefined(c.Kind))
        {
            return new(ReasonCode.InvalidChoice, "That is not one of the choices on offer.", Scenarios.FromBelow.Ref);
        }
        if (state.Actions.HasFlag(Reducer.SampleFlag(c.Kind)))
        {
            return new(ReasonCode.ActionAlreadyTaken, "That ACTION can be taken only once per activation.", RefActions);
        }
        var other = c.Target is { } t ? state.FindModel(t) : null;
        if (c.Target is not null && other is null)
        {
            return new(ReasonCode.UnknownModel, "There is no such model.", Scenarios.FromBelow.Ref);
        }
        return Scenarios.FromBelow.Refusal(state, actor!, c.Kind, other, c.Count) is { } why ? new(ReasonCode.NotACandidate, why, Scenarios.FromBelow.Ref) : null;
    }

    private static void ExecuteSample(Run run, HandleSamples c)
    {
        var s = run.State;
        var pit = c.Kind == SampleKind.Take ? Scenarios.FromBelow.PitWithSamples(s, s.FindModel(c.Model)!) : null;
        run.Emit(new SamplesHandled(c.Model, c.Kind, c.Target, c.Count, pit));
    }

    private static void AdvanceExplosion(Run run, MatchState s, IDiceSource dice)
    {
        var head = s.Explosions[0];
        if (!head.Started)
        {
            run.Emit(new GasExploded(head.Source, head.At, head.Causer, Scenarios.DontBreathe.InBlast(s, head.At)));
            return;
        }
        var model = s.FindModel(head.Left[0])!;
        var profile = s.Setup!.ProfileOf(model.Id)!;
        var down = model.Status == ModelStatus.Down;
        var injury = head.Gas
            ? InjuryRoll.Roll(dice, Scenarios.DontBreathe.ExplosionDice, 0, [profile.Armour], down)
            : InjuryRoll.Roll(dice, 0, 0, [], down);
        var hit = new ExplosionInjury(model.Id, head.Source, injury)
        {
            Gas = head.Gas,
            Negated = head.Gas && profile.Negates.HasFlag(WeaponKeywords.Fire),
            Tough = Reducer.ToughSaves(s, model, injury.Outcome),
            Spared = Reducer.MementoSaves(s, model, injury.Outcome),
        };
        hit = hit with { Warded = Reducer.Wards(s, model, hit.ResultMarkers + hit.ExtraMarkers()) };
        if (head.Gas && hit.Result != InjuryOutcome.OutOfAction)
        {
            var blown = D3(dice);
            hit = hit with { Blown = blown, BlownTo = Scenarios.DontBreathe.BlownTo(s, model, head.At, blown) };
        }
        run.Emit(hit);
        var after = run.State;
        if (after.Phase == Phase.Ended)
        {
            return;
        }
        if (after.FindModel(model.Id)!.Status == ModelStatus.OutOfAction && !Reducer.HasModelOnBattlefield(after, model.Seat))
        {
            run.Emit(new MatchEnded(model.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
        }
    }

    // Rules 1.1 (U182): Light of Samael's Injury Roll, then the drive back.
    private static void ExecuteSamael(Run run, CastHex c, IDiceSource dice)
    {
        run.Emit(new SpellCast(c.Caster, c.Spell, c.Cost, Reducer.SinsFor(run.State, c.Caster, c.Cost)!.Value));
        var s = run.State;
        var target = s.FindModel(c.Target)!;
        var caster = s.FindModel(c.Caster)!;
        var injury = InjuryRoll.Roll(dice, 0, 0, [s.Setup!.ProfileOf(target.Id)!.Armour], target.Status == ModelStatus.Down);
        var burned = new SamaelBurned(c.Caster, c.Target, injury)
        {
            Tough = Reducer.ToughSaves(s, target, injury.Outcome),
            Spared = Reducer.MementoSaves(s, target, injury.Outcome),
        };
        burned = burned with { Warded = Reducer.Wards(s, target, burned.ResultMarkers) };
        burned = burned with { Suffering = s.Setup.ProfileOf(c.Caster)!.MortalSuffering && burned.PlacedMarkers > 0 };
        if (burned.Result != InjuryOutcome.OutOfAction && Board.DrivenBySamael(s, target) && Board.BodyOf(s, caster) is { } from)
        {
            var driven = dice.RollD6();
            burned = burned with { Driven = driven, DrivenTo = Scenarios.DontBreathe.BlownTo(s, target, from.Centre, driven) };
        }
        run.Emit(burned);
        if (run.State.Phase != Phase.Ended && run.State.FindModel(target.Id)!.Status == ModelStatus.OutOfAction && !Reducer.HasModelOnBattlefield(run.State, target.Seat))
        {
            run.Emit(new MatchEnded(target.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
        }
    }

    // A Success Roll for the model in progress; Charm of Acedia (U184) makes the first of its next ACTION automatic.
    // Rules 1.1 Eye of God (U228): null when a failed roll is first asked about; the stage then comes round again with the answer.
    private static SuccessRollResult? Rolled(Run run, ModelId actor, IDiceSource dice, int bonus, int penalty, bool risky)
    {
        if (run.State.Charm is { } charm && charm.Model == actor && run.State.ActiveModel == actor)
        {
            run.Emit(new CharmUsed(actor));
            return SuccessRoll.Automatic(bonus, penalty, risky);
        }
        if (run.State.EyeRoll is { } eye)
        {
            return eye.Again ? SuccessRoll.Roll(dice, bonus, penalty, risky) with { Rerolled = true } : eye.Check;
        }
        var check = SuccessRoll.Roll(dice, bonus, penalty, risky);
        if (check.Outcome != SuccessOutcome.Failure || run.State.InProgress is null || !GearRules.Has(run.State, actor, Gear.EyeOfGod))
        {
            return check;
        }
        run.Emit(new RollForeseen(actor, check));
        run.Emit(new DecisionRequested(DecisionKind.Gear, run.State.FindModel(actor)!.Seat));
        return null;
    }

    // U191: the Fall of a model pushed into a pit: an Injury Roll with +1 INJURY DICE for every full 3" of the drop.
    private static void AdvancePitFall(Run run, MatchState s, PitFall pitFall, IDiceSource dice)
    {
        var faller = s.FindModel(pitFall.Model)!;
        var armour = s.Setup!.ProfileOf(faller.Id)!.Armour;
        var injury = InjuryRoll.Roll(dice, Towers.FallDice(pitFall.Drop), 0, [armour], faller.Status == ModelStatus.Down);
        var fell = new ModelFell(faller.Id, pitFall.Pit, pitFall.Drop, injury)
        {
            Tough = Reducer.ToughSaves(s, faller, injury.Outcome),
            Spared = Reducer.MementoSaves(s, faller, injury.Outcome),
        };
        run.Emit(fell with { Warded = Reducer.Wards(s, faller, fell.ResultMarkers) });
        var after = run.State.FindModel(faller.Id)!;
        if (after.Status == ModelStatus.OutOfAction && !Reducer.HasModelOnBattlefield(run.State, faller.Seat) && run.State.Phase != Phase.Ended)
        {
            run.Emit(new MatchEnded(faller.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
        }
        else if (run.State.ActiveModel == faller.Id && after.Status != ModelStatus.Standing && run.State.Pending is null && run.State.InProgress is null)
        {
            EndTakenDown(run, faller.Id);
        }
    }

    private static void EndIfFallen(Run run, ModelState model)
    {
        var hurt = run.State.FindModel(model.Id)!;
        if (hurt.Status == ModelStatus.OutOfAction && !Reducer.HasModelOnBattlefield(run.State, model.Seat))
        {
            run.Emit(new MatchEnded(model.Seat.Opponent(), OutcomeReason.AllEnemiesOutOfAction));
        }
        else if (hurt.Status != ModelStatus.Standing)
        {
            EndTakenDown(run, model.Id);
        }
    }

    // The activation of a model taken Down ends; after a free strike with Abyssal Claws (U246) only once their move and fight
    // are over (Advance ends it then).
    private static void EndTakenDown(Run run, ModelId model)
    {
        if (run.State.ClawsOwed is null)
        {
            run.Emit(new ActivationEnded(model, ActivationEndReason.TakenDown));
        }
    }

    // A Move or Dash that climbs a tower's side: the roll waits for the opponent's Blood Marker decision, as a Dash does.
    private static void DeclareClimb(Run run, ModelId model, MoveKind kind, ImmutableArray<Point2> path)
    {
        run.Emit(new SideClimbDeclared(model, kind, path) { Jump = Board.CheckMove(run.State, run.State.FindModel(model)!, path).Jump is not null });
        Offer(run);
    }

    // After a Retreat is declared and each free attack: offer the next free attack, or finish the retreat (p. 37).
    private static bool AdvanceRetreat(Run run, MatchState s, RetreatInProgress retreat)
    {
        var retreater = s.FindModel(retreat.Model)!;
        if (Reducer.OfferedSpell(s) == SpellKind.ShadowWalker)
        {
            run.Emit(new DecisionRequested(DecisionKind.CastSpell, retreater.Seat));
            return true;
        }
        if (!retreat.Closed && Board.FreeFighters(s, retreat).Count > 0)
        {
            run.Emit(new DecisionRequested(DecisionKind.FreeFight, retreater.Seat.Opponent()));
            return true;
        }
        if (retreater.Status == ModelStatus.Standing)
        {
            run.Emit(new RetreatResolved(retreat.Model, retreat.Path, Board.RetreatCost(s, retreater, retreat.Path)));
        }
        else if (retreater.Status == ModelStatus.Down && Board.RetreatFallPath(s, retreat) is { IsEmpty: false } fell)
        {
            // Rules 1.1 (U130): taken Down by a free strike, it falls where it got just outside the striker's 1".
            run.Emit(new RetreatResolved(retreat.Model, fell, Board.RetreatCost(s, retreater, fell)) { Fell = true });
            EndTakenDown(run, retreat.Model);
        }
        else
        {
            // Out of Action by a free strike: no move, and a model taken Down in its own activation ends it (p. 49).
            run.Emit(new RetreatResolved(retreat.Model, [], Length.Zero));
            EndTakenDown(run, retreat.Model);
        }
        return true;
    }
}
