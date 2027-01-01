using System.Collections.Immutable;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// The outcome of Decide: either the events the command caused (and the state after them), or a Rejection.
public sealed class DecideResult
{
    private DecideResult(ImmutableArray<GameEvent> events, MatchState? state, Rejection? rejection)
    {
        Events = events;
        State = state;
        Rejection = rejection;
    }

    public bool IsAccepted => Rejection is null;
    public ImmutableArray<GameEvent> Events { get; }
    public MatchState? State { get; }
    public Rejection? Rejection { get; }

    internal static DecideResult Accepted(IEnumerable<GameEvent> events, MatchState state) =>
        new(events.ToImmutableArray(), state, null);

    internal static DecideResult Rejected(Rejection rejection) => new([], null, rejection);
}

// The turn sequence (rulebook 1.0.2 pp. 32-33, 50-51, Core pp. 14, 20-21, Scenario I pp. 151-153): decides what a
// command does to a match. It checks the command against the state, rolls any dice the sequence needs
// (roll-offs, Morale Checks) from the injected source, and returns the events. It never changes a state itself:
// every change goes through Reducer.Apply. A rejected command rolls no dice and returns no events.
public static partial class TurnSequence
{
    private const string RefTurn = "1.0.2 p. 32";
    private const string RefActivation = "1.0.2 p. 33";
    private const string RefDeployment = "1.0.2 p. 152";
    private const string RefMorale = "1.0.2 p. 50";
    private const string RefWinning = "1.0.2 p. 51";
    private const int MaxRollOffRounds = 1000;

    public static Seat? NextActivator(MatchState state) => TurnRules.NextActivator(state);

    public static DecideResult Decide(MatchState state, Command command, IDiceSource dice)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(dice);

        if (Validate(state, command) is { } rejection)
        {
            return DecideResult.Rejected(rejection);
        }

        var run = new Run(state);
        Execute(run, command, dice);
        while (Advance(run, dice))
        {
        }
        return DecideResult.Accepted(run.Events, run.State);
    }

    // Every command that would be accepted in this state, in a fixed order.
    public static IReadOnlyList<Command> LegalCommands(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var commands = new List<Command>();
        switch (state.Phase)
        {
            case Phase.PreGame when state.Pending is { } early:
                AddDecisionCommands(state, early, commands);
                break;
            case Phase.PreGame:
                commands.Add(new StartMatch());
                break;
            case Phase.None or Phase.Ended:
                break;
            default:
                if (state.Pending is { } pending)
                {
                    AddDecisionCommands(state, pending, commands);
                }
                else if (state.Phase == Phase.Deployment && TurnRules.NextDeployer(state) is { } deployer && state.Setup!.Scenario is null)
                {
                    commands.AddRange(TurnRules.ModelsOf(state, deployer).Where(m => !m.Deployed).Select(m => new DeployModel(deployer, m.Id)));
                }
                else if (state.Phase == Phase.Activation)
                {
                    if (state.ActiveModel is { } active && state.MustCharge is { } hated)
                    {
                        // Hateful (U125): its charge comes first.
                        commands.Add(new ChargeModel(state.FindModel(active)!.Seat, active, hated));
                    }
                    else if (state.ActiveModel is { } active2)
                    {
                        var activeSeat = state.FindModel(active2)!.Seat;
                        // Rules 1.1 (U153): Slavemaster on each Chain Fiend in reach.
                        if (state.Commanded is null && state.Setup!.ProfileOf(active2) is { Slavemaster: true })
                        {
                            commands.AddRange(state.Models.Where(m => m.Seat == activeSeat && m.Id != active2)
                                .Select(m => new CommandFiend(activeSeat, active2, m.Id))
                                .Where(c => Validate(state, c) is null));
                        }
                        // Rules 1.1 (U161): Left-Hand Path as its Move or as its Dash.
                        if (state.Setup!.ProfileOf(active2) is { LeftHandPath: true })
                        {
                            commands.AddRange(new[] { false, true }.Select(dash => new VanishModel(activeSeat, active2, dash)).Where(c => Validate(state, c) is null));
                        }
                        // Rules 1.1 Court variant spells (U166 on): each hex at each model it can be cast at.
                        if (state.Setup!.Scenario is not null)
                        {
                            commands.AddRange(state.Models.SelectMany(m => Activation.Hexes(state, active2, m)).Where(c => Validate(state, c) is null));
                        }
                        commands.Add(new EndActivation(activeSeat));
                    }
                    else if (TurnRules.NextActivator(state) is { } next)
                    {
                        commands.AddRange(TurnRules.ModelsOf(state, next).Where(m => TurnRules.MayActivate(state, m)).Select(m => new ActivateModel(next, m.Id)));
                    }
                }
                break;
        }
        return commands;
    }

    private static void AddDecisionCommands(MatchState state, PendingDecision pending, List<Command> commands)
    {
        switch (pending.Kind)
        {
            case DecisionKind.ChooseDeploymentZone:
                commands.AddRange(state.Setup!.ZoneIds.Select(z => new ChooseDeploymentZone(pending.Seat, z)));
                break;
            case DecisionKind.ChooseAttacker:
                commands.Add(new ChooseAttacker(pending.Seat, Seat.One));
                commands.Add(new ChooseAttacker(pending.Seat, Seat.Two));
                break;
            case DecisionKind.LayMines:
                // One legal layout; any other legal one may be sent instead.
                var suggested = SuggestedMines(state);
                commands.Add(new LayMines(pending.Seat, suggested, [.. Enumerable.Range(0, Mines.DudsFor(state.Setup)).Select(Mines.IdOf)]));
                break;
            case DecisionKind.ChooseFirstActivation:
                commands.Add(new ChooseFirstActivation(pending.Seat, Seat.One));
                commands.Add(new ChooseFirstActivation(pending.Seat, Seat.Two));
                break;
            case DecisionKind.ChooseMoraleOrder:
                commands.Add(new ChooseMoraleOrder(pending.Seat, Seat.One));
                commands.Add(new ChooseMoraleOrder(pending.Seat, Seat.Two));
                break;
            case DecisionKind.FailedMorale:
                commands.Add(new ResolveFailedMorale(pending.Seat, MoraleFailureChoice.BecomeShaken));
                commands.Add(new ResolveFailedMorale(pending.Seat, MoraleFailureChoice.SoundRetreat));
                break;
            case DecisionKind.FreeFight:
                // Rules 1.1 (U130): the next free strike is the enemy the path leaves first.
                if (Board.FreeFighters(state, state.Retreat!).FirstOrDefault() is { } striker)
                {
                    commands.Add(new FreeFight(pending.Seat, striker.Id));
                    // Roster stage R3: a free strike with the second Melee Weapon, for a model that has one.
                    if (state.Setup!.ProfileOf(striker.Id)!.Weapons(AttackKind.Melee) == 2)
                    {
                        commands.Add(new FreeFight(pending.Seat, striker.Id) { Weapon = 1 });
                    }
                }
                commands.Add(new DeclineFreeFights(pending.Seat));
                break;
            case DecisionKind.ChooseFriendlyTarget:
                var shooter = state.FindModel(state.InProgress!.Actor)!;
                var intended = Board.BodyOf(state, state.FindModel(state.InProgress.Target!.Value)!)!;
                commands.AddRange(Board.FriendsNear(state, shooter, intended).Select(m => new ChooseFriendlyTarget(pending.Seat, m.Id)));
                break;
            case DecisionKind.ChooseScatterPoint:
                // Roster stage R4c (U103): the eight compass points it may land at (every 45 degrees), else the first
                // possible point; ScatterAttack accepts any other possible point too.
                var points = Board.ScatterPoints(state, state.InProgress!);
                var compass = points.Where(p => p.Degree % 45 == 0).ToList();
                commands.AddRange((compass.Count > 0 ? compass : points.Take(1)).Select(p => new ScatterAttack(pending.Seat, p.At)));
                break;
            case DecisionKind.UseTalisman:
                commands.Add(new UseTalisman(pending.Seat));
                commands.Add(new DeclineTalisman(pending.Seat));
                break;
            case DecisionKind.CarryOnCharge:
                commands.Add(new CarryOnCharge(pending.Seat));
                commands.Add(new StopCharge(pending.Seat));
                break;
            case DecisionKind.Bodyguard:
                commands.AddRange(Reducer.Guards(state).Select(g => new GuardHit(pending.Seat, g)));
                commands.Add(new DeclineGuard(pending.Seat));
                break;
            case DecisionKind.SpendBlessings:
                commands.AddRange(Enumerable.Range(0, Reducer.BlessedModel(state)!.BlessingMarkers + 1).Select(n => new SpendBlessings(pending.Seat, n)));
                break;
            case DecisionKind.Perversion:
                commands.AddRange(Enumerable.Range(0, state.PervertOwed!.Most + 1).Select(n => new PervertLaw(pending.Seat, n)));
                break;
            case DecisionKind.CastSpell:
                commands.Add(new CastSpell(pending.Seat));
                commands.Add(new DeclineSpell(pending.Seat));
                break;
            case DecisionKind.SerpentMoon:
                commands.Add(new InvokeSerpentMoon(pending.Seat, 0));
                commands.AddRange(new[] { 2, 4, 6 }.Where(cost => Reducer.SpellRefusal(state, Reducer.MoonOffered(state)!.Id, SpellKind.SerpentMoon, cost) is null)
                    .Select(cost => new InvokeSerpentMoon(pending.Seat, cost)));
                break;
            case DecisionKind.FiendOrder:
                commands.AddRange(Enum.GetValues<FiendOrder>().Where(o => o == FiendOrder.Sacrifice || state.FindModel(state.Commanded!.Fiend) is { Status: ModelStatus.Standing })
                    .Select(o => new OrderFiend(pending.Seat, o)));
                break;
            case DecisionKind.PuppetMove:
                commands.AddRange(Board.PuppetPoints(state, state.Puppet!).Select(at => new PullStrings(pending.Seat, at)));
                break;
            case DecisionKind.ClawMove:
                commands.AddRange(Board.ClawPoints(state, state.ClawsOwed!).Select(at => new ClawStep(pending.Seat, at)));
                commands.Add(new HoldClaws(pending.Seat));
                break;
            case DecisionKind.Burst:
                commands.Add(new BurstGut(pending.Seat));
                commands.Add(new HoldGut(pending.Seat));
                break;
            case DecisionKind.TopPriority:
                commands.AddRange(Board.ScenarioOf(state)!.ObjectiveIds.Select(id => new ChoosePriority(pending.Seat, id)));
                break;
            case DecisionKind.PlaceTerrain:
                commands.AddRange(Scenarios.PlayerTerrain.Spots(state.Setup!).Select(s => new PlaceTerrain(pending.Seat, s.Piece, s.At)));
                commands.Add(new FinishTerrain(pending.Seat));
                break;
            case DecisionKind.PlaceCrater:
                commands.AddRange(Scenarios.HuntForHeroes.CraterPoints(state).Take(8).Select(at => new PlaceCrater(pending.Seat, at)));
                break;
            case DecisionKind.Gear:
                commands.AddRange(GearRules.Commands(state, pending.Seat));
                break;
            case DecisionKind.PlaceShrine:
                if (Reducer.ShrineOwed(state) is { } shrineOwner)
                {
                    commands.AddRange(Board.ShrinePoints(state, shrineOwner).Take(8).Select(at => new PlaceShrine(pending.Seat, at)));
                    commands.Add(new PlaceShrine(pending.Seat, null));
                }
                break;
            case DecisionKind.ForbiddenPleasures:
                if (Reducer.PleasureGiver(state) is { } giver)
                {
                    commands.AddRange(Reducer.PleasureTargets(state, giver).Select(t => new GivePleasures(pending.Seat, t)));
                    commands.Add(new GivePleasures(pending.Seat, null));
                }
                break;
            case DecisionKind.HuntPicks:
            {
                // Hunt for Heroes (U178): a Mark while fewer than three are named, or the Asset, which ends the picks.
                commands.AddRange(Scenarios.HuntForHeroes.MarkCandidates(state, pending.Seat).Select(m => new ChooseMark(pending.Seat, m)));
                var assets = Scenarios.HuntForHeroes.AssetCandidates(state, pending.Seat);
                commands.AddRange(assets.IsEmpty ? [new ChooseAsset(pending.Seat, null)] : assets.Select(a => (Command)new ChooseAsset(pending.Seat, a)));
                break;
            }
            case DecisionKind.PlaceCache:
                // Supply Raid (U176): the first legal points of a 1/2" grid; any other legal point may be sent.
                commands.AddRange(Scenarios.SupplyRaid.CachePoints(state).Take(8).Select(at => new PlaceCache(pending.Seat, at)));
                break;
            case DecisionKind.Reinforce:
                foreach (var reserve in Scenarios.Reinforcements.Reserves(state, pending.Seat))
                {
                    commands.AddRange(Scenarios.Reinforcements.Points(state, pending.Seat, reserve).Take(4).Select(at => new Reinforce(pending.Seat, reserve.Id, at)));
                }
                break;
            case DecisionKind.SplitTarget:
                commands.AddRange(Board.SplitTargets(state, state.FindModel(state.InProgress!.Actor)!, state.InProgress.Target!.Value).Select(t => new NameSplitTarget(pending.Seat, t)));
                commands.Add(new DeclineSplit(pending.Seat));
                break;
            case DecisionKind.SplitPlace:
                commands.AddRange(Board.SplitPoints(state, state.FindModel(state.Split!.Model)!, state.Split.Second)
                    .Select(at => new SplitThroughTime(pending.Seat, state.Split.Model, state.Split.Second, at)));
                break;
            case DecisionKind.DivingCharge:
                commands.Add(new DiveCharge(pending.Seat));
                commands.Add(new JumpCharge(pending.Seat));
                break;
            case DecisionKind.VanishTo:
                commands.AddRange(Board.VanishPoints(state, state.FindModel(state.Vanishing!.Value)!).Select(at => new VanishTo(pending.Seat, at)));
                break;
            case DecisionKind.OracleCloak:
                commands.Add(new CloakInjury(pending.Seat));
                commands.Add(new KeepInjury(pending.Seat));
                break;
            case DecisionKind.TooProud:
                commands.Add(new StandProud(pending.Seat));
                commands.Add(new FallDown(pending.Seat));
                break;
            case DecisionKind.TimeSlip:
                commands.AddRange(Board.SlipPoints(state, state.FindModel(state.SlipOwed!.Value)!).Select(at => new SlipAway(pending.Seat, at)));
                commands.Add(new StayPut(pending.Seat));
                break;
            case DecisionKind.SpendMarkersOnSuccessRoll or DecisionKind.SpendMarkersOnInjuryRoll:
                var available = MarkersAvailable(state, pending.Kind);
                commands.AddRange(Enumerable.Range(0, available + 1).Select(n => new SpendMarkers(pending.Seat, n)));
                if (BloodbathCost(state) is { } cost)
                {
                    commands.Add(new SpendMarkers(pending.Seat, cost) { Bloodbath = true });
                }
                break;
        }
    }

    // ---- validation: reasons a player can read; nothing here rolls dice or changes anything ----

    // Read-only, for the client (proposal J, stage J2a, decision D1 approved by Jason on 2026-10-20): the very check
    // Decide makes before anything happens, so a preview can ask the rules themselves whether a command would be refused
    // and why. It rolls nothing and changes nothing; Decide's answer is the one that counts.
    public static Rejection? Check(MatchState state, Command command)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(command);
        return Validate(state, command);
    }

    private static Rejection? Validate(MatchState state, Command command)
    {
        if (!IsKnown(command))
        {
            return new(ReasonCode.UnknownCommand, $"Unknown command {command.GetType().Name}.", RefTurn);
        }
        if (state.Phase == Phase.None)
        {
            return new(ReasonCode.MatchNotCreated, "No match has been created.", RefTurn);
        }
        if (state.Phase == Phase.Ended)
        {
            return new(ReasonCode.MatchEnded, "The match has ended.", RefWinning);
        }
        if (command is StartMatch)
        {
            return state.Phase == Phase.PreGame && state.Pending is null ? null : new(ReasonCode.WrongPhase, "The match has already started.", RefTurn);
        }
        if (state.Phase == Phase.PreGame && state.Pending is null)
        {
            return new(ReasonCode.MatchNotStarted, "The match has not been started.", RefTurn);
        }

        // Rules 1.1 (U203): a RELOAD weapon that shoots on: nothing but its next attack.
        if (state.Volley is { Reload: true } volley && state.Pending is null && state.InProgress is null && command is not EndActivation
            && !(command is Shoot shot && shot.Weapon == volley.Weapon || command is ShootPoint spot && spot.Weapon == volley.Weapon))
        {
            return new(ReasonCode.ActionExcluded, ActionLimits.VolleyReloadText, ActionLimits.Ref);
        }

        if (CherubRefusal(state, command) is { } awed)
        {
            return awed;
        }

        if (command is SpendMarkers spend)
        {
            return ValidateSpend(state, spend);
        }
        if (command is UseGear or FreeFight or DeclineFreeFights or ChooseFriendlyTarget or ScatterAttack or UseTalisman or DeclineTalisman or CarryOnCharge or StopCharge or GuardHit or DeclineGuard or SlipAway or StayPut or ClawStep or HoldClaws or BurstGut or HoldGut or DiveCharge or JumpCharge or CloakInjury or KeepInjury or StandProud or FallDown or VanishTo or SpendBlessings or PullStrings or PervertLaw or CastSpell or DeclineSpell or InvokeSerpentMoon or OrderFiend or NameSplitTarget or DeclineSplit or SplitThroughTime)
        {
            return ValidateChoice(state, command);
        }

        var expected = ExpectedDecision(command);
        if (expected is { } kind)
        {
            if (state.Pending is not { } pending)
            {
                return new(ReasonCode.NoDecisionPending, "There is no decision to make right now.", RefTurn);
            }
            if (pending.Kind != kind)
            {
                return new(ReasonCode.WrongDecision, $"A different decision is pending ({pending.Kind}).", RefTurn);
            }
            if (pending.Seat != SeatOf(command))
            {
                return new(ReasonCode.NotYourTurn, "That decision belongs to the other player.", RefTurn);
            }
            if (HasUndefinedChoice(command))
            {
                return new(ReasonCode.InvalidChoice, "That is not one of the choices on offer.", RefTurn);
            }
            if (command is LayMines mines)
            {
                return ValidateMines(state, mines);
            }
            if (command is ChoosePriority priority && !Board.ScenarioOf(state)!.ObjectiveIds.Contains(priority.Objective))
            {
                return new(ReasonCode.InvalidChoice, "That is not one of the scenario's Objectives.", RefTurn);
            }
            if (command is PlaceTerrain terrain && Scenarios.PlayerTerrain.Refusal(state.Setup!, terrain.Piece, terrain.At, terrain.Turned) is { } terrainWhy)
            {
                return new(ReasonCode.PlacementIllegal, terrainWhy, Scenarios.PlayerTerrain.Ref);
            }
            // U191 Deep Craters.
            if (command is PlaceCrater crater && Scenarios.HuntForHeroes.CraterRefusal(state, crater.At) is { } craterWhy)
            {
                return new(ReasonCode.PlacementIllegal, craterWhy, Scenarios.HuntForHeroes.Ref);
            }
            // Rules 1.1 Field Shrine (U189).
            if (command is PlaceShrine { At: { } shrineAt } && Reducer.ShrineOwed(state) is { } shrineOwner
                && Board.ShrineRefusal(state, shrineOwner, shrineAt) is { } shrineWhy)
            {
                return new(ReasonCode.PlacementIllegal, shrineWhy, Board.RefShrine);
            }
            // Rules 1.1 Forbidden Pleasures (U185).
            if (command is GivePleasures pleasures && pleasures.Target is { } pick
                && !(Reducer.PleasureGiver(state) is { } giver && Reducer.PleasureTargets(state, giver).Contains(pick)))
            {
                return new(ReasonCode.InvalidChoice, "Forbidden Pleasures picks a model of your warband without DEMONIC.", Spells.Ref);
            }
            // Hunt for Heroes (U178).
            if (command is ChooseMark mark && !Scenarios.HuntForHeroes.MarkCandidates(state, mark.Seat).Contains(mark.Model))
            {
                return new(ReasonCode.InvalidChoice, $"A Mark is an enemy ELITE model not already named, and at most {Scenarios.HuntForHeroes.MaxMarks} are named.", Scenarios.HuntForHeroes.Ref);
            }
            if (command is ChooseAsset asset)
            {
                var assets = Scenarios.HuntForHeroes.AssetCandidates(state, asset.Seat);
                if (asset.Model is { } named ? !assets.Contains(named) : !assets.IsEmpty)
                {
                    return new(ReasonCode.InvalidChoice, "The Asset is one of your ELITE models (none only when you have no ELITE model).", Scenarios.HuntForHeroes.Ref);
                }
            }
            // Supply Raid (U176).
            if (command is PlaceCache cache)
            {
                return Scenarios.SupplyRaid.CacheRefusal(state, cache.At) is { } why ? new(ReasonCode.PlacementIllegal, why, Scenarios.SupplyRaid.Ref) : null;
            }
            if (command is Reinforce reinforce)
            {
                var reserve = state.FindModel(reinforce.Model);
                if (reserve is null || reserve.Seat != reinforce.Seat || reserve.Deployed || reserve.Status == ModelStatus.OutOfAction)
                {
                    return new(ReasonCode.InvalidChoice, "That is not one of the seat's reinforcements.", Scenarios.SupplyRaid.Ref);
                }
                return Scenarios.Reinforcements.Refusal(state, reinforce.Seat, reserve, reinforce.At) is { } refused
                    ? new(ReasonCode.PlacementIllegal, refused, Scenarios.SupplyRaid.Ref) : null;
            }
            return command is ChooseDeploymentZone z && !state.Setup!.ZoneIds.Contains(z.ZoneId)
                ? new(ReasonCode.UnknownZone, "That is not one of the scenario's deployment zones.", RefDeployment)
                : null;
        }

        if (state.Pending is { } waiting)
        {
            return new(ReasonCode.DecisionPending, $"A decision must be made first ({waiting.Kind}).", RefTurn);
        }

        // Rules 1.1 (U151): a spell paid for takes effect in the same command; nothing comes in between.
        if (state.Casting is { } casting)
        {
            return new(ReasonCode.DecisionPending, $"{Spells.Name(casting.Spell)} is still taking effect.", Spells.Ref);
        }
        if (state.Commanded is { Order: null })
        {
            return new(ReasonCode.DecisionPending, "The Chain Fiend's command is chosen first.", Spells.Ref);
        }

        // Hateful (U125): until it has taken its Charge ACTION, the active model's player can send only that charge.
        // Call of the Flesh (U187) uses the same: a lured model within 12" of its caster must charge it.
        if (state.MustCharge is { } mustCharge && state.ActiveModel is { } hateful && ActingSeat(command) == state.FindModel(hateful)!.Seat
            && !(command is ChargeModel forced && forced.Model == hateful && forced.Target == mustCharge))
        {
            return state.Lured == hateful
                ? new(ReasonCode.MustCharge, $"Call of the Flesh: {hateful} must first take a Charge ACTION at {mustCharge}.", Spells.Ref)
                : new(ReasonCode.MustCharge, $"Hateful: {hateful} must first take a Charge ACTION at {mustCharge}, the closest enemy it can charge.", Board.RefHateful);
        }
        // Call of the Flesh (U187): a lured model within 1" of an enemy must first Retreat (or end its activation).
        if (state.Lured is { } luredModel && state.ActiveModel == luredModel && state.Actions == ActionsTaken.None && state.MustCharge is null
            && state.FindModel(luredModel) is { Status: ModelStatus.Standing } luredState && Board.IsEngaged(state, luredState) && ActingSeat(command) == luredState.Seat
            && command is not (RetreatModel or EndActivation))
        {
            return new(ReasonCode.MustCharge, $"Call of the Flesh: {luredModel} must first Retreat.", Spells.Ref);
        }

        // Armoured Train (U193): a model carrying a crate may only Move or Retreat (or set it down or carry it off).
        if (state.Pending is null && state.ActiveModel is { } laden && Scenarios.ArmouredTrain.CarriedBy(state, laden) is not null
            && ActingSeat(command) == state.FindModel(laden)!.Seat && command is not (MoveModel or RetreatModel or EndActivation or HandleCrate or SpendMarkers or CarryOnCharge or StopCharge))
        {
            return new(ReasonCode.ActionExcluded, "A model carrying a crate can only Move or Retreat.", Scenarios.ArmouredTrain.Ref);
        }

        // Rules 1.1 (U153): a commanded Chain Fiend takes only the ACTION it was given (or its player ends the command).
        if (state.Commanded is { Order: { } order } commanded && ActingSeat(command) == state.FindModel(commanded.Fiend)!.Seat
            && CommandRefusal(command, commanded, order) is { } notCommanded)
        {
            return notCommanded;
        }

        return command switch
        {
            DeployModel c when state.Setup!.Scenario is not null => new(ReasonCode.PositionRequired, "This scenario has a battlefield: set a model up with PlaceModel at a point.", RefDeployment),
            DeployModel c => ValidateDeploy(state, c),
            PlaceModel c => ValidatePlace(state, c),
            MoveModel c => ValidateMove(state, c.Seat, c.Model, c.Path, ActionsTaken.Move),
            DashModel c => ValidateMove(state, c.Seat, c.Model, c.Path, ActionsTaken.Dash),
            Shoot c => ValidateShoot(state, c),
            ShootPoint c => ValidateShootPoint(state, c),
            TreatModel c => ValidateTreat(state, c),
            TriggerMartyrdom c => ValidateTrigger(state, c),
            TakeSelfAction c => ValidateSelfAction(state, c),
            HandleSamples c => ValidateSample(state, c),
            HandleCrate c => ValidateCrate(state, c),
            AttackDragon c => ValidateAttackDragon(state, c),
            VanishModel c => ValidateVanish(state, c),
            RainBlood c => ValidateRain(state, c),
            CastHex c => ValidateHex(state, c),
            CommandFiend c => ValidateCommandFiend(state, c),
            ChargeModel c => ValidateCharge(state, c),
            RetreatModel c => ValidateRetreat(state, c),
            FightModel c => ValidateFight(state, c),
            AttackCache c => ValidateAttackCache(state, c),
            AttackShrine c => ValidateAttackShrine(state, c),
            UseRite c => ValidateRite(state, c),
            ShootCloud c => ValidateShootCloud(state, c),
            PlaceDemo c => ValidateDemo(state, c.Seat, c.Model, place: true),
            DetonateDemo c => ValidateDemo(state, c.Seat, c.Model, place: false),
            ActivateModel c => ValidateActivate(state, c),
            EndActivation c => ValidateEnd(state, c),
            _ => new(ReasonCode.UnknownCommand, $"Unknown command {command.GetType().Name}.", RefTurn),
        };
    }

    private static Rejection? ValidateDeploy(MatchState state, DeployModel c)
    {
        if (state.Phase != Phase.Deployment)
        {
            return new(ReasonCode.WrongPhase, "Models are deployed only during Deployment.", RefDeployment);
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
        return model.Deployed ? new(ReasonCode.ModelAlreadyDeployed, "That model is already deployed.", RefDeployment) : null;
    }

    private static Rejection? ValidateActivate(MatchState state, ActivateModel c)
    {
        if (state.Phase != Phase.Activation)
        {
            return new(ReasonCode.WrongPhase, "Models activate only during the Activation Phase.", RefActivation);
        }
        if (state.ActiveModel is not null)
        {
            return new(ReasonCode.ActivationInProgress, "A model is already activating; end its activation first.", RefActivation);
        }
        if (TurnRules.NextActivator(state) != c.Seat)
        {
            return new(ReasonCode.NotYourTurn, "It is the other player's turn to activate.", RefActivation);
        }
        var model = state.FindModel(c.Model);
        if (model is null)
        {
            return new(ReasonCode.UnknownModel, "There is no such model.", RefActivation);
        }
        if (model.Seat != c.Seat)
        {
            return new(ReasonCode.NotYourModel, "That model belongs to the other player.", RefActivation);
        }
        if (model.Status == ModelStatus.OutOfAction)
        {
            return new(ReasonCode.ModelOutOfAction, "That model is Out of Action.", RefActivation);
        }
        return model.ActivatedThisTurn
            ? new(ReasonCode.ModelAlreadyActivated, "That model has already activated this turn.", RefActivation)
            : TurnRules.MayActivate(state, model) ? null : new(ReasonCode.NotACandidate, $"{state.Called} must activate next.", RiteRules.Ref);
    }

    // Rules 1.1 (U153): what a commanded Chain Fiend's player may send: the commanded ACTION by the Fiend, or EndActivation
    // (which ends the command).
    private static Rejection? CommandRefusal(Command command, FiendCommand given, FiendOrder order)
    {
        var fiend = given.Fiend;
        var fits = command switch
        {
            EndActivation => true,
            MoveModel c => order == FiendOrder.Move && c.Model == fiend,
            Shoot c => order == FiendOrder.Shoot && c.Attacker == fiend && ModelProfile.InfernoCost(c.Weapon) == 0,
            ShootPoint c => order == FiendOrder.Shoot && c.Attacker == fiend && ModelProfile.InfernoCost(c.Weapon) == 0,
            FightModel c => order == FiendOrder.Fight && c.Model == fiend && !ModelProfile.IsActionAttack(c.Weapon) && (!given.Claws || c.Weapon == 0),
            _ => false,
        };
        return fits ? null
            : given.Claws ? new(ReasonCode.NotCommanded, "After its Abyssal Claws' move it takes only a Fight ACTION with them (or End).", RefClaws)
            : new(ReasonCode.NotCommanded, $"The Chain Fiend was commanded to {order}: it takes only that ACTION (or End ends the command).", Spells.Ref);
    }

    private static Rejection? ValidateEnd(MatchState state, EndActivation c)
    {
        if (state.Phase != Phase.Activation)
        {
            return new(ReasonCode.WrongPhase, "Activations happen only during the Activation Phase.", RefActivation);
        }
        if (state.ActiveModel is not { } active)
        {
            return new(ReasonCode.NoActivationInProgress, "No model is activating.", RefActivation);
        }
        return state.FindModel(active)!.Seat == c.Seat
            ? null
            : new(ReasonCode.NotYourTurn, "That is the other player's activation.", RefActivation);
    }

    // The seat sending a command of the activation (null for any other command).
    private static Seat? ActingSeat(Command command) => command switch
    {
        MoveModel c => c.Seat,
        DashModel c => c.Seat,
        Shoot c => c.Seat,
        ShootPoint c => c.Seat,
        TreatModel c => c.Seat,
        TriggerMartyrdom c => c.Seat,
        TakeSelfAction c => c.Seat,
        HandleSamples c => c.Seat,
        HandleCrate c => c.Seat,
        AttackDragon c => c.Seat,
        VanishModel c => c.Seat,
        ChargeModel c => c.Seat,
        RetreatModel c => c.Seat,
        FightModel c => c.Seat,
        AttackCache c => c.Seat,
        AttackShrine c => c.Seat,
        UseRite c => c.Seat,
        ShootCloud c => c.Seat,
        PlaceDemo c => c.Seat,
        DetonateDemo c => c.Seat,
        EndActivation c => c.Seat,
        _ => null,
    };

    // A command type the rules do not know (a newer client, a damaged message) is refused before anything else is
    // looked at, whatever the phase.
    private static bool IsKnown(Command command) => command is StartMatch or ChooseDeploymentZone or DeployModel or ChooseFirstActivation
        or ActivateModel or EndActivation or ResolveFailedMorale or ChooseMoraleOrder or PlaceModel or MoveModel or DashModel or Shoot
        or ShootPoint or SpendMarkers or ChargeModel or RetreatModel or FightModel or FreeFight or DeclineFreeFights or ChooseFriendlyTarget or ChooseAttacker or LayMines or GivePleasures or UseGear or PlaceShrine or PlaceCrater or PlaceTerrain or FinishTerrain or AttackShrine or UseRite or StandProud or FallDown or ScatterAttack or TreatModel or TriggerMartyrdom or TakeSelfAction or HandleSamples or HandleCrate or AttackDragon or VanishModel or SplitThroughTime or NameSplitTarget or DeclineSplit or UseTalisman or DeclineTalisman or CarryOnCharge or StopCharge or GuardHit or DeclineGuard or SlipAway or StayPut or ClawStep or HoldClaws or BurstGut or HoldGut or DiveCharge or JumpCharge or CloakInjury or KeepInjury or StandProud or FallDown or VanishTo or SpendBlessings or PullStrings or PervertLaw or CastSpell or DeclineSpell or RainBlood or CastHex or InvokeSerpentMoon or CommandFiend or OrderFiend or ChoosePriority or ChooseMark or ChooseAsset or PlaceCache or Reinforce or AttackCache or PlaceDemo or DetonateDemo or ShootCloud or HandleSamples or HandleCrate or AttackDragon;

    // A value outside its enum (a cast number, a damaged message) is never read as one of the real choices.
    private static bool HasUndefinedChoice(Command command) => command switch
    {
        ChooseFirstActivation c => !Enum.IsDefined(c.First),
        ChooseAttacker c => !Enum.IsDefined(c.Attacker),
        ChooseMoraleOrder c => !Enum.IsDefined(c.First),
        ResolveFailedMorale c => !Enum.IsDefined(c.Choice),
        _ => false,
    };

    private static DecisionKind? ExpectedDecision(Command command) => command switch
    {
        ChooseDeploymentZone => DecisionKind.ChooseDeploymentZone,
        ChooseAttacker => DecisionKind.ChooseAttacker,
        LayMines => DecisionKind.LayMines,
        ChoosePriority => DecisionKind.TopPriority,
        ChooseMark or ChooseAsset => DecisionKind.HuntPicks,
        GivePleasures => DecisionKind.ForbiddenPleasures,
        PlaceShrine => DecisionKind.PlaceShrine,
        PlaceCrater => DecisionKind.PlaceCrater,
        PlaceTerrain or FinishTerrain => DecisionKind.PlaceTerrain,
        PlaceCache => DecisionKind.PlaceCache,
        Reinforce => DecisionKind.Reinforce,
        ChooseFirstActivation => DecisionKind.ChooseFirstActivation,
        ChooseMoraleOrder => DecisionKind.ChooseMoraleOrder,
        ResolveFailedMorale => DecisionKind.FailedMorale,
        _ => null,
    };

    private static Seat SeatOf(Command command) => command switch
    {
        ChooseDeploymentZone c => c.Seat,
        ChooseAttacker c => c.Seat,
        LayMines c => c.Seat,
        ChoosePriority c => c.Seat,
        ChooseMark c => c.Seat,
        ChooseAsset c => c.Seat,
        GivePleasures c => c.Seat,
        PlaceShrine c => c.Seat,
        PlaceCrater c => c.Seat,
        PlaceTerrain c => c.Seat,
        FinishTerrain c => c.Seat,
        PlaceCache c => c.Seat,
        Reinforce c => c.Seat,
        ChooseFirstActivation c => c.Seat,
        ChooseMoraleOrder c => c.Seat,
        ResolveFailedMorale c => c.Seat,
        _ => throw new ArgumentException("Command has no seat."),
    };

    // ---- executing an accepted command ----

    private static void Execute(Run run, Command command, IDiceSource dice)
    {
        switch (command)
        {
            case StartMatch when run.State.Setup!.Scenario is { Kit.IsEmpty: false }:
                // The players place the terrain first (U199).
                var terrainRoll = RollOff(dice, RollOffPurpose.Terrain);
                run.Emit(terrainRoll);
                run.Emit(new TerrainBegun(terrainRoll.Winner));
                run.Emit(new DecisionRequested(DecisionKind.PlaceTerrain, terrainRoll.Winner));
                break;
            case PlaceTerrain or FinishTerrain:
                run.Emit(command is PlaceTerrain set ? new TerrainPlaced(set.Seat, set.Piece, set.At, set.Turned) : new TerrainFinished(((FinishTerrain)command).Seat));
                if (run.State.TerrainRound is { } terrain)
                {
                    run.Emit(new DecisionRequested(DecisionKind.PlaceTerrain, terrain.Next));
                }
                else
                {
                    Execute(run, new StartMatch(), dice);
                }
                break;
            case StartMatch when Scenarios.DontBreathe.Is(run.State.Setup) && Scenarios.DontBreathe.AttackerBySize(run.State) is { } bigger:
                // Don't Breathe (p. 187, U179): the warband with more models attacks.
                run.Emit(new PhaseEntered(Phase.Deployment));
                run.Emit(new AttackerChosen(bigger, bigger));
                break;
            case StartMatch when Scenarios.TrenchWarfare.Rules(run.State.Setup):
                // Trench Warfare (p. 161, a one-off game): roll off, and the winner chooses who attacks.
                var rolesRoll = RollOff(dice, RollOffPurpose.Roles);
                run.Emit(rolesRoll);
                run.Emit(new PhaseEntered(Phase.Deployment));
                run.Emit(new DecisionRequested(DecisionKind.ChooseAttacker, rolesRoll.Winner));
                break;
            case StartMatch:
                var zoneRoll = RollOff(dice, RollOffPurpose.DeploymentZone);
                run.Emit(zoneRoll);
                run.Emit(new PhaseEntered(Phase.Deployment));
                run.Emit(new DecisionRequested(DecisionKind.ChooseDeploymentZone, zoneRoll.Winner));
                break;
            case ChooseDeploymentZone c:
                run.Emit(new DeploymentZoneChosen(c.Seat, c.ZoneId));
                break;
            case ChooseAttacker c when Scenarios.SupplyRaid.Is(run.State.Setup):
                run.Emit(new RaidRolesSet(c.Attacker));
                break;
            case ChooseAttacker c:
                run.Emit(new AttackerChosen(c.Seat, c.Attacker));
                break;
            case PlaceCache c:
                run.Emit(new CachePlaced(c.Seat, c.At));
                break;
            case Reinforce c:
                run.Emit(new ReinforcementPlaced(c.Seat, c.Model, c.At));
                break;
            case PlaceDemo c:
                run.Emit(new DemoPlaced(c.Model, Scenarios.DontBreathe.BunkerTouched(run.State, run.State.FindModel(c.Model)!)!.Id));
                break;
            case DetonateDemo c:
                ExecuteDetonate(run, c);
                break;
            case CastHex { Spell: SpellKind.LightOfSamael } c:
                ExecuteSamael(run, c, dice);
                break;
            case ShootCloud c:
                ExecuteShootCloud(run, c, dice);
                break;
            case UseRite c:
                run.Emit(GearRules.UseOf(run.State, c.Model, c.Rite, c.Target));
                if (c.Rite == Rites.HoldFire)
                {
                    run.Emit(new ActivationEnded(c.Model, ActivationEndReason.Spell));
                }
                break;
            case AttackShrine c:
                ExecuteAttackShrine(run, c, dice);
                break;
            case AttackDragon c:
                ExecuteAttackDragon(run, c, dice);
                break;
            case AttackCache c:
                ExecuteAttackCache(run, c, dice);
                break;
            case LayMines c:
                run.Emit(new MinesLaid(c.Seat, [.. c.Markers.Select((at, i) => new MineMarker(Mines.IdOf(i), at))], c.Duds));
                break;
            case ChoosePriority c:
                run.Emit(new PriorityChosen(c.Seat, c.Objective));
                break;
            case ChooseMark c:
                run.Emit(new MarkChosen(c.Seat, c.Model));
                break;
            case PlaceCrater c:
                run.Emit(new CraterPlaced(c.Seat, Scenarios.HuntForHeroes.CraterId(run.State.Craters.Length), c.At, 3 + D3(dice)));
                break;
            case UseGear c:
            {
                var asked = GearRules.Asked(run.State)!;
                run.Emit(GearRules.Answered(run.State, asked, c.Use ? new(c.At, c.Target, c.Terrain) : null));
                break;
            }
            case PlaceShrine c:
            {
                var owner = Reducer.ShrineOwed(run.State)!;
                run.Emit(new ShrinePlaced(owner.Id, Board.ShrineId(owner.Id), c.At));
                break;
            }
            case GivePleasures c:
                run.Emit(new PleasuresGiven(Reducer.PleasureGiver(run.State)!.Id, c.Target));
                break;
            case ChooseAsset c:
                run.Emit(new AssetChosen(c.Seat, c.Model));
                break;
            case DeployModel c:
                run.Emit(new ModelDeployed(c.Seat, c.Model));
                break;
            case ChooseFirstActivation c:
                run.Emit(new FirstActivationChosen(c.First));
                break;
            case ActivateModel c:
                run.Emit(new ActivationStarted(c.Seat, c.Model));
                if (Scenarios.DontBreathe.Is(run.State.Setup) && Scenarios.DontBreathe.Breathes(run.State, run.State.FindModel(c.Model)!))
                {
                    // Don't Breathe (U179): Activated within 6" of a Gas Cloud's centre.
                    run.Emit(new GasBreathed(c.Model));
                }
                if (run.State.Setup!.Scenario is not null && run.State.FindModel(c.Model)!.Status == ModelStatus.Down && !PerkRules.HeldDown(run.State, c.Model))
                {
                    run.Emit(new ModelStoodUp(c.Model) { Quick = run.State.Setup.ProfileOf(c.Model)!.QuickToRise });
                }
                // Hateful (U125): the rules have named the enemy it must charge first; say so.
                if (run.State.MustCharge is { } hated)
                {
                    run.Emit(new ChargeCompelled(c.Model, hated));
                }
                break;
            case PlaceModel or MoveModel or DashModel or Shoot or ShootPoint or TreatModel or TriggerMartyrdom or TakeSelfAction or HandleSamples or HandleCrate or AttackDragon or VanishModel or SplitThroughTime or NameSplitTarget or DeclineSplit or SpendMarkers or ChargeModel or RetreatModel or FightModel or FreeFight or DeclineFreeFights or ChooseFriendlyTarget or ScatterAttack or UseTalisman or DeclineTalisman or CarryOnCharge or StopCharge or GuardHit or DeclineGuard or SlipAway or StayPut or ClawStep or HoldClaws or BurstGut or HoldGut or DiveCharge or JumpCharge or CloakInjury or KeepInjury or StandProud or FallDown or VanishTo or SpendBlessings or PullStrings or PervertLaw or CastSpell or DeclineSpell or RainBlood or CastHex or InvokeSerpentMoon or CommandFiend or OrderFiend:
                ExecuteBoard(run, command);
                break;
            // Rules 1.1 (U153): a commanded Chain Fiend's player ends its command, not the caster's activation.
            case EndActivation when run.State.Commanded is { Order: not null } commanding:
                run.Emit(new CommandEnded(commanding.Fiend));
                break;
            case EndActivation:
                run.Emit(new ActivationEnded(run.State.ActiveModel!.Value, ActivationEndReason.Voluntary));
                break;
            case ChooseMoraleOrder c:
                run.Emit(new MoraleOrderSet(c.First, Chosen: true));
                break;
            case ResolveFailedMorale { Choice: MoraleFailureChoice.BecomeShaken } c:
                run.Emit(new WarbandShaken(c.Seat));
                break;
            case ResolveFailedMorale c:
                run.Emit(new WarbandFled(c.Seat, FledReason.SoundedRetreat));
                run.Emit(new MatchEnded(c.Seat.Opponent(), OutcomeReason.OpponentFled));
                break;
        }
    }

    // ---- automatic steps: run until a player has to act, a decision is pending, or the match ends ----

    private static bool Advance(Run run, IDiceSource dice)
    {
        var s = run.State;
        if (s.Pending is not null)
        {
            return false;
        }

        if (s.MineStop is { } stop)
        {
            return AdvanceMine(run, s, stop, dice);
        }

        // Rules 1.1 (U150): BLOOD MARKERS just placed on a Court DEMONIC model with SIN MARKERS: its opponent chooses.
        if (s.PervertOwed is { } pervert)
        {
            run.Emit(new DecisionRequested(DecisionKind.Perversion, s.FindModel(pervert.Model)!.Seat.Opponent()));
            return true;
        }

        // U198: a missed jump: the model is at the gap, and falls.
        if (s.JumpFall is { } miss && s.InProgress is null)
        {
            run.Emit(new JumpMissed(miss.Model, miss.Fall.From, miss.Fall.At, miss.Fall.Drop));
            return true;
        }

        // U191: a model pushed into a pit Falls.
        if (s.PitFall is { } pitFall)
        {
            AdvancePitFall(run, s, pitFall, dice);
            return true;
        }

        if (s.InProgress is not null)
        {
            return AdvanceRoll(run, s, dice);
        }

        if (Reducer.FreeAttackDue(s) is { } due)
        {
            return AdvanceFreeAttack(run, s, due);
        }

        if (s.Retreat is { } retreat)
        {
            return AdvanceRetreat(run, s, retreat);
        }

        // A side's last model taken Out of Action by something other than an attack (the Dragon, U194): the match is over.
        if (Reducer.TerminalReason(s) == OutcomeReason.AllEnemiesOutOfAction)
        {
            run.Emit(new MatchEnded(Reducer.HasModelOnBattlefield(s, Seat.One) ? Seat.One : Seat.Two, OutcomeReason.AllEnemiesOutOfAction));
            return true;
        }

        // U175: a model taken Down within 1" of a ledge rolls once the attack or retreat that took it Down is over (a
        // retreater falls where its path says first); a failure Falls.
        // The models on the Dragon hold on or fall before it does anything more (U196).
        if (s.LedgeFall is not null || !s.LedgesOwed.IsDefaultOrEmpty)
        {
            AdvanceLedge(run, s, dice);
            return true;
        }

        // Dragon Hunt (U194): it arrives at the start of Turn 2, and acts when its D6 says so.
        if (Scenarios.DragonHunt.Is(s.Setup) && AdvanceDragon(run, s, dice))
        {
            return true;
        }

        // Armoured Train (U193): the D3 crates of a wagon just unlocked.
        if (s.Train is { Revealing: { } door } && s.Pending is null && s.InProgress is null && s.Phase != Phase.Ended)
        {
            var die = dice.RollD6();
            run.Emit(new CratesFound(door.Wagon, (die + 1) / 2));
            return true;
        }

        // From Below (U192): the pits' Injury Rolls, then the Volatile Reaction of the ACTION just resolved.
        if (s.Below is { } below && s.Pending is null && s.InProgress is null && s.MineStop is null && s.Phase != Phase.Ended)
        {
            if (!below.Injuries.IsEmpty)
            {
                AdvancePit(run, s, dice);
                return true;
            }
            if (below.Reacting is { } reacting)
            {
                run.Emit(new PitReacted(reacting));
                return true;
            }
        }

        // Don't Breathe (U179): Gas Clouds caught in a blast explode once the attack is over, and a Demo Charge's
        // explosion; each model hit makes its Injury Roll in turn.
        // Once the match has ended (an explosion took a side's last model) nothing more goes off.
        // Rules 1.1 (U189): Field Shrines a blast caught are removed once its attack is over.
        if (!s.ShrinesCaught.IsDefaultOrEmpty && s.InProgress is null && s.Pending is null && s.Phase != Phase.Ended)
        {
            run.Emit(new ShrineToppled(s.ShrinesCaught[0]));
            return true;
        }
        if (!s.Explosions.IsEmpty && s.InProgress is null && s.Pending is null && s.Phase != Phase.Ended)
        {
            AdvanceExplosion(run, s, dice);
            return true;
        }

        // Rules 1.1 (U147): a successful Puppet Master: the D6, then its player picks where the model goes.
        if (s.Puppet is { } pull)
        {
            if (pull.Die == 0)
            {
                run.Emit(new PuppetRolled(pull.Priest, pull.Model, dice.RollD6()));
            }
            else
            {
                run.Emit(new DecisionRequested(DecisionKind.PuppetMove, s.FindModel(pull.Priest)!.Seat));
            }
            return true;
        }

        // Rules 1.1 (U148): a successful Loudspeakers ACTION: each friend that answers moves in turn.
        if (!s.Rallying.IsEmpty)
        {
            var friend = s.FindModel(s.Rallying[0])!;
            var (at, towards) = Board.RallyEnd(s, friend);
            var charged = at != friend.Position && !Board.IsEngaged(s, friend) && Board.IsEngaged(s, Board.Placed(s, friend, at));
            run.Emit(new RallyMoved(friend.Id, friend.Position!.Value, at) { Towards = towards, Charged = charged });
            return true;
        }

        // Rules 1.1 Call of the Flesh (U187): the lured model's first ACTION, a Move straight at its caster.
        if (Reducer.LureMoveDue(s))
        {
            var lured = s.FindModel(s.Lured!.Value)!;
            var caster = s.FindModel(s.Spurned.First(p => p.Model == lured.Id).Caster)!;
            run.Emit(new LureMoved(lured.Id, caster.Id, lured.Position!.Value, Board.LureEnd(s, lured, caster)));
            return true;
        }

        // Rules 1.1 (U161): Left-Hand Path was cast: its player says where the model reappears.
        if (s.Vanishing is { } vanisher && s.Pending is null)
        {
            run.Emit(new DecisionRequested(DecisionKind.VanishTo, s.FindModel(vanisher)!.Seat));
            return true;
        }

        // Rules 1.1 (U158): Abyssal Claws took a target Down or Out of Action: its player chooses whether it moves.
        if (s.ClawsOwed is { } clawing && s.Phase == Phase.Activation && s.ActiveModel is not null)
        {
            run.Emit(new DecisionRequested(DecisionKind.ClawMove, s.FindModel(clawing.Model)!.Seat));
            return true;
        }

        // Rules 1.1 (U209): battlekit asks its player something.
        if (GearRules.Asked(s) is { } gear && s.Phase != Phase.Ended)
        {
            run.Emit(new DecisionRequested(DecisionKind.Gear, s.FindModel(gear.Model)!.Seat));
            return true;
        }

        // Rules 1.1 (U164): an enemy ended a move within 3" of a Bursting Gut: its player chooses whether it bursts.
        if (!s.GutsOwed.IsDefaultOrEmpty)
        {
            // Rules 1.1 (U211): a Sarcophagus Mine its bearer has just triggered.
            if (s.ActiveModel == s.GutsOwed[0] && s.Actions.HasFlag(ActionsTaken.TriggerMine))
            {
                var (hit, close) = Board.MartyrdomHits(s, s.FindModel(s.GutsOwed[0])!);
                run.Emit(new MartyrdomTriggered(s.GutsOwed[0], hit, close));
                return true;
            }
            run.Emit(new DecisionRequested(DecisionKind.Burst, s.FindModel(s.GutsOwed[0])!.Seat));
            return true;
        }

        // Rules 1.1 (U143): a failed attack at a model with Time Slip: its player chooses first.
        if (s.SlipOwed is { } slipping)
        {
            run.Emit(new DecisionRequested(DecisionKind.TimeSlip, s.FindModel(slipping)!.Seat));
            return true;
        }

        // Rules 1.1 (U149): the Temporal Assassin's Fight with its first target is over: its player says where it is
        // redeployed by its second target, or the split lapses when there is no such place.
        if (Reducer.SplitPlaceOwed(s))
        {
            var assassin = s.FindModel(s.Split!.Model)!;
            run.Emit(Board.SplitPoints(s, assassin, s.Split.Second).Count > 0 ? new DecisionRequested(DecisionKind.SplitPlace, assassin.Seat) : new SplitLapsed(assassin.Id));
            return true;
        }

        // Rules 1.1 (U153): Slavemaster cast: its player commands the Chain Fiend; once the Fiend's ACTION is over, the
        // caster goes on.
        if (s.Commanded is { Order: null } chosen)
        {
            run.Emit(new DecisionRequested(DecisionKind.FiendOrder, s.FindModel(chosen.Caster)!.Seat));
            return true;
        }
        if (Reducer.CommandDone(s))
        {
            run.Emit(new CommandEnded(s.Commanded!.Fiend));
            return true;
        }

        // Roster stage R4c (U103): a scattered attack's failed Risky roll ends the activation once the attack is over.
        if (s.MustEndActivation && s.Phase == Phase.Activation && s.ActiveModel is { } risked)
        {
            EndForRisky(run, risked);
            return true;
        }

        // RELOAD (roster stage R2b, p. 56): the attack's ACTION is done, so the activation ends.
        if (s.ReloadEnds && s.Phase == Phase.Activation && s.ActiveModel is { } reloading)
        {
            run.Emit(new ActivationEnded(reloading, ActivationEndReason.Reload));
            return true;
        }

        // Roster stage R4b (U102): a model its own blast took Down or Out of Action ends its activation (p. 49), as the
        // reducer requires once its attack is over.
        if (s.Phase == Phase.Activation && s.ActiveModel is { } hurt && s.FindModel(hurt) is { Status: not ModelStatus.Standing }
            && (s.Actions != ActionsTaken.None || s.MovementHalved) && Board.ScenarioOf(s) is not null)
        {
            run.Emit(new ActivationEnded(hurt, ActivationEndReason.TakenDown));
            return true;
        }

        switch (s.Phase)
        {
            case Phase.Deployment:
                return AdvanceDeployment(run, s, dice);
            case Phase.Initiative:
                return AdvanceInitiative(run, s, dice);
            case Phase.Activation:
                if (s.ActiveModel is not null || TurnRules.NextActivator(s) is not null)
                {
                    return false;
                }
                run.Emit(new PhaseEntered(Phase.Morale));
                return true;
            case Phase.Morale:
                return AdvanceMorale(run, s, dice);
            default:
                return false;
        }
    }

    private static bool AdvanceDeployment(Run run, MatchState s, IDiceSource dice)
    {
        if (GearRules.Preparing(s) is { } preparing)
        {
            // Rules 1.1 (U209): what battlekit asks before or during deployment.
            run.Emit(new DecisionRequested(DecisionKind.Gear, s.FindModel(preparing.Model)!.Seat));
            return true;
        }
        if (Reducer.ShrineOwed(s) is { } shrineOwner)
        {
            // Rules 1.1 Field Shrine (U189): after the model is deployed, its player may set up its shrine.
            run.Emit(new DecisionRequested(DecisionKind.PlaceShrine, shrineOwner.Seat));
            return true;
        }
        if (Reducer.PleasureGiver(s) is { } giver)
        {
            // Rules 1.1 Forbidden Pleasures (U185): at the start of the game, before deployment.
            run.Emit(new DecisionRequested(DecisionKind.ForbiddenPleasures, giver.Seat));
            return true;
        }
        if (s.DeploymentFirst is null && s.Attacker is { } defended && !s.MinesLaid)
        {
            // Trench Warfare: before any model is deployed the defender sets up the Mine Markers (p. 162).
            run.Emit(new DecisionRequested(DecisionKind.LayMines, defended.Opponent()));
            return true;
        }
        if (s.DeploymentFirst is null && s.Attacker is not null && Scenarios.DontBreathe.Is(s.Setup) && s.GasExtra == 0)
        {
            // Don't Breathe (U179): the attacker may set up 6 + D3 models.
            run.Emit(new RaidCapRolled(D3(dice)));
            return true;
        }
        if (s.DeploymentFirst is null && s.Attacker is { } attacker)
        {
            // Trench Warfare: the attacker deploys first, then the players alternate (p. 162).
            run.Emit(new DeploymentOrderSet(attacker));
            return true;
        }
        if (s.DeploymentFirst is null && Scenarios.SupplyRaid.Is(s.Setup) && AdvanceRaidSetup(run, s, dice))
        {
            return true;
        }
        if (s.DeploymentFirst is null)
        {
            // More models deploys first; equal counts roll off (p. 152). Provisional rule R7: the roll-off winner starts.
            var one = TurnRules.WarbandSize(s, Seat.One);
            var two = TurnRules.WarbandSize(s, Seat.Two);
            if (one != two)
            {
                run.Emit(new DeploymentOrderSet(one > two ? Seat.One : Seat.Two));
            }
            else
            {
                var roll = RollOff(dice, RollOffPurpose.DeploymentOrder);
                run.Emit(roll);
                run.Emit(new DeploymentOrderSet(roll.Winner));
            }
            return true;
        }
        if (TurnRules.DeploymentDone(s) && Scenarios.HighGround.Is(s.Setup) && (!s.One.PriorityChosen || !s.Two.PriorityChosen))
        {
            // The High Ground (p. 193): after deployment each player secretly picks a Top Priority Objective.
            run.Emit(new DecisionRequested(DecisionKind.TopPriority, s.One.PriorityChosen ? Seat.Two : Seat.One));
            return true;
        }
        if (TurnRules.DeploymentDone(s) && Scenarios.HuntForHeroes.Is(s.Setup) && (!s.One.HuntPicked || !s.Two.HuntPicked))
        {
            // Hunt for Heroes (p. 155): after deployment each player secretly names its Marks and its Asset, seat One first.
            run.Emit(new DecisionRequested(DecisionKind.HuntPicks, s.One.HuntPicked ? Seat.Two : Seat.One));
            return true;
        }
        if (TurnRules.DeploymentDone(s))
        {
            run.Emit(new TurnStarted(1));
            return true;
        }
        return false;
    }

    // Supply Raid (U176), before the deployment order: the roles, the six caches, the attacker's D3.
    private static bool AdvanceRaidSetup(Run run, MatchState s, IDiceSource dice)
    {
        if (s.Raid is not { } raid)
        {
            if (Scenarios.SupplyRaid.AttackerBySize(s) is { } bigger)
            {
                run.Emit(new RaidRolesSet(bigger));
            }
            else
            {
                var roles = RollOff(dice, RollOffPurpose.Roles);
                run.Emit(roles);
                run.Emit(new DecisionRequested(DecisionKind.ChooseAttacker, roles.Winner));
            }
            return true;
        }
        if (Scenarios.SupplyRaid.NextCachePlacer(raid) is { } placer && Scenarios.SupplyRaid.CachePoints(s).Any())
        {
            run.Emit(new DecisionRequested(DecisionKind.PlaceCache, placer));
            return true;
        }
        if (raid.AttackerExtra == 0)
        {
            run.Emit(new RaidCapRolled(D3(dice)));
            return true;
        }
        return false;
    }

    private static int D3(IDiceSource dice) => (Roll(dice) + 1) / 2;

    // Supply Raid (U176) and Relic Hunt (U177), at the start of each Turn before Initiative: the reinforcements.
    private static bool AdvanceReinforcements(Run run, MatchState s, IDiceSource dice)
    {
        if (s.Reinforcing.Wave is null)
        {
            if (!Scenarios.Reinforcements.CanReinforce(s, Seat.One) && !Scenarios.Reinforcements.CanReinforce(s, Seat.Two))
            {
                EndReinforcements(run, s.Turn);
                return true;
            }
            var roll = RollOff(dice, RollOffPurpose.Reinforcements);
            run.Emit(roll);
            run.Emit(new ReinforcementsRolled(s.Turn, roll.Winner, D3(dice)));
            return true;
        }
        if (Scenarios.Reinforcements.NextReinforcer(s) is { } next)
        {
            run.Emit(new DecisionRequested(DecisionKind.Reinforce, next));
            return true;
        }
        EndReinforcements(run, s.Turn);
        return true;
    }

    // The Turn's reinforcements are over (placed, or none could be): a warband with no model on the battlefield then
    // loses at once, whether or not any reinforcement came (U176).
    private static void EndReinforcements(Run run, int turn)
    {
        run.Emit(new ReinforcementsDone(turn));
        var after = run.State;
        var oneIn = Reducer.OnBattlefieldNow(after, Seat.One);
        var twoIn = Reducer.OnBattlefieldNow(after, Seat.Two);
        if (oneIn != twoIn)
        {
            run.Emit(new MatchEnded(oneIn ? Seat.One : Seat.Two, OutcomeReason.AllEnemiesOutOfAction));
        }
    }

    private static bool AdvanceInitiative(Run run, MatchState s, IDiceSource dice)
    {
        // Hunt for Heroes (p. 155): at the start of each Turn after the first, a D6; on a 5 or 6 a D3 for the Unforeseen Event.
        if (Scenarios.HuntForHeroes.Is(s.Setup) && s.Turn >= 2 && s.UnforeseenTurn < s.Turn && s.InitiativeHolder is null)
        {
            var roll = Roll(dice);
            run.Emit(new UnforeseenRolled(s.Turn, roll, roll >= Scenarios.HuntForHeroes.EventFrom ? D3(dice) : null));
            return true;
        }
        // U191 Deep Craters: the roll-off, then the six Crater Markers, alternately, each pit D3+3" deep.
        if (s.CratersOwed && s.InitiativeHolder is null)
        {
            var craterRoll = RollOff(dice, RollOffPurpose.Craters);
            run.Emit(craterRoll);
            run.Emit(new CratersBegun(craterRoll.Winner));
            return true;
        }
        if (s.CraterRound is { } craterRound && s.InitiativeHolder is null)
        {
            if (!Scenarios.HuntForHeroes.CraterPoints(s).Any())
            {
                run.Emit(new CraterPlaced(craterRound.Next, Scenarios.HuntForHeroes.CraterId(s.Craters.Length), null, 3 + D3(dice)));
            }
            else
            {
                run.Emit(new DecisionRequested(DecisionKind.PlaceCrater, craterRound.Next));
            }
            return true;
        }
        if (Scenarios.Reinforcements.Owed(s))
        {
            return AdvanceReinforcements(run, s, dice);
        }
        if (s.InitiativeHolder is null)
        {
            var one = TurnRules.InitiativeCount(s, Seat.One);
            var two = TurnRules.InitiativeCount(s, Seat.Two);
            Seat holder;
            if (one != two)
            {
                holder = one < two ? Seat.One : Seat.Two;
            }
            else
            {
                var roll = RollOff(dice, RollOffPurpose.Initiative);
                run.Emit(roll);
                holder = roll.Winner;
            }
            run.Emit(new InitiativeDetermined(one, two, holder));
            run.Emit(new DecisionRequested(DecisionKind.ChooseFirstActivation, holder));
            return true;
        }
        if (s.FirstActivator is not null)
        {
            run.Emit(new PhaseEntered(Phase.Activation));
            return true;
        }
        return false;
    }

    private static bool AdvanceDragon(Run run, MatchState s, IDiceSource dice)
    {
        if (s.Pending is not null || s.InProgress is not null || s.Retreat is not null || s.Phase is Phase.Deployment or Phase.Ended || s.ActiveModel is not null)
        {
            return false;
        }
        var dragon = s.Dragon;
        if (dragon is null)
        {
            if (s.Turn < 2)
            {
                return false;
            }
            var edge = dice.RollD6();
            run.Emit(new DragonArrived(Scenarios.DragonHunt.Entry(s, edge), edge));
            return true;
        }
        if (dragon.Slain)
        {
            return false;
        }
        if (dragon.RouseOwed)
        {
            run.Emit(new DragonRouseRolled(dice.RollD6()));
            return true;
        }
        if (!dragon.Acting)
        {
            // Told to, or every model is done and it has not acted this Turn.
            if (!(dragon.ActOwed || (s.Phase == Phase.Morale && !s.TurnEnded && dragon.ActedTurn < s.Turn)))
            {
                return false;
            }
            run.Emit(new DragonStirred(Scenarios.DragonHunt.Prey(s), dragon.Down, dragon.Markers > 0));
            return true;
        }
        if (!dragon.Blows.IsEmpty)
        {
            var blow = dragon.Blows[0];
            var check = blow.Hit == DragonHit.Teeth ? Rules.Core.Dice.SuccessRoll.Roll(dice, Scenarios.DragonHunt.AttackDiceBonus, 0) : null;
            Rules.Core.Dice.InjuryRollResult? injury = null;
            if (check is null || check.Outcome != Rules.Core.Dice.SuccessOutcome.Failure)
            {
                var (bonus, penalty, modifier) = Scenarios.DragonHunt.InjuryOf(s, blow.Target, blow.Hit, check?.Outcome == Rules.Core.Dice.SuccessOutcome.CriticalSuccess);
                injury = Rules.Core.Dice.InjuryRoll.Roll(dice, bonus, penalty, [modifier], s.FindModel(blow.Target)!.Status == ModelStatus.Down);
            }
            var model = s.FindModel(blow.Target)!;
            var extra = injury is null ? 0 : Scenarios.DragonHunt.ExtraMarkers(s, blow.Target, blow.Hit);
            var tough = injury is not null && Reducer.ToughSaves(s, model, injury.Outcome);
            var spared = injury is not null && Reducer.MementoSaves(s, model, injury.Outcome);
            var placed = injury is null ? 0 : Rules.Core.Dice.InjuryRoll.BloodMarkersFor(spared ? Rules.Core.Dice.InjuryOutcome.NoEffect : tough ? Rules.Core.Dice.InjuryOutcome.Down : injury.Outcome, injury.TargetAlreadyDown) + extra;
            run.Emit(new DragonStruck(blow.Target, blow.Hit, check, injury) { ExtraMarkers = extra, Tough = tough, Spared = spared, Warded = Reducer.Wards(s, model, placed) });
            return true;
        }
        var attacks = !dragon.Struck && (!dragon.MoveFirst || dragon.Moved);
        if (attacks)
        {
            run.Emit(new DragonAimed(Scenarios.DragonHunt.Aim(s)));
            return true;
        }
        if (!dragon.Moved)
        {
            var (to, crushed) = Scenarios.DragonHunt.Flight(s);
            run.Emit(new DragonMoved(to, crushed));
            return true;
        }
        run.Emit(new DragonRested());
        return true;
    }

    private static bool AdvanceMorale(Run run, MatchState s, IDiceSource dice)
    {
        if (Reducer.HuntLengthOwed(s))
        {
            var die = Roll(dice);
            run.Emit(new HuntLengthRolled(die, die <= Scenarios.DragonHunt.EndsOnOrBelow ? Scenarios.DragonHunt.LengthRollTurn : Scenarios.DragonHunt.TurnLimit));
            return true;
        }
        if (s.TurnEnded)
        {
            if (Reducer.LengthRollOwed(s))
            {
                // Trench Warfare (p. 162, rules 1.1): the attacker's D6; on 1-2 the game ends now, on 3+ after Turn 6.
                var die = Roll(dice);
                run.Emit(new GameLengthRolled(s.Attacker!.Value, die,
                    die <= Scenarios.TrenchWarfare.EndsOnOrBelow ? Scenarios.TrenchWarfare.LengthRollTurn : Scenarios.TrenchWarfare.TurnLimit));
                return true;
            }
            if (Reducer.BunkersOwed(s))
            {
                // Don't Breathe (p. 189, U179): 4 VP per Bunker each player controls at the end of the game.
                var (onePoints, twoPoints) = Scenarios.DontBreathe.BunkerPointsNow(s);
                run.Emit(new BunkersScored(onePoints, twoPoints));
                return true;
            }
            if (s.Turn >= s.FinalTurn)
            {
                // With a battlefield the Victory Points decide (p. 153); equal points are a draw (provisional, U40).
                // Without one (the M2 setups) nothing scores and there is no winner.
                run.Emit(s.Setup!.Scenario is null
                    ? new MatchEnded(null, OutcomeReason.FinalTurnComplete)
                    : new MatchEnded(Reducer.WinnerByPoints(s), OutcomeReason.VictoryPoints));
            }
            else
            {
                run.Emit(new TurnStarted(s.Turn + 1));
            }
            return true;
        }

        var remaining = TurnRules.MoraleRemaining(s);
        if (remaining.Count == 0)
        {
            // Trench Warfare (p. 163): score the trench sections.
            if (Scenarios.TrenchWarfare.Rules(s.Setup) && s.ScoredTurn < s.Turn)
            {
                run.Emit(new TrenchesScored(s.Turn, Board.TrenchResults(s)));
                return true;
            }
            // End-of-turn tasks (p. 50): in a scenario with Objectives, score them (p. 153).
            // Hunt for Heroes (p. 156): 1 VP per Objective within 1" of a friendly model and 1 per Objective controlled.
            if (Scenarios.HuntForHeroes.Is(s.Setup) && s.ScoredTurn < s.Turn)
            {
                run.Emit(new HeroesScored(s.Turn, Scenarios.HuntForHeroes.TurnPoints(s, Seat.One), Scenarios.HuntForHeroes.TurnPoints(s, Seat.Two)));
                return true;
            }
            if (s.Setup!.Scenario is { ObjectiveIds.Length: > 0 } scenario && s.ScoredTurn < s.Turn)
            {
                run.Emit(new ObjectivesScored(s.Turn, scenario.ObjectiveIds.Select(id =>
                {
                    var controller = Board.Controller(s, id);
                    return new ObjectiveResult(id, controller, controller is null ? 0 : Scoring.PointsPerObjective);
                })));
                return true;
            }
            // Don't Breathe (U179): 2 VP to the attacker per Bunker blown up this Turn.
            if (Scenarios.DontBreathe.Is(s.Setup) && !s.BlownThisTurn.IsEmpty && s.DemolitionsScoredTurn < s.Turn && s.Attacker is { } blower)
            {
                run.Emit(new DemolitionsScored(s.Turn, blower, Scenarios.DontBreathe.DemolitionPoints * s.BlownThisTurn.Length));
                return true;
            }
            // Relic Hunt (p. 159): each Turn's Reliquary claims score.
            if (Scenarios.RelicHunt.Is(s.Setup) && s.RelicsScoredTurn < s.Turn)
            {
                run.Emit(new RelicsScored(s.Turn, Scenarios.RelicHunt.PointsFor(s, Seat.One), Scenarios.RelicHunt.PointsFor(s, Seat.Two)));
                return true;
            }
            // Supply Raid (p. 180): at the end of the game the caches score.
            if (Scenarios.SupplyRaid.Is(s.Setup) && s.Raid is { Scored: false } scoring && s.Turn >= s.FinalTurn)
            {
                var (attackerPoints, defenderPoints) = Scenarios.SupplyRaid.EndPoints(scoring);
                run.Emit(new CachesScored(attackerPoints, defenderPoints));
                return true;
            }
            // Hunt for Heroes (p. 156): at the end of the game the Marks and Assets are revealed and scored.
            if (Scenarios.HuntForHeroes.Is(s.Setup) && !s.MarksRevealed && s.Turn >= s.FinalTurn)
            {
                var oneMarks = Scenarios.HuntForHeroes.MarksOf(s.One);
                var twoMarks = Scenarios.HuntForHeroes.MarksOf(s.Two);
                run.Emit(new MarksScored(oneMarks, s.One.Asset, twoMarks, s.Two.Asset,
                    Scenarios.HuntForHeroes.EndPoints(s, oneMarks, s.One.Asset), Scenarios.HuntForHeroes.EndPoints(s, twoMarks, s.Two.Asset)));
                return true;
            }
            // The High Ground (p. 194): at the end of the game the Top Priority picks are revealed and scored.
            if (Scenarios.HighGround.Is(s.Setup) && !s.PrioritiesRevealed && s.Turn >= s.FinalTurn
                && s.One.Priority is { } onePick && s.Two.Priority is { } twoPick)
            {
                var (onePoints, twoPoints) = Scenarios.HighGround.PriorityPoints(s, onePick, twoPick);
                run.Emit(new PrioritiesScored(onePick, twoPick, onePoints, twoPoints));
                return true;
            }
            run.Emit(new TurnEnded(s.Turn));
            return true;
        }
        if (remaining.Count == 2 && s.MoraleFirst is null)
        {
            if (s.Setup!.Profile.MoraleOrder == MoraleOrderRule.InitiativeHolderChooses)
            {
                run.Emit(new DecisionRequested(DecisionKind.ChooseMoraleOrder, s.InitiativeHolder!.Value));
            }
            else
            {
                run.Emit(new MoraleOrderSet(s.InitiativeHolder!.Value, Chosen: false));
            }
            return true;
        }

        var seat = remaining.Count == 2 ? s.MoraleFirst!.Value : remaining[0];
        var wasShaken = s.SeatFor(seat).Shaken;
        // Provisional rule R3: a Morale Check is a plain Success Roll (pp. 21, 50); the only modifier is LEADER's +1 DICE
        // (p. 55, U106).
        var check = PerkRules.BannerFlies(s, seat) ? SuccessRoll.Automatic(Math.Max(0, TurnRules.LeaderDice(s, seat)), 0, false) : SuccessRoll.Roll(dice, TurnRules.LeaderDice(s, seat));
        run.Emit(new MoraleCheckRolled(seat, check, TurnRules.DownOrOut(s, seat), TurnRules.WarbandSize(s, seat), wasShaken));
        if (check.Outcome != SuccessOutcome.Failure)
        {
            if (wasShaken)
            {
                run.Emit(new WarbandRecovered(seat));
            }
        }
        else if (wasShaken)
        {
            run.Emit(new WarbandFled(seat, FledReason.FailedWhileShaken));
            run.Emit(new MatchEnded(seat.Opponent(), OutcomeReason.OpponentFled));
        }
        else
        {
            // Sounding the Retreat is the player's choice (Comprehensive p. 50 box).
            run.Emit(new DecisionRequested(DecisionKind.FailedMorale, seat));
        }
        return true;
    }

    // Each round: seat One rolls, then seat Two. A tie is rolled again (p. 31).
    private static RollOffResolved RollOff(IDiceSource dice, RollOffPurpose purpose)
    {
        var rounds = new List<RollOffRound>();
        for (var i = 0; i < MaxRollOffRounds; i++)
        {
            var round = new RollOffRound(Roll(dice), Roll(dice));
            rounds.Add(round);
            if (!round.IsTie)
            {
                return new RollOffResolved(purpose, rounds, round.SeatOne > round.SeatTwo ? Seat.One : Seat.Two);
            }
        }
        throw new InvalidOperationException("The dice source kept rolling ties.");
    }

    private static int Roll(IDiceSource dice)
    {
        var value = dice.RollD6();
        return value is < 1 or > 6 ? throw new InvalidOperationException($"Dice source returned {value}; a D6 must be 1 to 6.") : value;
    }

    private sealed class Run(MatchState state)
    {
        public MatchState State { get; private set; } = state;
        public List<GameEvent> Events { get; } = [];

        public void Emit(GameEvent e)
        {
            State = Reducer.Apply(State, e);
            Events.Add(e);
            // A Glorious Deed the event completed is announced at once, before anything else (U96); then (roster stage
            // R5g, U112) the BLOOD MARKERS the event owes nearby enemies, in order.
            while (!State.Deeds.Owed.IsEmpty || !State.MarkersOwed.IsDefaultOrEmpty)
            {
                GameEvent next;
                if (!State.Deeds.Owed.IsEmpty)
                {
                    var deed = State.Deeds.Owed[0];
                    next = new GloriousDeedCompleted(deed.Seat, deed.Deed, deed.Model);
                }
                else
                {
                    var owed = State.MarkersOwed[0];
                    next = new BloodMarkersPlaced(owed.Source, owed.Targets,
                        owed.Targets.Where(t => Reducer.Wards(State, State.FindModel(t)!, 1)).ToImmutableArray());
                }
                State = Reducer.Apply(State, next);
                Events.Add(next);
            }
        }
    }
}
