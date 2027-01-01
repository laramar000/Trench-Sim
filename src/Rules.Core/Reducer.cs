using System.Collections.Immutable;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Rules.Core;

// Thrown when an event cannot legally follow the state it is applied to. A log that triggers this
// was corrupted or forged; it is not a player mistake (those are Rejections from TurnSequence.Decide).
public sealed class InvalidEventException(string message) : InvalidOperationException(message);

// Applies one event to one state. Pure: the same state and event always give the same new state.
// It holds no rules of its own beyond refusing an event that cannot follow the state.
public static class Reducer
{
    public static MatchState Replay(IEnumerable<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var state = MatchState.None;
        foreach (var e in events)
        {
            state = Apply(state, e);
        }
        return state;
    }

    public static MatchState Apply(MatchState state, GameEvent e)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(e);

        if (e is MatchCreated created)
        {
            Require(state.Phase == Phase.None, "A match was already created.");
            var models = created.Setup.Models
                .Select(m => new ModelState(m.Id, m.Seat))
                .ToImmutableArray();
            return state with { Setup = created.Setup, Phase = Phase.PreGame, Models = models };
        }

        Require(state.Phase != Phase.None, "No match has been created.");
        Require(state.Phase != Phase.Ended, "The match has ended.");
        RequireFollowUp(state, e);
        // Hateful (U125): its Charge ACTION at that enemy comes before anything else in the activation.
        if (state.MustCharge is { } mustCharge)
        {
            Require(e is ChargeCompelled || (e is ChargeDeclared declared && declared.Model == state.ActiveModel && declared.Target == mustCharge),
                "A Hateful model must take its Charge ACTION at the closest enemy it can charge before anything else.");
        }
        state = ForgoAttacks(state, e);
        // Rules 1.1 Charm of Acedia (U184): an automatic Success only straight after the charm is used.
        Require(CheckOf(e) is not { Automatic: true } || state.CharmUsed || PerkRules.Burning(state, state.InProgress) || PerkRules.Floats(state, state.InProgress) || e is MoraleCheckRolled steady && PerkRules.BannerFlies(state, steady.Seat), "A roll is an automatic Success only by Charm of Acedia, straight after it is used, with a FLAMETHROWER, or on a levitating model's climb.");
        Require(!PerkRules.Floats(state, state.InProgress) || CheckOf(e) is null or { Automatic: true }, "A levitating model climbs and jumps with no roll.");
        Require(!PerkRules.Burning(state, state.InProgress) || CheckOf(e) is null or { Automatic: true }, "A FLAMETHROWER's attack is a Success with no roll.");
        Require(!state.CharmUsed || CheckOf(e) is { Automatic: true }, "A Charm of Acedia that is used makes the next Success Roll automatic.");
        Require(CheckOf(e) is not { Lowered: not 0 } eager || e is MeleeSuccessRolled && state.InProgress is { } blow && eager.Lowered == GearRules.Lowers(state, blow), "A Critical Success needs less than 12 only with a Vivisector, by the target's BLOOD MARKERS.");
        state = state.CharmUsed ? state with { CharmUsed = false } : state;
        if (CheckOf(e) is { } counted)
        {
            Require(state.EyeRoll is not { } eye ? !counted.Rerolled : eye.Again ? counted.Rerolled && counted.NetDice == eye.Check.NetDice : !counted.Rerolled && counted.Dice.Rolled.SequenceEqual(eye.Check.Dice.Rolled),
                "With Eye of God a failed roll is kept as it was, or made again once.");
            state = state.EyeRoll is null ? state : state with { EyeRoll = null };
        }

        var next = e switch
        {
            RollOffResolved x => OnRollOffResolved(state, x),
            DecisionRequested x => OnDecisionRequested(state, x),
            DeploymentZoneChosen x => OnZoneChosen(state, x),
            DeploymentOrderSet x => OnDeploymentOrderSet(state, x),
            ModelDeployed x => OnModelDeployed(state, x),
            PhaseEntered x => OnPhaseEntered(state, x),
            TurnStarted x => OnTurnStarted(state, x),
            InitiativeDetermined x => OnInitiativeDetermined(state, x),
            FirstActivationChosen x => OnFirstActivationChosen(state, x),
            ActivationStarted x => OnActivationStarted(state, x),
            ActivationEnded x => OnActivationEnded(state, x),
            MoraleOrderSet x => OnMoraleOrderSet(state, x),
            MoraleCheckRolled x => OnMoraleCheckRolled(state, x),
            WarbandShaken x => OnWarbandShaken(state, x),
            WarbandRecovered x => OnWarbandRecovered(state, x),
            WarbandFled x => OnWarbandFled(state, x),
            TurnEnded x => OnTurnEnded(state, x),
            MatchEnded x => OnMatchEnded(state, x),
            ModelStoodUp x => OnModelStoodUp(state, x),
            DashDeclared x => OnDashDeclared(state, x),
            DashRolled x => OnDashRolled(state, x),
            SideClimbDeclared x => OnSideClimbDeclared(state, x),
            SideClimbRolled x => OnSideClimbRolled(state, x),
            JumpMissed x => OnJumpMissed(state, x),
            ModelMoved x => OnModelMoved(state, x),
            MarkersSpent x => OnMarkersSpent(state, x),
            RangedAttackDeclared x => OnRangedAttackDeclared(state, x),
            RangedSuccessRolled x => OnRangedSuccessRolled(state, x),
            PointAttackDeclared x => OnPointAttackDeclared(state, x),
            PointSuccessRolled x => OnPointSuccessRolled(state, x),
            PointBlastHit x => OnPointBlastHit(state, x),
            InjuryRolled x => Claws(state, OnInjuryRolled(state, x) with { Foreseen = null }, x),
            ObjectivesScored x => OnObjectivesScored(state, x),
            ChargeDeclared x => OnChargeDeclared(state, x),
            ChargeCompelled x => OnChargeCompelled(state, x),
            ChargeRolled x => OnChargeRolled(state, x),
            ChargeMoved x => OnChargeMoved(state, x),
            ChargeCarriedOn x => OnChargeCarriedOn(state, x),
            ChargeStopped x => OnChargeStopped(state, x),
            RetreatDeclared x => OnRetreatDeclared(state, x),
            FreeFightsDeclined x => OnFreeFightsDeclined(state, x),
            RetreatResolved x => OnRetreatResolved(state, x),
            MeleeAttackDeclared x => OnMeleeAttackDeclared(state, x),
            MeleeSuccessRolled x => OnMeleeSuccessRolled(state, x),
            ShootingTargetRolled x => OnShootingTargetRolled(state, x),
            BlastHit x => OnBlastHit(state, x),
            AttackScattered x => OnAttackScattered(state, x),
            ScatterMissed x => OnScatterMissed(state, x),
            FriendlyTargetChosen x => OnFriendlyTargetChosen(state, x),
            AttackerChosen x => OnAttackerChosen(state, x),
            TrenchesScored x => OnTrenchesScored(state, x),
            GameLengthRolled x => OnGameLengthRolled(state, x),
            MinesLaid x => OnMinesLaid(state, x),
            PriorityChosen x => OnPriorityChosen(state, x),
            PrioritiesScored x => OnPrioritiesScored(state, x),
            RaidRolesSet x => OnRaidRolesSet(state, x),
            CachePlaced x => OnCachePlaced(state, x),
            RaidCapRolled x => OnRaidCapRolled(state, x),
            ReinforcementsRolled x => OnReinforcementsRolled(state, x),
            ReinforcementPlaced x => OnReinforcementPlaced(state, x),
            ReinforcementsDone x => OnReinforcementsDone(state, x),
            CacheAttacked x => OnCacheAttacked(state, x),
            CloudShot x => OnCloudShot(state, x),
            CachesScored x => OnCachesScored(state, x),
            RelicsScored x => OnRelicsScored(state, x),
            SamplesHandled x => OnSamplesHandled(state, x),
            PitReacted x => OnPitReacted(state, x),
            PitInjured x => OnPitInjured(state, x),
            CratesFound x => OnCratesFound(state, x),
            CrateHandled x => OnCrateHandled(state, x),
            DragonArrived x => OnDragonArrived(state, x),
            DragonRouseRolled x => OnDragonRouse(state, x),
            DragonStirred x => OnDragonStirred(state, x),
            DragonMoved x => OnDragonMoved(state, x),
            DragonAimed x => OnDragonAimed(state, x),
            DragonStruck x => OnDragonStruck(state, x),
            DragonRested => OnDragonRested(state),
            DragonAttacked x => OnDragonAttacked(state, x),
            HuntLengthRolled x => OnHuntLength(state, x),
            MarkChosen x => OnMarkChosen(state, x),
            AssetChosen x => OnAssetChosen(state, x),
            UnforeseenRolled x => OnUnforeseenRolled(state, x),
            HeroesScored x => OnHeroesScored(state, x),
            MarksScored x => OnMarksScored(state, x),
            MineRevealed x => OnMineRevealed(state, x),
            MineExploded x => OnMineExploded(state, x),
            GasCloudRose x => OnGasCloudRose(state, x),
            GasBreathed x => OnGasBreathed(state, x),
            BunkersScored x => OnBunkersScored(state, x),
            GasExploded x => OnGasExploded(state, x),
            ExplosionInjury x => OnExplosionInjury(state, x),
            DemoPlaced x => OnDemoPlaced(state, x),
            DemoDetonated x => OnDemoDetonated(state, x),
            DemolitionsScored x => OnDemolitionsScored(state, x),
            ModelFell x => OnModelFell(state, x),
            MoveResumed x => OnMoveResumed(state, x),
            GloriousDeedCompleted x => OnDeedCompleted(state, x),
            BloodMarkersPlaced x => OnBloodMarkersPlaced(state, x),
            TreatDeclared x => OnTreatDeclared(state, x),
            TreatRolled x => OnTreatRolled(state, x),
            SelfActionDeclared x => OnSelfActionDeclared(state, x),
            SelfActionRolled x => OnSelfActionRolled(state, x),
            MartyrdomTriggered x => OnMartyrdomTriggered(state, x),
            TalismanUsed x => OnTalismanUsed(state, x),
            HitTakenByGuard x => OnHitTakenByGuard(state, x),
            GuardDeclined x => OnGuardDeclined(state, x),
            TimeSlipped x => OnTimeSlipped(state, x),
            PuppetRolled x => OnPuppetRolled(state, x),
            PuppetMoved x => OnPuppetMoved(state, x),
            RallyMoved x => OnRallyMoved(state, x),
            TimeSplit x => OnTimeSplit(state, x),
            SplitDeclared x => OnSplitDeclared(state, x),
            SplitDeclined x => OnSplitDeclined(state, x),
            SplitLapsed x => OnSplitLapsed(state, x),
            TimeSlipDeclined x => OnTimeSlipDeclined(state, x),
            ClawMoved x => OnClawMoved(state, x),
            ClawsHeld x => OnClawsHeld(state, x),
            InjuryForeseen x => OnInjuryForeseen(state, x),
            RollForeseen x => OnRollForeseen(state, x),
            VanishDeclared x => OnVanishDeclared(state, x),
            ModelVanished x => OnModelVanished(state, x),
            BlessingsSpent x => OnBlessingsSpent(state, x),
            LawPerverted x => OnLawPerverted(state, x),
            FiendChosen x => OnFiendChosen(state, x),
            FiendOrdered x => OnFiendOrdered(state, x),
            CommandEnded x => OnCommandEnded(state, x),
            GutSpent x => OnGutSpent(state, x),
            GutHeld x => OnGutHeld(state, x),
            DiveDeclared x => OnDiveDeclared(state, x),
            DiveDeclined x => OnDiveDeclined(state, x),
            DiveRolled x => OnDiveRolled(state, x),
            HatredRolled x => OnHatredRolled(state, x),
            GearTested x => OnGearTested(state, x),
            GearUsed x => OnGearUsed(state, x),
            CharmUsed x => OnCharmUsed(state, x),
            PleasuresGiven x => OnPleasuresGiven(state, x),
            LureMoved x => OnLureMoved(state, x),
            ShrinePlaced x => OnShrinePlaced(state, x),
            ShrineAttacked x => OnShrineAttacked(state, x),
            RiteUsed x => OnRiteUsed(state, x),
            ShrineToppled x => OnShrineToppled(state, x),
            CannonPushed x => OnCannonPushed(state, x),
            TerrainBegun x => OnTerrainBegun(state, x),
            TerrainPlaced x => OnTerrainPlaced(state, x),
            TerrainFinished x => OnTerrainFinished(state, x),
            CratersBegun x => OnCratersBegun(state, x),
            CraterPlaced x => OnCraterPlaced(state, x),
            SpellCast x => OnSpellCast(state, x),
            SpellDeclined x => OnSpellDeclined(state, x),
            BloodRained x => OnBloodRained(state, x),
            HexTaken x => OnHexTaken(state, x),
            SamaelBurned x => OnSamaelBurned(state, x),
            LedgeRolled x => OnLedgeRolled(state, x),
            _ => throw new InvalidEventException($"Unknown event type {e.GetType().Name}."),
        };
        // U235: which way an oval base lies where this event put it.
        next = Board.Turned(state, next);
        // Rules 1.1 (U200): the dice of abilities and battlekit on a roll this event set up; what they do afterwards.
        next = PerkRules.Enter(state, next);
        next = PerkRules.Aftermath(state, e, next);
        next = PerkRules.Volley(state, e, next);
        // Roster stage R5f (U110): a dug-in model that has moved away from where it started is dug in no more.
        next = Undig(next, e);
        next = Unhide(state, e, next);
        // Roster stage R5g (U112): BLOOD MARKERS this event owes the enemies near a Crown or Damned Pact bearer.
        next = Burns(state, e, next);
        // Rules 1.1 Absorb (U141).
        next = Absorbs(state, next);
        // Rules 1.1 (U164): a move that ended within 3" of an enemy Bursting Gut.
        next = GutsDue(e, next);
        // U175: a model this event took Down within 1" of a ledge.
        next = LedgesDue(state, e, next);
        // Abyssal Claws after a free strike (U246): nobody is asked once the model with them is no longer standing.
        next = next.ClawsOwed is { Model: var clawer } && clawer != next.ActiveModel && next.FindModel(clawer) is not { Status: ModelStatus.Standing } ? next with { ClawsOwed = null } : next;
        next = CharmLapses(next, e);
        next = PitPushes(state, e, next);
        // From Below (U192): Volatile Reaction, the pits' Injury Rolls and dropped samples.
        next = PitHazards(state, e, next);
        // Armoured Train (U193): dropped crates and King of the Hill's count.
        next = TrainAfter(state, e, next);
        next = DragonScore(state, e, next);
        // Dragon Hunt (U194): the D6 after each activation, from Turn 2.
        if (e is ActivationEnded && next.Dragon is { Slain: false, Acting: false, ActOwed: false } resting)
        {
            next = next with { Dragon = resting with { RouseOwed = true } };
        }
        // Rules 1.1 Call of the Flesh (U187): its first ACTION taken (or its activation over), the lured model is free.
        next = next.Lured is { } lured && (next.ActiveModel != lured || next.Actions != ActionsTaken.None) ? next with { Lured = null } : next;
        // Great War (U171): an enemy model this event took Out of Action scores its cost.
        next = WarScore(state, next);
        // Supply Raid (U176): 1 VP for each enemy model this event took Out of Action.
        next = RaidScore(state, next);
        // The High Ground (U174): an enemy taken Out of Action by a Diving Charge's Melee Attack scores 1.
        next = DiveScore(state, e, next);
        // Glorious Deeds (U96): what the deeds need to know, and any deed this event completed.
        next = e is GloriousDeedCompleted ? next : Deeds.Track(state, e, next);
        next = PerkRules.Freed(state, e, next);
        // Rules 1.1 (U208): what battlekit asks for because of this event.
        var settled = GearRules.After(state, e, next);
        return ReferenceEquals(settled, next) ? next : PerkRules.Enter(next, settled);
    }

    // Rules 1.1 Charm of Acedia (U184): the Success Roll an event carries, if any.
    internal static SuccessRollResult? CheckOf(GameEvent e) => e switch
    {
        DashRolled x => x.Check,
        SideClimbRolled x => x.Check,
        RangedSuccessRolled x => x.Check,
        MeleeSuccessRolled x => x.Check,
        PointSuccessRolled x => x.Check,
        TreatRolled x => x.Check,
        SelfActionRolled x => x.Check,
        DiveRolled x => x.Check,
        HatredRolled x => x.Check,
        GearTested x => x.Check,
        _ => null,
    };

    // The charm lapses when its activation ends or an ACTION after it is over without having used it.
    private static MatchState CharmLapses(MatchState state, GameEvent e) =>
        state.Charm is { } charm && !state.CharmUsed && (state.ActiveModel != charm.Model || state.InProgress is null && state.Actions != charm.At && e is not HexTaken)
            ? state with { Charm = null }
            : state;

    // Rules 1.1 Forbidden Pleasures (U185): the next model with the ability whose pick is still to be made (in the
    // match's order), before deployment.
    internal static ModelState? PleasureGiver(MatchState state) =>
        state.Phase == Phase.Deployment && state.DeploymentFirst is null
            ? state.Models.FirstOrDefault(m => state.Setup?.ProfileOf(m.Id)?.ForbiddenPleasures == true && !state.PleasuresGiven.Contains(m.Id))
            : null;

    // The friends it may pick: models of its warband without DEMONIC.
    internal static ImmutableArray<ModelId> PleasureTargets(MatchState state, ModelState giver) =>
        [.. state.Models.Where(m => m.Seat == giver.Seat && m.Status != ModelStatus.OutOfAction && !state.Setup!.ProfileOf(m.Id)!.Traits.HasFlag(ModelTraits.Demonic)).Select(m => m.Id)];

    private static MatchState OnPleasuresGiven(MatchState state, PleasuresGiven e)
    {
        var giver = PleasureGiver(state);
        Require(state.Pending is { Kind: DecisionKind.ForbiddenPleasures } pending && giver is not null && giver.Id == e.Giver && giver.Seat == pending.Seat,
            "Forbidden Pleasures is used before deployment, once for each model with it, when its player is asked.");
        Require(e.Target is null || PleasureTargets(state, giver!).Contains(e.Target.Value), "Forbidden Pleasures picks a model of its own warband without DEMONIC.");
        var next = state with { Pending = null, PleasuresGiven = state.PleasuresGiven.Add(e.Giver) };
        if (e.Target is { } picked)
        {
            var target = next.FindModel(picked)!;
            var warded = Wards(next, target, 3);
            next = TurnRules.WithModel(next, target with { WardSpent = target.WardSpent || warded, BloodMarkers = Math.Min(BloodMarkers.Max, target.BloodMarkers + 3 - (warded ? 1 : 0)) });
        }
        return next;
    }

    // Rules 1.1 Field Shrine (U189): the deployed model whose player is still to say where its shrine goes.
    internal static ModelState? ShrineOwed(MatchState state) =>
        state.Phase == Phase.Deployment
            ? state.Models.FirstOrDefault(m => m.Deployed && m.Position is not null && state.Setup?.ProfileOf(m.Id)?.FieldShrine == true && !state.ShrinesAsked.Contains(m.Id))
            : null;

    private static MatchState OnShrinePlaced(MatchState state, ShrinePlaced e)
    {
        var owner = ShrineOwed(state);
        Require(state.Pending is { Kind: DecisionKind.PlaceShrine } && owner is not null && owner.Id == e.Owner && e.Shrine == Board.ShrineId(e.Owner),
            "A Field Shrine is set up when its player is asked, after its model is deployed.");
        Require(e.At is not { } at || Board.ShrineRefusal(state, owner!, at) is null, "A Field Shrine is set up wholly within its model's deployment zone, clear of terrain and bases.");
        var next = state with { Pending = null, ShrinesAsked = state.ShrinesAsked.Add(e.Owner) };
        return e.At is { } placed ? next with { Shrines = next.Shrines.Add(new FieldShrine(e.Shrine, owner!.Seat, e.Owner, placed)) } : next;
    }

    // Rules 1.1 (U204): battlekit or an ability used with no roll.
    private static MatchState OnRiteUsed(MatchState state, RiteUsed e)
    {
        // Explosive Charges the other player planted (U218): a view learns where as they go off.
        if (e is { Rite: Rites.Detonate, Terrain: { } piece } && GearRules.ChargesOf(state, e.Model) is { Terrain: null })
        {
            state = state with { Planted = [.. state.Planted.Select(p => p.Owner == e.Model ? p with { Terrain = piece } : p)] };
        }
        var model = Active(state, e.Model, "That ACTION");
        Require(state.InProgress is null && state.Retreat is null && RiteRules.Has(state, e.Model, e.Rite) && RiteRules.UseRefusal(state, model, e.Rite, e.Target) is null && GearRules.Fits(state, e), "That cannot be used now.");
        return RiteRules.Use(state, e);
    }

    // BLOOD MARKERS a rule places on a model outside an Injury Roll: a Sacrificial Lamb keeps off the first.
    internal static MatchState BleedFrom(MatchState state, ModelState model, int count)
    {
        var warded = Wards(state, model, count);
        return TurnRules.WithModel(state, model with { WardSpent = model.WardSpent || warded, BloodMarkers = Math.Min(BloodMarkers.Max, model.BloodMarkers + count - (warded ? 1 : 0)) });
    }

    private static MatchState OnShrineAttacked(MatchState state, ShrineAttacked e)
    {
        Require(state.Phase == Phase.Activation && state.Pending is null && state.ActiveModel == e.Model && state.InProgress is null,
            "Only the active model attacks a Field Shrine.");
        var attacker = state.FindModel(e.Model)!;
        Require(Board.ShrineAttackRefusal(state, attacker, e.Shrine, e.Kind, e.Weapon) is null, "That attack at the Field Shrine is not allowed.");
        Require(!e.Check.Risky && e.Check.NetDice == Board.ShrineAttackDice(state, attacker, e.Shrine, e.Kind, e.Weapon), "The roll must use the attack's DICE.");
        var next = state with
        {
            Actions = state.Actions | (e.Kind == AttackKind.Ranged ? ActionsTaken.Shoot : ActionsTaken.Fight),
            ShotWeapon = e.Kind == AttackKind.Ranged ? e.Weapon : state.ShotWeapon,
            ReloadEnds = e.Kind == AttackKind.Ranged && ActionLimits.Reloads(Elemental(state, e.Model, AttackKind.Ranged, e.Weapon), AttackKind.Ranged),
        };
        return e.Destroyed ? next with { Shrines = next.Shrines.RemoveAll(s => s.Id == e.Shrine) } : next;
    }

    // ---- Hunt for Heroes Deep Craters (U191) ----

    private static MatchState OnTerrainBegun(MatchState state, TerrainBegun e)
    {
        Require(state.Phase == Phase.PreGame && state.TerrainRound is null && state.RollOff == new RollOffResult(RollOffPurpose.Terrain, e.First) && state.Pending is null,
            "The winner of the terrain roll-off places the first piece.");
        return state with { RollOff = null, TerrainRound = (e.First, false) };
    }

    private static MatchState OnTerrainPlaced(MatchState state, TerrainPlaced e)
    {
        Require(state.Pending == new PendingDecision(DecisionKind.PlaceTerrain, e.Seat), "The terrain is placed a piece at a time, by the player whose turn it is.");
        Require(PlayerTerrain.Refusal(state.Setup!, e.Piece, e.At, e.Turned) is null, "A piece of terrain goes only where it may stand.");
        var scenario = PlayerTerrain.Placed(state.Setup!.Scenario!, e.Piece, e.At, e.Turned);
        var alone = state.TerrainRound!.Value.Stopped;
        return state with
        {
            Pending = null,
            Setup = state.Setup with { Scenario = scenario },
            TerrainRound = scenario.Kit.IsEmpty ? null : (alone ? e.Seat : e.Seat.Opponent(), alone),
        };
    }

    // The last player to stop leaves the other pieces off the table.
    private static MatchState OnTerrainFinished(MatchState state, TerrainFinished e)
    {
        Require(state.Pending == new PendingDecision(DecisionKind.PlaceTerrain, e.Seat), "Only the player whose turn it is stops placing terrain.");
        return state.TerrainRound!.Value.Stopped
            ? state with { Pending = null, TerrainRound = null, Setup = state.Setup! with { Scenario = state.Setup.Scenario! with { Kit = [] } } }
            : state with { Pending = null, TerrainRound = (e.Seat.Opponent(), true) };
    }

    private static MatchState OnCratersBegun(MatchState state, CratersBegun e)
    {
        Require(HuntForHeroes.Is(state.Setup) && state.CratersOwed && state.RollOff == new RollOffResult(RollOffPurpose.Craters, e.First) && state.Pending is null,
            "The winner of the Deep Craters roll-off places the first Crater Marker.");
        return state with { RollOff = null, CratersOwed = false, CraterRound = (HuntForHeroes.Craters, e.First) };
    }

    private static MatchState OnCraterPlaced(MatchState state, CraterPlaced e)
    {
        Require(state.CraterRound is { } round && round.Next == e.Seat && e.Crater == HuntForHeroes.CraterId(state.Craters.Length),
            "The Crater Markers are placed one at a time, alternately, from the roll-off's winner.");
        Require(e.Depth is >= 4 and <= 6, "A pit is D3+3\" deep.");
        var (left, next) = state.CraterRound!.Value;
        Require(e.At is { } at ? state.Pending == new PendingDecision(DecisionKind.PlaceCrater, e.Seat) && HuntForHeroes.CraterRefusal(state, at) is null
            : state.Pending is null && !HuntForHeroes.CraterPoints(state).Any(), "A Crater Marker goes where its player chooses, at a legal place; it is skipped only when there is none.");
        var craters = e.At is { } placed ? state.Craters.Add(new Pit(e.Crater, placed, Length.FromInches(e.Depth))) : state.Craters;
        return state with { Pending = null, Craters = craters, CraterRound = left > 1 ? (left - 1, next.Opponent()) : null };
    }

    // U191: the Fall of a model pushed into a pit by a rule (a Grand Cannon, Light of Samael, a gas explosion, Puppet
    // Master, Loudspeakers, Call of the Flesh): who caused it, for Dangerous Fall.
    private static MatchState PitPushes(MatchState before, GameEvent e, MatchState after)
    {
        if (after.Craters.IsDefaultOrEmpty || after.PitFall is not null || Board.ScenarioOf(after) is not { } scenario)
        {
            return after;
        }
        var (moved, cause) = e switch
        {
            CannonPushed c => (c.Model, before.ActiveModel),
            SamaelBurned s => (s.Target, (ModelId?)s.Caster),
            ExplosionInjury x => (x.Model, before.Explosions.IsDefaultOrEmpty ? null : before.Explosions[0].Causer),
            PuppetMoved p => (p.Model, before.Puppet?.Priest),
            RallyMoved r => (r.Model, (ModelId?)null),
            LureMoved l => (l.Model, (ModelId?)null),
            _ => (default(ModelId), (ModelId?)null),
        };
        if (moved == default || before.FindModel(moved)?.Position is not { } from || after.FindModel(moved) is not { Position: { } to, Status: not ModelStatus.OutOfAction })
        {
            return after;
        }
        var field = scenario.Battlefield;
        return !PerkRules.Has(after, moved, Perks.Levitates) && Pits.At(field, to) is { } pit && !pit.Holds(from) ? after with { PitFall = new PitFall(moved, pit.Id, pit.Depth, cause) } : after;
    }

    internal static bool HuntLengthOwed(MatchState state) =>
        DragonHunt.Is(state.Setup) && state.Phase == Phase.Morale && state.TurnEnded && state.Turn == DragonHunt.LengthRollTurn
        && state.LastTurn is null && !state.One.Fled && !state.Two.Fled;

    private static MatchState OnHuntLength(MatchState state, HuntLengthRolled e)
    {
        Require(HuntLengthOwed(state) && e.Die is >= 1 and <= 6
            && e.LastTurn == (e.Die <= DragonHunt.EndsOnOrBelow ? DragonHunt.LengthRollTurn : DragonHunt.TurnLimit), "The game-length D6 is rolled once, at the end of Turn 4.");
        return state with { LastTurn = e.LastTurn };
    }

    private static DragonState TheDragon(MatchState state)
    {
        Require(DragonHunt.Is(state.Setup) && state.Dragon is { Slain: false }, "There is no Dragon on the battlefield.");
        return state.Dragon!;
    }

    private static MatchState OnDragonArrived(MatchState state, DragonArrived e)
    {
        Require(DragonHunt.Is(state.Setup) && state.Dragon is null && state.Turn >= 2 && e.Die is >= 1 and <= 6 && e.At == DragonHunt.Entry(state, e.Die),
            "The Dragon arrives once, from Turn 2, at the north or south edge.");
        return state with { Dragon = new DragonState { At = e.At } };
    }

    private static MatchState OnDragonRouse(MatchState state, DragonRouseRolled e)
    {
        var dragon = TheDragon(state);
        Require(dragon.RouseOwed && e.Die is >= 1 and <= 6, "The Dragon's D6 follows an activation.");
        return state with { Dragon = dragon with { RouseOwed = false, ActOwed = e.Die == 6 } };
    }

    private static MatchState OnDragonStirred(MatchState state, DragonStirred e)
    {
        var dragon = TheDragon(state);
        Require(!dragon.Acting && state.ActiveModel is null && e.Prey == DragonHunt.Prey(state) && e.StoodUp == dragon.Down && e.Regenerated == dragon.Markers > 0,
            "The Dragon takes its prey as it starts to act.");
        var close = e.Prey is { } prey && DragonHunt.Within(state, state.FindModel(prey)!, DragonHunt.Reach);
        return state with
        {
            Dragon = dragon with
            {
                Acting = true, ActOwed = false, RouseOwed = false, Down = false, Markers = Math.Max(0, dragon.Markers - 1),
                Prey = e.Prey, MoveFirst = !close, Moved = false, Struck = false, ActedTurn = state.Turn,
            },
        };
    }

    private static MatchState OnDragonMoved(MatchState state, DragonMoved e)
    {
        var dragon = TheDragon(state);
        Require(dragon.Acting && !dragon.Moved && dragon.Blows.IsEmpty, "The Dragon moves once in an activation.");
        var (to, crushed) = DragonHunt.Flight(state);
        Require(e.To == to && e.Crushed.SequenceEqual(crushed), "The Dragon flies straight at its prey.");
        // U196: the models on its back go with it, and each then rolls to hold on.
        var riders = DragonHunt.Riders(state);
        var (dx, dy) = (e.To.X - dragon.At.X, e.To.Y - dragon.At.Y);
        if (e.To != dragon.At)
        {
            foreach (var rider in riders)
            {
                state = TurnRules.WithModel(state, rider with { Position = new Point2(rider.Position!.Value.X + dx, rider.Position.Value.Y + dy) });
            }
            state = state with { LedgesOwed = [.. state.LedgesOwed.IsDefault ? [] : state.LedgesOwed, .. riders.Select(r => new LedgeOwed(r.Id, null) { Thrown = true })] };
        }
        // After attacking first it looks for new prey to move to.
        return state with { Dragon = dragon with { At = e.To, Moved = true, Blows = e.Crushed.Select(m => new DragonBlow(m, DragonHit.Crushed)).ToImmutableArray() } };
    }

    private static MatchState OnDragonAimed(MatchState state, DragonAimed e)
    {
        var dragon = TheDragon(state);
        Require(dragon.Acting && !dragon.Struck && dragon.Blows.IsEmpty && e.Blows.SequenceEqual(DragonHunt.Aim(state)), "The Dragon attacks once, at what it can reach.");
        var next = dragon with { Struck = true, Blows = e.Blows };
        return state with { Dragon = next };
    }

    private static MatchState OnDragonStruck(MatchState state, DragonStruck e)
    {
        var dragon = TheDragon(state);
        Require(dragon.Acting && !dragon.Blows.IsEmpty && dragon.Blows[0] == new DragonBlow(e.Model, e.Hit), "Only the next blow lands.");
        var next = state with { Dragon = dragon with { Blows = dragon.Blows.RemoveAt(0) } };
        var model = state.FindModel(e.Model)!;
        if (e.Injury is null || model.Status == ModelStatus.OutOfAction)
        {
            return next;
        }
        var (_, _, modifier) = DragonHunt.InjuryOf(state, e.Model, e.Hit, e.Check?.Outcome == SuccessOutcome.CriticalSuccess);
        Require(e.Injury.Modifier == modifier && e.ExtraMarkers == DragonHunt.ExtraMarkers(state, e.Model, e.Hit) && e.Tough == ToughSaves(state, model, e.Injury.Outcome)
            && e.Spared == MementoSaves(state, model, e.Injury.Outcome), "The Injury Roll must follow the blow.");
        var markers = Math.Clamp(model.BloodMarkers + e.PlacedMarkers, 0, BloodMarkers.Max);
        var hurt = Hurt(model, e.Result!.Value, markers, e.Tough || e.Spared) with { WardSpent = model.WardSpent || e.Warded };
        return TurnRules.WithModel(next, hurt);
    }

    private static MatchState OnDragonRested(MatchState state)
    {
        var dragon = TheDragon(state);
        Require(dragon.Acting && dragon.Moved && dragon.Struck && dragon.Blows.IsEmpty, "The Dragon rests once it has moved and attacked.");
        return state with { Dragon = dragon with { Acting = false, Prey = null } };
    }

    private static MatchState OnDragonAttacked(MatchState state, DragonAttacked e)
    {
        Require(state.Phase == Phase.Activation && state.Pending is null && state.ActiveModel == e.Model && state.InProgress is null, "Only the active model attacks the Dragon.");
        var attacker = state.FindModel(e.Model)!;
        Require(DragonHunt.AttackRefusal(state, attacker, e.Kind, e.Weapon) is null && e.Check.NetDice == DragonHunt.AttackDiceFor(state, attacker, e.Kind, e.Weapon)
            && e.Check.Risky == DragonHunt.RiskyAttack(state, e.Model, state.Setup!.ProfileOf(e.Model)!.Using(e.Kind, e.Weapon), e.Kind),
            "That attack on the Dragon is not allowed.");
        var dragon = state.Dragon!;
        var next = state with
        {
            Actions = state.Actions | (e.Kind == AttackKind.Ranged ? ActionsTaken.Shoot : ActionsTaken.Fight),
            ShotWeapon = e.Kind == AttackKind.Ranged ? e.Weapon : state.ShotWeapon,
            MustEndActivation = e.Check.RiskyFailure && RiskyEnds(state, e.Model),
            ReloadEnds = !(e.Check.RiskyFailure && RiskyStops(state, e.Model)) && e.Kind == AttackKind.Ranged && ActionLimits.Reloads(Elemental(state, e.Model, AttackKind.Ranged, e.Weapon), AttackKind.Ranged),
        };
        dragon = dragon with { Attackers = dragon.Attackers.RemoveAll(a => a.Model == e.Model).Add(new DragonAttacker(e.Model, state.Turn)) };
        var points = 0;
        if (e.Injury is { } injury)
        {
            if (injury.Outcome == InjuryOutcome.OutOfAction)
            {
                if (dragon.Undying < DragonHunt.UndyingMarks)
                {
                    points = DragonHunt.UndyingPoints;
                    dragon = dragon with { Undying = dragon.Undying + 1, Markers = 0, Defiant = dragon.Undying + 1 == DragonHunt.UndyingMarks };
                }
                else if (dragon.Defiant)
                {
                    dragon = dragon with { Down = true };
                }
                else
                {
                    points = DragonHunt.SlainPoints;
                    dragon = dragon with { Slain = true };
                }
            }
            else
            {
                var markers = Math.Min(BloodMarkers.Max, dragon.Markers + InjuryRoll.BloodMarkersFor(injury.Outcome, dragon.Down) + e.ExtraMarkers);
                dragon = dragon with { Markers = markers, Down = dragon.Down || injury.Outcome == InjuryOutcome.Down, Defiant = dragon.Defiant && markers < BloodMarkers.Max };
            }
        }
        next = next with { Dragon = dragon };
        return TurnRules.WithSeat(next, attacker.Seat, next.SeatFor(attacker.Seat) with { VictoryPoints = next.SeatFor(attacker.Seat).VictoryPoints + points });
    }

    // Dragon Hunt: 1 VP per enemy model taken Out of Action, at most 4 a Turn.
    private static MatchState DragonScore(MatchState before, GameEvent e, MatchState after)
    {
        if (!DragonHunt.Is(after.Setup) || after.Dragon is not { } dragon || e is not InjuryRolled hit
            || before.FindModel(hit.Target) is not { Status: not ModelStatus.OutOfAction } was || after.FindModel(hit.Target)!.Status != ModelStatus.OutOfAction
            || after.FindModel(hit.Attacker) is not { } attacker || attacker.Seat == was.Seat)
        {
            return after;
        }
        if (dragon.KillTurn != after.Turn)
        {
            dragon = dragon with { KillTurn = after.Turn, KillsOne = 0, KillsTwo = 0 };
        }
        var one = attacker.Seat == Seat.One;
        if ((one ? dragon.KillsOne : dragon.KillsTwo) >= DragonHunt.KillCap)
        {
            return after with { Dragon = dragon };
        }
        dragon = one ? dragon with { KillsOne = dragon.KillsOne + 1 } : dragon with { KillsTwo = dragon.KillsTwo + 1 };
        var scored = after with { Dragon = dragon };
        return TurnRules.WithSeat(scored, attacker.Seat, scored.SeatFor(attacker.Seat) with { VictoryPoints = scored.SeatFor(attacker.Seat).VictoryPoints + 1 });
    }

    internal static ActionsTaken CrateFlag(CrateKind kind) => kind switch
    {
        CrateKind.Carry => ActionsTaken.CarryCrate,
        CrateKind.Drop => ActionsTaken.DropCrate,
        _ => ActionsTaken.EscapeCrate,
    };

    private static MatchState OnCratesFound(MatchState state, CratesFound e)
    {
        Require(state.Train?.Revealing is { } door && door.Wagon == e.Wagon && e.Die is >= 1 and <= 3, "Only a wagon just unlocked shows its D3 crates.");
        var train = state.Train!;
        var at = train.Revealing!.Value.At;
        return state with
        {
            Train = train with { Revealing = null, Crates = train.Crates + e.Die, Loose = train.Loose.AddRange(Enumerable.Range(train.Crates + 1, e.Die).Select(n => new CrateAt($"crate-{n}", at))) },
        };
    }

    private static MatchState OnCrateHandled(MatchState state, CrateHandled e)
    {
        var model = Active(state, e.Model, "A crate ACTION");
        Require(Enum.IsDefined(e.Kind) && state.InProgress is null && state.Retreat is null && !state.Actions.HasFlag(CrateFlag(e.Kind))
            && ArmouredTrain.CrateRefusal(state, model, e.Kind) is null, "That crate ACTION is not possible.");
        var train = state.Train!;
        Require(e.Crate == (e.Kind == CrateKind.Carry ? ArmouredTrain.CrateNear(state, model)!.Value.Id : ArmouredTrain.CarriedBy(state, e.Model)), "Only that crate.");
        var next = state with { Actions = state.Actions | CrateFlag(e.Kind) };
        if (e.Kind == CrateKind.Carry)
        {
            return next with { Train = train with { Loose = train.Loose.RemoveAll(c => c.Id == e.Crate), Carried = train.Carried.Add(new CrateHeld(e.Crate, e.Model)) } };
        }
        train = train with { Carried = train.Carried.RemoveAll(c => c.Id == e.Crate) };
        if (e.Kind == CrateKind.Drop)
        {
            return next with { Train = train with { Loose = train.Loose.Add(new CrateAt(e.Crate, model.Position!.Value)) } };
        }
        // Escape: the model leaves the table with the crate (no casualty: TurnRules.DownOrOut skips it).
        next = next with { Train = train with { Escaped = train.Escaped.Add(e.Model) } };
        next = TurnRules.WithModel(next, model with { Status = ModelStatus.OutOfAction, Position = null });
        return TurnRules.WithSeat(next, model.Seat, next.SeatFor(model.Seat) with { VictoryPoints = next.SeatFor(model.Seat).VictoryPoints + ArmouredTrain.EscapePoints });
    }

    private static MatchState TrainAfter(MatchState before, GameEvent e, MatchState after)
    {
        if (!ArmouredTrain.Is(after.Setup))
        {
            return after;
        }
        var train = after.Train ?? TrainState.Empty;
        foreach (var held in train.Carried)
        {
            var carrier = after.FindModel(held.Model)!;
            var attacked = e is MeleeAttackDeclared melee && melee.Target == held.Model;
            if ((carrier.Status != ModelStatus.Standing || attacked) && (carrier.Position ?? before.FindModel(held.Model)?.Position) is { } at)
            {
                train = train with { Carried = train.Carried.Remove(held), Loose = train.Loose.Add(new CrateAt(held.Id, at)) };
            }
        }
        if (e is ActivationEnded ended && after.FindModel(ended.Model) is { } done)
        {
            var holds = train.Holds.FirstOrDefault(h => h.Model == done.Id).Count;
            var rest = train.Holds.Where(h => h.Model != done.Id);
            train = train with { Holds = ArmouredTrain.Holding(after, done) ? [.. rest, new HoldCount(done.Id, holds + 1)] : [.. rest] };
        }
        return train == (after.Train ?? TrainState.Empty) ? after : after with { Train = train };
    }

    private static MatchState PitHazards(MatchState before, GameEvent e, MatchState after)
    {
        if (!FromBelow.Is(after.Setup))
        {
            return after;
        }
        var below = after.Below ?? BelowState.Empty;
        foreach (var carried in below.Carried)
        {
            // A carrier taken Out of Action drops its samples where it was (or where the event left it).
            if (after.FindModel(carried.Model) is { Status: ModelStatus.OutOfAction } && (before.FindModel(carried.Model)?.Position ?? after.FindModel(carried.Model)?.Position) is { } at)
            {
                below = below with { Carried = below.Carried.Remove(carried), Loose = below.Loose.Add(new LooseSamples(at, carried.Count)) };
            }
        }
        if (e is ActivationStarted && after.ActiveModel is { } starting)
        {
            below = below with { StartedInPit = FromBelow.PitTouched(after, Board.BodyOf(after, after.FindModel(starting)!)!) is null ? null : starting };
        }
        // An ACTION newly taken by a model that was in contact when it took it.
        if (before.ActiveModel is { } actor && (after.Actions & ~before.Actions) != ActionsTaken.None
            && before.FindModel(actor) is { } acting && FromBelow.InLivePit(before, acting))
        {
            below = below with { Reacting = actor };
        }
        if (e is ActivationEnded ended && after.FindModel(ended.Model) is { } done && FromBelow.InLivePit(after, done))
        {
            below = below with { Injuries = below.Injuries.Add(new PitOwed(done.Id, null)) };
        }
        var (moved, cause) = e switch
        {
            SamaelBurned s => ((ModelId?)s.Target, (ModelId?)s.Caster),
            PuppetMoved p => (p.Model, before.Puppet?.Priest),
            LureMoved l => (l.Model, null),
            _ => (null, null),
        };
        if (moved is { } id && before.FindModel(id) is { } was && after.FindModel(id) is { } now && !FromBelow.InLivePit(before, was) && FromBelow.InLivePit(after, now))
        {
            below = below with { Injuries = below.Injuries.Add(new PitOwed(id, cause)) };
        }
        return below == (after.Below ?? BelowState.Empty) ? after : after with { Below = below };
    }

    private static MatchState OnSamplesHandled(MatchState state, SamplesHandled e)
    {
        var model = Active(state, e.Model, "A sample ACTION");
        var other = e.Target is { } t ? state.FindModel(t) : null;
        var flag = SampleFlag(e.Kind);
        Require(Enum.IsDefined(e.Kind) && state.InProgress is null && state.Retreat is null && !state.Actions.HasFlag(flag), "That ACTION can be taken once per activation.");
        Require(FromBelow.Refusal(state, model, e.Kind, other, e.Count) is null, "That sample ACTION is not possible.");
        Require(e.Pit == (e.Kind == SampleKind.Take ? FromBelow.PitWithSamples(state, model) : null), "A sample comes from the pit in contact.");
        var below = state.Below ?? BelowState.Empty;
        var vp = 0;
        switch (e.Kind)
        {
            case SampleKind.Take when e.Pit is { } pit:
                below = WithCarried(below with { Taken = below.Taken.Add(pit), Extractors = below.Extractors.Add(e.Model) }, e.Model, 1, 0);
                break;
            case SampleKind.Take:
                var touched = FromBelow.LooseTouched(state, model).ToHashSet();
                below = WithCarried(below with
                {
                    Loose = [.. below.Loose.Where((_, i) => !touched.Contains(i))],
                    Extractors = below.Extractors.AddRange(Enumerable.Repeat(e.Model, e.Count)),
                }, e.Model, e.Count, 0);
                break;
            case SampleKind.Secure:
                vp = e.Count;
                below = below with { Carried = [.. below.Carried.Where(c => c.Model != e.Model)] };
                break;
            default:
                var from = e.Kind == SampleKind.Give ? e.Model : e.Target!.Value;
                var to = e.Kind == SampleKind.Give ? e.Target!.Value : e.Model;
                var held = below.Carried.First(c => c.Model == from);
                // Samples already stolen from an enemy stay marked as stolen when they change hands.
                var stolen = e.Kind == SampleKind.Steal ? e.Count : Math.Min(held.Stolen, e.Count);
                below = below with { Carried = [.. below.Carried.Where(c => c.Model != from)] };
                if (held.Count > e.Count)
                {
                    below = WithCarried(below, from, held.Count - e.Count, held.Stolen - (e.Kind == SampleKind.Steal ? 0 : stolen));
                }
                below = WithCarried(below, to, e.Count, stolen);
                break;
        }
        var next = state with { Actions = state.Actions | flag, Below = below };
        return vp == 0 ? next : TurnRules.WithSeat(next, model.Seat, next.SeatFor(model.Seat) with { VictoryPoints = next.SeatFor(model.Seat).VictoryPoints + vp });
    }

    private static BelowState WithCarried(BelowState below, ModelId model, int count, int stolen)
    {
        var held = below.Carried.FirstOrDefault(c => c.Model == model);
        var rest = below.Carried.Where(c => c.Model != model);
        return below with { Carried = [.. rest.Append(new CarriedSamples(model, held.Count + count, held.Stolen + stolen)).OrderBy(c => c.Model.Value, StringComparer.Ordinal)] };
    }

    internal static ActionsTaken SampleFlag(SampleKind kind) => kind switch
    {
        SampleKind.Take => ActionsTaken.TakeSample,
        SampleKind.Give or SampleKind.Collect => ActionsTaken.TradeSample,
        SampleKind.Steal => ActionsTaken.StealSample,
        _ => ActionsTaken.SecureSample,
    };

    private static MatchState OnPitReacted(MatchState state, PitReacted e)
    {
        Require(state.Below?.Reacting == e.Model && state.InProgress is null && state.Pending is null, "No Volatile Reaction is owed.");
        var next = state with { Below = state.Below! with { Reacting = null } };
        var model = state.FindModel(e.Model)!;
        return model.Status == ModelStatus.OutOfAction ? next
            : TurnRules.WithModel(next, model with { BloodMarkers = Math.Min(BloodMarkers.Max, model.BloodMarkers + 1) });
    }

    private static MatchState OnPitInjured(MatchState state, PitInjured e)
    {
        Require(state.Below is { Injuries: [var head, ..] } && head.Model == e.Model && state.InProgress is null && state.Pending is null,
            "Only the next model a pit holds makes its Injury Roll.");
        var model = state.FindModel(e.Model)!;
        var profile = state.Setup!.ProfileOf(e.Model)!;
        Require(e.Injury.NetDice == 0 && !e.Injury.Deadly && e.Injury.Modifier == InjuryRoll.CombineModifiers([profile.Armour])
            && e.Injury.TargetAlreadyDown == (model.Status == ModelStatus.Down), "A pit's Injury Roll is plain, against the model's armour.");
        Require(e.Tough == ToughSaves(state, model, e.Injury.Outcome) && e.Spared == MementoSaves(state, model, e.Injury.Outcome)
            && e.Warded == Wards(state, model, e.ResultMarkers), "The model's own rules apply to the pit's Injury Roll.");
        var hurt = Hurt(model, e.Result, Math.Min(BloodMarkers.Max, model.BloodMarkers + e.PlacedMarkers), e.Tough || e.Spared) with { WardSpent = model.WardSpent || e.Warded };
        return TurnRules.WithModel(state with { Below = state.Below! with { Injuries = state.Below!.Injuries.RemoveAt(0) } }, hurt);
    }

    private static MatchState OnCannonPushed(MatchState state, CannonPushed e)
    {
        Require(state.PushOwed is { } owed && owed.Model == e.Model && e.Die >= 1 && e.Die <= (owed.Far ? 6 : 3), "Only a model a cannon or bomb hit is pushed, a D6\" or a D3\".");
        var model = state.FindModel(e.Model)!;
        Require(e.To == DontBreathe.BlownTo(state, model, state.PushOwed!.Value.From, e.Die), "It is pushed straight away from the attacking model, stopping at models, Impassable terrain and terrain it would climb.");
        var next = state with { PushOwed = null };
        return e.To is { } to ? TurnRules.WithModel(next, Board.Placed(state, model, to) with { DugInAt = null, Hidden = false }) : next;
    }

    private static MatchState OnShrineToppled(MatchState state, ShrineToppled e)
    {
        Require(!state.ShrinesCaught.IsDefaultOrEmpty && state.ShrinesCaught[0] == e.Shrine && state.InProgress is null && state.Pending is null,
            "A Field Shrine caught in a blast is removed once the attack is over.");
        return state with { ShrinesCaught = state.ShrinesCaught.RemoveAt(0), Shrines = state.Shrines.RemoveAll(s => s.Id == e.Shrine) };
    }

    // Rules 1.1 Call of the Flesh (U187): whether the lured model's first ACTION is the automatic Move at its caster now.
    internal static bool LureMoveDue(MatchState state) =>
        state.Lured is { } lured && state.ActiveModel == lured && state.Actions == ActionsTaken.None && state.Pending is null && state.InProgress is null
        && state.MustCharge is null && state.Retreat is null && state.FindModel(lured) is { Status: ModelStatus.Standing } model && !Board.IsEngaged(state, model)
        && state.FindModel(state.Spurned.First(s => s.Model == lured).Caster) is { Position: not null };

    private static MatchState OnLureMoved(MatchState state, LureMoved e)
    {
        Require(LureMoveDue(state) && state.Lured == e.Model && state.Spurned.Contains((e.Model, e.Caster)), "Only a model answering Call of the Flesh moves at its caster, as its first ACTION.");
        var model = state.FindModel(e.Model)!;
        Require(model.Position == e.From && e.At == Board.LureEnd(state, model, state.FindModel(e.Caster)!),
            "Call of the Flesh: the model moves straight at the caster, as far as it can within its Movement.");
        var moved = e.At == e.From ? model : Board.Placed(state, model, e.At) with { DugInAt = null, Hidden = false };
        return TurnRules.WithModel(state, moved) with { Actions = state.Actions | ActionsTaken.Move, Lured = null };
    }

    private static MatchState OnCharmUsed(MatchState state, CharmUsed e)
    {
        Require(state.Charm is { } charm && charm.Model == e.Model && state.InProgress is { } p && p.Actor == e.Model && state.Pending is null,
            "Charm of Acedia is used on its caster's next Success Roll, in the same activation.");
        return state with { Charm = null, CharmUsed = true };
    }

    // Rules 1.1 Absorb (U141): each model this event took Out of Action heals every model with Absorb within 1" of where it
    // was: its TOUGH comes back when the fallen model was on a base of 40 mm or larger and its TOUGH was used (read as the
    // better of the two, so no decision is asked), otherwise 1 BLOOD MARKER comes off. Done here, after any event, as
    // Unhide is: no event of its own.
    private static MatchState Absorbs(MatchState before, MatchState after)
    {
        if (after.Setup is not { } setup || !setup.Models.Any(m => m.Profile is { Absorbs: true }))
        {
            return after;
        }
        foreach (var fallen in before.Models)
        {
            if (fallen.Status == ModelStatus.OutOfAction || after.FindModel(fallen.Id) is not { Status: ModelStatus.OutOfAction } || Board.BodyOf(before, fallen) is not { } where)
            {
                continue;
            }
            var large = LargeBase(before, fallen.Id);
            foreach (var absorber in after.Models.Where(m => m.Id != fallen.Id && m.Status != ModelStatus.OutOfAction && setup.ProfileOf(m.Id) is { Absorbs: true }).ToList())
            {
                if (Board.BodyOf(after, absorber) is not { } body || !Measure.IsWithin(where, body, AbsorbReach))
                {
                    continue;
                }
                var healed = large && absorber.ToughSpent ? absorber with { ToughSpent = false }
                    : absorber.BloodMarkers > 0 ? absorber with { BloodMarkers = absorber.BloodMarkers - 1 } : absorber;
                after = TurnRules.WithModel(after, healed);
            }
        }
        return after;
    }

    private static readonly Length AbsorbReach = Length.FromInches(1);

    // A move that leaves the spot counts even when it ends there again.
    private static MatchState Undig(MatchState state, GameEvent e)
    {
        var walked = e switch
        {
            ModelMoved m => (m.Model, m.Path),
            ChargeMoved c => (c.Model, c.Path),
            ChargeCarriedOn c => (c.Model, c.Path),
            RetreatResolved r => (r.Model, r.Path),
            MoveResumed r => (r.Model, r.Path),
            // Rules 1.1 (U147-U149): moves made by another model's rule, and the Temporal Assassin's split.
            PuppetMoved p when p.At != p.From => (p.Model, ImmutableArray.Create(p.At)),
            RallyMoved r when r.At != r.From => (r.Model, ImmutableArray.Create(r.At)),
            TimeSplit t => (t.Model, ImmutableArray.Create(t.At)),
            ClawMoved c => (c.Model, ImmutableArray.Create(c.At)),
            GearUsed { Moved: { } m, At: { } at } => (m, ImmutableArray.Create(at)),
            RiteUsed { At: { } shoved } r => (r.Model, ImmutableArray.Create(shoved)),
            ModelVanished v => (v.Model, ImmutableArray.Create(v.At)),
            _ => ((ModelId?)null, ImmutableArray<Point2>.Empty),
        };
        bool Away(ModelState m) => m.DugInAt is { } at && (m.Position != at || walked.Item1 == m.Id && !walked.Item2.IsDefault && walked.Item2.Any(p => p != at));
        return state.Models.Any(Away)
            ? state with { Models = state.Models.Select(m => Away(m) ? m with { DugInAt = null } : m).ToImmutableArray() }
            : state;
    }

    // Roster stage R3 (U100): the Melee Attacks still to come of a Fight or free attack are made one after another;
    // anything else that happens ends them (the active model chose to do something else, or the action is over).
    // Rules 1.1: the answers to the offers made before a roll (Bodyguard, Blessings, a spell or the Serpent Moon, U142,
    // U145, U151, U152), Perversion of God's Law (U150), a declined Time Slip (U143) and a held Abyssal Claws move (U158)
    // are part of the attack and keep them.
    private static MatchState ForgoAttacks(MatchState state, GameEvent e) =>
        state.AttacksLeft is not null && e is not (MeleeAttackDeclared or MeleeSuccessRolled or InjuryRolled or MarkersSpent or DecisionRequested or GloriousDeedCompleted or BloodMarkersPlaced or MatchEnded
            or BlessingsSpent or SpellDeclined or HitTakenByGuard or GuardDeclined or LawPerverted or TimeSlipDeclined or ClawsHeld or InjuryForeseen
            or RollForeseen or GearUsed { What: Gear.EyeOfGod })
            && !(e is SpellCast && state.InProgress is not null)
            ? state with { AttacksLeft = null }
            : state;

    // The CLEAVE free attack that must come next: the free attacker has attacks left, nothing is waiting, and the
    // retreating model is still on the battlefield (p. 37 with p. 53).
    internal static MeleeAttacksLeft? FreeAttackDue(MatchState state) =>
        state.AttacksLeft is { Free: true, Next.Length: > 0 } left && state.InProgress is null && state.Pending is null
        && state.Retreat is { } retreat && state.FindModel(retreat.Model) is { Position: not null, Status: not ModelStatus.OutOfAction }
            ? left
            : null;

    // The Melee Attacks a Fight or free attack has after its first: the rest of the first weapon's CLEAVE attacks, then
    // (a Fight with two Melee Weapons) the other weapon's, with the Off-Hand -1 DICE (p. 45).
    internal static ImmutableArray<MeleeAttackSlot> AttacksAfterFirst(ModelProfile profile, int weapon, bool free)
    {
        var next = ImmutableArray.CreateBuilder<MeleeAttackSlot>();
        for (var i = 1; i < profile.MeleeAttacksWith(weapon); i++)
        {
            next.Add(new MeleeAttackSlot(weapon, false));
        }
        if (!free && profile.Weapons(AttackKind.Melee) == 2 && !profile.Perks.HasFlag(Perks.Annihilates))
        {
            var other = 1 - weapon;
            for (var i = 0; i < profile.MeleeAttacksWith(other); i++)
            {
                next.Add(new MeleeAttackSlot(other, true));
            }
        }
        return next.ToImmutable();
    }

    // The weapon an attack in progress is made with (roster stage R3). A Martyrdom Device's detonation (U115) has no
    // weapon: no injury modifier or keywords of its own.
    internal static ModelProfile AttackProfile(MatchState state, RollInProgress progress) =>
        progress.Martyrdom ? OwnAttackProfile(state, progress) : PerkRules.Situational(state, progress, OwnAttackProfile(state, progress));

    internal static ModelProfile OwnAttackProfile(MatchState state, RollInProgress progress) => progress.Martyrdom
        ? GearRules.Bare(state, progress) is { } bare ? bare
        : progress.Gut
            // Rules 1.1 (U156): a Bursting Gut's hits are GAS and place INFECTION MARKERS (its 3" reach as the "range").
            ? new ModelProfile(state.Setup!.ProfileOf(progress.Actor)!.Movement, state.Setup.ProfileOf(progress.Actor)!.BaseRadius, Length.FromInches(3))
                { RangedWeaponKeywords = WeaponKeywords.Gas | WeaponKeywords.Infection }
            // Rules 1.1 (U211): a Sarcophagus Mine's hits are SHRAPNEL.
            : GearRules.Has(state, progress.Actor, Gear.Sarcophagus) ? new ModelProfile(state.Setup!.ProfileOf(progress.Actor)!.Movement, state.Setup.ProfileOf(progress.Actor)!.BaseRadius, Length.FromInches(3)) { RangedWeaponKeywords = WeaponKeywords.Shrapnel }
            : new ModelProfile(state.Setup!.ProfileOf(progress.Actor)!.Movement, state.Setup.ProfileOf(progress.Actor)!.BaseRadius, Length.Zero)
        : InfernoDirect(state, progress)
            ? state.Setup!.ProfileOf(progress.Actor)!.Using(progress.Kind, progress.Weapon) is var inferno ? inferno with { RangedWeaponKeywords = inferno.RangedWeaponKeywords | WeaponKeywords.IgnoreArmour } : null!
        : Elemental(state, progress.Actor, progress.Kind, progress.Weapon);

    // Rules 1.1 Elemental Change (U157): the attacker's weapon as the attack uses it, with the element it switched to.
    internal static ModelProfile Elemental(MatchState state, ModelId attacker, AttackKind kind, int weapon)
    {
        var owned = state.Setup!.ProfileOf(attacker)!;
        var armed = kind == AttackKind.Ranged ? RiteRules.Drive(state, attacker, owned.Using(kind, weapon)) : owned.Using(kind, weapon);
        return state.FindModel(attacker) is { Element: not WeaponKeywords.None and var now } ? owned.Switched(armed, now, kind, weapon) : armed;
    }

    // The element a model's weapons have now (FIRE, GAS or SHRAPNEL), or none without Mastery of the Elements.
    internal static WeaponKeywords ElementNow(MatchState state, ModelId model) =>
        state.FindModel(model) is { Element: not WeaponKeywords.None and var now } ? now : state.Setup?.ProfileOf(model)?.Element ?? WeaponKeywords.None;

    // The element an Elemental Change ACTION switches to.
    internal static WeaponKeywords ElementOf(SelfActionKind action) => action switch
    {
        SelfActionKind.ElementFire => WeaponKeywords.Fire,
        SelfActionKind.ElementGas => WeaponKeywords.Gas,
        SelfActionKind.ElementShrapnel => WeaponKeywords.Shrapnel,
        _ => WeaponKeywords.None,
    };

    internal static bool IsElementChange(SelfActionKind action) => ElementOf(action) != WeaponKeywords.None;

    // Why the model cannot switch to that element now, or null: only to one of the other two.
    internal static string? ElementRefusal(MatchState state, ModelState model, SelfActionKind action) =>
        ElementNow(state, model.Id) == ElementOf(action) ? $"Its weapons are {ElementOf(action).ToString().ToUpperInvariant()} already: an Elemental Change switches to one of the other two." : null;

    // Rules 1.1 (U151): a Burning Inferno cast with 3 SIN MARKERS gives IGNORE ARMOUR against the model it hits directly:
    // the target of an attack that hit, or a model whose base the attack's point (aimed at, or scattered to) lies on.
    internal static bool InfernoDirect(MatchState state, RollInProgress progress)
    {
        if (progress.Kind != AttackKind.Ranged || ModelProfile.InfernoCost(progress.Weapon) != 3 || progress.Stage != RollStage.InjuryRoll || progress.Target is not { } victim)
        {
            return false;
        }
        if (progress.BlastAt is not { } at)
        {
            return victim == progress.Aimed;
        }
        return state.FindModel(victim) is { } model && Board.BodyOf(state, model) is { } body && Measure.PlanNear(body, at, Length.Zero, strict: false);
    }

    // Roster stage R5j (U115): a Trigger Martyrdom Device ACTION, once per game: the models within 3" (itself last) and
    // the others within 1", worked out again from the positions; then the first one's Injury Roll.
    // Rules 1.1 (U164): a Bursting Gut may also burst when its player is asked after an enemy's move (not its ACTION).
    private static MatchState OnMartyrdomTriggered(MatchState state, MartyrdomTriggered e)
    {
        var reacting = state.Pending is { Kind: DecisionKind.Burst } && !state.GutsOwed.IsDefaultOrEmpty && state.GutsOwed[0] == e.Model;
        var model = reacting ? state.FindModel(e.Model)! : Active(state, e.Model, "A Martyrdom Device");
        Require(state.InProgress is null && state.Retreat is null, "A Martyrdom Device waits for the last action to finish.");
        Require(MartyrdomRefusal(state, model) is null, "Only a model with a Martyrdom Device not yet detonated can trigger it, standing on the battlefield.");
        var (hit, close) = Board.MartyrdomHits(state, model);
        Require(hit.SequenceEqual(e.Hit) && close.SequenceEqual(e.Close), "The device hits exactly the models within 3\" (its bearer last); +1 INJURY DICE for the others within 1\".");
        var spent = reacting
            ? TurnRules.WithModel(state, model with { MartyrdomSpent = true }) with { Pending = null, GutsOwed = state.GutsOwed.RemoveAt(0) }
            : TurnRules.WithModel(state, model with { MartyrdomSpent = true }) with { Actions = state.Actions | ActionsTaken.Trigger, AttacksLeft = null };
        var progress = new RollInProgress(RollStage.InjuryRoll, e.Model, Martyrdom: true, MartyrClose: e.Close, Gut: state.Setup!.ProfileOf(e.Model)!.BurstingGut);
        return spent with { InProgress = NextBlastRoll(spent, progress, e.Hit) };
    }

    // Rules 1.1 (U162): a Minehelm gives +1 more INJURY DICE (+2 in all) to the detonation's hits on enemies within 1".
    internal static int MartyrCloseDice(MatchState state, ModelId bearer, ModelId victim) =>
        state.Setup!.ProfileOf(bearer)!.Minehelm && state.FindModel(bearer)!.Seat != state.FindModel(victim)!.Seat ? 2 : 1;

    // Rules 1.1 (U162): the bearer of a Bursting Gut or a Minehelm has no Injury Roll: it is taken Out of Action (GutSpent).
    internal static bool BearerTakenOut(MatchState state, RollInProgress progress) =>
        progress.Gut || progress.Martyrdom && progress.Gear == Gear.None && (state.Setup!.ProfileOf(progress.Actor)!.Minehelm || GearRules.Has(state, progress.Actor, Gear.Sarcophagus));

    // Why the model cannot trigger its Martyrdom Device now (Decide's check, in the rules' words), or null.
    internal static string? MartyrdomRefusal(MatchState state, ModelState model) =>
        state.Setup?.ProfileOf(model.Id) is not ({ Martyrdom: true } or { BurstingGut: true }) && !GearRules.Has(state, model.Id, Gear.Sarcophagus) ? "Only a model with a Martyrdom Device can take a Trigger Martyrdom Device ACTION."
        : model.MartyrdomSpent ? "The Martyrdom Device has already detonated; it cannot be used again."
        : model.Position is null || model.Status != ModelStatus.Standing ? "A Down model cannot take a Trigger Martyrdom Device ACTION."
        : null;

    // A Glorious Deed is announced right after the event that completed it, in the order they were completed, and gives
    // its seat 1 Victory Point (pp. 149-150; counted at once, U96).
    private static MatchState OnDeedCompleted(MatchState state, GloriousDeedCompleted e)
    {
        Require(state.Deeds.Owed is [var owed, ..] && owed == new CompletedDeed(e.Deed, e.Seat, e.Model), "No such Glorious Deed was just completed.");
        var seat = state.SeatFor(e.Seat);
        var next = TurnRules.WithSeat(state, e.Seat, seat with { VictoryPoints = seat.VictoryPoints + Deeds.PointsFor(e.Deed) });
        return next with { Deeds = state.Deeds with { Owed = state.Deeds.Owed.RemoveAt(0), Completed = state.Deeds.Completed.Add(state.Deeds.Owed[0]) } };
    }

    // Some states leave exactly one event that can come next, because the rules give nobody a choice: the match is
    // over, a roll-off has to be used, a Risky roll failed, a Down model stands, a Morale result takes effect, or the
    // opponent must be asked about Blood Markers. Decide always emits that event; a log that does anything else was
    // edited. Everything here is worked out from the state, except the two facts it cannot show (MustEndActivation,
    // SeatState.MustFlee) and the roll-off result.
    private static void RequireFollowUp(MatchState state, GameEvent e)
    {
        if (!state.Deeds.Owed.IsEmpty)
        {
            Require(e is GloriousDeedCompleted, "A Glorious Deed was just completed; it is announced before anything else happens.");
            return;
        }
        // A model a weapon pushes away (U190, U200) moves before anything else: before RELOAD ends the activation, or a
        // Perversion is asked.
        if (state.PushOwed is not null && e is CannonPushed)
        {
            return;
        }
        if (state.GasOwed is { } gas)
        {
            // Don't Breathe (U179): a live Gas Mine leaves its Gas Cloud before anything else happens.
            Require(e is GasCloudRose rose && rose.Mine == gas.Id, "A Gas Mine that explodes leaves a Gas Cloud at once.");
            return;
        }
        if (!state.MarkersOwed.IsDefaultOrEmpty)
        {
            Require(e is BloodMarkersPlaced, "BLOOD MARKERS are owed to the enemies near a Crown of Hellfire or Damned Pact; they are placed before anything else happens.");
            return;
        }
        if (TerminalReason(state) is { } reason)
        {
            Require(e is MatchEnded ended && ended.Reason == reason, $"The match is over ({reason}); only the end of the match can follow.");
            return;
        }

        if (state.RollOff is { } rollOff)
        {
            var uses = rollOff.Purpose switch
            {
                RollOffPurpose.DeploymentZone => e is PhaseEntered { Phase: Phase.Deployment }
                    || e is DecisionRequested { Kind: DecisionKind.ChooseDeploymentZone },
                RollOffPurpose.DeploymentOrder => e is DeploymentOrderSet,
                RollOffPurpose.Roles => e is PhaseEntered { Phase: Phase.Deployment }
                    || e is DecisionRequested { Kind: DecisionKind.ChooseAttacker },
                RollOffPurpose.Reinforcements => e is ReinforcementsRolled,
                RollOffPurpose.Craters => e is CratersBegun,
                RollOffPurpose.Terrain => e is TerrainBegun,
                _ => e is InitiativeDetermined,
            };
            Require(uses, $"The {rollOff.Purpose} roll-off has to be used before anything else happens.");
            return;
        }

        if (state.Phase == Phase.PreGame && state.Setup?.Scenario is { Kit.IsEmpty: false })
        {
            Require(e is RollOffResolved { Purpose: RollOffPurpose.Terrain } or DecisionRequested { Kind: DecisionKind.PlaceTerrain } or TerrainPlaced or TerrainFinished,
                "The players place the terrain before anything else.");
            return;
        }

        if (LengthRollOwed(state))
        {
            Require(e is GameLengthRolled, $"At the end of Turn {TrenchWarfare.LengthRollTurn} the attacker rolls for the game's length.");
            return;
        }

        if (state.MineStop is { } stop)
        {
            // A halted move: the marker is revealed, a live one detonates, then the model carries on (p. 162).
            // U172: a Fall where a jump down lands is rolled the same way.
            var next = !stop.Revealed ? e is MineRevealed : stop.Live ? (stop.Current.Fall > Length.Zero ? e is ModelFell : e is MineExploded) : e is MoveResumed;
            Require(next, "A move halted at a Mine Marker: the marker is revealed, a live mine detonates, and the model carries on.");
            return;
        }

        // Rules 1.1 (U150): BLOOD MARKERS just placed by a Court DEMONIC model with SIN MARKERS: the opponent is asked
        // whether SIN MARKERS come off instead, before anything else.
        if (state.PervertOwed is { } pervert)
        {
            var asker = state.FindModel(pervert.Model)!.Seat.Opponent();
            Require(state.Pending is { Kind: DecisionKind.Perversion }
                    ? e is LawPerverted perverted && perverted.Model == pervert.Model
                    : e is DecisionRequested { Kind: DecisionKind.Perversion } asked && asked.Seat == asker,
                "Once BLOOD MARKERS are placed by a DEMONIC model with SIN MARKERS, its opponent chooses whether SIN MARKERS come off instead.");
            return;
        }

        // Rules 1.1 (U151): a Cast Spell ACTION paid for: its effect comes next.
        if (state.Casting is { } casting)
        {
            Require(casting.Spell == SpellKind.LeftHandPath
                    ? e is VanishDeclared vanish && vanish.Model == casting.Caster
                    : casting.Spell == SpellKind.RainingBlood
                    ? e is BloodRained rained && rained.Caster == casting.Caster
                    : casting.Spell == SpellKind.Slavemaster
                    ? e is FiendChosen chosen && chosen.Caster == casting.Caster
                    : casting.Spell is SpellKind.WhatIsYours or SpellKind.ExquisitePain or SpellKind.CovetedPosition or SpellKind.CharmOfAcedia or SpellKind.CallOfTheFlesh or SpellKind.UncaringGluttony
                    ? e is HexTaken hex && hex.Caster == casting.Caster
                    : casting.Spell == SpellKind.LightOfSamael
                    ? e is SamaelBurned burned && burned.Caster == casting.Caster
                    : e is RangedAttackDeclared ranged && ranged.Attacker == casting.Caster && ModelProfile.InfernoCost(ranged.Weapon) == casting.Cost
                        || e is PointAttackDeclared point && point.Attacker == casting.Caster && ModelProfile.InfernoCost(point.Weapon) == casting.Cost,
                "A Cast Spell ACTION's effect follows as soon as the spell is paid for.");
            return;
        }

        // Rules 1.1 (U153): Slavemaster cast on a Chain Fiend: its player gives the command next.
        if (state.Commanded is { Order: null } waiting)
        {
            Require(state.Pending is { Kind: DecisionKind.FiendOrder }
                    ? e is FiendOrdered ordered && ordered.Fiend == waiting.Fiend
                    : e is DecisionRequested { Kind: DecisionKind.FiendOrder } askedOrder && askedOrder.Seat == state.FindModel(waiting.Caster)!.Seat,
                "Once Slavemaster is cast on a Chain Fiend, its player chooses the command.");
            return;
        }

        // Rules 1.1 (U153): a commanded Chain Fiend takes only the ACTION it was given.
        if (state.Commanded is { Order: { } order } command)
        {
            var fiend = command.Fiend;
            var fits = e switch
            {
                ModelMoved m when m.Model == fiend => order == FiendOrder.Move && m.Kind == MoveKind.Move,
                SideClimbDeclared c when c.Model == fiend => order == FiendOrder.Move && c.Kind == MoveKind.Move,
                RangedAttackDeclared r when r.Attacker == fiend => order == FiendOrder.Shoot,
                PointAttackDeclared p when p.Attacker == fiend => order == FiendOrder.Shoot,
                MeleeAttackDeclared m when m.Attacker == fiend && !m.FreeFight => order == FiendOrder.Fight && !ModelProfile.IsActionAttack(m.Weapon) && (!command.Claws || m.Weapon == 0),
                DashDeclared d when d.Model == fiend => false,
                ChargeDeclared c when c.Model == fiend => false,
                RetreatDeclared r when r.Model == fiend => false,
                SelfActionDeclared a when a.Model == fiend => false,
                TreatDeclared t when t.Model == fiend => false,
                ModelStoodUp u when u.Model == fiend => false,
                ActivationEnded => false,
                _ => true,
            };
            Require(fits, $"A commanded model takes only the {order} ACTION it was given, then the activation goes on.");
        }

        // What an attack or a move caused on the ground is settled before anything the attack itself leaves owed (a failed
        // Risky roll, RELOAD, a Time Slip), as Advance does it: a ledge roll and its Fall, a toppled Field Shrine, an
        // explosion, a pit. Each event's own handler checks that it is due.
        if (state.InProgress is null && state.Pending is null
            && e is LedgeRolled or ModelFell or ShrineToppled or GasExploded or ExplosionInjury or PitInjured or PitReacted)
        {
            return;
        }

        // Rules 1.1 (U147): a successful Puppet Master: the D6, its player's choice, then the move.
        if (state.Puppet is { } pull)
        {
            Require(pull.Die == 0 ? e is PuppetRolled rolled && rolled.Model == pull.Model
                : state.Pending is { Kind: DecisionKind.PuppetMove } ? e is PuppetMoved moved && moved.Model == pull.Model
                : e is DecisionRequested { Kind: DecisionKind.PuppetMove }, "A successful Puppet Master rolls its D6, then its player picks where the model goes.");
            return;
        }

        // Rules 1.1 (U148): a successful Loudspeakers ACTION: each friend that answers moves, in turn.
        if (!state.Rallying.IsEmpty)
        {
            Require(e is RallyMoved rally && rally.Model == state.Rallying[0], "The friends answering the Loudspeakers move in turn.");
            return;
        }

        // Rules 1.1 (U158): Abyssal Claws' player has been asked whether the model moves: that answer comes next. (What
        // the rules settle first, such as burns and Perversion of God's Law, comes before the question: Advance.)
        if (state.ClawsOwed is { } clawing && state.Pending is { Kind: DecisionKind.ClawMove })
        {
            Require(e is ClawMoved moved && moved.Model == clawing.Model || e is ClawsHeld held && held.Model == clawing.Model,
                "The model with Abyssal Claws either moves or stays.");
            return;
        }

        // Rules 1.1 (U143): a failed attack at a model with Time Slip: its player is asked before anything else.
        if (state.SlipOwed is { } slipping)
        {
            if (state.Pending is { Kind: DecisionKind.TimeSlip })
            {
                Require(e is TimeSlipped slipped && slipped.Model == slipping || e is TimeSlipDeclined stayed && stayed.Model == slipping,
                    "The model with Time Slip either slips away or stays.");
            }
            else
            {
                Require(e is DecisionRequested { Kind: DecisionKind.TimeSlip } asked && asked.Seat == state.FindModel(slipping)!.Seat,
                    "The player of a model with Time Slip is asked whether it slips away once an attack at it fails.");
            }
            return;
        }

        // Rules 1.1 (U198): a failed jump falls before anything else, and its Fall is rolled.
        if (state.JumpFall is { } falling && state.InProgress is null && state.MineStop is null)
        {
            Require(e is JumpMissed miss && miss.Model == falling.Model, "A model whose jump failed falls into the gap.");
            return;
        }
        if (state.MustEndActivation && state.PitFall is { } gap)
        {
            Require(e is ModelFell fell && fell.Model == gap.Model, "A model that fell 3\" or more makes its Injury Roll.");
            return;
        }

        // A failed Risky roll or RELOAD ends a commanded model's ACTION, not the activation it was lent.
        if (e is CommandEnded && state.Commanded is not null && (state.MustEndActivation || state.ReloadEnds))
        {
            return;
        }

        if (state.MustEndActivation)
        {
            // Roster stage R5k (U116): first the player of a model with a Talisman left is asked whether it uses one.
            if (state.Pending is { Kind: DecisionKind.UseTalisman })
            {
                Require(e is TalismanUsed used && used.Model == state.ActiveModel
                    || e is ActivationEnded { Reason: ActivationEndReason.RiskyFailure } declined && declined.Model == state.ActiveModel,
                    "After a failed Risky roll the model either uses a Talisman or its activation ends.");
                return;
            }
            if (TalismanReady(state, state.ActiveModel))
            {
                Require(e is DecisionRequested { Kind: DecisionKind.UseTalisman } asked && asked.Seat == state.FindModel(state.ActiveModel!.Value)!.Seat,
                    "A model with a Talisman left is asked whether it uses one after a failed Risky roll.");
                return;
            }
            Require(e is ActivationEnded { Reason: ActivationEndReason.RiskyFailure } lost && lost.Model == state.ActiveModel,
                "A failed Risky roll ends the activation at once.");
            return;
        }

        if (state.Called is not null && state.ActiveModel is { } caller)
        {
            Require(e is ActivationEnded { Reason: ActivationEndReason.Spell } silent && silent.Model == caller, "Hold Your Fire! and Voice of God end the activation.");
            return;
        }

        if (state.ReloadEnds)
        {
            Require(e is ActivationEnded { Reason: ActivationEndReason.Reload } reloaded && reloaded.Model == state.ActiveModel,
                "An attack with a RELOAD weapon ends the activation once its ACTION is done.");
            return;
        }

        if (FreeAttackDue(state) is { } due)
        {
            Require(e is MeleeAttackDeclared { FreeFight: true } next && next.Attacker == due.Attacker,
                "A free attack's CLEAVE attacks are made one after another.");
            return;
        }

        foreach (var seat in new[] { Seat.One, Seat.Two })
        {
            var s = state.SeatFor(seat);
            if (s.MustFlee)
            {
                Require(e is WarbandFled { Reason: FledReason.FailedWhileShaken } fled && fled.Seat == seat, "A Shaken warband that fails its Morale Check flees.");
                return;
            }
            if (s.MoraleChecked && s.MoraleOutcome == SuccessOutcome.Success && s.Shaken)
            {
                Require(e is WarbandRecovered recovered && recovered.Seat == seat, "A Shaken warband that passes its Morale Check recovers.");
                return;
            }
            if (s.MoraleChecked && s.MoraleOutcome == SuccessOutcome.Failure && !s.Shaken && !s.Fled && state.Pending is null)
            {
                Require(e is DecisionRequested { Kind: DecisionKind.FailedMorale } asked && asked.Seat == seat,
                    "A warband that fails its Morale Check chooses at once between becoming Shaken and Sounding the Retreat.");
                return;
            }
        }

        if (state.Phase == Phase.Activation && state.ActiveModel is { } active && state.Pending is null && state.InProgress is null
            && state.Retreat is null && state.MineStop is null && state.Explosions.IsEmpty && Board.ScenarioOf(state) is not null && state.FindModel(active) is { } model && model.Status != ModelStatus.Standing)
        {
            // Abyssal Claws (U246): the activation of the retreater they struck ends only once they have been asked about.
            if (state.ClawsOwed is not null)
            {
                Require(e is not ActivationEnded, "Abyssal Claws' player is asked before the activation ends.");
                return;
            }
            // What their move set off (battlekit's question, a Bursting Gut) comes before that end too.
            if (e is DecisionRequested { Kind: DecisionKind.Gear or DecisionKind.Burst })
            {
                return;
            }
            // Rules 1.1 (U153): a commanded Chain Fiend taken Down: the caster goes on.
            if (state.Commanded is { Order: not null } fallen && fallen.Fiend == active)
            {
                Require(e is CommandEnded ended && ended.Fiend == active, "A commanded Chain Fiend taken Down gives the activation back to its caster.");
                return;
            }
            // Armoured Train (U193): a model that escaped with its crate just ends.
            if (Scenarios.ArmouredTrain.Escaped(state, active))
            {
                Require(e is ActivationEnded left && left.Model == active, "A model that escaped ends its activation.");
                return;
            }
            // Rules 1.1 (U200): held Down, it cannot stand up; its player ends the activation.
            if (PerkRules.HeldDown(state, active))
            {
                return;
            }
            if (state.Actions == ActionsTaken.None && !state.MovementHalved)
            {
                // U30: a Down model stands up as soon as its activation starts.
                // Don't Breathe (U179): the gas is breathed as the activation starts, before the model stands up.
                Require(e is ModelStoodUp up && up.Model == active || e is GasBreathed breathed && breathed.Model == active && Scenarios.DontBreathe.Breathes(state, model),
                    "A Down model stands up as soon as it activates.");
            }
            else
            {
                // Taken Down or Out of Action by a free attack during its own Retreat: the activation ends (p. 49).
                Require(e is ActivationEnded { Reason: ActivationEndReason.TakenDown } down && down.Model == active,
                    "A model taken Down during its own activation ends it.");
            }
            return;
        }

        if (state.InProgress is { Stage: RollStage.Scatter } && state.Pending is null)
        {
            // Roster stage R4c (U103): a missed SCATTER attack scatters at once, or misses when it has nowhere to land.
            Require(e is DecisionRequested { Kind: DecisionKind.ChooseScatterPoint } or ScatterMissed, "A missed SCATTER attack scatters at once.");
            return;
        }

        if (MarkerOfferOwed(state) is { } owed)
        {
            Require(e is DecisionRequested offer && offer.Kind == owed.Kind && offer.Seat == owed.Seat,
                "The opponent must be asked about Blood Markers before this roll.");
        }
    }

    // The match is over once a warband has fled, a warband has no model left on the battlefield, or the final turn
    // has ended. MatchEnded with this reason is then the only event that can follow.
    internal static OutcomeReason? TerminalReason(MatchState state)
    {
        if (state.Phase is Phase.None or Phase.PreGame or Phase.Ended)
        {
            return null;
        }
        if (state.One.Fled || state.Two.Fled)
        {
            return OutcomeReason.OpponentFled;
        }
        var scenario = Board.ScenarioOf(state);
        if (scenario is not null && Fighting(state)
            && (!HasModelOnBattlefield(state, Seat.One) || !HasModelOnBattlefield(state, Seat.Two)))
        {
            return OutcomeReason.AllEnemiesOutOfAction;
        }
        if (state.Phase == Phase.Morale && state.TurnEnded && state.Turn >= state.FinalTurn && !LengthRollOwed(state) && !BunkersOwed(state))
        {
            return scenario is null ? OutcomeReason.FinalTurnComplete : OutcomeReason.VictoryPoints;
        }
        return null;
    }

    // When a warband can lose its last model: the Activation Phase, and in Dragon Hunt the Morale Phase, where the Dragon may
    // still act.
    private static bool Fighting(MatchState state) =>
        state.Phase == Phase.Activation || DragonHunt.Is(state.Setup) && state.Phase == Phase.Morale && !state.TurnEnded;

    // Decide asks the opponent about Blood Markers whenever the model whose markers count has any and nobody has been
    // asked yet for this roll (pp. 27-28): before a Success Roll the rolling model's opponent, before an Injury Roll
    // the attacker (never on a friendly-fire injury, U52).
    internal static PendingDecision? OfferOwed(MatchState state) => MarkerOfferOwed(state);

    private static PendingDecision? MarkerOfferOwed(MatchState state)
    {
        if (state.Pending is not null || state.Foreseen is not null || state.InProgress is not { MarkersAsked: false } progress || state.FindModel(progress.Actor) is not { } actor || PerkRules.Burning(state, progress) || PerkRules.Floats(state, progress))
        {
            return null;
        }
        // Rules 1.1 (U142): whether a Bodyguard takes the hit comes first, then the markers of the model that is hit.
        if (!Guards(state).IsEmpty)
        {
            return new PendingDecision(DecisionKind.Bodyguard, state.FindModel(progress.Target!.Value)!.Seat);
        }
        // Rules 1.1 (U145): the model's own player may spend its Blessing Markers before the opponent's Blood Marker offer,
        // on its own Success Roll as on an Injury Roll against it.
        if (BlessedModel(state) is { } blessed)
        {
            return new PendingDecision(DecisionKind.SpendBlessings, blessed.Seat);
        }
        // Rules 1.1 (U151): then a spell the rolling model may cast before its own roll (Black Heart, Blood Magic).
        if (OfferedSpell(state) is not null)
        {
            return new PendingDecision(DecisionKind.CastSpell, actor.Seat);
        }
        // Rules 1.1 (U152): then Blessing of the Serpent Moon, by the model an Injury Roll is against.
        if (MoonOffered(state) is { } moonlit)
        {
            return new PendingDecision(DecisionKind.SerpentMoon, moonlit.Seat);
        }
        if (progress.Stage is RollStage.DashRoll or RollStage.ShotRoll or RollStage.FightRoll or RollStage.ClimbRoll or RollStage.DiveRoll or RollStage.HatredRoll or RollStage.TreatRoll or RollStage.GearRoll or RollStage.SelfRoll && actor.Markers > 0
            && !(progress.Stage == RollStage.ShotRoll && ShotsIgnoreMarkers(state, actor.Id)))
        {
            return new PendingDecision(DecisionKind.SpendMarkersOnSuccessRoll, actor.Seat.Opponent());
        }
        if (progress.Stage == RollStage.InjuryRoll && !progress.FriendlyFire && progress.Target is { } target
            && state.FindModel(target) is { Markers: > 0 })
        {
            return new PendingDecision(DecisionKind.SpendMarkersOnInjuryRoll, actor.Seat);
        }
        return null;
    }

    // Each round is checked again here and the winner is read from the last round's dice, so a log cannot name a
    // different winner than its dice show. The roll-off must be one the sequence calls for at this point.
    private static MatchState OnRollOffResolved(MatchState state, RollOffResolved e)
    {
        var rounds = e.Rounds;
        Require(!rounds.IsDefaultOrEmpty && rounds.All(r => r is not null && r.SeatOne is >= 1 and <= 6 && r.SeatTwo is >= 1 and <= 6),
            "A roll-off has at least one round of two D6.");
        Require(rounds.Take(rounds.Length - 1).All(r => r.IsTie) && !rounds[^1].IsTie, "Every round but the last is a tie, and the last is not.");
        var winner = rounds[^1].SeatOne > rounds[^1].SeatTwo ? Seat.One : Seat.Two;
        Require(e.Winner == winner, "The winner is the seat with the higher die in the last round.");
        switch (e.Purpose)
        {
            case RollOffPurpose.DeploymentZone:
                Require(state.Phase == Phase.PreGame && state.Pending is null && !TrenchWarfare.Rules(state.Setup), "The deployment-zone roll-off comes first, before Deployment.");
                break;
            case RollOffPurpose.Roles when SupplyRaid.Is(state.Setup):
                Require(state.Phase == Phase.Deployment && state.Pending is null && state.Raid is null && state.One.ZoneId is not null
                    && SupplyRaid.AttackerBySize(state) is null, "In Supply Raid equal warbands roll off for the roles, after the zones are chosen.");
                break;
            case RollOffPurpose.Terrain:
                Require(state.Phase == Phase.PreGame && state.Pending is null && state.TerrainRound is null && state.Setup?.Scenario is { Kit.IsEmpty: false },
                    "The terrain roll-off comes first, on a map whose terrain the players place.");
                break;
            case RollOffPurpose.Craters:
                Require(state.Phase == Phase.Initiative && state.Pending is null && state.CratersOwed, "The Deep Craters roll-off comes after the event is rolled.");
                break;
            case RollOffPurpose.Reinforcements:
                Require(state.Phase == Phase.Initiative && state.Pending is null && Reinforcements.Owed(state) && state.Reinforcing.Wave is null,
                    "The reinforcements roll-off is made once, at the start of each Turn.");
                break;
            case RollOffPurpose.Roles:
                Require(state.Phase == Phase.PreGame && state.Pending is null && TrenchWarfare.Rules(state.Setup) && state.Attacker is null,
                    "In Trench Warfare the roles roll-off comes first, before Deployment.");
                break;
            case RollOffPurpose.DeploymentOrder:
                Require(state.Phase == Phase.Deployment && state.Pending is null && state.One.ZoneId is not null && state.DeploymentFirst is null
                    && TurnRules.WarbandSize(state, Seat.One) == TurnRules.WarbandSize(state, Seat.Two),
                    "The deployment-order roll-off happens once, after the zones are chosen, and only between equal warbands.");
                break;
            case RollOffPurpose.Initiative:
                Require(state.Phase == Phase.Initiative && state.Pending is null && state.InitiativeHolder is null
                    && TurnRules.InitiativeCount(state, Seat.One) == TurnRules.InitiativeCount(state, Seat.Two),
                    "The Initiative roll-off happens once per turn, and only when both sides count the same models.");
                break;
            default:
                throw new InvalidEventException("Unknown roll-off purpose.");
        }
        return state with { RollOff = new RollOffResult(e.Purpose, winner) };
    }

    private static MatchState OnDecisionRequested(MatchState state, DecisionRequested e)
    {
        Require(state.Pending is null, "A decision is already pending.");
        switch (e.Kind)
        {
            case DecisionKind.ChooseDeploymentZone:
                Require(state.Phase == Phase.Deployment && state.One.ZoneId is null, "Zones are chosen once, at the start of Deployment.");
                Require(state.RollOff == new RollOffResult(RollOffPurpose.DeploymentZone, e.Seat), "The winner of the deployment-zone roll-off chooses the zone.");
                state = state with { RollOff = null };
                break;
            case DecisionKind.ChooseAttacker when SupplyRaid.Is(state.Setup):
                Require(state.Phase == Phase.Deployment && state.Raid is null && state.One.ZoneId is not null, "The Supply Raid roles are chosen once, after the zones.");
                Require(state.RollOff == new RollOffResult(RollOffPurpose.Roles, e.Seat), "The winner of the roles roll-off chooses who attacks.");
                state = state with { RollOff = null };
                break;
            case DecisionKind.ChooseAttacker:
                Require(state.Phase == Phase.Deployment && state.Attacker is null && state.One.ZoneId is null, "The roles are chosen once, at the start of Deployment.");
                Require(state.RollOff == new RollOffResult(RollOffPurpose.Roles, e.Seat), "The winner of the roles roll-off chooses who attacks.");
                state = state with { RollOff = null };
                break;
            case DecisionKind.ChooseFirstActivation:
                Require(state.Phase == Phase.Initiative && state.InitiativeHolder == e.Seat && state.FirstActivator is null,
                    "Only the Initiative holder chooses who activates first.");
                break;
            case DecisionKind.ChooseMoraleOrder:
                Require(state.Phase == Phase.Morale && state.InitiativeHolder == e.Seat && state.MoraleFirst is null
                    && TurnRules.MoraleRemaining(state).Count == 2, "Morale order is chosen only when both warbands must check.");
                break;
            case DecisionKind.FailedMorale:
                var s = state.SeatFor(e.Seat);
                Require(state.Phase == Phase.Morale && s.MoraleChecked && s.MoraleOutcome == Dice.SuccessOutcome.Failure && !s.Shaken,
                    "Only a failed, not-yet-Shaken warband chooses how to answer."); 
                break;
            case DecisionKind.SpendMarkersOnSuccessRoll:
                var rolling = state.InProgress;
                Require(rolling is { Stage: RollStage.DashRoll or RollStage.ShotRoll or RollStage.FightRoll or RollStage.ClimbRoll or RollStage.DiveRoll or RollStage.HatredRoll or RollStage.TreatRoll or RollStage.GearRoll or RollStage.SelfRoll, MarkersAsked: false }
                    && state.FindModel(rolling.Actor) is { Markers: > 0 } holder
                    && holder.Seat.Opponent() == e.Seat, "Only the rolling model's opponent may spend its markers, once, before a Success Roll.");
                Require(!(rolling!.Stage == RollStage.ShotRoll && ShotsIgnoreMarkers(state, rolling.Actor)), "No BLOOD MARKERS are spent on the Ranged Attacks of a model with Absolute Faith.");
                state = state with { InProgress = rolling! with { MarkersAsked = true } };
                break;
            case DecisionKind.SpendMarkersOnInjuryRoll:
                var injuring = state.InProgress;
                // U52: nobody spends a friendly model's markers on a forced shot's Injury Roll.
                Require(injuring is { Stage: RollStage.InjuryRoll, MarkersAsked: false, FriendlyFire: false, Target: { } victim }
                    && state.FindModel(injuring.Actor) is { } shooter && shooter.Seat == e.Seat
                    && state.FindModel(victim) is { Markers: > 0 }, "Only the attacker may spend the target's markers, once, before an Injury Roll.");
                state = state with { InProgress = injuring! with { MarkersAsked = true } };
                break;
            case DecisionKind.ChooseScatterPoint:
                // Roster stage R4c (U103): the attacker's opponent picks where a missed SCATTER attack lands, when it can land.
                var scattering = state.InProgress;
                Require(scattering is { Stage: RollStage.Scatter } && state.FindModel(scattering.Actor) is { } thrower && thrower.Seat.Opponent() == e.Seat
                    && Board.HasScatterPoint(state, scattering), "The attacker's opponent picks where a missed SCATTER attack lands, when it can land somewhere.");
                break;
            case DecisionKind.LayMines:
                Require(TrenchWarfare.Rules(state.Setup) && state.Phase == Phase.Deployment && state.Attacker is { } attacking && attacking.Opponent() == e.Seat
                    && !state.MinesLaid && state.DeploymentFirst is null, "The defender sets up the Mine Markers once, after the roles are chosen and before deployment.");
                break;
            case DecisionKind.FreeFight:
                Require(state.Retreat is { Closed: false } retreat && state.InProgress is null && state.Phase == Phase.Activation
                    && state.FindModel(retreat.Model) is { } retreater && retreater.Seat.Opponent() == e.Seat
                    && Board.FreeFighters(state, retreat).Count > 0, "Free attacks are offered to the opponent of a retreating model while someone can still attack.");
                break;
            case DecisionKind.UseTalisman:
                Require(state.MustEndActivation && TalismanReady(state, state.ActiveModel) && state.FindModel(state.ActiveModel!.Value)!.Seat == e.Seat,
                    "Only the player of an active model with a Talisman left is asked, after its failed Risky roll.");
                break;
            case DecisionKind.Bodyguard:
                Require(!Guards(state).IsEmpty && state.FindModel(state.InProgress!.Target!.Value)!.Seat == e.Seat,
                    "Only the player of a model hit with a Bodyguard friend within 1\" is asked whether the Bodyguard takes the hit.");
                break;
            case DecisionKind.SpendBlessings:
                Require(BlessedModel(state) is { } blessing && blessing.Seat == e.Seat,
                    "Only the player of a model with BLESSING MARKERS is asked, once, before its own roll or one against it.");
                break;
            case DecisionKind.Perversion:
                Require(state.PervertOwed is { } owedSin && state.FindModel(owedSin.Model)!.Seat.Opponent() == e.Seat,
                    "Only the opponent of a DEMONIC model just given BLOOD MARKERS is asked whether SIN MARKERS come off instead.");
                break;
            case DecisionKind.CastSpell:
                Require(OfferedSpell(state) is not null && state.FindModel(OfferedCaster(state)!.Value)!.Seat == e.Seat,
                    "Only the player of a model with Black Heart, Blood Magic or Shadow-walker it can pay for is asked, once, before its roll or Retreat.");
                break;
            case DecisionKind.SerpentMoon:
                Require(MoonOffered(state) is { } moonModel && moonModel.Seat == e.Seat,
                    "Only the player of a model with Blessing of the Serpent Moon it can pay for is asked, once, before an Injury Roll against it.");
                break;
            case DecisionKind.FiendOrder:
                Require(state.Commanded is { Order: null } commanding && state.FindModel(commanding.Caster)!.Seat == e.Seat,
                    "Only the Slavemaster's player is asked for the Chain Fiend's command, once the spell is cast.");
                break;
            case DecisionKind.PuppetMove:
                Require(state.Puppet is { Die: > 0 } puppet && state.FindModel(puppet.Priest)!.Seat == e.Seat,
                    "Only the Puppet Master's player is asked where the model goes, once the D6 is rolled.");
                break;
            case DecisionKind.VanishTo:
                Require(state.Vanishing is { } vanisher && state.FindModel(vanisher)!.Seat == e.Seat,
                    "Only the player of a model that cast Left-Hand Path is asked where it reappears.");
                break;
            case DecisionKind.OracleCloak:
                Require(CloakOffered(state) is { } cloaked && cloaked.Seat == e.Seat,
                    "Only the player of a model with Oracle Beast Cloak it can pay for is asked, once a roll for it is rolled.");
                break;
            case DecisionKind.TooProud:
                Require(ProudOffered(state) is { } proud && proud.Seat == e.Seat,
                    "Only the player of a model with Too Proud to Fall it can pay for is asked, once a roll would take it Down.");
                break;
            case DecisionKind.PlaceCache:
                Require(SupplyRaid.Is(state.Setup) && state.Phase == Phase.Deployment && state.DeploymentFirst is null && state.Raid is { } placing
                    && SupplyRaid.NextCachePlacer(placing) == e.Seat, "The Supply Caches are set up alternately, the defender first, before deployment.");
                break;
            case DecisionKind.Reinforce:
                Require(Reinforcements.Uses(state.Setup) && state.Phase == Phase.Initiative && Reinforcements.NextReinforcer(state) == e.Seat,
                    "Reinforcements are set up alternately at the start of the Turn, the roll-off winner first.");
                break;
            case DecisionKind.TopPriority:
                Require(HighGround.Is(state.Setup) && state.Phase == Phase.Deployment && TurnRules.DeploymentDone(state)
                    && !state.SeatFor(e.Seat).PriorityChosen && (e.Seat == Seat.One || state.One.PriorityChosen),
                    "After deployment each player, seat One first, secretly picks a Top Priority Objective once.");
                break;
            case DecisionKind.PlaceTerrain:
                Require(state.TerrainRound is { } terrainTurn && terrainTurn.Next == e.Seat, "Only the player whose turn it is places the next piece of terrain.");
                break;
            case DecisionKind.PlaceCrater:
                Require(state.CraterRound is { } craterTurn && craterTurn.Next == e.Seat, "Only the player whose turn it is places the next Crater Marker.");
                break;
            case DecisionKind.Gear:
                Require((GearRules.Asked(state) ?? GearRules.Preparing(state)) is { } geared && state.FindModel(geared.Model)!.Seat == e.Seat, "Only the player whose battlekit asks is asked.");
                state = GearRules.Ask(state);
                break;
            case DecisionKind.PlaceShrine:
                Require(ShrineOwed(state) is { } shrineOwner && shrineOwner.Seat == e.Seat, "Only the player of a model with a Field Shrine is asked where it goes, once the model is deployed.");
                break;
            case DecisionKind.ForbiddenPleasures:
                Require(PleasureGiver(state) is { } giver && giver.Seat == e.Seat, "Only the player of a model with Forbidden Pleasures is asked, before deployment.");
                break;
            case DecisionKind.HuntPicks:
                Require(HuntForHeroes.Is(state.Setup) && state.Phase == Phase.Deployment && TurnRules.DeploymentDone(state)
                    && !state.SeatFor(e.Seat).HuntPicked && (e.Seat == Seat.One || state.One.HuntPicked),
                    "After deployment each player, seat One first, secretly names its Marks and its Asset.");
                break;
            case DecisionKind.SplitTarget:
                Require(SplitOffered(state) && state.FindModel(state.InProgress!.Actor)!.Seat == e.Seat,
                    "Only the player of a Temporal Assassin whose Charge Bonus is rolled, before its first Fight, is asked whether it splits through time.");
                break;
            case DecisionKind.SplitPlace:
                Require(SplitPlaceOwed(state) && state.FindModel(state.Split!.Model)!.Seat == e.Seat,
                    "Only the player of a Temporal Assassin whose Fight with its first target is over is asked where it reappears.");
                break;
            case DecisionKind.DivingCharge:
                Require(state.InProgress is { Stage: RollStage.ChargeMove, DiveAsked: false } diving && state.FindModel(diving.Actor) is { } diver && diver.Seat == e.Seat
                    && DiveOffered(state), "Only the player of a charge jumping down 3\" or more into contact is asked whether it is a Diving Charge.");
                break;
            case DecisionKind.Burst:
                Require(!state.GutsOwed.IsDefaultOrEmpty && state.FindModel(state.GutsOwed[0])!.Seat == e.Seat,
                    "Only the player of a Bursting Gut an enemy just ended a move within 3\" of is asked.");
                break;
            case DecisionKind.ClawMove:
                Require(state.ClawsOwed is { } clawer && state.FindModel(clawer.Model)!.Seat == e.Seat,
                    "Only the player of a model whose Abyssal Claws just took a target Down or Out of Action is asked.");
                break;
            case DecisionKind.TimeSlip:
                Require(state.SlipOwed is { } slipper && state.FindModel(slipper)!.Seat == e.Seat,
                    "Only the player of a model with Time Slip is asked, once an attack at it failed.");
                break;
            case DecisionKind.CarryOnCharge:
                Require(state.InProgress is { Stage: RollStage.ChargeCarryOn } carrying && state.FindModel(carrying.Actor) is { } charging && charging.Seat == e.Seat,
                    "Only the charging model's player is asked whether its charge carries on.");
                break;
            case DecisionKind.ChooseFriendlyTarget:
                Require(state.InProgress is { Stage: RollStage.TargetChoice } choosing
                    && state.FindModel(choosing.Actor) is { } chooser && chooser.Seat == e.Seat, "Only the shooter chooses which of its own models is shot.");
                break;
            default:
                throw new InvalidEventException("Unknown decision kind.");
        }
        return state with { Pending = new PendingDecision(e.Kind, e.Seat) };
    }

    private static MatchState OnZoneChosen(MatchState state, DeploymentZoneChosen e)
    {
        Require(state.Pending == new PendingDecision(DecisionKind.ChooseDeploymentZone, e.Seat), "No zone choice is pending for that seat.");
        var zones = state.Setup!.ZoneIds;
        Require(zones.Contains(e.ZoneId), "Unknown deployment zone.");
        var other = zones[0] == e.ZoneId ? zones[1] : zones[0];
        var next = TurnRules.WithSeat(state, e.Seat, state.SeatFor(e.Seat) with { ZoneId = e.ZoneId });
        next = TurnRules.WithSeat(next, e.Seat.Opponent(), next.SeatFor(e.Seat.Opponent()) with { ZoneId = other });
        return next with { Pending = null };
    }

    private static MatchState OnDeploymentOrderSet(MatchState state, DeploymentOrderSet e)
    {
        Require(state.Phase == Phase.Deployment && state.Pending is null && state.One.ZoneId is not null && state.DeploymentFirst is null,
            "Deployment order is set once, after the zones are chosen.");
        Require(!SupplyRaid.Is(state.Setup) || state.Raid is { AttackerExtra: > 0 }, "In Supply Raid the caches and the attacker's D3 come before deployment.");
        Require(!DontBreathe.Is(state.Setup) || state.GasExtra > 0, "In Don't Breathe the attacker's D3 comes before deployment.");
        // Trench Warfare: the attacker deploys first (p. 162).
        if (state.Attacker is { } attacker)
        {
            Require(state.RollOff is null && e.First == attacker, "In Trench Warfare the attacker deploys first.");
            Require(state.MinesLaid, "In Trench Warfare the defender sets up the Mine Markers before deployment.");
            return state with { DeploymentFirst = e.First };
        }
        // The warband with more models deploys first; equal warbands roll off and the winner starts (p. 152, R7).
        var one = TurnRules.WarbandSize(state, Seat.One);
        var two = TurnRules.WarbandSize(state, Seat.Two);
        if (one != two)
        {
            Require(state.RollOff is null && e.First == (one > two ? Seat.One : Seat.Two), "The warband with more models deploys first.");
        }
        else
        {
            Require(state.RollOff == new RollOffResult(RollOffPurpose.DeploymentOrder, e.First), "Equal warbands roll off, and the winner deploys first.");
        }
        return state with { DeploymentFirst = e.First, RollOff = null };
    }

    private static MatchState OnModelDeployed(MatchState state, ModelDeployed e)
    {
        Require(state.Phase == Phase.Deployment && state.Pending is null, "Models are deployed during Deployment.");
        Require(TurnRules.NextDeployer(state) == e.Seat, "It is not that seat's turn to deploy.");
        var model = state.FindModel(e.Model);
        Require(model is not null && model.Seat == e.Seat && !model.Deployed, "That model cannot be deployed by that seat.");
        Require(Reinforcements.MayDeploy(state, model!), "The scenario's deployment cap leaves that model for the reinforcements.");
        if (Board.ScenarioOf(state) is null)
        {
            Require(e.Position is null, "Without a battlefield a model has no position.");
        }
        else
        {
            Require(e.Position is { } at && Board.CheckPlacement(state, e.Seat, model!, at).IsLegal, "A model must be set up at a legal point in its zone.");
        }
        // Roster stage R5f (U110): a model with a Shovel set up on Open terrain is dug in there.
        var dug = e.Position is { } start && state.Setup!.ProfileOf(e.Model)!.DigsIn && Board.OnOpenTerrain(state, start) ? e.Position : null;
        return TurnRules.WithModel(state, model! with { Deployed = true, Position = e.Position, DugInAt = dug, BlessingMarkers = Math.Max(model!.BlessingMarkers, state.Setup!.ProfileOf(e.Model)?.Blessed ?? 0) }) with { LastDeployer = e.Seat };
    }

    private static MatchState OnPhaseEntered(MatchState state, PhaseEntered e)
    {
        Require(state.Pending is null, "A decision is pending.");
        switch ((state.Phase, e.Phase))
        {
            case (Phase.PreGame, Phase.Deployment):
                // Don't Breathe (U179): with unequal warbands the roles need no roll-off.
                Require(state.RollOff is { Purpose: RollOffPurpose.DeploymentZone or RollOffPurpose.Roles }
                    || (DontBreathe.Is(state.Setup) && DontBreathe.AttackerBySize(state) is not null), "Deployment starts after the deployment-zone (or roles) roll-off.");
                break;
            case (Phase.Initiative, Phase.Activation):
                Require(state.FirstActivator is not null, "Nobody has chosen who activates first.");
                break;
            case (Phase.Activation, Phase.Morale):
                Require(state.ActiveModel is null && TurnRules.NextActivator(state) is null, "Models still have to activate.");
                break;
            default:
                throw new InvalidEventException($"Cannot go from {state.Phase} to {e.Phase}.");
        }
        return state with { Phase = e.Phase };
    }

    private static ModelState GreedyBlessings(MatchState state, ModelState model) =>
        state.Setup?.ProfileOf(model.Id)?.GreedyHearts == true
            ? model with { BlessingMarkers = Math.Min(BloodMarkers.Max, model.BlessingMarkers + state.Models.Count(o => o.Seat != model.Seat && state.Setup.ProfileOf(o.Id)?.Valuable == true)) }
            : model;

    private static MatchState OnTurnStarted(MatchState state, TurnStarted e)
    {
        Require(e.Turn == state.Turn + 1, "Turns count up by one.");
        Require(e.Turn <= state.FinalTurn, "The match has no more turns.");
        if (state.Phase == Phase.Deployment)
        {
            Require(state.Turn == 0 && TurnRules.DeploymentDone(state) && state.Pending is null, "Deployment is not finished.");
            Require(!HighGround.Is(state.Setup) || (state.One.PriorityChosen && state.Two.PriorityChosen), "Both Top Priority Objectives are picked before the first Turn.");
            Require(!HuntForHeroes.Is(state.Setup) || (state.One.HuntPicked && state.Two.HuntPicked), "Both players name their Marks and Asset before the first Turn.");
        }
        else
        {
            Require(state.Phase == Phase.Morale && state.TurnEnded, "A new turn starts only after the previous one ended.");
        }
        // Rules 1.1 (U145): Greedy Hearts: as deployment ends, 1 BLESSING MARKER per enemy model worth 150 ducats or more.
        var models = state.Phase == Phase.Deployment ? state.Models.Select(m => GreedyBlessings(state, m)).ToImmutableArray() : state.Models;
        return state with
        {
            Turn = e.Turn,
            TurnEnded = false,
            RelicClaims = [],
            BlownThisTurn = [],
            Models = models.Select(m => m with { ActivatedThisTurn = false }).ToImmutableArray(),
            One = state.One with { MoraleChecked = false, MoraleOutcome = null },
            Two = state.Two with { MoraleChecked = false, MoraleOutcome = null },
            Phase = Phase.Initiative,
            InitiativeHolder = null,
            FirstActivator = null,
            LastActivator = null,
            MoraleFirst = null,
        };
    }

    private static MatchState OnInitiativeDetermined(MatchState state, InitiativeDetermined e)
    {
        Require(state.Phase == Phase.Initiative && state.InitiativeHolder is null && state.Pending is null, "Initiative is decided once per turn.");
        var one = TurnRules.InitiativeCount(state, Seat.One);
        var two = TurnRules.InitiativeCount(state, Seat.Two);
        Require(e.CountSeatOne == one && e.CountSeatTwo == two, "Counts do not match the state.");
        if (one != two)
        {
            Require(state.RollOff is null && e.Holder == (one < two ? Seat.One : Seat.Two), "The seat with fewer models holds the Initiative.");
        }
        else
        {
            Require(state.RollOff == new RollOffResult(RollOffPurpose.Initiative, e.Holder), "On equal counts the Initiative roll-off decides who holds it.");
        }
        return state with { InitiativeHolder = e.Holder, RollOff = null };
    }

    private static MatchState OnFirstActivationChosen(MatchState state, FirstActivationChosen e)
    {
        Require(state.Phase == Phase.Initiative && state.Pending is { Kind: DecisionKind.ChooseFirstActivation }, "No choice of first activator is pending.");
        Require(Enum.IsDefined(e.FirstActivator), "Unknown seat.");
        return state with { FirstActivator = e.FirstActivator, Pending = null };
    }

    private static MatchState OnActivationStarted(MatchState state, ActivationStarted e)
    {
        Require(state.Phase == Phase.Activation && state.Pending is null && state.ActiveModel is null, "An activation cannot start now.");
        Require(TurnRules.NextActivator(state) == e.Seat, "It is not that seat's turn to activate.");
        var model = state.FindModel(e.Model);
        Require(model is not null && model.Seat == e.Seat && TurnRules.MayActivate(state, model), "That model cannot activate.");
        // Rules 1.1 (U144): a model with any INFECTION MARKERS gains 1 more as it activates (up to 6).
        var started = TurnRules.WithModel(state, model! with
        {
            ActivatedThisTurn = true,
            InfectionMarkers = model.InfectionMarkers > 0 ? Math.Min(BloodMarkers.Max, model.InfectionMarkers + 1) : 0,
            // Rules 1.1 (U150): Beacon of Corruption and Totemic.
            SinMarkers = Math.Min(BloodMarkers.Max, model.SinMarkers + SinsOnActivation(state, model)),
        }) with
        {
            ActiveModel = e.Model,
            LastActivator = e.Seat,
            Actions = ActionsTaken.None,
            Aiming = false,
            CounterCharging = false,
            MovementHalved = false,
            Boost = null,
            Struck = null,
            Called = null,
            CalledNow = false,
            Together = null,
            ActionsAtCharge = ActionsTaken.None,
            Split = null,
            SpellsCast = [],
        };
        // Rules 1.1 Call of the Flesh (U187): the first enemy model to activate after it is cast answers it.
        if (state.Lure is { } lure && state.FindModel(lure) is { } luring && luring.Seat != e.Seat)
        {
            started = started with { Lure = null, Lured = e.Model, Spurned = started.Spurned.Add((e.Model, lure)) };
        }
        // Hateful (U125): a standing Hateful model must charge (a Down one once it has stood up: OnModelStoodUp).
        var activated = started.FindModel(e.Model)!;
        return started with { MustCharge = Board.LureCharge(started, activated) ?? Board.HatefulTarget(started, activated) };
    }

    private static MatchState OnActivationEnded(MatchState state, ActivationEnded e)
    {
        Require(state.Phase == Phase.Activation && state.ActiveModel == e.Model, "That model is not the one activating.");
        Require(Enum.IsDefined(e.Reason), "Unknown end reason.");
        // A Talisman's player may let the activation end instead of using one (roster stage R5k).
        var declined = state.Pending is { Kind: DecisionKind.UseTalisman } && e.Reason == ActivationEndReason.RiskyFailure;
        Require(state.InProgress is null && (state.Pending is null || declined) && state.Retreat is null && state.MineStop is null, "An action is still being resolved.");
        if (e.Reason == ActivationEndReason.TakenDown)
        {
            Require(state.FindModel(e.Model)!.Status != ModelStatus.Standing, "An activation ends as taken Down only when the model is Down or Out of Action.");
        }
        if (e.Reason == ActivationEndReason.RiskyFailure)
        {
            Require(state.MustEndActivation, "An activation ends for a failed Risky roll only after one.");
        }
        if (e.Reason == ActivationEndReason.Reload)
        {
            Require(state.ReloadEnds, "An activation ends for RELOAD only after an attack with a RELOAD weapon.");
        }
        // Rules 1.1 (U223): an Ammunition Sacrament lasts until its model's next activation ends.
        if (state.FindModel(e.Model) is { } blest && (blest.GearOn & GearRules.Sacraments) != 0)
        {
            state = TurnRules.WithModel(state, blest with { GearOn = blest.GearOn & ~GearRules.Sacraments });
        }
        if (state.Together is { } together)
        {
            state = state with { Together = null };
            state = state.FindModel(together) is { } friend && TurnRules.CanActivate(friend) ? state with { Called = together, CalledNow = true } : state;
        }
        return state with { Dragging = null, ActiveModel = null, Actions = ActionsTaken.None, MovementHalved = false, Boost = null, Struck = null, MustEndActivation = false, ReloadEnds = false, ShotWeapon = 0, Pending = null, Aiming = false, CounterCharging = false, MustCharge = null, ActionsAtCharge = ActionsTaken.None, Split = null, SpellsCast = [], ClawsOwed = null };
    }

    private static MatchState OnMoraleOrderSet(MatchState state, MoraleOrderSet e)
    {
        Require(state.Phase == Phase.Morale && state.MoraleFirst is null && TurnRules.MoraleRemaining(state).Count == 2,
            "Morale order is set only when both warbands must check.");
        Require(Enum.IsDefined(e.First), "Unknown seat.");
        if (e.Chosen)
        {
            Require(state.Pending is { Kind: DecisionKind.ChooseMoraleOrder }, "No choice of Morale order is pending.");
        }
        else
        {
            Require(state.Pending is null && e.First == state.InitiativeHolder, "The default order puts the Initiative holder first.");
        }
        return state with { MoraleFirst = e.First, Pending = null };
    }

    private static MatchState OnMoraleCheckRolled(MatchState state, MoraleCheckRolled e)
    {
        Require(state.Phase == Phase.Morale && state.Pending is null, "A Morale Check cannot be rolled now.");
        var remaining = TurnRules.MoraleRemaining(state);
        Require(remaining.Contains(e.Seat), "That warband does not need a Morale Check.");
        Require(remaining.Count == 1 || state.MoraleFirst == e.Seat, "It is not that warband's turn to check.");
        Require(e.ModelsDownOrOut == TurnRules.DownOrOut(state, e.Seat)
            && e.WarbandSize == TurnRules.WarbandSize(state, e.Seat)
            && e.WasShaken == state.SeatFor(e.Seat).Shaken, "Counts do not match the state.");
        Require(e.Check.Automatic == PerkRules.BannerFlies(state, e.Seat) && e.Check.NetDice == TurnRules.LeaderDice(state, e.Seat) && !e.Check.Risky, "The Morale Check's dice do not match the state.");
        var failed = e.Check.Outcome == Dice.SuccessOutcome.Failure;
        var seat = state.SeatFor(e.Seat) with
        {
            MoraleChecked = true,
            MoraleOutcome = failed ? Dice.SuccessOutcome.Failure : Dice.SuccessOutcome.Success,
            MustFlee = failed && e.WasShaken,
            MoraleDice = 0,
        };
        return TurnRules.WithSeat(state, e.Seat, seat);
    }

    private static MatchState OnWarbandShaken(MatchState state, WarbandShaken e)
    {
        Require(state.Pending == new PendingDecision(DecisionKind.FailedMorale, e.Seat), "No failed-Morale choice is pending for that warband.");
        return TurnRules.WithSeat(state, e.Seat, state.SeatFor(e.Seat) with { Shaken = true }) with { Pending = null };
    }

    private static MatchState OnWarbandRecovered(MatchState state, WarbandRecovered e)
    {
        var s = state.SeatFor(e.Seat);
        Require(state.Phase == Phase.Morale && s.Shaken && s.MoraleChecked && s.MoraleOutcome == Dice.SuccessOutcome.Success,
            "Only a Shaken warband that passed its check recovers.");
        return TurnRules.WithSeat(state, e.Seat, s with { Shaken = false });
    }

    private static MatchState OnWarbandFled(MatchState state, WarbandFled e)
    {
        var s = state.SeatFor(e.Seat);
        Require(state.Phase == Phase.Morale && s.MoraleChecked && s.MoraleOutcome == Dice.SuccessOutcome.Failure && !s.Fled,
            "Only a warband that failed its check can flee.");
        switch (e.Reason)
        {
            case FledReason.FailedWhileShaken:
                Require(s.Shaken && s.MustFlee && state.Pending is null, "Only a warband that failed while already Shaken flees without a choice.");
                break;
            case FledReason.SoundedRetreat:
                Require(!s.Shaken && state.Pending == new PendingDecision(DecisionKind.FailedMorale, e.Seat), "No retreat choice is pending.");
                break;
            default:
                throw new InvalidEventException("Unknown reason.");
        }
        return TurnRules.WithSeat(state, e.Seat, s with { Fled = true, MustFlee = false }) with { Pending = null };
    }

    private static MatchState OnTurnEnded(MatchState state, TurnEnded e)
    {
        Require(state.Phase == Phase.Morale && e.Turn == state.Turn && !state.TurnEnded && state.Pending is null
            && TurnRules.MoraleRemaining(state).Count == 0 && !state.One.Fled && !state.Two.Fled,
            "The turn cannot end yet.");
        Require(Board.ScenarioOf(state) is not { ObjectiveIds.Length: > 0 } || state.ScoredTurn == state.Turn, "The turn's Objectives have not been scored.");
        Require(!TrenchWarfare.Rules(state.Setup) || state.ScoredTurn == state.Turn, "The turn's trench sections have not been scored.");
        return state with { TurnEnded = true, ChargedThisTurn = [], ClawsUsed = [], CloaksUsed = [], Spurned = [], WorksUsed = [] };
    }

    private static MatchState OnMatchEnded(MatchState state, MatchEnded e)
    {
        Require(TerminalReason(state) == e.Reason, "The match ends only when that outcome has actually happened.");
        var scenario = Board.ScenarioOf(state);
        switch (e.Reason)
        {
            case OutcomeReason.OpponentFled:
                Require(e.Winner is { } w && state.SeatFor(w.Opponent()).Fled, "A winner by fleeing needs a warband that fled.");
                break;
            case OutcomeReason.FinalTurnComplete:
                Require(scenario is null && e.Winner is null && state.Phase == Phase.Morale && state.TurnEnded && state.Turn == state.Setup!.TurnLimit,
                    "The final turn is not complete.");
                break;
            case OutcomeReason.AllEnemiesOutOfAction when state.Phase == Phase.Initiative && Reinforcements.Uses(state.Setup):
                // Supply Raid (U176), Relic Hunt (U177): checked once the Turn's reinforcements are in.
                Require(e.Winner is { } raider && state.Reinforcing is { Wave: null } over && over.ReinforcedTurn == state.Turn && state.InitiativeHolder is null
                    && !OnBattlefieldNow(state, raider.Opponent()) && OnBattlefieldNow(state, raider),
                    "A winner by elimination needs a warband with no models on the battlefield once the reinforcements are in.");
                break;
            case OutcomeReason.AllEnemiesOutOfAction:
                Require(scenario is not null && e.Winner is { } victor && Fighting(state)
                    && !HasModelOnBattlefield(state, victor.Opponent()) && HasModelOnBattlefield(state, victor),
                    "A winner by elimination needs a warband with no models left on the battlefield.");
                break;
            case OutcomeReason.VictoryPoints:
                Require(scenario is not null && state.Phase == Phase.Morale && state.TurnEnded && state.Turn == state.FinalTurn
                    && !state.One.Fled && !state.Two.Fled && e.Winner == WinnerByPoints(state),
                    "The winner must be the warband with more Victory Points once the final turn is complete.");
                break;
            default:
                throw new InvalidEventException("Unknown outcome reason.");
        }
        return state with { Phase = Phase.Ended, Pending = null, InProgress = null, Retreat = null, Outcome = new MatchOutcome(e.Winner, e.Reason) };
    }

    // Supply Raid (U176): a warband with reinforcements still to come is not beaten while they wait.
    internal static bool HasModelOnBattlefield(MatchState state, Seat seat) =>
        OnBattlefieldNow(state, seat) || (Reinforcements.Uses(state.Setup) && Reinforcements.Reserves(state, seat).Any())
        || GearRules.Any(state, Gear.SecretPaths) && state.Models.Any(m => m.Seat == seat && GearRules.Waiting(state, m));

    internal static bool OnBattlefieldNow(MatchState state, Seat seat) =>
        state.Models.Any(m => m.Seat == seat && m.Deployed && m.Status != ModelStatus.OutOfAction);

    internal static Seat? WinnerByPoints(MatchState state) =>
        state.One.VictoryPoints == state.Two.VictoryPoints ? null : state.One.VictoryPoints > state.Two.VictoryPoints ? Seat.One : Seat.Two;

    // ---- M4: positions, movement, Ranged Attacks, Blood Markers, scoring ----

    private static ModelState Active(MatchState state, ModelId id, string what)
    {
        Require(Board.ScenarioOf(state) is not null, "This needs a battlefield.");
        Require(state.Phase == Phase.Activation && state.ActiveModel == id && state.Pending is null, $"{what} needs the active model and no pending decision.");
        var model = state.FindModel(id)!;
        Require(model.Status == ModelStatus.Standing && model.Position is not null, $"{what} needs a standing model on the table.");
        return model;
    }

    private static MatchState OnModelStoodUp(MatchState state, ModelStoodUp e)
    {
        Require(Board.ScenarioOf(state) is not null && state.Phase == Phase.Activation && state.ActiveModel == e.Model
            && state.Actions == ActionsTaken.None && !state.MovementHalved && state.InProgress is null, "A model stands up only at the start of its activation.");
        var model = state.FindModel(e.Model)!;
        Require(model.Status == ModelStatus.Down && model.Position is not null && !PerkRules.HeldDown(state, model.Id), "Only a Down model on the table that nothing holds down stands up.");
        // Roster stage R6c (U119): Frightening Speed keeps its Movement whole.
        var quick = state.Setup!.ProfileOf(e.Model)!.QuickToRise;
        Require(e.Quick == quick, "A model's Movement is halved when it stands up, unless it has Frightening Speed.");
        var stood = TurnRules.WithModel(state, model with { Status = ModelStatus.Standing }) with { MovementHalved = !quick };
        // Hateful (U125): standing up, it must then charge. Call of the Flesh (U187) likewise.
        var risen = stood.FindModel(e.Model)!;
        return stood with { MustCharge = Board.LureCharge(stood, risen) ?? Board.HatefulTarget(stood, risen) };
    }

    private static MatchState OnDashDeclared(MatchState state, DashDeclared e)
    {
        var model = Active(state, e.Model, "A Dash");
        Require(state.InProgress is null && !state.Actions.HasFlag(ActionsTaken.Dash), "A Dash can be taken once per activation.");
        Require(ActionLimits.MoveExcluded(state, e.Model) is null, ActionLimits.HeavyText);
        Require(Board.CheckMove(state, model, e.Path) is { IsLegal: true } dash && PerkRules.DashRefusal(state, model, dash.Cost) is null, "A Dash must follow a legal path.");
        return state with
        {
            Actions = state.Actions | ActionsTaken.Dash,
            InProgress = new RollInProgress(RollStage.DashRoll, e.Model, BonusDice: DashDice(state, model), DashPath: e.Path),
        };
    }

    private static MatchState OnDashRolled(MatchState state, DashRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.DashRoll } p && p.Actor == e.Model && state.Pending is null, "No Dash roll is waiting.");
        var progress = state.InProgress!;
        Require(e.Check.Risky && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice, "A Dash is a Risky Success Roll with the spent markers as penalty dice.");
        return state with
        {
            InProgress = e.Check.Outcome == SuccessOutcome.Failure ? null : progress with { Stage = RollStage.DashMove },
            MustEndActivation = e.Check.Outcome == SuccessOutcome.Failure && RiskyEnds(state, e.Model),
        };
    }

    // Roster stage R5h (U113): a Medi-kit's Treat ACTION (p. 84), once per activation, on the model itself or a friendly
    // model within 1": remove 1 BLOOD MARKER from one that has any, or stand up a Down friend.
    private static MatchState OnTreatDeclared(MatchState state, TreatDeclared e)
    {
        var model = Active(state, e.Model, "A Treat");
        Require(Enum.IsDefined(e.Choice), "Unknown Treat choice.");
        Require(state.InProgress is null && state.Retreat is null && !state.Actions.HasFlag(ActionsTaken.Treat), "A Treat ACTION can be taken once per activation.");
        Require(state.Setup!.ProfileOf(e.Model)!.Treats, "Only a model with a Medi-kit can take a Treat ACTION.");
        Require(TreatRefusal(state, model, e.Target, e.Choice) is null, "That model cannot be treated that way.");
        return state with
        {
            Actions = state.Actions | ActionsTaken.Treat,
            InProgress = new RollInProgress(RollStage.TreatRoll, e.Model, Target: e.Target, BonusDice: TreatDice(state, e.Model), TreatStandUp: e.Choice == TreatChoice.StandUp),
        };
    }

    private static MatchState OnTreatRolled(MatchState state, TreatRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.TreatRoll } p && p.Actor == e.Model && p.Target == e.Target && state.Pending is null
            && p.TreatStandUp == (e.Choice == TreatChoice.StandUp), "No such Treat roll is waiting.");
        var progress = state.InProgress!;
        Require(e.Check.Risky && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice, "A Treat is a Risky Success Roll with the spent markers as penalty dice.");
        var failed = e.Check.Outcome == SuccessOutcome.Failure;
        var target = state.FindModel(e.Target)!;
        // The opponent may have spent the model's own last marker; then there is nothing left to remove.
        var treated = !failed && TreatRefusal(state, state.FindModel(e.Model)!, e.Target, e.Choice) is null;
        Require(e.Treated == treated, "A successful Treat roll carries out its choice when it still can, and only then.");
        var next = state with { InProgress = null, MustEndActivation = failed && RiskyEnds(state, e.Model) };
        return !treated ? next : TurnRules.WithModel(next, e.Choice == TreatChoice.StandUp
            ? target with { Status = ModelStatus.Standing }
            : target with { BloodMarkers = target.BloodMarkers - 1 });
    }

    // Why a Treat on that target with that choice is not possible now, or null (the rules' own words; Decide's check).
    internal static string? TreatRefusal(MatchState state, ModelState medic, ModelId targetId, TreatChoice choice)
    {
        var target = state.FindModel(targetId);
        if (target is null || target.Seat != medic.Seat || target.Position is null || target.Status == ModelStatus.OutOfAction)
        {
            return "A Treat ACTION treats the model itself or a friendly model on the battlefield.";
        }
        if (target.Id != medic.Id && !(Board.BodyOf(state, medic) is { } from && Board.BodyOf(state, target) is { } to && Measure.IsWithin(from, to, TreatReach)))
        {
            return "A Treat ACTION treats the model itself or a friendly model within 1\".";
        }
        return choice switch
        {
            TreatChoice.RemoveMarker when target.BloodMarkers == 0 => "That model has no BLOOD MARKER to remove.",
            TreatChoice.RemoveMarker when MarkersLocked(state, target, medic.Seat) => "A GOLEM's own player cannot remove its BLOOD MARKERS.",
            TreatChoice.StandUp when target.Id == medic.Id || target.Status != ModelStatus.Down => "A Treat stands up only a Down friendly model.",
            _ => null,
        };
    }

    private static readonly Length TreatReach = Length.FromInches(1);

    // Roster stage R6b (U118): an Aim or Fortify ACTION, once per activation each, by a model whose unit has it.
    // Roster stage R6e (U121): Enforced Orthodoxy and Laying on of Hands (on a friend within 6", its Target) the same way.
    private static MatchState OnSelfActionDeclared(MatchState state, SelfActionDeclared e)
    {
        var model = Active(state, e.Model, "That ACTION");
        Require(Enum.IsDefined(e.Action), "Unknown ACTION.");
        Require(state.InProgress is null && state.Retreat is null && !state.Actions.HasFlag(SelfActionFlag(e.Action)), "That ACTION can be taken once per activation.");
        Require(MayTakeSelfAction(state, e.Model, e.Action), "Only a model whose unit has it can take that ACTION.");
        Require(e.Action != SelfActionKind.ClaimRelic || RelicHunt.ClaimRefusal(state, model) is null, "A Claim Reliquary ACTION needs an unclaimed Reliquary within 1\".");
        Require(e.Action is not (SelfActionKind.UnlockWagon or SelfActionKind.DrawSupplies) || ArmouredTrain.ActionRefusal(state, model, e.Action) is null,
            "Unlock Wagon needs a locked door, Draw Supplies a crate, within 1\".");
        var rite = RiteRules.RiteOf(e.Action) != Rites.None;
        Require(rite ? RiteRules.Refusal(state, model, e.Action, e.Target) is null
            : e.Action == SelfActionKind.LayingOnHands
            ? e.Target is { } target && HandsRefusal(state, model, target) is null
            : e.Action == SelfActionKind.Mend
            ? e.Target is { } mended && MendRefusal(state, model, mended) is null
            : e.Action == SelfActionKind.PuppetMaster
            ? e.Target is { } puppet && Board.PuppetRefusal(state, model, puppet) is null
            : e.Target is null, "A Laying on of Hands needs a friend within 6\" with a BLOOD MARKER, a Puppet Master another model within 12\" in sight; no other ACTION has a target.");
        Require(e.Movers.IsEmpty || e.Action == SelfActionKind.Loudspeakers && e.Movers.Distinct().Count() == e.Movers.Length && e.Movers.All(Board.RallyCandidates(state, model).Contains),
            "Only Loudspeakers names movers: standing friends within 8\" of the model, each once.");
        Require(!IsElementChange(e.Action) || ElementRefusal(state, model, e.Action) is null, "An Elemental Change switches to one of the other two elements.");
        Require(e.Action != SelfActionKind.Hide || HideRefusal(state, model) is null, "A Hide ACTION needs the model in contact with terrain at least 1/2\" high.");
        Require(e.Action != SelfActionKind.Ram || RamRefusal(state, model) is null, "A Living Battering Ram ACTION comes right after a Charge ACTION, with a model within 1\".");
        Require(e.Action is not (SelfActionKind.SetMine or SelfActionKind.Defuse) || MineRefusal(state, model, e.Action) is null,
            "A Set Mine ACTION needs a terrain piece up to 8\" by 8\" without MINED in contact; Defuse Mine needs a MINED piece in contact.");
        return state with
        {
            Actions = state.Actions | SelfActionFlag(e.Action),
            InProgress = new RollInProgress(RollStage.SelfRoll, e.Model, Target: e.Target, BonusDice: SelfActionBonus(state.Setup!.ProfileOf(e.Model)!, e.Action), SelfAction: e.Action,
                BlastQueue: e.Action == SelfActionKind.Ram ? RamTargets(state, model) : e.Action == SelfActionKind.Loudspeakers ? e.Movers : default),
        };
    }

    private static MatchState OnSelfActionRolled(MatchState state, SelfActionRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.SelfRoll } p && p.Actor == e.Model && p.SelfAction == e.Action && (p.Target == e.Target || e.Action == SelfActionKind.Ram) && state.Pending is null, "No such ACTION roll is waiting.");
        var progress = state.InProgress!;
        var model = state.FindModel(e.Model)!;
        if (e.Action == SelfActionKind.Ram)
        {
            return OnRamRolled(state, e, progress);
        }
        Require(e.Check.Risky == SelfActionRisky(state, model, e.Action) && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice,
            "The ACTION's Success Roll is Risky (never for Laying on of Hands), with the spent markers as penalty dice.");
        var stood = e.Succeeded && e.Action == SelfActionKind.EnforcedOrthodoxy ? OrthodoxyStands(state, model) : RisesNow(state, e.Action, e.Target, e.Succeeded);
        var removed = e.Succeeded && e.Action == SelfActionKind.LayingOnHands ? HandsRemove(state, e.Target!.Value, e.Check) : 0;
        // U163: a Mend removes D3 markers (the D3 is in the event), as many as the model has.
        var mendCan = e.Succeeded && e.Action == SelfActionKind.Mend ? Math.Min(3, state.FindModel(e.Target!.Value)!.Markers)
            : e.Succeeded && e.Action == SelfActionKind.Arise ? RiteRules.Removable(state, model, state.FindModel(e.Target!.Value)!) : 0;
        Require(e.StoodUp.SequenceEqual(stood) && (e.Action is SelfActionKind.Mend or SelfActionKind.Arise ? e.Removed >= Math.Min(1, mendCan) && e.Removed <= mendCan : e.Removed == removed),
            "The ACTION's result must be what the rules give.");
        var next = state with { InProgress = null, MustEndActivation = e.Check.RiskyFailure && RiskyEnds(state, e.Model) };
        if (!e.Succeeded)
        {
            return next;
        }
        if (RiteRules.RiteOf(e.Action) != Rites.None)
        {
            return RiteRules.Succeed(next, e);
        }
        switch (e.Action)
        {
            case SelfActionKind.Aim:
                return next with { Aiming = true };
            case SelfActionKind.Fortify:
                // COVER until it moves, as a dug-in Shovel's (Undig ends both).
                return TurnRules.WithModel(next, model with { DugInAt = model.Position });
            case SelfActionKind.EnforcedOrthodoxy:
                return next with { Models = [.. next.Models.Select(m => stood.Contains(m.Id) ? m with { Status = ModelStatus.Standing } : m)] };
            case SelfActionKind.Hide:
                return TurnRules.WithModel(next, model with { Hidden = true });
            case SelfActionKind.ClaimRelic:
                // U177: claimed for the side for the rest of the Turn.
                return next with { RelicClaims = next.RelicClaims.Add(new RelicClaim(RelicHunt.ClaimableBy(state, model)!, model.Seat, model.Id)) };
            case SelfActionKind.UnlockWagon:
            {
                var door = ArmouredTrain.DoorFor(state, model)!.Value;
                var train = next.Train ?? TrainState.Empty;
                return next with { Train = train with { Unlocked = train.Unlocked.Add(door.Wagon), Unlocks = train.Unlocks.Add(new WagonUnlock(model.Id, door.Wagon)), Revealing = new CrateDoor(door.Wagon, door.Door) } };
            }
            case SelfActionKind.DrawSupplies:
            {
                var crate = ArmouredTrain.CrateNear(state, model)!.Value;
                var drawn = next with { Train = next.Train! with { Loose = next.Train!.Loose.Remove(crate) } };
                drawn = TurnRules.WithModel(drawn, model with { BlessingMarkers = Math.Min(BloodMarkers.Max, model.BlessingMarkers + 1) });
                return TurnRules.WithSeat(drawn, model.Seat, drawn.SeatFor(model.Seat) with { VictoryPoints = drawn.SeatFor(model.Seat).VictoryPoints + ArmouredTrain.DrawPoints });
            }
            case SelfActionKind.SetMine:
                return next with { Mined = next.Mined.Add(MinePiece(state, model, e.Action)!) };
            case SelfActionKind.Defuse:
                return next with { Mined = next.Mined.Remove(MinePiece(state, model, e.Action)!) };
            case SelfActionKind.PuppetMaster:
                return next with { Puppet = new PuppetPull(model.Id, e.Target!.Value) };
            case SelfActionKind.ElementFire or SelfActionKind.ElementGas or SelfActionKind.ElementShrapnel:
                return TurnRules.WithModel(next, model with { Element = ElementOf(e.Action) });
            case SelfActionKind.Loudspeakers:
                // The movers named when the ACTION was declared (kept in BlastQueue), those still standing and within 8".
                return next with { Rallying = [.. progress.BlastQueue.Where(Board.RallyCandidates(state, model).Contains)] };
            case SelfActionKind.Mend:
            {
                // BLOOD MARKERS first, then INFECTION MARKERS.
                var mended = next.FindModel(e.Target!.Value)!;
                var blood = Math.Min(mended.BloodMarkers, e.Removed);
                return TurnRules.WithModel(next, mended with { BloodMarkers = mended.BloodMarkers - blood, InfectionMarkers = mended.InfectionMarkers - (e.Removed - blood) });
            }
            default:
                var target = next.FindModel(e.Target!.Value)!;
                return TurnRules.WithModel(next, target with { BloodMarkers = target.BloodMarkers - removed });
        }
    }

    // Rules 1.1 Living Battering Ram (U139): one Success Roll per model within 1" when the ACTION was declared, in the setup's
    // order (RollInProgress.BlastQueue holds those still to roll); -1 DICE against a model on a base of 40 mm or larger, the
    // spent BLOOD MARKERS as penalty dice on each. On a Success or a Critical the model is taken Down. Not Risky.
    private static MatchState OnRamRolled(MatchState state, SelfActionRolled e, RollInProgress progress)
    {
        Require(!progress.BlastQueue.IsDefaultOrEmpty && e.Target == progress.BlastQueue[0] && e.StoodUp.IsEmpty && e.Removed == 0,
            "The Living Battering Ram rolls against each model within 1\" in turn.");
        var target = state.FindModel(e.Target!.Value)!;
        Require(e.Check.Risky == (DragonHunt.Rides(state, state.FindModel(e.Model)!) || PerkRules.Buzzed(state, e.Model)) && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice - RamPenalty(state, target.Id),
            "The Living Battering Ram's roll is a plain Success Roll, -1 DICE against a base of 40 mm or larger.");
        var rest = progress.BlastQueue.RemoveAt(0);
        var next = state with { InProgress = rest.IsEmpty ? null : progress with { BlastQueue = rest } };
        return e.Succeeded && target.Status == ModelStatus.Standing ? TurnRules.WithModel(next, target with { Status = ModelStatus.Down }) : next;
    }

    // Rules 1.1 (U139): why a Living Battering Ram ACTION cannot be taken now, or null: only right after this activation's
    // Charge ACTION (no other ACTION since), and only with a Standing model within 1".
    internal static string? RamRefusal(MatchState state, ModelState model)
    {
        if (!state.Actions.HasFlag(ActionsTaken.Charge) || state.Actions != state.ActionsAtCharge)
        {
            return "A Living Battering Ram ACTION is taken right after a Charge ACTION, before any other ACTION.";
        }
        return RamTargets(state, model).IsEmpty ? "There is no standing model within 1\" to ram." : null;
    }

    // U204: the Down model an Arise and be Healed! stands up.
    internal static ImmutableArray<ModelId> RisesNow(MatchState state, SelfActionKind action, ModelId? target, bool succeeded) =>
        succeeded && action == SelfActionKind.Arise && target is { } id && state.FindModel(id) is { Status: ModelStatus.Down } ? [id] : [];

    // The Standing models on the battlefield within 1" of the rammer, friend or foe, in the setup's order.
    internal static ImmutableArray<ModelId> RamTargets(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { } from
            ? [.. state.Models.Where(m => m.Id != model.Id && m.Status == ModelStatus.Standing && Board.BodyOf(state, m) is { } body && Measure.IsWithin(from, body, RamReach)).Select(m => m.Id)]
            : [];

    private static readonly Length RamReach = Length.FromInches(1);

    // -1 DICE against a model on a base of 40 mm or larger.
    internal static int RamPenalty(MatchState state, ModelId target) => LargeBase(state, target) ? 1 : 0;

    // A base of 40 mm or larger (rules 1.1: Living Battering Ram, Absorb), by the radius content reads for 40 mm.
    internal static bool LargeBase(MatchState state, ModelId model) => state.Setup!.ProfileOf(model)!.BaseRadius >= LargeRadius;

    private static readonly Length LargeRadius = Length.FromThousandths(Length.FromMillimetres(40).Thousandths / 2);

    internal static ActionsTaken SelfActionFlag(SelfActionKind action) => action switch
    {
        SelfActionKind.Hide => ActionsTaken.Hide,
        SelfActionKind.Ram => ActionsTaken.Ram,
        SelfActionKind.SetMine => ActionsTaken.SetMine,
        SelfActionKind.Defuse => ActionsTaken.Defuse,
        SelfActionKind.PuppetMaster => ActionsTaken.PuppetMaster,
        SelfActionKind.Loudspeakers => ActionsTaken.Loudspeakers,
        SelfActionKind.ElementFire or SelfActionKind.ElementGas or SelfActionKind.ElementShrapnel => ActionsTaken.ElementalChange,
        SelfActionKind.Aim => ActionsTaken.Aim,
        SelfActionKind.Fortify => ActionsTaken.Fortify,
        SelfActionKind.EnforcedOrthodoxy => ActionsTaken.Orthodoxy,
        SelfActionKind.Mend => ActionsTaken.Mend,
        SelfActionKind.UnlockWagon => ActionsTaken.UnlockWagon,
        SelfActionKind.DrawSupplies => ActionsTaken.DrawSupplies,
        SelfActionKind.ClaimRelic => ActionsTaken.ClaimRelic,
        _ when RiteRules.RiteOf(action) != Rites.None => RiteRules.FlagOf(action),
        _ => ActionsTaken.LayingOnHands,
    };

    // U177: any model in Relic Hunt may take a Claim Reliquary ACTION; the others need the unit's own rule.
    internal static bool MayTakeSelfAction(MatchState state, ModelId model, SelfActionKind action) =>
        action == SelfActionKind.ClaimRelic ? RelicHunt.Is(state.Setup)
        : action is SelfActionKind.UnlockWagon or SelfActionKind.DrawSupplies ? ArmouredTrain.Is(state.Setup)
        : HasSelfAction(state.Setup!.ProfileOf(model)!, action);

    internal static bool HasSelfAction(ModelProfile profile, SelfActionKind action) => action switch
    {
        SelfActionKind.Hide => profile.Hides,
        SelfActionKind.Ram => profile.BatteringRam,
        SelfActionKind.SetMine => profile.SetsMines,
        SelfActionKind.Defuse => profile.Defuses,
        SelfActionKind.PuppetMaster => profile.PuppetMaster,
        SelfActionKind.Loudspeakers => profile.Loudspeakers,
        SelfActionKind.ElementFire or SelfActionKind.ElementGas or SelfActionKind.ElementShrapnel => profile.ElementalChange,
        SelfActionKind.Aim => profile.Aims,
        SelfActionKind.Fortify => profile.Fortifies,
        SelfActionKind.EnforcedOrthodoxy => profile.EnforcesOrthodoxy,
        SelfActionKind.Mend => profile.Mends,
        SelfActionKind.UnlockWagon or SelfActionKind.DrawSupplies => false,
        SelfActionKind.ClaimRelic => false,
        _ when RiteRules.RiteOf(action) is var rite && rite != Rites.None => profile.Rites.HasFlag(rite),
        _ => profile.LaysOnHands,
    };

    // The roll's bonus dice: Aim +2, Enforced Orthodoxy +1, Laying on of Hands +1 with Holy Water of Lalibela (an ACTION
    // that can remove BLOOD MARKERS, Warbands p. 76).
    internal static int SelfActionBonus(ModelProfile profile, SelfActionKind action) => action switch
    {
        SelfActionKind.Aim => AimDice,
        SelfActionKind.EnforcedOrthodoxy => 1,
        SelfActionKind.LayingOnHands or SelfActionKind.Arise => profile.HealingWaters ? 1 : 0,
        SelfActionKind.Hide => 1,
        SelfActionKind.SetMine => 2,
        _ when GearRules.ActionBonus(profile, action) is not 0 and var more => more,
        SelfActionKind.Loudspeakers => 2,
        SelfActionKind.ElementFire or SelfActionKind.ElementGas or SelfActionKind.ElementShrapnel => 1,
        _ => 0,
    };

    // Every one of these ACTIONS is Risky but Laying on of Hands, a plain Success Roll (since rules 1.1 also for a Shaken
    // warband, U127).
    internal static bool SelfActionRisky(MatchState state, ModelState model, SelfActionKind action) =>
        RiteRules.RiteOf(action) != Rites.None ? DragonHunt.Rides(state, model) || PerkRules.Buzzed(state, model.Id) || RiteRules.IsRisky(action)
        : DragonHunt.Rides(state, model) || PerkRules.Buzzed(state, model.Id) || action is not (SelfActionKind.LayingOnHands or SelfActionKind.Ram or SelfActionKind.SetMine or SelfActionKind.ClaimRelic or SelfActionKind.UnlockWagon or SelfActionKind.DrawSupplies);

    // Roster stage R6e (U121): the Down friendly models on the battlefield within 8" of an Enforced Orthodoxy, in order.
    internal static ImmutableArray<ModelId> OrthodoxyStands(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { } body
            ? [.. state.Models.Where(m => m.Seat == model.Seat && m.Id != model.Id && m.Status == ModelStatus.Down && Board.BodyOf(state, m) is { } friend && Measure.IsWithin(body, friend, OrthodoxyReach) && !PerkRules.Shunned(state, m)).Select(m => m.Id)]
            : [];

    private static readonly Length OrthodoxyReach = Length.FromInches(8);

    // Why a Laying on of Hands on that target is not possible now, or null.
    internal static string? HandsRefusal(MatchState state, ModelState healer, ModelId targetId)
    {
        var target = state.FindModel(targetId);
        if (target is null || target.Seat != healer.Seat || target.Position is null || target.Status == ModelStatus.OutOfAction)
        {
            return "A Laying on of Hands ACTION is taken on the model itself or a friendly model on the battlefield.";
        }
        if (target.Id != healer.Id && !(Board.BodyOf(state, healer) is { } from && Board.BodyOf(state, target) is { } to && Measure.IsWithin(from, to, HandsReach)))
        {
            return "A Laying on of Hands ACTION is taken on the model itself or a friendly model within 6\".";
        }
        return target.BloodMarkers == 0 ? "That model has no BLOOD MARKER to remove."
            : MarkersLocked(state, target, healer.Seat) ? "A GOLEM's own player cannot remove its BLOOD MARKERS." : null;
    }

    private static readonly Length HandsReach = Length.FromInches(6);

    // Rules 1.1 (U163): why a Mend on that target is not possible now, or null: the model itself or a friendly ARTIFICIAL
    // model within 1" (the summary gives no range; the reach of a Treat, U113), with a BLOOD or INFECTION MARKER.
    internal static string? MendRefusal(MatchState state, ModelState mender, ModelId targetId)
    {
        var target = state.FindModel(targetId);
        if (target is null || target.Seat != mender.Seat || target.Position is null || target.Status == ModelStatus.OutOfAction
            || !state.Setup!.ProfileOf(target.Id)!.Traits.HasFlag(ModelTraits.Artificial))
        {
            return "A Mend ACTION is taken on a friendly ARTIFICIAL model on the battlefield.";
        }
        if (target.Id != mender.Id && !(Board.BodyOf(state, mender) is { } from && Board.BodyOf(state, target) is { } to && Measure.IsWithin(from, to, TreatReach)))
        {
            return "A Mend ACTION is taken on a friendly ARTIFICIAL model within 1\".";
        }
        return target.Markers == 0 ? "That model has no BLOOD or INFECTION MARKER to remove." : null;
    }

    // Hide ACTION (U126): why the model cannot hide here, or null. It must be in contact with a terrain piece at least 1/2"
    // high (a trench has nothing above the ground); "in contact" is its base within HideContact of the piece, as bases are
    // placed by hand to about that.
    internal static string? HideRefusal(MatchState state, ModelState model)
    {
        if (Board.BodyOf(state, model) is not { } body || Board.ScenarioOf(state) is not { } scenario)
        {
            return "The model is not on the battlefield.";
        }
        return scenario.Battlefield.Terrain.Any(t => SightHeights.TopOf(t) >= HideHeight && t.Footprint.Within(body, HideContact))
            ? null
            : "A Hide ACTION needs the model in contact with a terrain piece at least 1/2\" high.";
    }

    // Rules 1.1 (U146): the terrain piece a Set Mine ACTION (a piece up to 8" by 8" without MINED, not smoke) or a Defuse
    // Mine (a MINED piece) works on: the first such piece in the battlefield's order that the model touches (HideContact).
    internal static string? MinePiece(MatchState state, ModelState model, SelfActionKind action)
    {
        if (Board.BodyOf(state, model) is not { } body || Board.ScenarioOf(state) is not { } scenario)
        {
            return null;
        }
        return scenario.Battlefield.Terrain.FirstOrDefault(t => t.Footprint.Within(body, HideContact)
            && (action == SelfActionKind.Defuse
                ? state.Mined.Contains(t.Id)
                : !state.Mined.Contains(t.Id) && !t.Smoke && t.Footprint.Bounds.Width <= MineablePiece && t.Footprint.Bounds.Height <= MineablePiece))?.Id;
    }

    internal static string? MineRefusal(MatchState state, ModelState model, SelfActionKind action) =>
        MinePiece(state, model, action) is not null ? null
        : action == SelfActionKind.Defuse ? "Defuse Mine needs the model in contact with a MINED terrain piece."
        : "A Set Mine ACTION needs the model in contact with a terrain piece up to 8\" by 8\" that is not MINED yet.";

    private static readonly Length MineablePiece = Length.FromInches(8);

    internal static readonly Length HideHeight = Length.HalfInch;
    internal static readonly Length HideContact = Length.Parse("0.1");
    private static readonly Length HideBreak = Length.Parse("1.5");

    // Hide ACTION (U126): a Hidden model is hidden no more once it moves, charges, retreats or makes a Ranged Attack, or once
    // an enemy model moves within 1.5" of it (anywhere along that move, base to base).
    private static MatchState Unhide(MatchState before, GameEvent e, MatchState state)
    {
        if (!state.Models.Any(m => m.Hidden))
        {
            return state;
        }
        ModelId? acted = e switch
        {
            ChargeDeclared c => c.Model,
            RetreatDeclared r => r.Model,
            RangedAttackDeclared r => r.Attacker,
            PointAttackDeclared p => p.Attacker,
            _ => null,
        };
        var walked = e switch
        {
            ModelMoved m => (m.Model, m.Path),
            ChargeMoved c => (c.Model, c.Path),
            ChargeCarriedOn c => (c.Model, c.Path),
            RetreatResolved r => (r.Model, r.Path),
            MoveResumed r => (r.Model, r.Path),
            // Rules 1.1 (U147-U149): moves made by another model's rule, and the Temporal Assassin's split.
            PuppetMoved p when p.At != p.From => (p.Model, ImmutableArray.Create(p.At)),
            RallyMoved r when r.At != r.From => (r.Model, ImmutableArray.Create(r.At)),
            TimeSplit t => (t.Model, ImmutableArray.Create(t.At)),
            ClawMoved c => (c.Model, ImmutableArray.Create(c.At)),
            GearUsed { Moved: { } m, At: { } at } => (m, ImmutableArray.Create(at)),
            RiteUsed { At: { } shoved } r => (r.Model, ImmutableArray.Create(shoved)),
            ModelVanished v => (v.Model, ImmutableArray.Create(v.At)),
            _ => ((ModelId?)null, ImmutableArray<Point2>.Empty),
        };
        var mover = walked.Item1 is { } id ? before.FindModel(id) : null;
        bool Ends(ModelState hidden)
        {
            if (!hidden.Hidden)
            {
                return false;
            }
            if (acted == hidden.Id || walked.Item1 == hidden.Id)
            {
                return true;
            }
            if (mover is null || mover.Seat == hidden.Seat || mover.Position is not { } start || walked.Item2.IsDefaultOrEmpty
                || Board.BodyOf(before, hidden) is not { } body || state.Setup!.ProfileOf(mover.Id) is not { } profile)
            {
                return false;
            }
            var points = new[] { start }.Concat(walked.Item2).ToList();
            if (body.IsOval || profile.HalfSpine > Length.Zero)
            {
                var walker = Board.BodyOf(before, mover)!;
                var ways = Board.ScenarioOf(before) is { } scenario ? Headings.ForLegs(scenario.Battlefield, walker, points, []) : [];
                return Measure.PlanNear(body, walker, HideBreak, strict: false)
                    || Enumerable.Range(1, points.Count - 1).Any(i => Measure.Sweeps(ways.Count == 0 ? walker : walker with { Spine = ways[i - 1] }, points[i - 1], points[i], body, HideBreak, strict: false));
            }
            var reach = body.Radius + profile.BaseRadius + HideBreak;
            return points.Zip(points.Skip(1)).Any(s => Shapes.PointNearSegment(body.Centre, s.First, s.Second, reach, strict: false))
                || Shapes.PointNearSegment(body.Centre, start, start, reach, strict: false);
        }
        return state.Models.Any(Ends)
            ? state with { Models = [.. state.Models.Select(m => Ends(m) ? m with { Hidden = false } : m)] }
            : state;
    }

    // A successful Laying on of Hands removes 1 BLOOD MARKER, 3 on a Critical Success, at most what the target has left.
    internal static int HandsRemove(MatchState state, ModelId target, SuccessRollResult check) =>
        Math.Min(state.FindModel(target)!.BloodMarkers, check.Outcome == SuccessOutcome.CriticalSuccess ? 3 : 1);

    // Roster stage R6b (U118): +2 DICE on the Aim roll, and on the model's Ranged Attacks once it succeeded.
    internal const int AimDice = 2;

    internal static int AimedDice(MatchState state, ModelId shooter) => state.Aiming && state.ActiveModel == shooter ? AimDice : 0;

    // Roster stage R5h (U113): Holy Water of Lalibela's +1 DICE to the Treat roll (an ACTION that can remove BLOOD MARKERS).
    // Roster stage R6a (U117): +2 DICE more for an Expert Medic.
    internal static int TreatDice(MatchState state, ModelId model) => state.Setup?.ProfileOf(model) is { } p ? (p.HealingWaters ? 1 : 0) + (p.ExpertMedic ? 2 : 0) : 0;

    // Roster stage R6a (U117): Finish the Fallen, +1 INJURY DICE to a Melee Attack's Injury Roll at a Down target that is
    // neither CULT nor DEMONIC.
    internal static int FinishDice(MatchState state, RollInProgress progress, ModelId target) =>
        state.Setup?.ProfileOf(progress.Actor)?.FinishesTheFallen == true && state.FindModel(target) is { Status: ModelStatus.Down }
        && (state.Setup.ProfileOf(target)!.Traits & (ModelTraits.Cult | ModelTraits.Demonic)) == 0 ? 1 : 0;

    // Roster stage R6a (U117): Absolute Faith, no BLOOD MARKERS spent for -DICE on the model's Ranged Attacks.
    internal static bool ShotsIgnoreMarkers(MatchState state, ModelId model) => state.Setup?.ProfileOf(model)?.ShotsIgnoreMarkers == true;

    // Towers stage T6 (p. 39, U75, U76): a Move or Dash that climbs a tower's side. A Move is taken here; a Dash has
    // already succeeded its own roll and reached its move.
    private static MatchState OnSideClimbDeclared(MatchState state, SideClimbDeclared e)
    {
        var model = Active(state, e.Model, "A climb");
        Require(Enum.IsDefined(e.Kind), "Unknown move kind.");
        if (e.Kind == MoveKind.Move)
        {
            Require(state.InProgress is null && state.Retreat is null && (state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat)) == 0,
                "A model can take a Move or a Charge or a Retreat ACTION, but not more than one.");
            Require(ActionLimits.MoveExcluded(state, e.Model) is null, ActionLimits.HeavyText);
        }
        else
        {
            Require(state.InProgress is { Stage: RollStage.DashMove } p && p.Actor == e.Model && p.DashPath.SequenceEqual(e.Path),
                "A Dash climbs only after its own roll succeeded, along the declared path.");
        }
        Require(Board.CheckMove(state, model, e.Path) is { IsLegal: true, SideClimb: not null } way && way.Jump is not null == e.Jump, "A climb or jump must be part of a legal move that makes one.");
        var action = e.Kind == MoveKind.Move ? ActionsTaken.Move : ActionsTaken.Dash;
        return state with
        {
            Actions = state.Actions | action,
            InProgress = new RollInProgress(RollStage.ClimbRoll, e.Model, BonusDice: ClimbDice(state, e.Model, e.Jump), DashPath: e.Path, ClimbAction: action),
        };
    }

    private static MatchState OnSideClimbRolled(MatchState state, SideClimbRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.ClimbRoll } p && p.Actor == e.Model && state.Pending is null, "No climb roll is waiting.");
        var progress = state.InProgress!;
        Require(e.Check.Risky && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice, "A climb is a Risky Success Roll with the spent markers as penalty dice.");
        if (e.Check.Outcome != SuccessOutcome.Failure)
        {
            return state with { InProgress = progress with { Stage = RollStage.ClimbMove } };
        }
        // U198: a failed jump falls, once it has come to the gap.
        var missed = Board.CheckMove(state, state.FindModel(e.Model)!, progress.DashPath).Jump;
        // Failed: the model moves only as far as the climb's start, if it is not there already, and then stops.
        var stops = ClimbStopPath(state, progress).Length > 0;
        return state with
        {
            InProgress = stops ? progress with { Stage = RollStage.ClimbStop } : null,
            MustEndActivation = !stops && RiskyEnds(state, e.Model),
            JumpFall = missed is null ? null : (e.Model, missed),
        };
    }

    private static MatchState OnJumpMissed(MatchState state, JumpMissed e)
    {
        Require(state.JumpFall is { } miss && miss.Model == e.Model && miss.Fall == new JumpFall(e.From, e.At, e.Drop) && state.MineStop is null && state.InProgress is null && state.Pending is null,
            "Only a model whose jump just failed falls into the gap.");
        var model = state.FindModel(e.Model)!;
        return TurnRules.WithModel(state, Board.Placed(state, model, e.At) with { Hidden = false, DugInAt = null }) with
        {
            JumpFall = null,
            PitFall = e.Drop >= Towers.FallHeight ? new PitFall(e.Model, e.From, e.Drop, null) : null,
        };
    }

    // Roster stage R5d (U108): a failed Risky roll ends the activation, unless the model keeps going (the Supreme
    // Pontiff's Crucifix).
    internal static bool RiskyEnds(MatchState state, ModelId model) => state.Setup?.ProfileOf(model)?.KeepsGoingAfterRisky != true;

    // Roster stage R5k (U116): the model would lose its activation to a failed Risky roll, is Standing, and has a Talisman
    // it has not used yet, so its player is asked first. A Down or Out of Action model loses its activation anyway.
    internal static bool TalismanReady(MatchState state, ModelId? model) =>
        model is { } id && RiskyEnds(state, id) && state.FindModel(id) is { Status: ModelStatus.Standing } bearer
        && bearer.TalismansUsed < (state.Setup?.ProfileOf(id)?.Talismans ?? 0);

    // A failed Risky roll surely ends the activation: no Crucifix and no Talisman left to use. RELOAD ends it otherwise.
    private static bool RiskyStops(MatchState state, ModelId model) => RiskyEnds(state, model) && !TalismanReady(state, model);

    // Roster stage R5k (U116): the model uses a Talisman, so its failed Risky roll does not end the activation; RELOAD
    // still does, when the attack was made with a RELOAD weapon.
    // Rules 1.1 (U142): the friends that may take the hit of the Injury Roll now waiting: Standing, on the battlefield,
    // within 1" of the model hit, with Bodyguard and its faction keyword (PILGRIM or CULT), in id order. Only for one
    // model's hit by a single enemy attack (not a blast, a scattered attack, Martyrdom or a forced shot at a friend), and
    // only before it was asked.
    internal static ImmutableArray<ModelId> Guards(MatchState state)
    {
        if (state.InProgress is not { Stage: RollStage.InjuryRoll, GuardAsked: false, FriendlyFire: false, Martyrdom: false, BlastAt: null, Target: { } hit } progress
            || !progress.BlastQueue.IsDefaultOrEmpty || progress.Aimed is not null
            || (progress.Kind == AttackKind.Ranged && AttackProfile(state, progress).RangedWeaponBlast > 0)
            || state.FindModel(hit) is not { } target || Board.BodyOf(state, target) is not { } body)
        {
            return [];
        }
        var keywords = state.Setup!.ProfileOf(hit)!.Traits & GuardKeywords;
        // Rules 1.1 (U232): and a Homunculus for an Alchemist with its secrets.
        var maker = GearRules.Has(state, hit, Gear.Homunculist);
        if (keywords == ModelTraits.None && !maker)
        {
            return [];
        }
        return Board.FriendsNear(state, target, body)
            .Where(f => f.Status == ModelStatus.Standing && (state.Setup.ProfileOf(f.Id) is { Guards: true } p && (p.Traits & keywords) != 0 || maker && GearRules.Has(state, f.Id, Gear.Homunculus)) && !PerkRules.Shunned(state, f))
            .Select(f => f.Id)
            .ToImmutableArray();
    }

    // Rules 1.1 (U145): the model whose BLESSING MARKERS may be spent on the roll now waiting, before it was asked: the
    // rolling model on its Success Roll, the model hit on an Injury Roll against it.
    internal static ModelState? BlessedModel(MatchState state)
    {
        if (state.InProgress is not { BlessingsAsked: false, MarkersAsked: false } progress)
        {
            return null;
        }
        var holder = progress.Stage switch
        {
            RollStage.DashRoll or RollStage.ShotRoll or RollStage.FightRoll or RollStage.ClimbRoll or RollStage.DiveRoll or RollStage.HatredRoll or RollStage.TreatRoll or RollStage.GearRoll or RollStage.SelfRoll => progress.Actor,
            RollStage.InjuryRoll => progress.Target,
            _ => null,
        };
        return holder is { } id && state.FindModel(id) is { BlessingMarkers: > 0 } model ? model : null;
    }

    private static MatchState OnBlessingsSpent(MatchState state, BlessingsSpent e)
    {
        Require(state.Pending is { Kind: DecisionKind.SpendBlessings } && BlessedModel(state) is { } holder && holder.Id == e.Model
            && e.Count >= 0 && e.Count <= holder.BlessingMarkers, "A model's player spends at most its BLESSING MARKERS, once, when asked.");
        var progress = state.InProgress!;
        var next = progress.Stage == RollStage.InjuryRoll
            ? progress with { PenaltyDice = progress.PenaltyDice + e.Count, BlessingsAsked = true }
            : progress with { BonusDice = progress.BonusDice + e.Count, BlessingsAsked = true };
        var model = state.FindModel(e.Model)!;
        return TurnRules.WithModel(state, model with { BlessingMarkers = model.BlessingMarkers - e.Count }) with { Pending = null, InProgress = next };
    }

    // ---- Rules 1.1 (U150, U151): SIN MARKERS and Goetic spells ----

    // Mortal Suffering: an attack by a Court DEMONIC model at an enemy places no BLOOD MARKERS on it; as many SIN
    // MARKERS are placed by the attacker instead.
    internal static bool Suffers(MatchState state, RollInProgress progress) =>
        !progress.FriendlyFire && !progress.Martyrdom && state.Setup!.ProfileOf(progress.Actor)!.MortalSuffering
        && progress.Target is { } target && state.FindModel(target) is { } hit && state.FindModel(progress.Actor) is { } actor && hit.Seat != actor.Seat;

    // The friendly DEMONIC models on the battlefield (Down ones too) whose SIN MARKERS pay for a spell, and how many each
    // gives: the caster's first, then the others in warband order. Null when they hold fewer than the cost.
    internal static ImmutableArray<SinPayment>? SinsFor(MatchState state, ModelId caster, int cost)
    {
        if (state.FindModel(caster) is not { } model || cost < 1)
        {
            return null;
        }
        var payers = state.Models
            .Where(m => m.Seat == model.Seat && m.SinMarkers > 0 && m.Position is not null && m.Status != ModelStatus.OutOfAction
                && state.Setup!.ProfileOf(m.Id)!.Traits.HasFlag(ModelTraits.Demonic))
            .OrderBy(m => m.Id == caster ? 0 : 1);
        var paid = ImmutableArray.CreateBuilder<SinPayment>();
        var left = cost;
        foreach (var payer in payers)
        {
            if (left == 0)
            {
                break;
            }
            var take = Math.Min(left, payer.SinMarkers);
            paid.Add(new SinPayment(payer.Id, take));
            left -= take;
        }
        return left == 0 ? paid.ToImmutable() : null;
    }

    // The highest cost a spell may have: Raining Blood and Burning Inferno 1 to 3, the others 1.
    internal static int MostCost(SpellKind spell) => spell switch
    {
        SpellKind.RainingBlood or SpellKind.BurningInferno => 3,
        SpellKind.SerpentMoon => 6,
        SpellKind.ShadowWalker => 2,
        SpellKind.OracleCloak => 3,
        SpellKind.LeftHandPath => 2,
        SpellKind.ExquisitePain => 2,
        SpellKind.CovetedPosition => 2,
        SpellKind.TooProud or SpellKind.LightOfSamael or SpellKind.CallOfTheFlesh or SpellKind.UncaringGluttony => 2,
        _ => 1,
    };

    // The costs a spell may be cast at: Blessing of the Serpent Moon 2, 4 or 6 (U152), the others 1 to MostCost.
    internal static bool CostAllowed(SpellKind spell, int cost) =>
        spell == SpellKind.SerpentMoon ? cost is 2 or 4 or 6 : spell == SpellKind.ShadowWalker ? cost == 2 : spell == SpellKind.OracleCloak ? cost == 3 : spell == SpellKind.LeftHandPath ? cost == 2 : spell is SpellKind.CovetedPosition or SpellKind.TooProud or SpellKind.LightOfSamael or SpellKind.CallOfTheFlesh or SpellKind.UncaringGluttony ? cost == 2 : cost >= 1 && cost <= MostCost(spell);

    internal static string CostText(SpellKind spell) => spell switch
    {
        SpellKind.SerpentMoon => "2, 4 or 6 SIN MARKERS",
        SpellKind.ShadowWalker => "2 SIN MARKERS",
        SpellKind.OracleCloak => "3 SIN MARKERS",
        SpellKind.LeftHandPath => "2 SIN MARKERS",
        SpellKind.CovetedPosition or SpellKind.TooProud or SpellKind.LightOfSamael or SpellKind.CallOfTheFlesh or SpellKind.UncaringGluttony => "2 SIN MARKERS",
        _ when MostCost(spell) == 1 => "1 SIN MARKER",
        _ => $"1 to {MostCost(spell)} SIN MARKERS",
    };

    internal static bool HasSpell(ModelProfile profile, SpellKind spell) => spell switch
    {
        SpellKind.BlackHeart => profile.BlackHeart,
        SpellKind.BloodMagic => profile.BloodMagic,
        SpellKind.RainingBlood => profile.RainingBlood,
        SpellKind.BurningInferno => profile.BurningInferno,
        SpellKind.SerpentMoon => profile.SerpentMoon,
        SpellKind.Slavemaster => profile.Slavemaster,
        SpellKind.ShadowWalker => profile.ShadowWalker,
        SpellKind.OracleCloak => profile.OracleCloak,
        SpellKind.LeftHandPath => profile.LeftHandPath,
        SpellKind.WhatIsYours => profile.StealsMarkers,
        SpellKind.ExquisitePain => profile.ExquisitePain,
        SpellKind.CovetedPosition => profile.CovetedPosition,
        SpellKind.TooProud => profile.TooProud,
        SpellKind.LightOfSamael => profile.LightOfSamael,
        SpellKind.CharmOfAcedia => profile.CharmOfAcedia,
        SpellKind.CallOfTheFlesh => profile.CallOfTheFlesh,
        SpellKind.UncaringGluttony => profile.Perks.HasFlag(Perks.Gluttonous),
        _ => false,
    };

    // Why the model cannot cast the spell at that cost now, or null: it must have the spell, not have cast it this
    // activation (Oracle Beast Cloak: once per Turn per model instead, CloaksUsed, U159), and the friendly DEMONIC models must hold the SIN MARKERS.
    internal static string? SpellRefusal(MatchState state, ModelId caster, SpellKind spell, int cost) =>
        state.Setup?.ProfileOf(caster) is not { } profile || !HasSpell(profile, spell) ? $"That model does not have the {Spells.Name(spell)} spell."
        : !CostAllowed(spell, cost) ? $"{Spells.Name(spell)} costs {CostText(spell)}."
        : spell != SpellKind.OracleCloak && state.SpellsCast.Contains(spell) ? $"{Spells.Name(spell)} has already been cast this activation."
        : SinsFor(state, caster, cost) is null ? $"Friendly DEMONIC models on the battlefield hold fewer than {cost} SIN MARKER{(cost == 1 ? "" : "s")}."
        : null;

    // The spell the rolling model may cast before the roll now waiting, if it has not been asked: Black Heart before its
    // own Success Roll, Blood Magic before its attack's Injury Roll at an enemy.
    internal static SpellKind? OfferedSpell(MatchState state)
    {
        // U155: Shadow-walker, offered once a Retreat is declared and before any free strike, if one could come.
        if (state.InProgress is null && state.Retreat is { Closed: false, SpellAsked: false, Fought.IsEmpty: true } retreat)
        {
            return state.Setup?.ProfileOf(retreat.Model)?.ShadowWalker == true && Board.FreeFighters(state, retreat).Count > 0
                && SpellRefusal(state, retreat.Model, SpellKind.ShadowWalker, 2) is null ? SpellKind.ShadowWalker : null;
        }
        if (state.InProgress is not { SpellAsked: false, MarkersAsked: false } progress)
        {
            return null;
        }
        SpellKind? spell = progress.Stage switch
        {
            RollStage.DashRoll or RollStage.ShotRoll or RollStage.FightRoll or RollStage.ClimbRoll or RollStage.DiveRoll or RollStage.HatredRoll or RollStage.TreatRoll or RollStage.GearRoll or RollStage.SelfRoll => SpellKind.BlackHeart,
            RollStage.InjuryRoll when !progress.FriendlyFire && !progress.Martyrdom && progress.Target != progress.Actor => SpellKind.BloodMagic,
            _ => null,
        };
        return spell is { } s && SpellRefusal(state, progress.Actor, s, 1) is null ? s : null;
    }

    // The model offered the spell now waiting: the rolling model, or the retreating one for Shadow-walker (U155).
    internal static ModelId? OfferedCaster(MatchState state) => state.InProgress?.Actor ?? state.Retreat?.Model;

    // The cost of a spell offered: Shadow-walker 2, the others 1.
    internal static int OfferedCost(SpellKind spell) => spell == SpellKind.ShadowWalker ? 2 : 1;

    // SIN MARKERS come off the models that pay.
    private static MatchState Pay(MatchState state, ImmutableArray<SinPayment> paid)
    {
        foreach (var payment in paid)
        {
            var payer = state.FindModel(payment.Model)!;
            state = TurnRules.WithModel(state, payer with { SinMarkers = payer.SinMarkers - payment.Count });
        }
        return state;
    }

    private static MatchState OnSpellCast(MatchState state, SpellCast e)
    {
        Require(Enum.IsDefined(e.Spell) && state.Casting is null, "A spell is cast once the last one has taken effect.");
        Require(SpellRefusal(state, e.Caster, e.Spell, e.Cost) is null, "A spell is cast by a model that has it, at its cost, once per activation, while friendly DEMONIC models hold the SIN MARKERS.");
        Require(SinsFor(state, e.Caster, e.Cost) is { } owed && owed.SequenceEqual(e.Paid), "The SIN MARKERS are paid by the caster first, then by the other friendly DEMONIC models in order.");
        var paid = Pay(state, e.Paid) with { SpellsCast = state.SpellsCast.Add(e.Spell) };
        if (e.Spell == SpellKind.SerpentMoon)
        {
            Require(state.Pending is { Kind: DecisionKind.SerpentMoon } && MoonOffered(state)?.Id == e.Caster,
                "Blessing of the Serpent Moon is cast when its model is asked, before the Injury Roll against it.");
            return paid with { Pending = null, InProgress = state.InProgress! with { MoonAsked = true, Moon = e.Cost / 2 } };
        }
        if (e.Spell == SpellKind.LeftHandPath)
        {
            // U161: cast as the model's Move or Dash; it vanishes next (VanishDeclared).
            Active(state, e.Caster, "Left-Hand Path");
            Require(state.InProgress is null && state.Retreat is null && state.Pending is null, "Left-Hand Path waits for the last action to finish.");
            return paid with { Casting = new SpellUnderway(e.Spell, e.Caster, e.Cost) };
        }
        if (e.Spell == SpellKind.OracleCloak)
        {
            // U159: cast once its roll is rolled; the InjuryRolled that follows is No Effect.
            Require(state.Pending is { Kind: DecisionKind.OracleCloak } && CloakOffered(state)?.Id == e.Caster,
                "Oracle Beast Cloak is cast when its model is asked, once a roll for it is rolled.");
            return paid with { Pending = null, Foreseen = state.Foreseen! with { Asked = true, Cloaked = true }, CloaksUsed = state.CloaksUsed.Add(e.Caster) };
        }
        if (e.Spell == SpellKind.TooProud)
        {
            // U181: cast once a roll would take it Down; the InjuryRolled that follows leaves it standing.
            Require(state.Pending is { Kind: DecisionKind.TooProud } && ProudOffered(state)?.Id == e.Caster,
                "Too Proud to Fall is cast when its model is asked, once a roll would take it Down.");
            return paid with { Pending = null, Foreseen = state.Foreseen! with { Asked = true, ProudAsked = true, Proud = true } };
        }
        if (e.Spell == SpellKind.ShadowWalker)
        {
            // U155: cast when its Retreat is declared, before the first free strike: none then come.
            Require(state.Pending is { Kind: DecisionKind.CastSpell } && OfferedSpell(state) == e.Spell && state.Retreat!.Model == e.Caster,
                "Shadow-walker is cast when its model is asked, as it Retreats.");
            return paid with { Pending = null, Retreat = state.Retreat! with { SpellAsked = true, Unseen = true } };
        }
        if (e.Spell is SpellKind.BlackHeart or SpellKind.BloodMagic)
        {
            Require(state.Pending is { Kind: DecisionKind.CastSpell } && OfferedSpell(state) == e.Spell && state.InProgress!.Actor == e.Caster,
                "Black Heart and Blood Magic are cast when their model is asked, before its roll.");
            var progress = state.InProgress!;
            return paid with
            {
                Pending = null,
                InProgress = progress with { BonusDice = progress.BonusDice + 1, SpellAsked = true, BloodMagic = e.Spell == SpellKind.BloodMagic },
            };
        }
        Active(state, e.Caster, "A Cast Spell ACTION");
        Require(state.InProgress is null && state.Retreat is null && state.Pending is null && !state.Actions.HasFlag(SpellAction(e.Spell)),
            "A Cast Spell ACTION waits for the last action to finish, once per activation.");
        return paid with { Casting = new SpellUnderway(e.Spell, e.Caster, e.Cost) };
    }

    internal static ActionsTaken SpellAction(SpellKind spell) => spell switch
    {
        SpellKind.RainingBlood => ActionsTaken.RainingBlood,
        SpellKind.Slavemaster => ActionsTaken.Slavemaster,
        SpellKind.WhatIsYours => ActionsTaken.WhatIsYours,
        SpellKind.ExquisitePain => ActionsTaken.ExquisitePain,
        SpellKind.CovetedPosition => ActionsTaken.CovetedPosition,
        SpellKind.LightOfSamael => ActionsTaken.LightOfSamael,
        SpellKind.CharmOfAcedia => ActionsTaken.CharmOfAcedia,
        SpellKind.CallOfTheFlesh => ActionsTaken.CallOfTheFlesh,
        SpellKind.UncaringGluttony => ActionsTaken.Gluttony,
        _ => ActionsTaken.Inferno,
    };

    private static MatchState OnSpellDeclined(MatchState state, SpellDeclined e)
    {
        if (e.Spell == SpellKind.SerpentMoon)
        {
            Require(state.Pending is { Kind: DecisionKind.SerpentMoon } && MoonOffered(state)?.Id == e.Caster,
                "A model declines Blessing of the Serpent Moon only when asked.");
            return state with { Pending = null, InProgress = state.InProgress! with { MoonAsked = true } };
        }
        if (e.Spell == SpellKind.OracleCloak)
        {
            Require(state.Pending is { Kind: DecisionKind.OracleCloak } && CloakOffered(state)?.Id == e.Caster,
                "A model declines Oracle Beast Cloak only when asked.");
            return state with { Pending = null, Foreseen = state.Foreseen! with { Asked = true } };
        }
        if (e.Spell == SpellKind.TooProud)
        {
            Require(state.Pending is { Kind: DecisionKind.TooProud } && ProudOffered(state)?.Id == e.Caster,
                "A model declines Too Proud to Fall only when asked.");
            return state with { Pending = null, Foreseen = state.Foreseen! with { Asked = true, ProudAsked = true } };
        }
        Require(state.Pending is { Kind: DecisionKind.CastSpell } && OfferedSpell(state) == e.Spell && OfferedCaster(state) == e.Caster,
            "A model declines only the spell it was offered, when asked.");
        if (e.Spell == SpellKind.ShadowWalker)
        {
            return state with { Pending = null, Retreat = state.Retreat! with { SpellAsked = true } };
        }
        return state with { Pending = null, InProgress = state.InProgress! with { SpellAsked = true } };
    }

    // Raining Blood: the targets, 1 to 3 different enemy models on the battlefield within 18" of the caster, Down ones too.
    internal static string? RainRefusal(MatchState state, ModelState caster, ImmutableArray<ModelId> targets)
    {
        if (targets.IsDefaultOrEmpty || targets.Length > 3 || targets.Distinct().Count() != targets.Length)
        {
            return "Raining Blood names 1 to 3 different enemy models, one for each SIN MARKER paid.";
        }
        if (Board.BodyOf(state, caster) is not { } from)
        {
            return "The caster is not on the battlefield.";
        }
        foreach (var id in targets)
        {
            if (state.FindModel(id) is not { } target || target.Seat == caster.Seat || target.Status == ModelStatus.OutOfAction
                || Board.BodyOf(state, target) is not { } body || !Measure.IsWithin(from, body, RainReach))
            {
                return $"{id} is not an enemy model on the battlefield within 18\" of the caster.";
            }
        }
        return null;
    }

    private static readonly Length RainReach = Length.FromInches(18);

    private static MatchState OnHexTaken(MatchState state, HexTaken e)
    {
        Require(state.Casting is { } casting && casting.Spell == e.Spell && casting.Caster == e.Caster && e.Spell is SpellKind.WhatIsYours or SpellKind.ExquisitePain or SpellKind.CovetedPosition or SpellKind.CharmOfAcedia or SpellKind.CallOfTheFlesh or SpellKind.UncaringGluttony,
            "A hex takes effect after its own SpellCast.");
        if (e.Spell == SpellKind.CallOfTheFlesh)
        {
            // Rules 1.1 (U187): it waits for the next enemy model to activate; the caster's activation ends next.
            Require(e.Target == e.Caster && !e.Blessing, "Call of the Flesh is cast with no target: the next enemy model to activate answers it.");
            return state with { Casting = null, Actions = state.Actions | ActionsTaken.CallOfTheFlesh, Lure = e.Caster };
        }
        if (e.Spell == SpellKind.CharmOfAcedia)
        {
            // Rules 1.1 (U184): no target: the caster's next ACTION.
            Require(e.Target == e.Caster && !e.Blessing, "Charm of Acedia is cast on the caster's own next ACTION.");
            var charmed = state with { Casting = null, Actions = state.Actions | ActionsTaken.CharmOfAcedia };
            return charmed with { Charm = new CharmState(e.Caster, charmed.Actions) };
        }
        Require(Board.HexRefusal(state, state.FindModel(e.Caster)!, e.Spell, e.Target, e.Blessing, e.Piece) is null, "The hex's target must still be one it may take.");
        var next = state with { Casting = null, Actions = state.Actions | SpellAction(e.Spell) };
        var caster = next.FindModel(e.Caster)!;
        var target = next.FindModel(e.Target)!;
        switch (e.Spell)
        {
            case SpellKind.WhatIsYours:
                next = TurnRules.WithModel(next, e.Blessing ? target with { BlessingMarkers = target.BlessingMarkers - 1 } : target with { BloodMarkers = target.BloodMarkers - 1 });
                caster = next.FindModel(e.Caster)!;
                return TurnRules.WithModel(next, e.Blessing
                    ? caster with { BlessingMarkers = Math.Min(BloodMarkers.Max, caster.BlessingMarkers + 1) }
                    : caster with { BloodMarkers = Math.Min(BloodMarkers.Max, caster.BloodMarkers + 1) });
            // Rules 1.1 (U220): for the rest of the match it is the model it would be without that piece.
            case SpellKind.UncaringGluttony:
                return next with { Setup = next.Setup!.With(e.Target, next.Setup.ProfileOf(e.Target)!.KitPieces().First(k => k.Id == e.Piece).Without) };
            case SpellKind.ExquisitePain:
            {
                var placed = state.Casting!.Cost;
                var warded = Wards(next, target, placed);
                return TurnRules.WithModel(next, target with
                {
                    WardSpent = target.WardSpent || warded,
                    BloodMarkers = Math.Min(BloodMarkers.Max, target.BloodMarkers + placed - (warded ? 1 : 0)),
                });
            }
            default:
                next = TurnRules.WithModel(next, caster with { Position = target.Position, Under = target.Under, Hidden = false });
                return TurnRules.WithModel(next, target with { Position = caster.Position, Under = caster.Under, Hidden = false });
        }
    }

    // Rules 1.1 Light of Samael (U182).
    private static MatchState OnSamaelBurned(MatchState state, SamaelBurned e)
    {
        Require(state.Casting is { Spell: SpellKind.LightOfSamael } casting && casting.Caster == e.Caster, "Light of Samael takes effect after its own SpellCast.");
        var caster = state.FindModel(e.Caster)!;
        Require(Board.HexRefusal(state, caster, SpellKind.LightOfSamael, e.Target, false) is null, "Light of Samael's target is an enemy model in sight within 24\".");
        var target = state.FindModel(e.Target)!;
        var profile = state.Setup!.ProfileOf(e.Target)!;
        Require(e.Injury.NetDice == 0 && !e.Injury.Deadly && e.Injury.Modifier == InjuryRoll.CombineModifiers([profile.Armour])
            && e.Injury.TargetAlreadyDown == (target.Status == ModelStatus.Down), "Light of Samael's Injury Roll is a plain one, with the model's armour.");
        Require(e.Tough == ToughSaves(state, target, e.Injury.Outcome), "TOUGH turns the model's first Out of Action result into Down, and nothing else.");
        Require(e.Spared == MementoSaves(state, target, e.Injury.Outcome), "Memento Mori turns the model's first Out of Action result into No Effect, and nothing else.");
        Require(e.Warded == Wards(state, target, e.ResultMarkers), "The Sacrificial Lamb keeps off the first BLOOD MARKER placed on the model, and only that one.");
        Require(e.Suffering == (state.Setup.ProfileOf(e.Caster)!.MortalSuffering && e.PlacedMarkers > 0), "Mortal Suffering turns the markers into SIN MARKERS on the caster.");
        var blood = e.Suffering ? 0 : e.PlacedMarkers;
        var hurt = Hurt(target, e.Result, Math.Min(BloodMarkers.Max, target.BloodMarkers + blood), e.Tough || e.Spared) with { WardSpent = target.WardSpent || e.Warded };
        var drives = hurt.Status != ModelStatus.OutOfAction && Board.DrivenBySamael(state, target);
        Require(drives ? e.Driven is >= 1 and <= 6 : e.Driven == 0, "A model on a base of 32 mm or less that stays on the battlefield is driven back a D6\".");
        Require(e.DrivenTo == (e.Driven > 0 ? DontBreathe.BlownTo(state, target, Board.BodyOf(state, caster)!.Centre, e.Driven) : null),
            "It is driven straight away from the caster, stopping at models, the table's edge and terrain it would have to climb.");
        if (e.DrivenTo is { } to)
        {
            hurt = Board.Placed(state, hurt, to) with { DugInAt = null, Hidden = false };
        }
        var next = TurnRules.WithModel(state, hurt) with { Casting = null, Actions = state.Actions | ActionsTaken.LightOfSamael };
        if (e.Suffering)
        {
            var sinner = next.FindModel(e.Caster)!;
            next = TurnRules.WithModel(next, sinner with { SinMarkers = Math.Min(BloodMarkers.Max, sinner.SinMarkers + e.PlacedMarkers) });
        }
        return next;
    }

    private static MatchState OnBloodRained(MatchState state, BloodRained e)
    {
        Require(state.Casting is { Spell: SpellKind.RainingBlood } casting && casting.Caster == e.Caster && casting.Cost == e.Targets.Length,
            "Raining Blood places one BLOOD MARKER for each SIN MARKER paid.");
        Require(RainRefusal(state, state.FindModel(e.Caster)!, e.Targets) is null, "Raining Blood's targets are enemy models on the battlefield within 18\".");
        var warded = e.Targets.Where(t => Wards(state, state.FindModel(t)!, 1)).ToList();
        Require(!e.Warded.IsDefault && e.Warded.SequenceEqual(warded), "The Sacrificial Lamb keeps off the first BLOOD MARKER placed on the model, and only that one.");
        var next = state with { Casting = null, Actions = state.Actions | ActionsTaken.RainingBlood };
        foreach (var id in e.Targets)
        {
            var model = next.FindModel(id)!;
            next = TurnRules.WithModel(next, e.Warded.Contains(id)
                ? model with { WardSpent = true }
                : model with { BloodMarkers = Math.Min(BloodMarkers.Max, model.BloodMarkers + 1) });
        }
        return next;
    }

    // Perversion of God's Law: the opponent takes Count of the BLOOD MARKERS just placed off again, with as many SIN
    // MARKERS.
    private static MatchState OnLawPerverted(MatchState state, LawPerverted e)
    {
        Require(state.Pending is { Kind: DecisionKind.Perversion } && state.PervertOwed is { } owed && owed.Model == e.Model && e.Count >= 0 && e.Count <= owed.Most,
            "The opponent takes off at most as many SIN MARKERS as BLOOD MARKERS were just placed and the model holds, once, when asked.");
        var model = state.FindModel(e.Model)!;
        return TurnRules.WithModel(state, model with { BloodMarkers = model.BloodMarkers - e.Count, SinMarkers = model.SinMarkers - e.Count }) with { Pending = null, PervertOwed = null };
    }

    // Glory Lost: +1 DICE to the model's Melee Attacks while friendly models with Glory Lost on the battlefield hold 3 or
    // more SIN MARKERS between them.
    internal static int GloryDice(MatchState state, ModelId attacker) =>
        state.Setup!.ProfileOf(attacker)!.GloryLost && state.FindModel(attacker) is { } model
        && state.Models.Where(m => m.Seat == model.Seat && m.Position is not null && m.Status != ModelStatus.OutOfAction && state.Setup.ProfileOf(m.Id)!.GloryLost).Sum(m => m.SinMarkers) >= 3
            ? 1 : 0;

    // Beacon of Corruption: +1 SIN MARKER as the model activates; Totemic: +1 as a DEMONIC model activates within 1" of
    // a friendly model with Totemic (not itself).
    private static int SinsOnActivation(MatchState state, ModelState model)
    {
        var profile = state.Setup?.ProfileOf(model.Id);
        if (profile is null)
        {
            return 0;
        }
        var gain = profile.BeaconOfCorruption ? 1 : 0;
        if (profile.Traits.HasFlag(ModelTraits.Demonic) && Board.BodyOf(state, model) is { } body
            && state.Models.Any(t => t.Seat == model.Seat && t.Id != model.Id && t.Position is not null && t.Status != ModelStatus.OutOfAction
                && state.Setup!.ProfileOf(t.Id)!.Totemic && Board.BodyOf(state, t) is { } saint && Measure.IsWithin(body, saint, TotemReach)))
        {
            gain++;
        }
        return gain;
    }

    private static readonly Length TotemReach = Length.FromInches(1);

    // The Injury Roll's modifiers: the weapon's and the target's, and (U152) -1 for every 2 SIN MARKERS paid for Blessing
    // of the Serpent Moon, all added up and floored together (U128).
    internal static int[] InjuryModifiers(MatchState state, RollInProgress progress, ModelId target)
    {
        var armed = AttackProfile(state, progress);
        var modifiers = AttackDice.InjuryModifiers(armed, state.Setup!.ProfileOf(target)!, progress.Kind);
        // Rules 1.1 (U200): the weapon's own rule (Headtaker, Shotel).
        var more = progress.Martyrdom ? 0 : PerkRules.ModifierParts(state, target, progress.Kind, armed).Sum(p => p.Value);
        return [.. modifiers, .. progress.Moon > 0 ? [-progress.Moon] : Array.Empty<int>(), .. more != 0 ? [more] : Array.Empty<int>()];
    }

    // Rules 1.1 (U159): the model an Injury Roll was just rolled for, if its player is still to be asked about Oracle Beast
    // Cloak (it has the spell, has not cast it this Turn, and the SIN MARKERS are there).
    internal static ModelState? CloakOffered(MatchState state) =>
        state.Foreseen is { Asked: false } foreseen && state.FindModel(foreseen.Target) is { } model && CloakReady(state, model.Id) ? model : null;

    // Rules 1.1 (U181): the model a shown Injury Roll would take Down, if its player is still to be asked about Too Proud to Fall.
    internal static ModelState? ProudOffered(MatchState state) =>
        state.Foreseen is { ProudAsked: false, Cloaked: false } foreseen && state.FindModel(foreseen.Target) is { } model && state.InProgress is { } progress
        && ProudReady(state, model, foreseen.Injury, progress.Bloodbath) ? model : null;

    // Whether an Injury Roll with that result would take a standing model with Too Proud to Fall Down while it can pay for
    // the spell (TOUGH's Down counts; Memento Mori's No Effect does not).
    internal static bool ProudReady(MatchState state, ModelState model, InjuryRollResult injury, bool bloodbath) =>
        model.Status == ModelStatus.Standing && state.Setup?.ProfileOf(model.Id) is { TooProud: true }
        && !(injury.Outcome == InjuryOutcome.OutOfAction && MementoSaves(state, model, injury.Outcome))
        && (injury.Outcome == InjuryOutcome.Down || ToughSaves(state, model, injury.Outcome, bloodbath))
        && SpellRefusal(state, model.Id, SpellKind.TooProud, 2) is null;

    // Whether a roll for the model may be cloaked now: it has the spell, has not cast it this Turn and can pay for it.
    internal static bool CloakReady(MatchState state, ModelId model) =>
        !state.CloaksUsed.Contains(model) && SpellRefusal(state, model, SpellKind.OracleCloak, 3) is null;

    // Rules 1.1 (U161): Left-Hand Path: the Move or Dash ACTION is taken; where the model reappears is asked next.
    private static MatchState OnVanishDeclared(MatchState state, VanishDeclared e)
    {
        Require(state.Casting is { Spell: SpellKind.LeftHandPath } casting && casting.Caster == e.Model, "A model vanishes once Left-Hand Path is paid for.");
        var action = e.Dash ? ActionsTaken.Dash : ActionsTaken.Move;
        Require(!state.Actions.HasFlag(action), "Left-Hand Path is the model's Move or Dash ACTION, once each per activation.");
        return state with { Casting = null, Actions = state.Actions | action, Vanishing = e.Model };
    }

    private static MatchState OnModelVanished(MatchState state, ModelVanished e)
    {
        Require(state.Pending is { Kind: DecisionKind.VanishTo } && state.Vanishing == e.Model, "A model reappears only when its player is asked where.");
        var model = state.FindModel(e.Model)!;
        Require(model.Position == e.From && Board.VanishRefusal(state, model, e.At) is null,
            "Left-Hand Path ends within 24\" of where the model stood, set up as any model is and more than 1\" from every enemy.");
        return TurnRules.WithModel(state, model with { Position = e.At, Under = false, DugInAt = null }) with { Pending = null, Vanishing = null };
    }

    // Rules 1.1 (U228): Eye of God.
    private static MatchState OnRollForeseen(MatchState state, RollForeseen e)
    {
        Require(state.InProgress is { } progress && progress.Actor == e.Model && state is { Pending: null, EyeRoll: null } && GearRules.Has(state, e.Model, Gear.EyeOfGod) && e.Check is { Outcome: SuccessOutcome.Failure, Rerolled: false, Automatic: false },
            "Only a failed Success Roll of a model with Eye of God is shown before it counts.");
        return state with { EyeRoll = new(e.Model, e.Check), GearChoices = state.GearChoices.Insert(0, new(e.Model, Gear.EyeOfGod)) };
    }

    private static MatchState OnInjuryForeseen(MatchState state, InjuryForeseen e)
    {
        Require(state.InProgress is { Stage: RollStage.InjuryRoll, Target: { } target } && target == e.Target && state.Pending is null && state.Foreseen is null
            && (CloakReady(state, e.Target) && e.Injury.Outcome != InjuryOutcome.NoEffect || ProudReady(state, state.FindModel(e.Target)!, e.Injury, state.InProgress!.Bloodbath)),
            "An Injury Roll is shown before it takes effect only for a model that can cast Oracle Beast Cloak, and only when it would do something.");
        return state with { Foreseen = new Foresight(e.Target, e.Injury) };
    }

    // Rules 1.1 (U152): the model an Injury Roll is about to be made against, if it may cast Blessing of the Serpent Moon
    // and has not been asked for this roll.
    internal static ModelState? MoonOffered(MatchState state) =>
        state.InProgress is { Stage: RollStage.InjuryRoll, MoonAsked: false, MarkersAsked: false, Target: { } target }
        && state.FindModel(target) is { } model && SpellRefusal(state, target, SpellKind.SerpentMoon, 2) is null
            ? model : null;

    // Rules 1.1 (U153): why Slavemaster cannot command that model, or null: a friendly Chain Fiend on the battlefield within
    // 18" of the caster.
    internal static string? FiendRefusal(MatchState state, ModelState caster, ModelId fiendId) =>
        state.FindModel(fiendId) is not { } fiend || fiend.Seat != caster.Seat || state.Setup!.ProfileOf(fiendId) is not { ChainFiend: true }
            ? "Slavemaster commands a friendly Chain Fiend."
        : fiend.Status == ModelStatus.OutOfAction || Board.BodyOf(state, fiend) is not { } body || Board.BodyOf(state, caster) is not { } from
            ? "That Chain Fiend is not on the battlefield."
        : !Measure.IsWithin(from, body, FiendReach) ? "That Chain Fiend is more than 18\" from the caster."
        : null;

    private static readonly Length FiendReach = Length.FromInches(18);

    private static MatchState OnFiendChosen(MatchState state, FiendChosen e)
    {
        Require(state.Casting is { Spell: SpellKind.Slavemaster } casting && casting.Caster == e.Caster, "Slavemaster's Chain Fiend is named as the spell is paid for.");
        Require(FiendRefusal(state, state.FindModel(e.Caster)!, e.Fiend) is null, "Slavemaster commands a friendly Chain Fiend on the battlefield within 18\".");
        return state with { Casting = null, Commanded = new FiendCommand(e.Caster, e.Fiend) };
    }

    private static MatchState OnFiendOrdered(MatchState state, FiendOrdered e)
    {
        var command = state.Commanded;
        Require(state.Pending is { Kind: DecisionKind.FiendOrder } && command is { Order: null } && command.Fiend == e.Fiend && Enum.IsDefined(e.Order),
            "The Chain Fiend's command is given when its player is asked.");
        var fiend = state.FindModel(e.Fiend)!;
        if (e.Order == FiendOrder.Sacrifice)
        {
            return TurnRules.WithModel(state, Hurt(fiend, InjuryOutcome.OutOfAction, fiend.BloodMarkers, false)) with
            {
                Pending = null,
                Commanded = null,
                Actions = state.Actions | ActionsTaken.Slavemaster,
            };
        }
        Require(fiend.Status == ModelStatus.Standing && fiend.Position is not null, "Only a standing Chain Fiend can Fight, Move or Shoot.");
        return Lend(state with { Pending = null, Actions = state.Actions | ActionsTaken.Slavemaster }, command! with { Order = e.Order });
    }

    // The command's Fiend acts in the active model's place until CommandEnded gives the activation back.
    private static MatchState Lend(MatchState state, FiendCommand command) =>
        state with
        {
            Commanded = command with
            {
                Actions = state.Actions,
                Aiming = state.Aiming,
                CounterCharging = state.CounterCharging,
                MovementHalved = state.MovementHalved,
                ActionsAtCharge = state.ActionsAtCharge,
                Split = state.Split,
                MustCharge = state.MustCharge,
                ShotWeapon = state.ShotWeapon,
            },
            ActiveModel = command.Fiend,
            Actions = ActionsTaken.None,
            Aiming = false,
            CounterCharging = false,
            MovementHalved = false,
            ActionsAtCharge = ActionsTaken.None,
            Split = null,
            MustCharge = null,
            ShotWeapon = 0,
        };

    // Whether the commanded Chain Fiend's ACTION is over: it is no longer standing, a roll ended it, or it has taken its
    // ACTION (a Fight's further CLEAVE attacks wait for its player).
    internal static bool CommandDone(MatchState state) =>
        state.Commanded is { Order: { } order } command && order != FiendOrder.Sacrifice
        && state.InProgress is null && state.Retreat is null && state.Pending is null && state.MineStop is null
        && (state.FindModel(command.Fiend) is not { Status: ModelStatus.Standing, Position: not null } || state.MustEndActivation || state.ReloadEnds
            || state.Actions.HasFlag(order switch { FiendOrder.Fight => ActionsTaken.Fight, FiendOrder.Move => ActionsTaken.Move, _ => ActionsTaken.Shoot })
                && (state.AttacksLeft is not { Free: false, Next: { Length: > 0 } next } || command.Claws && next[0].Weapon != 0) && state.Volley is null);

    // Rules 1.1 (U156): the Bursting Gut's own turn in its queue: no roll, the Thrall is taken Out of Action.
    // Rules 1.1 (U164): the Thrall's player keeps its Bursting Gut this time.
    private static MatchState OnGutHeld(MatchState state, GutHeld e)
    {
        Require(state.Pending is { Kind: DecisionKind.Burst } && !state.GutsOwed.IsDefaultOrEmpty && state.GutsOwed[0] == e.Model,
            "A Bursting Gut is kept only when its player is asked.");
        return state with { Pending = null, GutsOwed = state.GutsOwed.RemoveAt(0) };
    }

    // Rules 1.1 (U164): the model whose move an event ends, or null.
    internal static ModelId? MoverOf(GameEvent e) => e switch
    {
        ModelMoved m => m.Model,
        ChargeMoved c => c.Model,
        RetreatResolved { Moved: true } r => r.Model,
        ChargeCarriedOn c => c.Model,
        TimeSlipped t => t.Model,
        ClawMoved c => c.Model,
        GearUsed { Moved: { } m } => m,
        RiteUsed { At: not null } r => r.Model,
        ModelVanished v => v.Model,
        PuppetMoved p => p.Model,
        RallyMoved r => r.Model,
        TimeSplit t => t.Model,
        _ => null,
    };

    // Rules 1.1 (U164): a Thrall whose Bursting Gut its player may burst now: unspent, standing on the battlefield.
    internal static bool GutReady(MatchState state, ModelState thrall) =>
        (state.Setup?.ProfileOf(thrall.Id) is { BurstingGut: true } || GearRules.Has(state, thrall.Id, Gear.Sarcophagus)) && !thrall.MartyrdomSpent && thrall.Status == ModelStatus.Standing && thrall.Position is not null;

    // After every event: the Thralls still owed a question that can still burst; and, when a standing enemy has just ended
    // a move within 3" of a ready Thrall, that Thrall is owed one (each once until answered).
    // Great War (U171, p. 195): each model this event took Out of Action scores the opponent its Cost / 10 in ducats plus
    // its Cost / 3 in Glory, each rounded up. Done after any event, as Absorb is, since many events take models out.
    private static MatchState WarScore(MatchState before, MatchState next)
    {
        if (!GreatWar.Is(next.Setup) || before.Models == next.Models)
        {
            return next;
        }
        foreach (var model in next.Models)
        {
            if (model.Status == ModelStatus.OutOfAction && before.FindModel(model.Id) is { Status: not ModelStatus.OutOfAction }
                && GreatWar.PointsFor(next.Setup!.ProfileOf(model.Id)) is > 0 and var points)
            {
                var scorer = next.SeatFor(model.Seat.Opponent());
                next = TurnRules.WithSeat(next, model.Seat.Opponent(), scorer with { VictoryPoints = scorer.VictoryPoints + points });
            }
        }
        return next;
    }

    private static MatchState GutsDue(GameEvent e, MatchState next)
    {
        if (next.Setup is null || next.Phase == Phase.Ended)
        {
            return next.GutsOwed.IsDefaultOrEmpty ? next : next with { GutsOwed = [] };
        }
        var owed = next.GutsOwed.IsDefaultOrEmpty ? [] : next.GutsOwed.Where(t => next.FindModel(t) is { } m && GutReady(next, m)).ToImmutableArray();
        if (MoverOf(e) is { } mover && next.FindModel(mover) is { Status: ModelStatus.Standing } moved && Board.BodyOf(next, moved) is { } body)
        {
            foreach (var thrall in next.Models.Where(m => m.Seat != moved.Seat && GutReady(next, m) && !owed.Contains(m.Id)
                && Board.BodyOf(next, m) is { } gut && Measure.IsWithin(gut, body, GutReach)))
            {
                owed = owed.Add(thrall.Id);
            }
        }
        return owed.SequenceEqual(next.GutsOwed.IsDefault ? [] : next.GutsOwed) ? next : next with { GutsOwed = owed };
    }

    private static readonly Length GutReach = Length.FromInches(3);

    // U175 (core rules p. 42): each model this event took Down while within 1" of a ledge owes its ledge Success Roll, with
    // the enemy model whose roll or activation took it Down (the attacker first, else the active model). An owed model
    // that is no longer Down (taken Out of Action meanwhile) or no longer by a ledge (a retreater's fall path) owes it no
    // more.
    private static MatchState LedgesDue(MatchState before, GameEvent e, MatchState next)
    {
        var owed = next.LedgesOwed.IsDefault ? [] : next.LedgesOwed;
        if (next.Setup?.Scenario is null || next.Phase == Phase.Ended)
        {
            return owed.IsEmpty ? next : next with { LedgesOwed = [] };
        }
        var kept = owed.Where(o => next.FindModel(o.Model) is { Position: not null } m && (m.Status == ModelStatus.Down || o.Thrown && m.Status == ModelStatus.Standing) && Board.LedgeOf(next, m) is not null).ToImmutableArray();
        if (e is not LedgeRolled)
        {
            foreach (var model in next.Models)
            {
                if (model.Status == ModelStatus.Down && before.FindModel(model.Id) is { Status: ModelStatus.Standing }
                    && !kept.Any(o => o.Model == model.Id) && Board.LedgeOf(next, model) is not null)
                {
                    kept = kept.Add(new LedgeOwed(model.Id, LedgeCause(before, model)));
                }
            }
        }
        return kept.SequenceEqual(owed) ? next : next with { LedgesOwed = kept };
    }

    private static ModelId? LedgeCause(MatchState before, ModelState fallen)
    {
        foreach (var id in new[] { before.InProgress?.Actor, before.ActiveModel })
        {
            if (id is { } cause && before.FindModel(cause) is { } causer && causer.Seat != fallen.Seat)
            {
                return cause;
            }
        }
        return null;
    }

    // U175: the ledge Success Roll (a plain roll: it is made before the model is Down). A Failure moves it to the ground
    // beside the nearest open side; a drop of 3" or more owes the Fall's Injury Roll (ModelFell) next.
    private static MatchState OnLedgeRolled(MatchState state, LedgeRolled e)
    {
        Require(!state.LedgesOwed.IsDefaultOrEmpty && state.LedgesOwed[0].Model == e.Model && state.Pending is null && state.LedgeFall is null,
            "Only the model next owed a ledge roll makes one.");
        Require(e.Check.NetDice == 0 && !e.Check.Risky, "A ledge roll is a plain Success Roll.");
        var owed = state.LedgesOwed[0];
        var model = state.FindModel(e.Model)!;
        var rest = state with { LedgesOwed = state.LedgesOwed.RemoveAt(0) };
        var ledge = Board.LedgeOf(state, model);
        Require(ledge is not null, "The model must stand within 1\" of a ledge.");
        if (e.Check.Outcome != Dice.SuccessOutcome.Failure)
        {
            Require(e.Landing is null, "A model that passes its ledge roll stays where it is.");
            return rest;
        }
        Require(e.Landing == ledge!.Value.Landing, "A model that fails its ledge roll Falls to the ground beside the nearest open side.");
        if (e.Landing is not { } landing)
        {
            return rest;
        }
        var moved = TurnRules.WithModel(rest, model with { Position = landing, Under = false });
        var (from, drop) = (ledge.Value.Id, ledge.Value.Height);
        // Rules 1.1 (U221): no Injury Roll for a levitating model's Fall.
        return drop >= Towers.FallHeight && !PerkRules.Has(state, model.Id, Perks.Levitates)
            ? moved with { LedgeFall = new LedgeFall(model.Id, from, drop, owed.Cause, Board.ScenarioOf(state)!.ObjectiveIds.Contains(from)) }
            : moved;
    }

    private static MatchState OnGutSpent(MatchState state, GutSpent e)
    {
        Require(state.InProgress is { Stage: RollStage.InjuryRoll } p && BearerTakenOut(state, p) && p.Actor == e.Model && p.Target == e.Model && p.BlastQueue.IsDefaultOrEmpty,
            "A Bursting Gut's Thrall is taken Out of Action once every other model within 3\" is hit.");
        var thrall = state.FindModel(e.Model)!;
        return AttackOver(TurnRules.WithModel(state, Hurt(thrall, InjuryOutcome.OutOfAction, thrall.BloodMarkers, false)), state.InProgress!);
    }

    private static MatchState OnCommandEnded(MatchState state, CommandEnded e)
    {
        var command = state.Commanded;
        Require(command is { Order: { } order } && order != FiendOrder.Sacrifice && command.Fiend == e.Fiend && state.ActiveModel == e.Fiend
                && state.InProgress is null && state.Retreat is null && state.Pending is null && state.MineStop is null,
            "A commanded model gives the activation back once its ACTION is resolved.");
        return state with
        {
            ActiveModel = command!.Caster,
            Actions = command.Actions,
            Aiming = command.Aiming,
            CounterCharging = command.CounterCharging,
            MovementHalved = command.MovementHalved,
            ActionsAtCharge = command.ActionsAtCharge,
            Split = command.Split,
            MustCharge = command.MustCharge,
            ShotWeapon = command.ShotWeapon,
            MustEndActivation = false,
            ReloadEnds = false,
            AttacksLeft = state.AttacksLeft is { Free: false } left && left.Attacker == e.Fiend ? null : state.AttacksLeft,
            Commanded = null,
        };
    }

    private const ModelTraits GuardKeywords = ModelTraits.Pilgrim | ModelTraits.Cult;

    private static MatchState OnHitTakenByGuard(MatchState state, HitTakenByGuard e)
    {
        Require(state.Pending is { Kind: DecisionKind.Bodyguard } && state.InProgress is { Target: { } hit } && hit == e.Target
            && Guards(state).Contains(e.Guard), "Only a Bodyguard within 1\" of the model hit may take the hit, when its player is asked.");
        var progress = state.InProgress!;
        var profile = AttackProfile(state, progress);
        var guard = state.Setup!.ProfileOf(e.Guard)!;
        var (bonus, penalty) = progress.Kind == AttackKind.Ranged
            ? AttackDice.InjuryDice(profile, AttackKind.Ranged, progress.Critical, meleeOnDownTarget: false, progress.InjuryDiceLater, guard)
            : AttackDice.InjuryDice(profile, AttackKind.Melee, progress.Critical, meleeOnDownTarget: false, FinishDice(state, progress, e.Guard), guard);
        return state with
        {
            Pending = null,
            InProgress = progress with { Target = e.Guard, BonusDice = bonus, PenaltyDice = penalty, GuardAsked = true, MarkersAsked = false, BlessingsAsked = false, SpellAsked = false, MoonAsked = false, Moon = 0 },
        };
    }

    private static MatchState OnGuardDeclined(MatchState state, GuardDeclined e)
    {
        Require(state.Pending is { Kind: DecisionKind.Bodyguard } && state.InProgress is { Target: { } hit } && hit == e.Target,
            "The hit stays on its model only when its player is asked about a Bodyguard.");
        return state with { Pending = null, InProgress = state.InProgress! with { GuardAsked = true } };
    }

    // Rules 1.1 (U143): the target of a failed single attack, when it has Time Slip, stands on the battlefield, is not
    // retreating, and has somewhere to slip to. A forced shot at a friend and a scattered attack do not count.
    private static ModelId? Slipper(MatchState state, RollInProgress progress) =>
        progress is { FriendlyFire: false, Target: { } target } && state.Retreat is null
        && state.Setup?.ProfileOf(target)?.TimeSlip == true && state.FindModel(target) is { Status: not ModelStatus.OutOfAction, Position: not null } slipper
        && Board.SlipPoints(state, slipper).Count > 0 ? target : null;

    private static MatchState OnTimeSlipped(MatchState state, TimeSlipped e)
    {
        Require(state.Pending is { Kind: DecisionKind.TimeSlip } && state.SlipOwed == e.Model, "A model slips through time only when its player is asked.");
        var model = state.FindModel(e.Model)!;
        Require(model.Position == e.From, "The slip starts where the model stands.");
        Require(Board.SlipRefusal(state, model, e.At) is null, "The model must slip to within 6\" of where it stood, onto open ground more than 1\" from every enemy.");
        return TurnRules.WithModel(state, model with { Position = e.At, Under = false, DugInAt = null }) with { Pending = null, SlipOwed = null };
    }

    // Rules 1.1 Abyssal Claws (U158): an attack with the claws (weapon 0), in the model's own activation or a free strike (U246),
    // that took its target from Standing to Down or from Standing or Down to Out of Action, once per Turn: the move is owed.
    private static MatchState Claws(MatchState before, MatchState after, InjuryRolled e)
    {
        if (before.InProgress is not { Kind: AttackKind.Melee, Weapon: 0 } progress || progress.Actor != e.Attacker
            || before.Setup?.ProfileOf(e.Attacker) is not { AbyssalClaws: true }
            || (progress.FreeFight ? !GearRules.Has(before, e.Attacker, Gear.ClawsStrike) : after.ActiveModel != e.Attacker)
            || !after.ClawsUsed.IsDefaultOrEmpty && after.ClawsUsed.Contains(e.Attacker)
            || after.FindModel(e.Attacker) is not { Status: ModelStatus.Standing, Position: not null }
            || before.FindModel(e.Target) is not { } was || after.FindModel(e.Target) is not { } now
            || now.Status == was.Status || now.Status == ModelStatus.Standing || after.MustEndActivation || after.ReloadEnds)
        {
            return after;
        }
        return after with { ClawsOwed = new ClawsDue(e.Attacker, e.Target) };
    }

    private static MatchState OnClawMoved(MatchState state, ClawMoved e)
    {
        Require(state.Pending is { Kind: DecisionKind.ClawMove } && state.ClawsOwed is { } due && due.Model == e.Model, "Abyssal Claws move only when their player is asked.");
        var model = state.FindModel(e.Model)!;
        Require(model.Position == e.From && e.At != e.From, "The move starts where the model stands and goes somewhere.");
        Require(Board.StraightRefusal(state, model, e.At, Board.ClawReach) is null, "Abyssal Claws move the model up to 3\" in a straight line.");
        var moved = TurnRules.WithModel(state, Board.Placed(state, model, e.At) with { DugInAt = null });
        Require(e.FightsAgain == Board.ClawFightsAgain(moved, e.Model, state.ClawsOwed!.Target), "It fights again only when it ends within 1\" of another enemy.");
        moved = moved with { Pending = null, ClawsOwed = null, ClawsUsed = state.ClawsUsed.Add(e.Model), AttacksLeft = null };
        return !e.FightsAgain ? moved
            : state.ActiveModel == e.Model ? moved with { Actions = state.Actions & ~ActionsTaken.Fight }
            : Lend(moved, new FiendCommand(state.ActiveModel!.Value, e.Model, FiendOrder.Fight) { Claws = true });
    }

    private static MatchState OnClawsHeld(MatchState state, ClawsHeld e)
    {
        Require(state.Pending is { Kind: DecisionKind.ClawMove } && state.ClawsOwed is { } due && due.Model == e.Model, "A model stays put only when its player is asked about Abyssal Claws.");
        return state with { Pending = null, ClawsOwed = null };
    }

    private static MatchState OnTimeSlipDeclined(MatchState state, TimeSlipDeclined e)
    {
        Require(state.Pending is { Kind: DecisionKind.TimeSlip } && state.SlipOwed == e.Model, "A model stays put only when its player is asked about Time Slip.");
        return state with { Pending = null, SlipOwed = null };
    }

    // Rules 1.1 (U149): why this Fight is not the one the split calls for, or null (no split named by this model): its first
    // Fight is with the charge's target; once redeployed, its second is with the second target and the first's weapon.
    internal static string? SplitFightRefusal(MatchState state, ModelId attacker, ModelId target, int weapon) =>
        state.Split is not { } split || split.Model != attacker ? null
        : state.Actions.HasFlag(ActionsTaken.Split)
            ? target != split.Second || weapon != split.Weapon ? $"After splitting through time the Temporal Assassin fights {split.Second} with the weapon of its first Fight." : null
        : !split.Fought && target != split.First ? $"Splitting through time, the Temporal Assassin fights {split.First}, the target of its charge, first."
        : null;

    // Rules 1.1 (U149): the Temporal Assassin's Charge Bonus is rolled, before it moves, and its player has not been asked
    // yet whether it splits: it has not fought this activation and some other enemy could be named.
    internal static bool SplitOffered(MatchState state) =>
        state.InProgress is { Stage: RollStage.ChargeMove, SplitAsked: false, Diving: false } p && p.Target is { } first && state.Pending is null
        && state.FindModel(p.Actor) is { } charger && state.Setup!.ProfileOf(p.Actor)!.TemporalAssassin && !state.Actions.HasFlag(ActionsTaken.Fight)
        && Board.SplitTargets(state, charger, first).Count > 0;

    // Rules 1.1 (U149): the Temporal Assassin's Fight with its first target is over (every attack done), and it has not been
    // redeployed yet: it is now (or the split lapses when it cannot be).
    internal static bool SplitPlaceOwed(MatchState state) =>
        state.Split is { Fought: true } split && state.Phase == Phase.Activation && state.ActiveModel == split.Model && !state.Actions.HasFlag(ActionsTaken.Split)
        && state.InProgress is null && state.AttacksLeft is null && state.Retreat is null && state.Pending is null;

    private static MatchState OnSplitDeclared(MatchState state, SplitDeclared e)
    {
        Require(state.Pending is { Kind: DecisionKind.SplitTarget } && state.InProgress is { Stage: RollStage.ChargeMove, SplitAsked: false } p && p.Actor == e.Model
            && p.Target == e.First && Board.SplitTargets(state, state.FindModel(e.Model)!, e.First).Contains(e.Second),
            "A Temporal Assassin splits through time when its player is asked, its second target one it could have chosen for this Charge.");
        return state with { Pending = null, InProgress = state.InProgress! with { SplitAsked = true }, Split = new TimeSplitState(e.Model, e.First, e.Second) };
    }

    private static MatchState OnSplitDeclined(MatchState state, SplitDeclined e)
    {
        Require(state.Pending is { Kind: DecisionKind.SplitTarget } && state.InProgress is { Stage: RollStage.ChargeMove, SplitAsked: false } p && p.Actor == e.Model,
            "A Temporal Assassin declines to split only when its player is asked.");
        return state with { Pending = null, InProgress = state.InProgress! with { SplitAsked = true } };
    }

    private static MatchState OnSplitLapsed(MatchState state, SplitLapsed e)
    {
        Require(SplitPlaceOwed(state) && state.Split!.Model == e.Model && Board.SplitPoints(state, state.FindModel(e.Model)!, state.Split.Second).Count == 0,
            "A split lapses only when the Temporal Assassin cannot be redeployed within 1\" of its second target.");
        return state with { Split = null };
    }

    // Rules 1.1 (U147): the Puppet Master's D6, then the straight move its player chose (no further than the D6).
    private static MatchState OnPuppetRolled(MatchState state, PuppetRolled e)
    {
        Require(state.Puppet is { Die: 0 } pull && pull.Priest == e.Priest && pull.Model == e.Model && e.Die is >= 1 and <= 6 && state.Pending is null,
            "The Puppet Master's D6 is rolled once, after its Success.");
        return state with { Puppet = state.Puppet! with { Die = e.Die } };
    }

    private static MatchState OnPuppetMoved(MatchState state, PuppetMoved e)
    {
        Require(state.Pending is { Kind: DecisionKind.PuppetMove } && state.Puppet is { Die: > 0 } pull && pull.Model == e.Model, "The model moves only when the Puppet Master's player is asked.");
        var model = state.FindModel(e.Model)!;
        Require(model.Position == e.From && Board.StraightRefusal(state, model, e.At, Length.FromInches(state.Puppet!.Die)) is null,
            "The Puppet Master moves the model in a straight line, no further than its D6, never onto a base or terrain it cannot cross.");
        var moved = e.At == e.From ? model : Board.Placed(state, model, e.At) with { DugInAt = null };
        return TurnRules.WithModel(state, moved) with { Pending = null, Puppet = null };
    }

    // Rules 1.1 (U148): a friend answering the Loudspeakers: up to 3" at the nearest enemy it can see; it counts as having
    // charged when that brings it within 1" of an enemy.
    private static MatchState OnRallyMoved(MatchState state, RallyMoved e)
    {
        Require(state.Rallying.Length > 0 && state.Rallying[0] == e.Model && state.Pending is null, "Only the next friend answering the Loudspeakers moves.");
        var model = state.FindModel(e.Model)!;
        var (at, towards) = Board.RallyEnd(state, model);
        var charged = at != model.Position && !Board.IsEngaged(state, model) && Board.IsEngaged(state, Board.Placed(state, model, at));
        Require(model.Position == e.From && e.At == at && e.Towards == towards && e.Charged == charged,
            "A friend answering the Loudspeakers moves up to 3\" straight at the nearest enemy it can see, as close as it can.");
        var moved = at == e.From ? model : Board.Placed(state, model, at) with { DugInAt = null };
        return TurnRules.WithModel(state, moved) with
        {
            Rallying = state.Rallying.RemoveAt(0),
            ChargedThisTurn = charged && !state.ChargedThisTurn.Contains(e.Model) ? state.ChargedThisTurn.Add(e.Model) : state.ChargedThisTurn,
        };
    }

    // Rules 1.1 (U149): the Temporal Assassin splits through time to its second target; its Fight ACTION is open again,
    // for that target and the first Fight's weapon only.
    private static MatchState OnTimeSplit(MatchState state, TimeSplit e)
    {
        // Answered as a decision, so the usual "no pending decision" of an active model's event does not apply.
        Require(state.ActiveModel == e.Model && state.FindModel(e.Model) is not null, "Only the active Temporal Assassin is redeployed.");
        var model = state.FindModel(e.Model)!;
        Require(state.Pending is { Kind: DecisionKind.SplitPlace } && state.Setup!.ProfileOf(e.Model)!.TemporalAssassin && model.Position == e.From
            && Board.SplitRefusal(state, model, e.Target, e.At) is null && state.Split!.Second == e.Target,
            "Temporal Assassin is redeployed when its player is asked, after its first Fight, to within 1\" of its second target.");
        return TurnRules.WithModel(state, model with { Position = e.At, Under = false, DugInAt = null }) with
        {
            Pending = null,
            Actions = (state.Actions & ~ActionsTaken.Fight) | ActionsTaken.Split,
        };
    }

    private static MatchState OnTalismanUsed(MatchState state, TalismanUsed e)
    {
        Require(state.Pending is { Kind: DecisionKind.UseTalisman } && state.ActiveModel == e.Model && state.MustEndActivation,
            "A Talisman is used only when its player is asked, after the model's failed Risky roll.");
        var model = state.FindModel(e.Model)!;
        return TurnRules.WithModel(state, model with { TalismansUsed = model.TalismansUsed + 1 }) with { Pending = null, MustEndActivation = false };
    }

    // Roster stage R5d (U108): a Dash roll's bonus dice: +1 within 4" of a friendly Musical Instrument (the dashing
    // model's own included); a climb roll's: the model's Mountaineer Kit.
    // Roster stage R6c (U119): +1 more for Agile, and +1 for Frightening Speed, Loping Dash or Mad Dash.
    // Rules 1.1 (U135): Mehteran, +1 more while that instrument is within 4".
    internal static int DashDice(MatchState state, ModelState model)
    {
        var fanfare = FanfareDice(state, model);
        var profile = state.Setup!.ProfileOf(model.Id)!;
        return fanfare + (fanfare > 0 && profile.Mehteran ? 1 : 0) + OwnDashDice(profile);
    }

    internal static int OwnDashDice(ModelProfile profile) => (profile.Agile ? 1 : 0) + (profile.SwiftDash ? 1 : 0);

    internal static int FanfareDice(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { } body && state.Models.Any(m => m.Seat == model.Seat && m.Position is not null
            && state.Setup!.ProfileOf(m.Id)!.Fanfare && (m.Id == model.Id || Board.BodyOf(state, m) is { } other && Measure.IsWithin(body, other, FanfareReach))) ? 1 : 0;

    private static readonly Length FanfareReach = Length.FromInches(4);

    // U198: the Mountaineer Kit is for climbing only, Agile for a jump too.
    internal static int ClimbDice(MatchState state, ModelId model, bool jump) => state.Setup!.ProfileOf(model) is { } p ? (jump ? 0 : p.ClimbDice) + (p.Agile ? 1 : 0) : 0;

    // The part of a climbing move before the climb: where a failed climb leaves the model (may be empty).
    internal static ImmutableArray<Point2> ClimbStopPath(MatchState state, RollInProgress progress)
    {
        var model = state.FindModel(progress.Actor)!;
        var at = Board.CheckMove(state, model, progress.DashPath).SideClimb!.Value;
        return progress.DashPath.Take(at).ToImmutableArray();
    }

    private static MatchState OnModelMoved(MatchState state, ModelMoved e)
    {
        var model = Active(state, e.Model, "A move");
        if (state.InProgress is { Stage: RollStage.ClimbMove or RollStage.ClimbStop } climb && climb.Actor == e.Model)
        {
            var expected = climb.Stage == RollStage.ClimbMove ? climb.DashPath : ClimbStopPath(state, climb);
            Require(e.Kind == (climb.ClimbAction == ActionsTaken.Move ? MoveKind.Move : MoveKind.Dash) && expected.SequenceEqual(e.Path),
                "A climbing move follows its roll: the whole path on a Success, only up to the climb on a Failure.");
            var climbed = Board.CheckMove(state, model, e.Path);
            Require(climbed.IsLegal && climbed.Cost == e.Cost, "The move must follow a legal path at the recorded cost.");
            var climbedTo = TurnRules.WithModel(state, Board.Placed(state, model, e.Path)) with
            {
                InProgress = null,
                MustEndActivation = climb.Stage == RollStage.ClimbStop && RiskyEnds(state, e.Model),
            };
            // U198: a mine on the way halts the move there, so a missed jump never comes to its gap.
            var halted = HaltAtMine(state, climbedTo, e.Model, e.Path);
            return halted.MineStop is null ? halted : halted with { JumpFall = null };
        }
        if (e.Kind == MoveKind.Move)
        {
            Require(state.InProgress is null && state.Retreat is null && (state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat)) == 0,
                "A model can take a Move or a Charge or a Retreat ACTION, but not more than one.");
            Require(ActionLimits.MoveExcluded(state, e.Model) is null, ActionLimits.HeavyText);
        }
        else
        {
            Require(state.InProgress is { Stage: RollStage.DashMove } p && p.Actor == e.Model && p.DashPath.SequenceEqual(e.Path), "A Dash moves only after its roll succeeded, along the declared path.");
        }
        var check = Board.CheckMove(state, model, e.Path);
        Require(check.IsLegal && check.Cost == e.Cost, "The move must follow a legal path at the recorded cost.");
        Require(check.SideClimb is null, "A move that climbs a tower's side needs its Risky Success Roll first.");
        var after = TurnRules.WithModel(state, Board.Placed(state, model, e.Path)) with
        {
            Actions = e.Kind == MoveKind.Move ? state.Actions | ActionsTaken.Move : state.Actions,
            InProgress = null,
        };
        return HaltAtMine(state, after, e.Model, e.Path);
    }

    private static MatchState OnMarkersSpent(MatchState state, MarkersSpent e)
    {
        Require(state.Pending is { } pending && pending.Seat == e.Spender && state.InProgress is { } progress, "No marker decision is pending for that seat.");
        var holder = state.FindModel(e.Model);
        Require(holder is not null && e.Count <= holder.Markers, "A model cannot spend more markers than it has.");
        var rolling = state.InProgress!;
        MatchState next;
        if (state.Pending!.Kind == DecisionKind.SpendMarkersOnSuccessRoll)
        {
            Require(e.Purpose == MarkerSpendPurpose.ReduceSuccessRoll && e.Model == rolling.Actor, "Those markers belong to the rolling model.");
            next = state with { InProgress = rolling with { PenaltyDice = rolling.PenaltyDice + e.Count } };
        }
        else if (state.Pending.Kind == DecisionKind.SpendMarkersOnInjuryRoll)
        {
            Require(e.Purpose is MarkerSpendPurpose.RaiseInjuryRoll or MarkerSpendPurpose.Bloodbath && e.Model == rolling.Target, "Those markers belong to the target.");
            // U123: a Bloodbath Roll's markers are its price, not INJURY DICE; the roll keeps one more die instead.
            Require(e.Purpose != MarkerSpendPurpose.Bloodbath || TurnSequence.BloodbathCost(state) == e.Count,
                "A Bloodbath Roll spends exactly 6 of the target's Blood Markers (3 if it is Down).");
            next = state with
            {
                InProgress = e.Purpose == MarkerSpendPurpose.Bloodbath ? rolling with { Bloodbath = true } : rolling with { BonusDice = rolling.BonusDice + e.Count },
            };
        }
        else
        {
            throw new InvalidEventException("No marker decision is pending.");
        }
        // Rules 1.1 (U144): Blood Markers are spent first, then Infection Markers.
        var blood = Math.Min(holder!.BloodMarkers, e.Count);
        return TurnRules.WithModel(next, holder with { BloodMarkers = holder.BloodMarkers - blood, InfectionMarkers = holder.InfectionMarkers - (e.Count - blood) }) with { Pending = null };
    }

    private static MatchState OnRangedAttackDeclared(MatchState state, RangedAttackDeclared e)
    {
        var attacker = Active(state, e.Attacker, "A Ranged Attack");
        Require(state.InProgress is null && state.Retreat is null && ShotAllowed(state, e.Attacker, e.Weapon),
            "A Shoot ACTION can be taken once per activation, and not with a Charge or Fight ACTION (unless ASSAULT) or, with a HEAVY weapon, a move; Burning Inferno once it is paid for.");
        var target = state.FindModel(e.Target);
        Require(target is not null, "Unknown target.");
        var facts = Board.Assess(state, attacker, target!, e.Weapon);
        Require(facts.IsLegal, "The attack is not legal here.");
        Require(facts.LongRange == e.LongRange && facts.InCover == e.InCover && facts.CoverTerrainId == e.CoverTerrainId
            && facts.AttackerLevel == e.AttackerLevel && facts.TargetLevel == e.TargetLevel && facts.Elevated == e.Elevated, "The declared modifiers do not match the positions.");
        Require(facts.IntoMelee == e.IntoMelee, "A target within 1\" of a friendly model needs the D6 that decides who is shot, and no other does.");
        // The declared facts with the weapon's keywords and the attacker's own dice (roster stages R1, R2).
        // U205: an ACTION's own Success Roll is no Ranged Attack.
        var gun = GearRules.Blest(state, e.Attacker, state.Setup!.ProfileOf(e.Attacker)!.Using(AttackKind.Ranged, e.Weapon));
        var spoken = gun.RangedWeaponKeywords.HasFlag(WeaponKeywords.Spoken);
        var (bonus, penalty, later) = AttackDice.Shot(gun, e.LongRange, e.InCover, e.Elevated, spoken ? null : state.Setup.ProfileOf(e.Target),
            !spoken && Whispers(state, state.FindModel(e.Target)!), spoken ? 0 : AimedDice(state, e.Attacker));
        // Hunt for Heroes (U190): the defence works is used for this Turn; a model that fires a Gun Battery does not move
        // in this activation.
        var works = Board.WorksUsedBy(state, attacker, e.Weapon);
        var stays = e.Weapon == ModelProfile.BatteryWeapon ? ActionsTaken.Move | ActionsTaken.Dash | ActionsTaken.Retreat : ActionsTaken.None;
        return state with
        {
            Actions = state.Actions | ShotAction(e.Weapon) | stays,
            WorksUsed = works is { } used ? state.WorksUsed.Add(used.Id) : state.WorksUsed,
            Casting = null,
            ShotWeapon = e.Weapon == ModelProfile.WordWeapon ? state.ShotWeapon : e.Weapon,
            InProgress = new RollInProgress(e.IntoMelee ? RollStage.TargetRoll : RollStage.ShotRoll, e.Attacker, e.Target, bonus, penalty, InjuryDiceLater: later, Weapon: e.Weapon),
        };
    }

    // Rules 1.1 (U151): a Burning Inferno is a Cast Spell ACTION, not a Shoot ACTION: it needs its spell paid for just
    // before; any other ranged weapon the Shoot ACTION's limits.
    private static bool ShotAllowed(MatchState state, ModelId attacker, int weapon) => ModelProfile.InfernoCost(weapon) is > 0 and var cost
        ? state.Casting is { Spell: SpellKind.BurningInferno } casting && casting.Caster == attacker && casting.Cost == cost
        : weapon == ModelProfile.WordWeapon ? !state.Actions.HasFlag(ActionsTaken.Word)
        : !ActionLimits.ShootTaken(state, weapon) && ActionLimits.ShootExcluded(state, attacker, weapon) is null;

    internal static ActionsTaken ShotAction(int weapon) => ModelProfile.InfernoCost(weapon) > 0 ? ActionsTaken.Inferno : weapon == ModelProfile.WordWeapon ? ActionsTaken.Word : ActionsTaken.Shoot;

    private static MatchState OnRangedSuccessRolled(MatchState state, RangedSuccessRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.ShotRoll } p && p.Actor == e.Attacker && p.Target == e.Target && state.Pending is null, "No attack roll is waiting.");
        Require(e.Fumbled == AttackDice.Fumbles(AttackProfile(state, state.InProgress!), e.Check), "A FUMBLE weapon fumbles exactly on a roll of 2.");
        return e.Fumbled ? Fumble(state, e.Check) : AfterShotRoll(state, e.Check);
    }

    // Rules 1.1 (U132): the fumbled attack hits its own attacker: a BLAST weapon's blast is centred on the attacker (it is
    // the blast's target, so its friends around it are caught), any other weapon's Injury Roll is the attacker's. A
    // failed Risky roll still ends the activation once the attack is over, as for a scattered attack (U103).
    private static MatchState Fumble(MatchState state, SuccessRollResult check)
    {
        var progress = state.InProgress!;
        var profile = AttackProfile(state, progress);
        Require(check.Risky == DragonHunt.RiskyAttack(state, progress.Actor, profile, AttackKind.Ranged) && check.NetDice == progress.BonusDice - progress.PenaltyDice,
            "The roll must carry the declared and spent dice, and be Risky exactly when the weapon is RISKY.");
        var turned = progress with
        {
            Target = progress.Actor,
            Critical = false,
            RiskyEnds = check.RiskyFailure && RiskyEnds(state, progress.Actor),
            MarkersAsked = false, BlessingsAsked = false, SpellAsked = false, MoonAsked = false, Moon = 0,
        };
        if (profile.RangedWeaponBlast > 0)
        {
            return state with { InProgress = turned with { Stage = RollStage.Blast, BonusDice = 0, PenaltyDice = 0 } };
        }
        var (bonus, penalty) = AttackDice.InjuryDice(profile, AttackKind.Ranged, critical: false, meleeOnDownTarget: false, progress.InjuryDiceLater, state.Setup!.ProfileOf(progress.Actor)!);
        return state with
        {
            InProgress = turned with { Stage = RollStage.InjuryRoll, Aimed = progress.Actor, FriendlyFire = true, BonusDice = bonus, PenaltyDice = penalty },
        };
    }

    // Roster stage R5a (U105): a Ranged Attack with a BLAST weapon at a point (p. 53). Its dice are those of any Ranged
    // Attack (the weapon's keywords, the model's own dice, Long Range); a point has no cover and no height to shoot at.
    private static MatchState OnPointAttackDeclared(MatchState state, PointAttackDeclared e)
    {
        var attacker = Active(state, e.Attacker, "A Ranged Attack");
        Require(state.InProgress is null && state.Retreat is null && ShotAllowed(state, e.Attacker, e.Weapon),
            "A Shoot ACTION can be taken once per activation, and not with a Charge or Fight ACTION (unless ASSAULT) or, with a HEAVY weapon, a move; Burning Inferno once it is paid for.");
        var facts = Board.AssessPoint(state, attacker, e.At, e.Weapon);
        Require(facts.IsLegal, "The attack is not legal here.");
        Require(facts.LongRange == e.LongRange, "The declared Long Range does not match the positions.");
        var (bonus, penalty, later) = AttackDice.Shot(GearRules.Blest(state, e.Attacker, state.Setup!.ProfileOf(e.Attacker)!.Using(AttackKind.Ranged, e.Weapon)), e.LongRange, false, false, aim: AimedDice(state, e.Attacker));
        // Rules 1.1 (U160): the Flame Cannon makes no Success Roll: its line hits next.
        // Rules 1.1 (U213): nor does a Gas Censer's Cloud of Gas.
        var flame = state.Setup!.ProfileOf(e.Attacker)!.Flames(e.Weapon) || GearRules.Clouds(state, e.Attacker, e.Weapon);
        return state with
        {
            Actions = state.Actions | ShotAction(e.Weapon),
            Casting = null,
            ShotWeapon = e.Weapon,
            InProgress = flame
                ? new RollInProgress(RollStage.Blast, e.Attacker, null, InjuryDiceLater: later, Weapon: e.Weapon) { BlastAt = e.At }
                : new RollInProgress(RollStage.ShotRoll, e.Attacker, null, bonus, penalty, InjuryDiceLater: later, Weapon: e.Weapon) { BlastAt = e.At },
        };
    }

    private static MatchState OnPointSuccessRolled(MatchState state, PointSuccessRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.ShotRoll, Target: null } p && p.Actor == e.Attacker && p.BlastAt == e.At && state.Pending is null,
            "No attack roll at that point is waiting.");
        return AfterShotRoll(state, e.Check);
    }

    // Roster stage R5a (U105): the models the blast at the aimed point hits, worked out again from the positions; then
    // the first one's Injury Roll. No model was the attack's target, so a Critical Success adds no dice to any of them.
    private static MatchState OnPointBlastHit(MatchState state, PointBlastHit e)
    {
        Require(state.InProgress is { Stage: RollStage.Blast, Target: null } p && p.Actor == e.Attacker && p.BlastAt == e.At && state.Pending is null,
            "No blast at that point is waiting.");
        var progress = state.InProgress!;
        Require(Board.PointHits(state, state.FindModel(e.Attacker)!, e.At, progress.Weapon).SequenceEqual(e.Hit),
            "The blast must hit exactly the models within its radius of the point that see it, and the friends of those beside them.");
        var caught = Ignite(state, e.Attacker, e.At, progress.Weapon);
        return e.Hit.IsEmpty
            ? AttackOver(caught, progress)
            : caught with { InProgress = NextBlastRoll(caught, progress with { Aimed = null, Critical = false }, e.Hit) };
    }

    // A Ranged Attack's Success Roll, at a model or (R5a) at a point: a miss, a scatter, a blast or the Injury Roll.
    private static MatchState AfterShotRoll(MatchState state, SuccessRollResult check)
    {
        var progress = state.InProgress!;
        var attacker = state.FindModel(progress.Actor)!;
        var profile = AttackProfile(state, progress);
        Require(check.Risky == DragonHunt.RiskyAttack(state, progress.Actor, profile, AttackKind.Ranged) && check.NetDice == progress.BonusDice - progress.PenaltyDice,
            "The roll must carry the declared and spent dice, and be Risky exactly when the weapon is RISKY.");
        if (check.Outcome == SuccessOutcome.Failure && profile.RangedWeaponBlast > 0 && (profile.RangedWeaponKeywords & WeaponKeywords.Scatter) != 0)
        {
            // Roster stage R4c (U103): SCATTER: the attack scatters (7 - the roll)" instead of missing (p. 57); a failed
            // Risky roll still ends the activation, once the attack is over.
            return state with
            {
                InProgress = progress with
                {
                    Stage = RollStage.Scatter,
                    ScatterInches = SuccessRoll.SuccessFrom - check.Dice.Total,
                    RiskyEnds = check.RiskyFailure && RiskyEnds(state, progress.Actor),
                    BonusDice = 0,
                    PenaltyDice = 0,
                    MarkersAsked = false, BlessingsAsked = false, SpellAsked = false, MoonAsked = false, Moon = 0,
                },
            };
        }
        if (check.Outcome == SuccessOutcome.Failure)
        {
            var ends = check.RiskyFailure && RiskyEnds(state, progress.Actor);
            return state with { InProgress = null, MustEndActivation = ends, ReloadEnds = !(ends && RiskyStops(state, progress.Actor)) && ActionLimits.Reloads(profile, AttackKind.Ranged), SlipOwed = Slipper(state, progress) };
        }
        // Critical Success: +1 INJURY DICE on the Injury Roll (confirmed ruling; the print on pp. 44-45 says "+1 DICE"),
        // +2 with CRITICAL; the weapon's own INJURY DICE and SHOTGUN's -1 at Long Range (roster stages R1, R2).
        var critical = check.Outcome == SuccessOutcome.CriticalSuccess;
        if (profile.RangedWeaponBlast > 0)
        {
            // Roster stage R4b (U102): a BLAST attack: who it hits comes next (BlastHit), then their Injury Rolls.
            return state with { InProgress = progress with { Stage = RollStage.Blast, BonusDice = 0, PenaltyDice = 0, Critical = critical, MarkersAsked = false, BlessingsAsked = false, SpellAsked = false, MoonAsked = false, Moon = 0 } };
        }
        var (bonus, penalty) = AttackDice.InjuryDice(profile, AttackKind.Ranged, critical, meleeOnDownTarget: false, progress.InjuryDiceLater, state.Setup!.ProfileOf(progress.Target!.Value)!);
        return state with
        {
            InProgress = progress with { Stage = RollStage.InjuryRoll, BonusDice = bonus, PenaltyDice = penalty, Critical = critical, MarkersAsked = false, BlessingsAsked = false, SpellAsked = false, MoonAsked = false, Moon = 0 },
        };
    }

    // Roster stage R4b (U102): the models a BLAST attack hits, worked out again from the positions; then the first
    // one's Injury Roll.
    private static MatchState OnBlastHit(MatchState state, BlastHit e)
    {
        Require(state.InProgress is { Stage: RollStage.Blast } p && p.Actor == e.Attacker && p.Target == e.Target && state.Pending is null, "No blast is waiting.");
        var progress = state.InProgress!;
        var expected = Board.BlastHits(state, state.FindModel(e.Attacker)!, state.FindModel(e.Target)!, progress.Weapon);
        Require(expected.SequenceEqual(e.Hit), "The blast must hit exactly the models within its radius that see its target, and the friends of those beside them.");
        var caught = Ignite(state, e.Attacker, state.FindModel(e.Target)!.Position!.Value, progress.Weapon);
        return caught with { InProgress = NextBlastRoll(caught, progress with { Aimed = e.Target }, e.Hit) };
    }

    // Roster stage R4c (U103): the opponent put the scattered attack at a point it may land at; the blast there hits
    // exactly the models listed, worked out again from the positions; then the first one's Injury Roll.
    private static MatchState OnAttackScattered(MatchState state, AttackScattered e)
    {
        Require(state.InProgress is { Stage: RollStage.Scatter } p && p.Actor == e.Attacker && p.Target == e.Target
            && state.Pending is { Kind: DecisionKind.ChooseScatterPoint }, "No scattered attack is waiting for its point.");
        var progress = state.InProgress!;
        var attacker = state.FindModel(e.Attacker)!;
        Require(state.Pending!.Seat == attacker.Seat.Opponent(), "The attacker's opponent picks where the attack scatters to.");
        Require(e.Inches == progress.ScatterInches, "The attack scatters 7 minus its Success Roll in inches.");
        Require(Board.CanScatterTo(state, progress, e.At), "The attack must scatter exactly that far, to a point on the battlefield in Line of Sight of its target.");
        Require(Board.BlastHitsAt(state, attacker, e.At, progress.Weapon).SequenceEqual(e.Hit),
            "The blast must hit exactly the models within its radius of the point that see it, and the friends of those beside them.");
        var landed = Ignite(state, e.Attacker, e.At, progress.Weapon) with { Pending = null };
        return e.Hit.IsEmpty
            ? AttackOver(landed, progress)
            : landed with { InProgress = NextBlastRoll(landed, progress with { Aimed = e.Target, BlastAt = e.At, Critical = false }, e.Hit) };
    }

    // Roster stage R4c (U103): the scattered attack has nowhere to land, so it misses (p. 57).
    private static MatchState OnScatterMissed(MatchState state, ScatterMissed e)
    {
        Require(state.InProgress is { Stage: RollStage.Scatter } p && p.Actor == e.Attacker && p.Target == e.Target && state.Pending is null,
            "No scattered attack is waiting.");
        var progress = state.InProgress!;
        Require(e.Inches == progress.ScatterInches, "The attack scatters 7 minus its Success Roll in inches.");
        Require(!Board.HasScatterPoint(state, progress), "A scattered attack misses only when it has nowhere to land.");
        return AttackOver(state, progress);
    }

    // A Ranged Attack is over: a failed Risky roll ends the activation now (a scattered attack's, U103), else RELOAD does.
    internal static MatchState AttackOver(MatchState state, RollInProgress progress) => state with
    {
        InProgress = null,
        MustEndActivation = state.MustEndActivation || progress.RiskyEnds,
        ReloadEnds = !(progress.RiskyEnds && RiskyStops(state, progress.Actor)) && !progress.FreeFight && ActionLimits.Reloads(AttackProfile(state, progress), progress.Kind),
    };

    // The next model a blast hit: its Injury Roll, with a Critical Success's extra dice only for the model the attack
    // was aimed at (p. 53), friendly fire for the attacker's own models (no markers spent on them, U52).
    internal static RollInProgress NextBlastRoll(MatchState state, RollInProgress progress, ImmutableArray<ModelId> queue)
    {
        var victim = queue[0];
        if (progress.Martyrdom)
        {
            // Roster stage R5j (U115): +1 INJURY DICE within 1" and the INJURY DICE the target takes (Holy Smoke); the
            // bearer's own roll is always 4D6 added together.
            // Rules 1.1 (U156): a Bursting Gut's hits have -1 INJURY DICE; its bearer has no roll (GutSpent).
            var (more, fewer) = progress.Wears(victim) ? (0, 0)
                : AttackDice.With(progress.MartyrClose.Contains(victim) ? MartyrCloseDice(state, progress.Actor, victim) : 0, progress.Gut ? 1 : 0, AttackDice.TakenDice(state.Setup!.ProfileOf(victim)!, progress.Gut ? WeaponKeywords.Gas : WeaponKeywords.None));
            return progress with
            {
                Target = victim,
                BlastQueue = queue.RemoveAt(0),
                FriendlyFire = state.FindModel(victim)!.Seat == state.FindModel(progress.Actor)!.Seat,
                BonusDice = more,
                PenaltyDice = fewer,
                MarkersAsked = false, BlessingsAsked = false, SpellAsked = false, MoonAsked = false, Moon = 0,
            };
        }
        var (bonus, penalty) = AttackDice.InjuryDice(AttackProfile(state, progress), AttackKind.Ranged, progress.Critical && victim == progress.Aimed, meleeOnDownTarget: false, progress.InjuryDiceLater, state.Setup!.ProfileOf(victim)!);
        return progress with
        {
            Stage = RollStage.InjuryRoll,
            Target = victim,
            BlastQueue = queue.RemoveAt(0),
            FriendlyFire = state.FindModel(victim)!.Seat == state.FindModel(progress.Actor)!.Seat,
            // Rules 1.1 (U151): Blood Magic, once cast, adds to every Injury Roll of the attack.
            BonusDice = bonus + (progress.BloodMagic ? 1 : 0),
            PenaltyDice = penalty,
            MarkersAsked = false, BlessingsAsked = false, SpellAsked = progress.BloodMagic, MoonAsked = false, Moon = 0,
        };
    }

    private static MatchState OnInjuryRolled(MatchState state, InjuryRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.InjuryRoll } p && p.Actor == e.Attacker && p.Target == e.Target && state.Pending is null, "No Injury Roll is waiting.");
        var progress = state.InProgress!;
        var attacker = state.FindModel(e.Attacker)!;
        var target = state.FindModel(e.Target)!;
        Require((target.Id != attacker.Id || progress.Aimed is not null || progress.BlastAt is not null || progress.Martyrdom) && (target.Seat == attacker.Seat) == progress.FriendlyFire,
            "An attack injures an enemy model, unless a shot into melee was forced onto a friendly one or a blast hits it.");
        // Roster stage R5j (U115): a Martyrdom Device's bearer rolls 4D6 added together; every other roll keeps two or three.
        Require(e.Bloodbath == progress.Bloodbath, "A Bloodbath Roll is made only when its Blood Markers were spent for it.");
        var profile = AttackProfile(state, progress);
        Require(e.Injury.NetDice == progress.BonusDice - progress.PenaltyDice
            && e.Injury.Modifier == InjuryRoll.CombineModifiers(InjuryModifiers(state, progress, e.Target))
            && e.Injury.TargetAlreadyDown == (target.Status == ModelStatus.Down), "The Injury Roll must match the dice, modifiers and state of the target.");
        // Roster stage R5 (U104): a DEADLY weapon's Injury Rolls keep three dice, every other one two; a Martyrdom Device's
        // bearer rolls 4D6 added together (U115); a Bloodbath Roll keeps one more (U123).
        Require(e.Injury.Dice.Kept.Count == InjuryRoll.KeptFor((profile.AttackKeywords(progress.Kind) & WeaponKeywords.Deadly) != 0,
                progress.Wears(target.Id), progress.Bloodbath, profile.AttackKeywords(progress.Kind).HasFlag(WeaponKeywords.Tortures)),
            "A DEADLY weapon's Injury Roll is 3D6, any other is 2D6; a Martyrdom Device's bearer rolls 4D6; a Bloodbath Roll keeps one more.");

        // Roster stage R4a: SHRAPNEL, GAS and FIRE put extra BLOOD MARKERS on the target (U101).
        Require(e.ExtraMarkers == AttackDice.ExtraMarkers(profile, progress.Kind, state.Setup!.ProfileOf(e.Target)!), "The extra BLOOD MARKERS must be the weapon's SHRAPNEL, GAS and FIRE.");
        // Rules 1.1 (U159): a roll shown first for Oracle Beast Cloak keeps its dice, and is No Effect when the spell was cast.
        Require(state.Foreseen is null ? !e.Cloaked && !e.Proud : (state.Foreseen.Asked || state.Foreseen.ProudAsked) && state.Foreseen.Target == e.Target && state.Foreseen.Injury.Equals(e.Injury) && e.Cloaked == state.Foreseen.Cloaked && e.Proud == state.Foreseen.Proud,
            "A roll shown for Oracle Beast Cloak is the one that takes effect, once its player has answered, and is No Effect only when the spell was cast.");
        Require(e.Tough == (!e.Cloaked && ToughSaves(state, target, e.Injury.Outcome, e.Bloodbath)), "TOUGH turns the model's first Out of Action result into Down, and nothing else.");
        Require(e.Flattened == (PerkRules.Flattens(state, progress) || PerkRules.Spares(state, progress, e.Injury.Outcome) && !e.Cloaked) && e.Steadied == (PerkRules.Steadies(state, target.Id, e.Injury.Outcome) && !e.Cloaked && !e.Proud), "A Down result is a Minor Hit only for a model whose armour says so, and a blast flattens only with a Thunder Bombard.");
        Require(e.Doubled == PerkRules.Doubles(state, progress), "Only a Demonic Aura Grenade or a Torture Instrument doubles its roll's BLOOD MARKERS.");
        Require(e.Spared == (!e.Cloaked && MementoSaves(state, target, e.Injury.Outcome)), "Memento Mori turns the model's first Out of Action result into No Effect, and nothing else.");
        Require(e.Warded == Wards(state, target, BloodFromHit(state, progress, e.ResultMarkers + e.ExtraMarkers)), "The Sacrificial Lamb keeps off the first BLOOD MARKER placed on the model, and only that one.");
        // Rules 1.1 (U144): an attack with INFECTION MARKERS places Infection Markers instead; Touch of the Fly Lord 1 more.
        var infects = Infects(state, progress);
        // Rules 1.1 (U150): Mortal Suffering: the BLOOD MARKERS become SIN MARKERS placed by the attacker.
        var suffering = !infects && Suffers(state, progress) && e.PlacedMarkers > 0;
        Require(e.Suffering == suffering, "Mortal Suffering turns the BLOOD MARKERS a Court DEMONIC model would place on an enemy into SIN MARKERS on itself.");
        var blood = infects || suffering ? 0 : e.PlacedMarkers;
        var infection = (infects ? e.PlacedMarkers : 0) + (FlyLordAdds(state, progress, e.PlacedMarkers) ? 1 : 0);
        var markers = Math.Min(BloodMarkers.Max, target.BloodMarkers + blood);
        var hurt = Hurt(target, e.Result, markers, e.Tough || e.Spared) with
        {
            WardSpent = target.WardSpent || e.Warded,
            InfectionMarkers = Math.Min(BloodMarkers.Max, target.InfectionMarkers + infection),
        };
        state = Drain(state, progress, blood + infection);
        // Hunt for Heroes (U190): Unstoppable Object.
        // Rules 1.1 (U200): a Grand Cannon's D6", an Infernal Bomb's or a Gas Bomb's D3".
        var pushes = profile.AttackKeywords(progress.Kind) & (WeaponKeywords.PushesFar | WeaponKeywords.Pushes);
        if ((progress.Weapon == ModelProfile.BatteryWeapon || pushes != 0) && !progress.Martyrdom && target.Id != attacker.Id && hurt.Status != ModelStatus.OutOfAction && state.FindModel(progress.Actor)?.Position is { } firedFrom)
        {
            state = state with { PushOwed = (target.Id, firedFrom, pushes != WeaponKeywords.Pushes) };
        }
        else if (hurt.Status != ModelStatus.OutOfAction && GearRules.DrivesAway(state, progress, target.Id) && state.FindModel(progress.Actor)?.Position is { } struckFrom)
        {
            state = state with { PushOwed = (target.Id, struckFrom, false) };
        }
        if (suffering)
        {
            var sinner = state.FindModel(attacker.Id)!;
            state = TurnRules.WithModel(state, sinner with { SinMarkers = Math.Min(BloodMarkers.Max, sinner.SinMarkers + e.PlacedMarkers) });
        }
        state = Gluttony(state, progress, attacker.Id, target, markers - target.BloodMarkers + infection, e.PlacedMarkers);
        // Rules 1.1 (U150): Perversion of God's Law: BLOOD MARKERS placed by an enemy on a Court DEMONIC model with SIN
        // MARKERS that stays on the battlefield: its opponent may take SIN MARKERS off instead.
        var added = hurt.BloodMarkers - target.BloodMarkers;
        if (added > 0 && !progress.FriendlyFire && target.SinMarkers > 0 && hurt.Status != ModelStatus.OutOfAction
            && state.Setup!.ProfileOf(target.Id)!.MortalSuffering)
        {
            state = state with { PervertOwed = new SinOffer(target.Id, Math.Min(added, target.SinMarkers)) };
        }
        // A blast's next model (U102), once this one is rolled for.
        if (!progress.BlastQueue.IsDefaultOrEmpty)
        {
            var after = TurnRules.WithModel(state, hurt);
            return after with { InProgress = NextBlastRoll(after, progress, progress.BlastQueue) };
        }
        // RELOAD: the attacker's activation ends now its ACTION is done (not after a free attack, which is not its own); a
        // scattered attack's failed Risky roll ends it instead (U103).
        return AttackOver(TurnRules.WithModel(state, hurt), progress);
    }

    // Rules 1.1 Court, Gluttony (U165), after a Melee Attack's Injury Roll: Belly of the Beast puts 1 BLOOD MARKER on an
    // attacker that put markers on it; Eater of the Flesh takes 1 BLOOD MARKER off the attacker for each marker its roll
    // gave a target that is neither CULT nor DEMONIC (counted before Mortal Suffering turns them into SIN MARKERS).
    private static MatchState Gluttony(MatchState state, RollInProgress progress, ModelId attackerId, ModelState target, int onTarget, int given)
    {
        if (progress.Kind != AttackKind.Melee || progress.FriendlyFire || progress.Martyrdom || progress.BlastAt is not null || attackerId == target.Id)
        {
            return state;
        }
        var setup = state.Setup!;
        if (onTarget > 0 && setup.ProfileOf(target.Id) is { BellyOfTheBeast: true } && state.FindModel(attackerId) is { } fed)
        {
            state = TurnRules.WithModel(state, fed with { BloodMarkers = Math.Min(BloodMarkers.Max, fed.BloodMarkers + 1) });
        }
        if (given > 0 && setup.ProfileOf(attackerId) is { EaterOfTheFlesh: true }
            && (setup.ProfileOf(target.Id)!.Traits & (ModelTraits.Cult | ModelTraits.Demonic)) == 0 && state.FindModel(attackerId) is { } eater)
        {
            state = TurnRules.WithModel(state, eater with { BloodMarkers = Math.Max(0, eater.BloodMarkers - given) });
        }
        return state;
    }

    // Roster stage R5b (U106): TOUGH turns the first Out of Action result a model suffers into a Down result (p. 57).
    // Rules 1.1 GOLEM (U180): a GOLEM turns every Out of Action result into Down, unless a Bloodbath Roll caused it; the
    // event's Tough flag carries it.
    internal static bool ToughSaves(MatchState state, ModelState model, InjuryOutcome outcome, bool bloodbath = false) =>
        outcome == InjuryOutcome.OutOfAction && (state.Setup!.ProfileOf(model.Id)!.Traits.HasFlag(ModelTraits.Golem)
            ? !bloodbath
            : !model.ToughSpent && state.Setup!.ProfileOf(model.Id)! is { MementoMori: false } p && p.Traits.HasFlag(ModelTraits.Tough));

    // Rules 1.1 GOLEM (U180): its own player cannot remove BLOOD MARKERS from it (the opponent spends them as usual).
    internal static bool MarkersLocked(MatchState state, ModelState model, Seat by) =>
        model.Seat == by && state.Setup!.ProfileOf(model.Id)!.Traits.HasFlag(ModelTraits.Golem);

    // Roster stage R6c (U119): Memento Mori turns the first Out of Action result into No Effect; ToughSpent records it,
    // as such a model is never TOUGH.
    internal static bool MementoSaves(MatchState state, ModelState model, InjuryOutcome outcome) =>
        outcome == InjuryOutcome.OutOfAction && !model.ToughSpent && state.Setup!.ProfileOf(model.Id)!.MementoMori;

    // Roster stage R5g (U112): the BLOOD MARKERS an event owes. A Crown of Hellfire's bearer that ends an activation on
    // the battlefield, or a Damned Pact's bearer taken Out of Action by an Injury Roll or a mine (measured from where it
    // stood before it was removed), owes 1 to each enemy model on the battlefield within 1" of it, except a NEGATE FIRE
    // model (Warbands p. 150, p. 83).
    private static MatchState Burns(MatchState before, GameEvent e, MatchState after)
    {
        var source = e switch
        {
            ActivationEnded a when after.Setup?.ProfileOf(a.Model)?.BurnsAtActivationEnd == true => after.FindModel(a.Model),
            InjuryRolled { Result: InjuryOutcome.OutOfAction } i => TakenOut(before, i.Target),
            MineExploded { Result: InjuryOutcome.OutOfAction } m => TakenOut(before, m.Model),
            ModelFell { Result: InjuryOutcome.OutOfAction } f => TakenOut(before, f.Model),
            _ => null,
        };
        if (source is null || Board.BodyOf(before, source) is not { } body)
        {
            return after;
        }
        var targets = after.Models
            .Where(m => m.Seat != source.Seat && m.Position is not null && m.Status != ModelStatus.OutOfAction
                && (!after.Setup!.ProfileOf(m.Id)!.Negates.HasFlag(WeaponKeywords.Fire) || after.Setup.ProfileOf(source.Id)!.AlchemicalFire)
                && Board.BodyOf(after, m) is { } other && Measure.IsWithin(body, other, BurnReach))
            .Select(m => m.Id).ToImmutableArray();
        return targets.IsEmpty ? after : after with { MarkersOwed = after.MarkersOwed.Add(new OwedMarkers(source.Id, targets)) };
    }

    private static ModelState? TakenOut(MatchState before, ModelId model) =>
        before.FindModel(model) is { Status: not ModelStatus.OutOfAction, Position: not null } m && before.Setup?.ProfileOf(model)?.BurnsWhenTakenOut == true ? m : null;

    private static readonly Length BurnReach = Length.FromInches(1);

    // Roster stage R5g (U112): the owed BLOOD MARKERS are placed, one on each target, in the order they were owed; a
    // Sacrificial Lamb keeps the first one placed on its model off (U109).
    private static MatchState OnBloodMarkersPlaced(MatchState state, BloodMarkersPlaced e)
    {
        Require(state.MarkersOwed is [var owed, ..] && owed.Source == e.Source && owed.Targets.SequenceEqual(e.Targets), "No such BLOOD MARKERS are owed.");
        var warded = e.Targets.Where(t => Wards(state, state.FindModel(t)!, 1)).ToList();
        Require(e.Warded.SequenceEqual(warded), "The Sacrificial Lamb keeps off the first BLOOD MARKER placed on the model, and only that one.");
        var next = state with { MarkersOwed = state.MarkersOwed.RemoveAt(0) };
        foreach (var id in e.Targets)
        {
            var model = next.FindModel(id)!;
            next = TurnRules.WithModel(next, e.Warded.Contains(id)
                ? model with { WardSpent = true }
                : model with { BloodMarkers = Math.Min(BloodMarkers.Max, model.BloodMarkers + 1) });
        }
        return next;
    }

    // Roster stage R5e (U109): a model with a sacrificed Lamb ignores the first BLOOD MARKER placed on it.
    internal static bool Wards(MatchState state, ModelState model, int placed) =>
        placed > 0 && !model.WardSpent && state.Setup!.ProfileOf(model.Id)!.WardedByBlood;

    // Roster stage R5e (U109): -1 DICE to a Ranged Attack at a model that has the Urn of the Bitter Ashes or is within 3"
    // of a model that has it (friend or enemy; a Down bearer too).
    internal static bool Whispers(MatchState state, ModelState target) =>
        Board.BodyOf(state, target) is { } body && state.Models.Any(m => m.Position is not null && state.Setup!.ProfileOf(m.Id)!.SinisterWhispers
            && (m.Id == target.Id || Board.BodyOf(state, m) is { } urn && Measure.IsWithin(body, urn, UrnReach)));

    private static readonly Length UrnReach = Length.FromInches(3);

    // Rules 1.1 (U144): the attack places INFECTION MARKERS (its weapon has the keyword).
    internal static bool Infects(MatchState state, RollInProgress progress) =>
        (AttackProfile(state, progress).AttackKeywords(progress.Kind) & WeaponKeywords.Infection) != 0;

    // The BLOOD MARKERS an Injury Roll's result and extra markers would place: none when the attack infects instead.
    internal static int BloodFromHit(MatchState state, RollInProgress progress, int count) => Infects(state, progress) || Suffers(state, progress) ? 0 : count;

    // Touch of the Fly Lord: a Melee Attack of the model that places markers places 1 more INFECTION MARKER.
    private static bool FlyLordAdds(MatchState state, RollInProgress progress, int placed) =>
        placed > 0 && progress.Kind == AttackKind.Melee && !progress.FriendlyFire && state.Setup!.ProfileOf(progress.Actor)!.FlyLord;

    // Parasite Host: when its Melee Attack places markers, 1 INFECTION MARKER (else 1 BLOOD MARKER) comes off the
    // attacker; Infected Proboscis: when its attack without a weapon places markers, 1 BLOOD MARKER comes off it. Taken
    // whenever possible (the book says "may"; taking it is never worse).
    private static MatchState Drain(MatchState state, RollInProgress progress, int placed)
    {
        if (placed == 0 || progress.Kind != AttackKind.Melee || state.FindModel(progress.Actor) is not { } attacker)
        {
            return state;
        }
        var profile = state.Setup!.ProfileOf(attacker.Id)!;
        if (profile.ParasiteHost && attacker.Markers > 0)
        {
            attacker = attacker.InfectionMarkers > 0 ? attacker with { InfectionMarkers = attacker.InfectionMarkers - 1 } : attacker with { BloodMarkers = attacker.BloodMarkers - 1 };
        }
        if (profile.Proboscis && Infects(state, progress) && attacker.BloodMarkers > 0)
        {
            attacker = attacker with { BloodMarkers = attacker.BloodMarkers - 1 };
        }
        return TurnRules.WithModel(state, attacker);
    }

    // The model after an Injury Roll's result, with its BLOOD MARKERS (and TOUGH or Memento Mori spent when it saved the model).
    private static ModelState Hurt(ModelState model, InjuryOutcome result, int markers, bool tough) => result switch
    {
        InjuryOutcome.OutOfAction => model with { Status = ModelStatus.OutOfAction, Position = null, BloodMarkers = markers },
        InjuryOutcome.Down => model with { Status = ModelStatus.Down, BloodMarkers = markers, ToughSpent = model.ToughSpent || tough },
        _ => model with { BloodMarkers = markers, ToughSpent = model.ToughSpent || tough },
    };

    // ---- M4 Slice B: Charge, Retreat, Fight, shooting into melee ----

    private static MatchState OnChargeDeclared(MatchState state, ChargeDeclared e)
    {
        var charger = Active(state, e.Model, "A Charge");
        var profile = state.Setup!.ProfileOf(e.Model)!;
        Require(state.InProgress is null && state.Retreat is null && (state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat)) == 0
            && ActionLimits.MeleeExcluded(state, e.Model, ActionsTaken.Charge) is null,
            "A Charge is one of Move, Charge or Retreat, and cannot follow a Shoot ACTION (unless ASSAULT, and never with a HEAVY ranged weapon).");
        var target = state.FindModel(e.Target);
        if (e.RedirectedFrom is { } declared)
        {
            // Rules 1.1 (U129): declared at another enemy, turned on the one in the way.
            var first = state.FindModel(declared);
            Require(target is not null && first is not null && Board.Interposer(state, charger, first) == e.Target, "Only the enemy in the way of the charge can take it over.");
        }
        else
        {
            Require(target is not null && Board.AssessCharge(state, charger, target) is null && GearRules.DrawnTo(state, charger, target.Id) is null, "The charge is not legal here.");
        }
        // HEAVY battlekit: no Charge Bonus, so the charge moves at once (roster stage R2b, p. 55).
        // Rules 1.1 Charge of Hatred (U183): no Charge Bonus roll; a Risky Success Roll first unless the target is the
        // closest enemy in sight.
        var stage = profile.ChargeOfHatred ? Board.ClosestSeenEnemy(state, charger, e.Target) ? RollStage.ChargeMove : RollStage.HatredRoll
            : profile.NoChargeBonus ? RollStage.ChargeMove : RollStage.ChargeRoll;
        // Roster stage R3: BLOCK needs to know who charged this turn (p. 53); only matches with BLOCK keep the list.
        var charged = Board.TracksCharges(state.Setup) && !state.ChargedThisTurn.Contains(e.Model) ? state.ChargedThisTurn.Add(e.Model) : state.ChargedThisTurn;
        // Roster stage R6c (U119): Counter-Charge, when the Charge is the activation's first ACTION.
        var counter = profile.CounterCharge && state.Actions == ActionsTaken.None;
        return state with { Actions = state.Actions | ActionsTaken.Charge, InProgress = new RollInProgress(stage, e.Model, e.Target), ChargedThisTurn = charged, CounterCharging = state.CounterCharging || counter, MustCharge = null, ActionsAtCharge = state.Setup!.ProfileOf(e.Model)!.BatteringRam ? state.Actions | ActionsTaken.Charge : ActionsTaken.None };
    }

    // Hateful (U125): says which enemy the activating model must charge; the rules worked it out when the activation began.
    private static MatchState OnChargeCompelled(MatchState state, ChargeCompelled e)
    {
        Require(state.Phase == Phase.Activation && state.ActiveModel == e.Model && state.MustCharge == e.Target && state.Actions == ActionsTaken.None,
            "Only the enemy a Hateful model must charge is named, at the start of its activation.");
        return state;
    }

    private static MatchState OnChargeRolled(MatchState state, ChargeRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.ChargeRoll } p && p.Actor == e.Model && p.Target == e.Target && state.Pending is null, "No Charge Bonus is waiting.");
        // Roster stage R6a (U117): Shock Charge rolls 2D6 and keeps the highest.
        Require(state.Setup!.ProfileOf(e.Model)!.ExtraChargeDie ? e.Dropped is >= 1 and <= 6 && e.Dropped <= e.Die : e.Dropped == 0 && (e.Die <= 3 || !PerkRules.Has(state, e.Model, Perks.HeavyTread)),
            "The Charge Bonus is one D6, or the highest of two with Shock Charge.");
        return state with { InProgress = state.InProgress! with { Stage = RollStage.ChargeMove, ChargeDie = e.Die } };
    }

    private static MatchState OnChargeMoved(MatchState state, ChargeMoved e)
    {
        var charger = Active(state, e.Model, "A charge move");
        Require(state.InProgress is { Stage: RollStage.ChargeMove } p && p.Actor == e.Model && p.Target == e.Target, "No charge move is waiting.");
        var progress = state.InProgress!;
        var plan = Board.PlanCharge(state, charger, state.FindModel(e.Target)!, progress.ChargeDie);
        Require(plan.Path.SequenceEqual(e.Path) && plan.Cost == e.Cost && plan.Reached == e.Reached, "The charge move must be the one the rules plan from the Charge Bonus.");
        var moved = e.Path.IsEmpty ? charger : Board.Placed(state, charger, e.Path);
        // U173: a failed Diving Charge lands Down (with its BLOOD MARKER) and then Falls; a successful one does not Fall.
        var dove = progress.Diving && !progress.DiveFailed;
        var warded = false;
        if (progress.Diving && progress.DiveFailed)
        {
            warded = Wards(state, charger, 1);
            moved = Hurt(moved, InjuryOutcome.Down, Math.Min(BloodMarkers.Max, charger.BloodMarkers + (warded ? 0 : 1)), false) with { WardSpent = charger.WardSpent || warded };
        }
        // Rules 1.1 (U149): a split named with a charge that does not reach its target ends there.
        var split = !e.Reached && state.Split is { } named && named.Model == e.Model ? null : state.Split;
        var after = HaltAtMine(state, TurnRules.WithModel(state, moved) with
        {
            InProgress = null,
            Split = split,
            DiveBonus = dove ? state.DiveBonus.Add(e.Model) : state.DiveBonus,
        }, e.Model, e.Path, falls: !dove);
        // U124: a charge that stopped in contact and can carry on to within 1" of another enemy waits for its player's
        // choice, keeping the legs (not if a Mine Marker halted it on the way).
        return plan.CarryOn.IsEmpty || after.MineStop is not null
            ? after
            : after with { InProgress = progress with { Stage = RollStage.ChargeCarryOn, DashPath = plan.CarryOn } };
    }

    // U173: the charge in progress reaches its target by a jump down of 3" or more, and its player has not been asked yet.
    private static bool DiveOffered(MatchState state) =>
        state.InProgress is { Stage: RollStage.ChargeMove, DiveAsked: false } p && state.FindModel(p.Actor) is { } charger && state.FindModel(p.Target!.Value) is { } target
        && Board.PlanCharge(state, charger, target, p.ChargeDie).Reached && Board.DiveLanding(state, charger, target) is not null;

    private static MatchState OnDiveDeclared(MatchState state, DiveDeclared e)
    {
        Require(state.Pending is { Kind: DecisionKind.DivingCharge } && DiveOffered(state) && state.InProgress!.Actor == e.Model,
            "A charge becomes a Diving Charge only when its player chooses so, once it reaches its target by a jump down of 3\" or more.");
        var agile = state.Setup!.ProfileOf(e.Model)!.Agile ? 1 : 0;
        return state with
        {
            Pending = null,
            InProgress = state.InProgress! with
            {
                Stage = RollStage.DiveRoll, DiveAsked = true, Diving = true, BonusDice = agile, PenaltyDice = 0,
                MarkersAsked = false, GuardAsked = false, BlessingsAsked = false, SpellAsked = false,
            },
        };
    }

    private static MatchState OnDiveDeclined(MatchState state, DiveDeclined e)
    {
        Require(state.Pending is { Kind: DecisionKind.DivingCharge } && DiveOffered(state) && state.InProgress!.Actor == e.Model,
            "Only a charge whose player is asked about a Diving Charge can be made a plain jump.");
        return state with { Pending = null, InProgress = state.InProgress! with { DiveAsked = true } };
    }

    private static MatchState OnDiveRolled(MatchState state, DiveRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.DiveRoll } p && p.Actor == e.Model && state.Pending is null, "No Diving Charge roll is waiting.");
        var progress = state.InProgress!;
        Require(e.Check.Risky && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice, "A Diving Charge is a Risky Success Roll with the spent markers as penalty dice.");
        return state with { InProgress = progress with { Stage = RollStage.ChargeMove, MarkersAsked = true, DiveFailed = e.Check.Outcome == SuccessOutcome.Failure } };
    }

    // Rules 1.1 Charge of Hatred (U183).
    private static MatchState OnGearUsed(MatchState state, GearUsed e)
    {
        Require(state.Pending is { Kind: DecisionKind.Gear } pending && GearRules.Asked(state) is { } choice && choice.Model == e.Model && choice.What == e.What
            && state.FindModel(e.Model)!.Seat == pending.Seat, "No battlekit asks that.");
        var asked = GearRules.Asked(state)!;
        // Explosive Charges as the other player sees them planted (U218): not where.
        var kept = e is { Use: true, What: Gear.Charges, Terrain: null };
        Require(!e.Use || kept || GearRules.Refusal(state, asked, new(e.At, e.Target, e.Terrain)) is null, "It cannot be used so.");
        Require(e == GearRules.Answered(state, asked, e.Use ? new(e.At, e.Target, e.Terrain) : null), "The event must say what the answer does.");
        return GearRules.Used(state with { Pending = null, GearChoices = state.GearChoices.RemoveAt(0) }, asked, e);
    }

    private static MatchState OnGearTested(MatchState state, GearTested e)
    {
        Require(state.InProgress is { Stage: RollStage.GearRoll } p && p.Actor == e.Model && p.Gear == e.What && state.Pending is null, "No battlekit asks for that roll.");
        var progress = state.InProgress!;
        Require(e.Check.Risky == (GearRules.IsRisky(e.What) || PerkRules.Buzzed(state, e.Model)) && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice, "The roll must use the DICE and kind the battlekit asks for.");
        return GearRules.Tested(state, e);
    }

    private static MatchState OnHatredRolled(MatchState state, HatredRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.HatredRoll } p && p.Actor == e.Model && state.Pending is null, "No Charge of Hatred roll is waiting.");
        var progress = state.InProgress!;
        Require(e.Check.Risky && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice, "Charge of Hatred's roll is a Risky Success Roll with the spent markers as penalty dice.");
        return e.Check.Outcome == SuccessOutcome.Failure
            ? state with { InProgress = null, MustEndActivation = RiskyEnds(state, e.Model) }
            : state with { InProgress = progress with { Stage = RollStage.ChargeMove, MarkersAsked = true } };
    }

    private static MatchState OnChargeCarriedOn(MatchState state, ChargeCarriedOn e)
    {
        // The decision is pending, so not Active(): the charger is the active model, still on the table.
        Require(state.Phase == Phase.Activation && state.ActiveModel == e.Model && state.FindModel(e.Model) is { Position: not null }, "Only the charging model carries on.");
        var charger = state.FindModel(e.Model)!;
        Require(state.Pending is { Kind: DecisionKind.CarryOnCharge } && state.InProgress is { Stage: RollStage.ChargeCarryOn } p && p.Actor == e.Model
            && p.Target == e.Target && p.DashPath.SequenceEqual(e.Path) && e.Cost == CarryOnCost(state, charger, e.Path),
            "A charge carries on only when its player chooses to, along the legs the rules planned with the charge move.");
        var after = TurnRules.WithModel(state, Board.Placed(state, charger, e.Path)) with { InProgress = null, Pending = null };
        return HaltAtMine(state, after, e.Model, e.Path);
    }

    // What a carry-on's legs cost from where the charge stopped (difficult ground counts double, p. 35).
    internal static Length CarryOnCost(MatchState state, ModelState charger, ImmutableArray<Point2> path) =>
        Movement.Cost(Board.MoveField(state, charger), Board.BodyOf(state, charger)!, path);

    private static MatchState OnChargeStopped(MatchState state, ChargeStopped e)
    {
        Require(state.Pending is { Kind: DecisionKind.CarryOnCharge } && state.ActiveModel == e.Model && state.InProgress is { Stage: RollStage.ChargeCarryOn } p && p.Actor == e.Model,
            "A charge stops in contact only when its player is asked whether it carries on.");
        return state with { InProgress = null, Pending = null };
    }

    private static MatchState OnRetreatDeclared(MatchState state, RetreatDeclared e)
    {
        var retreater = Active(state, e.Model, "A Retreat");
        Require(state.InProgress is null && state.Retreat is null && (state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat)) == 0,
            "A Retreat is one of Move, Charge or Retreat.");
        Require(ActionLimits.MoveExcluded(state, e.Model) is null, ActionLimits.HeavyText);
        Require(Board.CheckRetreat(state, retreater, e.Path) is null, "A retreat must follow a legal path and end more than 1\" from every enemy.");
        return state with { Actions = state.Actions | ActionsTaken.Retreat, Retreat = new RetreatInProgress(e.Model, e.Path, []) };
    }

    private static MatchState OnFreeFightsDeclined(MatchState state, FreeFightsDeclined e)
    {
        Require(state.Pending is { Kind: DecisionKind.FreeFight } p && p.Seat == e.Seat && state.Retreat is { Closed: false }, "No free attack is on offer to that seat.");
        return state with { Pending = null, Retreat = state.Retreat! with { Closed = true } };
    }

    private static MatchState OnRetreatResolved(MatchState state, RetreatResolved e)
    {
        var current = state.Retreat;
        Require(state.Phase == Phase.Activation && state.ActiveModel == e.Model && state.Pending is null && state.InProgress is null
            && current is not null && current.Model == e.Model, "No retreat is waiting to be finished.");
        var retreat = current!;
        var retreater = state.FindModel(e.Model)!;
        Require(retreat.Closed || Board.FreeFighters(state, retreat).Count == 0, "The opponent can still make free attacks.");
        if (e.Fell)
        {
            // Rules 1.1 (U130): taken Down by a free strike, the model falls where it got just outside the striker's 1".
            Require(retreater.Status == ModelStatus.Down && e.Path.SequenceEqual(Board.RetreatFallPath(state, retreat)) && e.Moved
                && Board.RetreatCost(state, retreater, e.Path) == e.Cost, "A model taken Down by a free strike falls where it got just outside the striker's 1\".");
            return TurnRules.WithModel(state, Board.Placed(state, retreater, e.Path)) with { Retreat = null };
        }
        if (e.Moved)
        {
            Require(retreater.Status == ModelStatus.Standing && e.Path.SequenceEqual(retreat.Path) && Board.CheckRetreat(state, retreater, e.Path) is null
                && Board.RetreatCost(state, retreater, e.Path) == e.Cost, "A standing model finishes its retreat along the declared path at the recorded cost.");
            retreater = Board.Placed(state, retreater, e.Path);
            return HaltAtMine(state, TurnRules.WithModel(state, retreater) with { Retreat = null }, e.Model, e.Path);
        }
        Require(retreater.Status != ModelStatus.Standing, "Only a model taken Down or Out of Action by a free attack stays where it is.");
        return TurnRules.WithModel(state, retreater) with { Retreat = null };
    }

    // U173: the attack uses up a Diving Charge's +1 DICE.
    private static MatchState OnMeleeAttackDeclared(MatchState state, MeleeAttackDeclared e)
    {
        var next = MeleeAttackDeclaredCore(state, e);
        if (!next.DiveBonus.Contains(e.Attacker))
        {
            return next;
        }
        return next with
        {
            DiveBonus = next.DiveBonus.Remove(e.Attacker),
            InProgress = next.InProgress is { Stage: RollStage.FightRoll } p && p.Actor == e.Attacker ? p with { DiveAttack = true } : next.InProgress,
        };
    }

    private static MatchState MeleeAttackDeclaredCore(MatchState state, MeleeAttackDeclared e)
    {
        var attacker = state.FindModel(e.Attacker);
        var target = state.FindModel(e.Target);
        Require(attacker is not null && target is not null, "Unknown model.");
        var owned = state.Setup!.ProfileOf(e.Attacker)!;
        Require(ModelProfile.IsActionAttack(e.Weapon) ? owned.Has(AttackKind.Melee, e.Weapon) && !e.FreeFight && !e.OffHand : e.Weapon < owned.Weapons(AttackKind.Melee), "The model has no such Melee Weapon.");
        Require(e.Block == Board.Blocks(state, e.Attacker, e.Target, e.Weapon), "BLOCK applies exactly when the target has it and the attacker charged this turn.");
        Require(e.Fear == Board.Fears(state, e.Attacker, e.Target, e.Weapon), "FEAR applies exactly when the target has it and the attacker has neither FEAR nor NEGATE FEAR.");
        Require(e.Mud == HuntForHeroes.Muddy(state), "Rain, Mud and Guts gives -2 DICE to every Melee Attack while it lasts, and only then.");
        var left = state.AttacksLeft is { Next.Length: > 0 } l && l.Attacker == e.Attacker && l.Free == e.FreeFight ? l : null;
        ImmutableArray<MeleeAttackSlot> rest;
        if (!e.FreeFight)
        {
            var fighter = Active(state, e.Attacker, "A Fight");
            Require(state.InProgress is null && state.Retreat is null, "A Melee Attack waits for the last action to finish.");
            // Roster stage R5i (U114): a Grind to Dust ACTION, once per activation; it ends a Fight's attacks still to come.
            // Roster stage R6d (U120): a Trample ACTION the same.
            if (ModelProfile.IsActionAttack(e.Weapon))
            {
                var taken = ActionAttackFlag(e.Weapon);
                Require(!state.Actions.HasFlag(taken), "A Grind to Dust or Trample ACTION is taken once per activation.");
                var grind = Board.AssessMelee(state, fighter, target!, e.Weapon);
                Require(grind.Refusal is null && grind.CoverTerrainId == e.DefendedObstacleId, "The Grind to Dust or Trample attack is not legal here, or its modifiers do not match the positions.");
                var (grindBonus, grindPenalty) = MeleeDice(state, e);
                return state with
                {
                    Actions = state.Actions | taken,
                    AttacksLeft = null,
                    InProgress = new RollInProgress(RollStage.FightRoll, e.Attacker, e.Target, grindBonus, grindPenalty, Kind: AttackKind.Melee, Weapon: e.Weapon),
                };
            }
            if (left is null)
            {
                Require(!ActionLimits.FightTaken(state, e.Attacker, e.Weapon) && ActionLimits.MeleeExcluded(state, e.Attacker, ActionsTaken.Fight) is null,
                    "A Fight ACTION is taken once per activation and not after a Shoot ACTION (unless ASSAULT).");
                Require(!e.OffHand, "A Fight's first attack is not made with the Off-Hand weapon.");
                Require(SplitFightRefusal(state, e.Attacker, e.Target, e.Weapon) is null, "After splitting through time the Temporal Assassin fights its second target with the same weapon.");
                rest = AttacksAfterFirst(owned, e.Weapon, free: false).InsertRange(0, PerkRules.Sweep(state, fighter, target!, e.Weapon));
            }
            else
            {
                Require(left.Next[0] == new MeleeAttackSlot(e.Weapon, e.OffHand), "The Fight's next Melee Attack is made with the next weapon in turn.");
                rest = left.Next.RemoveAt(0);
            }
            var facts = Board.AssessMelee(state, fighter, target!, e.Weapon);
            Require(facts.Refusal is null && facts.CoverTerrainId == e.DefendedObstacleId, "The Melee Attack is not legal here, or its modifiers do not match the positions.");
            var (bonus, penalty) = MeleeDice(state, e);
            return state with
            {
                Split = left is null && state.Split is { Fought: false } first && first.Model == e.Attacker ? first with { Fought = true, Weapon = e.Weapon } : state.Split,
                Actions = state.Actions | ActionsTaken.Fight | (owned.Perks.HasFlag(Perks.Annihilates) ? ActionLimits.FightWith(e.Weapon) : ActionsTaken.None),
                AttacksLeft = rest.IsEmpty ? null : new MeleeAttacksLeft(e.Attacker, false, rest) { Swung = PerkRules.Sweeps(state, e.Attacker, e.Weapon) ? [.. left?.Swung ?? [], e.Target] : left?.Swung ?? [] },
                InProgress = new RollInProgress(RollStage.FightRoll, e.Attacker, e.Target, bonus, penalty, Kind: AttackKind.Melee, Weapon: e.Weapon, OffHand: e.OffHand, FriendlyFire: target!.Seat == fighter.Seat),
            };
        }

        var retreat = state.Retreat;
        Require(!e.OffHand, "A free attack is made with one weapon.");
        if (left is null)
        {
            Require(state.Phase == Phase.Activation && retreat is { Closed: false } && state.InProgress is null && retreat.Model == e.Target
                && state.Pending == new PendingDecision(DecisionKind.FreeFight, target!.Seat.Opponent()), "A free attack answers the offer made to the opponent of a retreating model.");
            Require(Board.FreeFighters(state, retreat!).FirstOrDefault()?.Id == e.Attacker, "That model cannot make a free strike now: they come in the order the path leaves the enemies (rules 1.1).");
            rest = AttacksAfterFirst(owned, e.Weapon, free: true);
        }
        else
        {
            Require(FreeAttackDue(state) == left && retreat!.Model == e.Target && left.Next[0] == new MeleeAttackSlot(e.Weapon, false),
                "A free attack's next CLEAVE attack follows at once, with the same weapon, against the retreating model.");
            rest = left.Next.RemoveAt(0);
        }
        var free = Board.AssessMelee(state, attacker!, target!, e.Weapon);
        Require(free.Refusal is null && free.CoverTerrainId == e.DefendedObstacleId, "The free attack is not legal here, or its modifiers do not match the positions.");
        var (freeBonus, freePenalty) = MeleeDice(state, e);
        return state with
        {
            Pending = null,
            Retreat = left is null ? retreat! with { Fought = retreat!.Fought.Add(e.Attacker) } : retreat,
            AttacksLeft = rest.IsEmpty ? null : new MeleeAttacksLeft(e.Attacker, true, rest),
            InProgress = new RollInProgress(RollStage.FightRoll, e.Attacker, e.Target, freeBonus, freePenalty, Kind: AttackKind.Melee, FreeFight: true, Weapon: e.Weapon),
        };
    }

    // A Melee Attack's Success Roll dice: the declared penalty and the attacker's own dice with that weapon (roster
    // stages R1, R3).
    private static (int Bonus, int Penalty) MeleeDice(MatchState state, MeleeAttackDeclared e) =>
        AttackDice.With(CounterDice(state, e.Attacker) + DiveDice(state, e.Attacker) + HordeDice(state, e.Attacker, e.Weapon) + GloryDice(state, e.Attacker), e.PenaltyDice, AttackDice.OwnDice(state.Setup!.ProfileOf(e.Attacker)!.Using(AttackKind.Melee, e.Weapon), AttackKind.Melee));

    // Roster stage R6c (U119): +1 DICE to the active model's Melee Attacks after a Counter-Charge this activation.
    internal static int CounterDice(MatchState state, ModelId attacker) => state.CounterCharging && state.ActiveModel == attacker ? 1 : 0;

    // U173: +1 DICE to the next Melee Attack of a model whose Diving Charge succeeded (used up by that attack).
    internal static int DiveDice(MatchState state, ModelId attacker) => state.DiveBonus.Contains(attacker) ? 1 : 0;

    // Roster stage R6d (U120): the ACTIONS taken by a Grind to Dust or a Trample attack.
    internal static ActionsTaken ActionAttackFlag(int weapon) => weapon == ModelProfile.TrampleWeapon ? ActionsTaken.Trample : ActionsTaken.Grind;

    // Roster stage R6d (U120): Overwhelming Horde, +1 DICE on its attacks without a weapon (weapon 0) for each other
    // friendly model on the battlefield within 3" (Down ones too, as for the other auras).
    internal static int HordeDice(MatchState state, ModelId attacker, int weapon) =>
        weapon == 0 && state.Setup!.ProfileOf(attacker)!.Horde && state.FindModel(attacker) is { } model && Board.BodyOf(state, model) is { } body
            ? state.Models.Count(m => m.Seat == model.Seat && m.Id != model.Id && m.Position is not null && m.Status != ModelStatus.OutOfAction && Board.BodyOf(state, m) is { } other && Measure.IsWithin(body, other, HordeReach) && !PerkRules.Shunned(state, m))
            : 0;

    private static readonly Length HordeReach = Length.FromInches(3);

    private static MatchState OnMeleeSuccessRolled(MatchState state, MeleeSuccessRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.FightRoll } p && p.Actor == e.Attacker && p.Target == e.Target && state.Pending is null, "No Melee Attack roll is waiting.");
        var progress = state.InProgress!;
        var attacker = state.FindModel(e.Attacker)!;
        var fighter = AttackProfile(state, progress);
        Require(e.Check.Risky == DragonHunt.RiskyAttack(state, progress.Actor, fighter, AttackKind.Melee) && e.Check.NetDice == progress.BonusDice - progress.PenaltyDice && e.Check.Lowered == GearRules.Lowers(state, progress),
            "The roll must carry the declared and spent dice, and be Risky exactly when the weapon is RISKY.");
        if (e.Check.Outcome == SuccessOutcome.Failure)
        {
            // Only the active model has an activation to lose; a free attack that fails simply misses (U49).
            return state with
            {
                InProgress = null,
                MustEndActivation = e.Check.RiskyFailure && !progress.FreeFight && RiskyEnds(state, progress.Actor),
                ReloadEnds = !progress.FreeFight && !(e.Check.RiskyFailure && RiskyStops(state, progress.Actor)) && ActionLimits.Reloads(fighter, AttackKind.Melee),
                SlipOwed = Slipper(state, progress),
            };
        }
        // +1 INJURY DICE for a Critical Success (confirmed ruling) and for a Melee Attack on a Down target (p. 49).
        var critical = e.Check.Outcome == SuccessOutcome.CriticalSuccess;
        var onDownTarget = state.FindModel(e.Target)!.Status == ModelStatus.Down;
        var (bonus, penalty) = AttackDice.InjuryDice(fighter, AttackKind.Melee, critical, onDownTarget, FinishDice(state, progress, e.Target), state.Setup!.ProfileOf(e.Target)!);
        return state with
        {
            InProgress = progress with
            {
                Stage = RollStage.InjuryRoll,
                BonusDice = bonus,
                PenaltyDice = penalty,
                Critical = critical,
                MarkersAsked = false, BlessingsAsked = false, SpellAsked = false, MoonAsked = false, Moon = 0,
            },
        };
    }

    private static MatchState OnShootingTargetRolled(MatchState state, ShootingTargetRolled e)
    {
        Require(state.InProgress is { Stage: RollStage.TargetRoll } p && p.Actor == e.Attacker && p.Target == e.Target && state.Pending is null, "No target roll is waiting.");
        return state with { InProgress = state.InProgress! with { Stage = e.HitsFriend ? RollStage.TargetChoice : RollStage.ShotRoll } };
    }

    private static MatchState OnFriendlyTargetChosen(MatchState state, FriendlyTargetChosen e)
    {
        Require(state.InProgress is { Stage: RollStage.TargetChoice } p && p.Actor == e.Attacker && state.Pending is { Kind: DecisionKind.ChooseFriendlyTarget }, "No choice of friendly target is waiting.");
        var progress = state.InProgress!;
        var shooter = state.FindModel(e.Attacker)!;
        Require(state.Pending!.Seat == shooter.Seat, "The shooter makes this choice.");
        var victim = state.FindModel(e.Victim);
        var intended = Board.BodyOf(state, state.FindModel(progress.Target!.Value)!)!;
        Require(victim is not null && Board.FriendsNear(state, shooter, intended).Any(m => m.Id == e.Victim), "The shot must be aimed at one of the shooter's own models within 1\" of the target.");
        var facts = Board.ForcedShotFacts(state, shooter, victim!, progress.Weapon);
        Require(facts.LongRange == e.LongRange && facts.InCover == e.InCover && facts.CoverTerrainId == e.CoverTerrainId && facts.Elevated == e.Elevated, "The declared modifiers do not match the positions.");
        var (bonus, penalty, later) = AttackDice.Shot(AttackProfile(state, progress), e.LongRange, e.InCover, e.Elevated, state.Setup!.ProfileOf(e.Victim), Whispers(state, victim!), AimedDice(state, e.Attacker));
        return state with
        {
            Pending = null,
            InProgress = progress with
            {
                Stage = RollStage.ShotRoll,
                Target = e.Victim,
                FriendlyFire = true,
                BonusDice = bonus,
                PenaltyDice = penalty,
                InjuryDiceLater = later,
                MarkersAsked = false, BlessingsAsked = false, SpellAsked = false, MoonAsked = false, Moon = 0,
            },
        };
    }

    private static MatchState OnObjectivesScored(MatchState state, ObjectivesScored e)
    {
        var scenario = Board.ScenarioOf(state);
        Require(scenario is { ObjectiveIds.Length: > 0 } && state.Phase == Phase.Morale && !state.TurnEnded && state.Pending is null
            && TurnRules.MoraleRemaining(state).Count == 0 && e.Turn == state.Turn && state.ScoredTurn < state.Turn, "Objectives are scored once, at the end of a turn.");
        var expected = scenario!.ObjectiveIds.Select(id => Board.Controller(state, id))
            .Zip(scenario.ObjectiveIds, (seat, id) => new ObjectiveResult(id, seat, seat is null ? 0 : Scoring.PointsPerObjective));
        Require(expected.SequenceEqual(e.Results), "The scores must match who controls each Objective.");
        var one = state.One.VictoryPoints + e.Results.Where(r => r.Controller == Seat.One).Sum(r => r.Points);
        var two = state.Two.VictoryPoints + e.Results.Where(r => r.Controller == Seat.Two).Sum(r => r.Points);
        return state with
        {
            One = state.One with { VictoryPoints = one },
            Two = state.Two with { VictoryPoints = two },
            ScoredTurn = state.Turn,
        };
    }

    // ---- Trench Warfare (trench-maps stage S6) ----

    // The end of Turn 5 of Trench Warfare (TrenchWarfare.LengthRollTurn), before the attacker's game-length roll.
    internal static bool LengthRollOwed(MatchState state) =>
        TrenchWarfare.Rules(state.Setup) && state.Phase == Phase.Morale && state.TurnEnded && state.Turn == TrenchWarfare.LengthRollTurn
        && state.LastTurn is null && !state.One.Fled && !state.Two.Fled;

    private static MatchState OnAttackerChosen(MatchState state, AttackerChosen e)
    {
        // Don't Breathe (U179): the bigger warband attacks without a choice.
        var bySize = DontBreathe.Is(state.Setup) && DontBreathe.AttackerBySize(state) is { } bigger && state.Pending is null && state.Attacker is null
            && state.Phase == Phase.Deployment && e.Seat == bigger && e.Attacker == bigger;
        Require(bySize || (state.Pending == new PendingDecision(DecisionKind.ChooseAttacker, e.Seat)
            && (!DontBreathe.Is(state.Setup) || DontBreathe.AttackerBySize(state) is null)), "No choice of attacker is pending for that seat.");
        Require(Enum.IsDefined(e.Attacker), "Unknown seat.");
        var zones = state.Setup!.ZoneIds;
        var defenderZone = TrenchWarfare.DefenderZone(Board.ScenarioOf(state)!.Battlefield);
        Require(defenderZone is not null && zones.Contains(defenderZone), "The map has no trench lines in a deployment zone.");
        var attackerZone = zones[0] == defenderZone ? zones[1] : zones[0];
        var next = TurnRules.WithSeat(state, e.Attacker, state.SeatFor(e.Attacker) with { ZoneId = attackerZone });
        next = TurnRules.WithSeat(next, e.Attacker.Opponent(), next.SeatFor(e.Attacker.Opponent()) with { ZoneId = defenderZone });
        return next with { Pending = null, Attacker = e.Attacker };
    }

    private static MatchState OnTrenchesScored(MatchState state, TrenchesScored e)
    {
        Require(TrenchWarfare.Rules(state.Setup) && state.Attacker is not null && state.Phase == Phase.Morale && !state.TurnEnded && state.Pending is null
            && TurnRules.MoraleRemaining(state).Count == 0 && e.Turn == state.Turn && state.ScoredTurn < state.Turn, "Trench sections are scored once, at the end of a turn.");
        Require(Board.TrenchResults(state).SequenceEqual(e.Results), "The scores must match who is in each trench section.");
        var attacker = state.Attacker!.Value;
        var defending = e.Results.Sum(r => r.DefenderPoints);
        var attacking = e.Results.Sum(r => r.AttackerPoints);
        var next = TurnRules.WithSeat(state, attacker, state.SeatFor(attacker) with { VictoryPoints = state.SeatFor(attacker).VictoryPoints + attacking });
        next = TurnRules.WithSeat(next, attacker.Opponent(), next.SeatFor(attacker.Opponent()) with { VictoryPoints = next.SeatFor(attacker.Opponent()).VictoryPoints + defending });
        return next with { ScoredTurn = state.Turn };
    }

    private static MatchState OnGameLengthRolled(MatchState state, GameLengthRolled e)
    {
        Require(LengthRollOwed(state), $"The game-length roll is made once, at the end of Turn {TrenchWarfare.LengthRollTurn}.");
        Require(e.Seat == state.Attacker, "The attacker rolls for the game's length.");
        Require(e.Die is >= 1 and <= 6, "A D6 is 1 to 6.");
        Require(e.LastTurn == (e.Die <= TrenchWarfare.EndsOnOrBelow ? TrenchWarfare.LengthRollTurn : TrenchWarfare.TurnLimit),
            $"On a 1 or 2 the game ends now; on a 3 or more it ends after Turn {TrenchWarfare.TurnLimit}.");
        return state with { LastTurn = e.LastTurn };
    }

    // ---- The High Ground's Top Priority Objectives (p. 193, U174) ----

    private static MatchState OnPriorityChosen(MatchState state, PriorityChosen e)
    {
        Require(state.Pending == new PendingDecision(DecisionKind.TopPriority, e.Seat), "No Top Priority pick is waiting on that seat.");
        Require(e.Objective is null || Board.ScenarioOf(state)!.ObjectiveIds.Contains(e.Objective), "A Top Priority is one of the scenario's Objectives.");
        var seat = state.SeatFor(e.Seat) with { PriorityChosen = true, Priority = e.Objective };
        return TurnRules.WithSeat(state with { Pending = null }, e.Seat, seat);
    }

    private static MatchState OnPrioritiesScored(MatchState state, PrioritiesScored e)
    {
        var objectives = Board.ScenarioOf(state)?.ObjectiveIds ?? [];
        Require(HighGround.Is(state.Setup) && !state.PrioritiesRevealed && state.Phase == Phase.Morale && !state.TurnEnded && state.Pending is null
            && state.Turn >= state.FinalTurn && state.ScoredTurn == state.Turn, "The Top Priority Objectives are scored once, at the end of the last Turn.");
        Require(objectives.Contains(e.OnePick) && objectives.Contains(e.TwoPick)
            && (state.One.Priority is null || state.One.Priority == e.OnePick) && (state.Two.Priority is null || state.Two.Priority == e.TwoPick),
            "The revealed picks are the ones each player made.");
        Require(HighGround.PriorityPoints(state, e.OnePick, e.TwoPick) == (e.OnePoints, e.TwoPoints), "The points must match who controls each pick.");
        return state with
        {
            PrioritiesRevealed = true,
            One = state.One with { Priority = e.OnePick, VictoryPoints = state.One.VictoryPoints + e.OnePoints },
            Two = state.Two with { Priority = e.TwoPick, VictoryPoints = state.Two.VictoryPoints + e.TwoPoints },
        };
    }

    // The High Ground (p. 194): 1 VP each time a model takes an enemy model Out of Action with a Melee Attack that has
    // the Diving Charge modifier.
    private static MatchState DiveScore(MatchState before, GameEvent e, MatchState next)
    {
        if (!HighGround.Is(next.Setup) || e is not InjuryRolled x || before.InProgress is not { DiveAttack: true, FriendlyFire: false }
            || next.FindModel(x.Target) is not { Status: ModelStatus.OutOfAction } || before.FindModel(x.Target) is { Status: ModelStatus.OutOfAction }
            || before.FindModel(x.Attacker) is not { } attacker)
        {
            return next;
        }
        var scorer = next.SeatFor(attacker.Seat);
        return TurnRules.WithSeat(next, attacker.Seat, scorer with { VictoryPoints = scorer.VictoryPoints + 1 });
    }

    // ---- Trench Warfare's Mine Markers (p. 162, U93) ----

    private static MatchState OnMinesLaid(MatchState state, MinesLaid e)
    {
        Require(state.Pending == new PendingDecision(DecisionKind.LayMines, e.Seat), "No Mine Markers are waiting on that seat.");
        Require(Board.MinePlacementArea(state) is { } area
            && (DontBreathe.Is(state.Setup) ? DontBreathe.MineProblem(state, [.. e.Markers.Select(m => m.At)])
                : Mines.Problem(Board.ScenarioOf(state)!.Battlefield, area, [.. e.Markers.Select(m => m.At)])) is null,
            "The Mine Markers must be set up legally within the Mine Placement Area.");
        Require(e.Duds.IsEmpty || e.Duds.Length == Mines.DudsFor(state.Setup), "The defender names the scenario's number of duds.");
        return state with
        {
            Pending = null,
            Mines = e.Markers,
            MinesLaid = true,
            Duds = e.Duds,
            DudsKnown = !e.Duds.IsEmpty,
        };
    }

    // A move event halted by a Mine Marker: the model stops at the first halt instead of the end of its path, and the
    // rest of the move waits in MineStop. Before is the state the move started from.
    private static MatchState HaltAtMine(MatchState before, MatchState after, ModelId id, ImmutableArray<Point2> path, bool falls = true)
    {
        if (path.IsDefaultOrEmpty)
        {
            return after;
        }
        var stops = Board.MineStops(before, before.FindModel(id)!, path, falls);
        if (stops.IsEmpty)
        {
            return after;
        }
        var moved = after.FindModel(id)!;
        return TurnRules.WithModel(after, Board.Placed(before, moved with { Position = before.FindModel(id)!.Position, Under = before.FindModel(id)!.Under }, path, stops[0].At)) with
        {
            // Rules 1.1 (U146): a MINED terrain piece needs no revealing: it is live.
            MineStop = new MineStop(id, path, stops, Revealed: stops[0].Known, Live: stops[0].Known, EndsActivation: after.MustEndActivation),
            MustEndActivation = false,
        };
    }

    private static MatchState OnMineRevealed(MatchState state, MineRevealed e)
    {
        Require(state.MineStop is { Revealed: false } stop && stop.Model == e.Model && stop.Current.Marker == e.Marker && state.Pending is null,
            "Only the Mine Marker the model halted at is revealed.");
        Require(!state.DudsKnown || e.Live == !state.Duds.Contains(e.Marker), "A dud is revealed as a dud and a live mine as live.");
        // Don't Breathe (U179): a live Gas Mine stays until it has gone off and its Gas Cloud takes its place.
        var keep = DontBreathe.Is(state.Setup) && e.Live;
        return state with
        {
            Mines = keep ? state.Mines : [.. state.Mines.Where(m => m.Id != e.Marker)],
            MineStop = state.MineStop! with { Revealed = true, Live = e.Live },
        };
    }

    private static MatchState OnMineExploded(MatchState state, MineExploded e)
    {
        Require(state.MineStop is { Revealed: true, Live: true } stop && stop.Model == e.Model && stop.Current.Marker == e.Marker && stop.Current.Terrain == e.Terrain && state.Pending is null,
            "Only a live mine that was just revealed (or a MINED piece just touched) detonates.");
        var model = state.FindModel(e.Model)!;
        var armour = state.Setup!.ProfileOf(e.Model)!.Armour;
        Require(e.Injury.NetDice == 0 && !e.Injury.Deadly && e.Injury.Modifier == InjuryRoll.CombineModifiers([armour]) && e.Injury.TargetAlreadyDown == (model.Status == ModelStatus.Down),
            "A mine's Injury Roll has no extra dice and no weapon modifier, only the model's armour.");
        Require(e.Steadied == PerkRules.Steadies(state, e.Model, e.Injury.Outcome), "A Down result is a Minor Hit only for a model whose armour says so.");
        Require(e.Negated == state.Setup!.ProfileOf(e.Model)!.Negates.HasFlag(WeaponKeywords.Shrapnel), "A mine adds its SHRAPNEL Blood Marker unless the model has NEGATE SHRAPNEL.");
        Require(e.Tough == ToughSaves(state, model, e.Injury.Outcome), "TOUGH turns the model's first Out of Action result into Down, and nothing else.");
        Require(e.Spared == MementoSaves(state, model, e.Injury.Outcome), "Memento Mori turns the model's first Out of Action result into No Effect, and nothing else.");
        Require(e.Warded == Wards(state, model, e.ResultMarkers + e.ExtraMarkers()), "The Sacrificial Lamb keeps off the first BLOOD MARKER placed on the model, and only that one.");
        var markers = Math.Min(BloodMarkers.Max, model.BloodMarkers + e.PlacedMarkers);
        var hurt = Hurt(model, e.Result, markers, e.Tough || e.Spared) with { WardSpent = model.WardSpent || e.Warded };
        // Don't Breathe (U179): a live Gas Mine is owed its Gas Cloud.
        var gas = DontBreathe.Is(state.Setup) && !e.Terrain ? state.Mines.First(m => m.Id == e.Marker) : null;
        // Taken Down or Out of Action: the move is over (and so is the activation, p. 49). Otherwise it carries on.
        // Rules 1.1 (U146): a MINED piece loses MINED once it has gone off.
        return TurnRules.WithModel(state, hurt) with
        {
            MineStop = hurt.Status == ModelStatus.Standing ? state.MineStop! with { Live = false } : null,
            Mined = e.Terrain ? state.Mined.Remove(e.Marker) : state.Mined,
            Mines = gas is null ? state.Mines : [.. state.Mines.Where(m => m.Id != e.Marker)],
            GasOwed = gas,
        };
    }

    // ---- Don't Breathe's Gas Clouds and Bunkers (U179) ----

    // Stage B: the Gas Clouds a BLAST attack centred there catches are queued to explode once the attack is over.
    private static MatchState Ignite(MatchState state, ModelId attacker, Point2 at, int weapon)
    {
        // Rules 1.1 (U189): a Field Shrine in the blast radius is removed once the attack is over.
        var shrines = Board.ShrinesCaught(state, attacker, at, weapon).Where(id => !state.ShrinesCaught.Contains(id)).ToList();
        if (shrines.Count > 0)
        {
            state = state with { ShrinesCaught = state.ShrinesCaught.AddRange(shrines) };
        }
        var caught = Board.GasCaught(state, attacker, at, weapon);
        if (caught.IsEmpty)
        {
            return state;
        }
        var from = state.FindModel(attacker)?.Position;
        return state with
        {
            Explosions = state.Explosions.AddRange(caught.Select(c => new Explosion(c.Id, c.At, attacker, Gas: true, Started: false, [],
                Far: from is { } p && !ExactMath.Near(p, c.At, DontBreathe.BurningSightReach, strict: false)))),
        };
    }

    private static MatchState OnGasExploded(MatchState state, GasExploded e)
    {
        Require(DontBreathe.Is(state.Setup) && !state.Explosions.IsEmpty && state.Explosions[0] is { Gas: true, Started: false } head && head.Source == e.Cloud
            && head.At == e.At && head.Causer == e.Causer && state.InProgress is null && state.Pending is null,
            "Only the next Gas Cloud caught in a blast explodes, once the attack is over.");
        Require(!e.Hit.IsDefault && e.Hit.SequenceEqual(DontBreathe.InBlast(state, e.At)), "A Gas Cloud's explosion hits every model within 3\" of its centre.");
        var clouds = state.GasClouds.RemoveAll(c => c.Id == e.Cloud);
        var started = state.Explosions[0] with { Started = true, Left = e.Hit };
        return state with
        {
            GasClouds = clouds,
            Explosions = e.Hit.IsEmpty ? state.Explosions.RemoveAt(0) : state.Explosions.SetItem(0, started),
        };
    }

    private static MatchState OnExplosionInjury(MatchState state, ExplosionInjury e)
    {
        Require(!state.Explosions.IsEmpty && state.Explosions[0] is { Started: true } head && head.Source == e.Source && head.Gas == e.Gas
            && !head.Left.IsEmpty && head.Left[0] == e.Model && state.InProgress is null && state.Pending is null, "Only the next model an explosion hits makes its Injury Roll.");
        var explosion = state.Explosions[0];
        var model = state.FindModel(e.Model)!;
        var profile = state.Setup!.ProfileOf(e.Model)!;
        var modifiers = e.Gas ? InjuryRoll.CombineModifiers([profile.Armour]) : InjuryRoll.CombineModifiers([]);
        Require(e.Injury.NetDice == (e.Gas ? DontBreathe.ExplosionDice : 0) && !e.Injury.Deadly && e.Injury.Modifier == modifiers
            && e.Injury.TargetAlreadyDown == (model.Status == ModelStatus.Down),
            "A Gas Cloud's Injury Roll has +2 INJURY DICE and the model's armour; a Demo Charge's has IGNORE ARMOUR.");
        Require(e.Negated == (e.Gas && profile.Negates.HasFlag(WeaponKeywords.Fire)), "A Gas Cloud's FIRE adds its BLOOD MARKER unless the model has NEGATE FIRE.");
        Require(e.Tough == ToughSaves(state, model, e.Injury.Outcome), "TOUGH turns the model's first Out of Action result into Down, and nothing else.");
        Require(e.Spared == MementoSaves(state, model, e.Injury.Outcome), "Memento Mori turns the model's first Out of Action result into No Effect, and nothing else.");
        Require(e.Warded == Wards(state, model, e.ResultMarkers + e.ExtraMarkers()), "The Sacrificial Lamb keeps off the first BLOOD MARKER placed on the model, and only that one.");
        var markers = Math.Min(BloodMarkers.Max, model.BloodMarkers + e.PlacedMarkers);
        var hurt = Hurt(model, e.Result, markers, e.Tough || e.Spared) with { WardSpent = model.WardSpent || e.Warded };
        var survives = hurt.Status != ModelStatus.OutOfAction;
        Require(e.Gas && survives ? e.Blown is >= 1 and <= 3 : e.Blown == 0, "A model a Gas Cloud's explosion does not take Out of Action is blown a D3\" away.");
        Require(e.BlownTo == (e.Blown > 0 ? DontBreathe.BlownTo(state, model, explosion.At, e.Blown) : null), "It is blown straight away from the centre, stopping at models, the table's edge and terrain it would have to climb.");
        if (e.BlownTo is { } to)
        {
            hurt = Board.Placed(state, hurt, to);
        }
        var killed = explosion.Killed + (!survives && explosion.Causer is { } causer && state.FindModel(causer) is { } c && c.Seat != model.Seat ? 1 : 0);
        var left = explosion.Left.RemoveAt(0);
        var next = TurnRules.WithModel(state, hurt);
        return next with { Explosions = left.IsEmpty ? state.Explosions.RemoveAt(0) : state.Explosions.SetItem(0, explosion with { Left = left, Killed = killed }) };
    }

    private static MatchState OnDemoPlaced(MatchState state, DemoPlaced e)
    {
        Require(state.Phase == Phase.Activation && state.ActiveModel == e.Model && state.Pending is null && state.InProgress is null && state.Explosions.IsEmpty,
            "Only the active model places a Demo Charge.");
        var model = state.FindModel(e.Model)!;
        Require(DontBreathe.PlaceRefusal(state, model) is null && DontBreathe.BunkerTouched(state, model)?.Id == e.Bunker, "A Demo Charge goes on the Bunker the model is in contact with.");
        return state with
        {
            Demos = state.Demos.Add(new DemoCharge(e.Model, e.Bunker)),
            DemosUsed = state.DemosUsed.Add(e.Model),
            Actions = state.Actions | ActionsTaken.Demolition,
        };
    }

    private static MatchState OnDemoDetonated(MatchState state, DemoDetonated e)
    {
        Require(state.Phase == Phase.Activation && state.ActiveModel == e.Model && state.Pending is null && state.InProgress is null && state.Explosions.IsEmpty,
            "Only the active model detonates its Demo Charge.");
        var model = state.FindModel(e.Model)!;
        Require(DontBreathe.DetonateRefusal(state, model) is null && DontBreathe.ChargeOf(state, e.Model)!.Bunker == e.Bunker, "A model detonates the Demo Charge it placed.");
        var bunker = DontBreathe.Bunkers(state).First(b => b.Id == e.Bunker);
        Require(!e.Hit.IsDefault && e.Hit.SequenceEqual(DontBreathe.NearBunker(state, bunker)), "A Demo Charge's Injury Rolls are made for every model within 3\" of the Bunker.");
        var centre = DontBreathe.CentreOf(bunker);
        return state with
        {
            Demos = state.Demos.RemoveAll(c => c.Model == e.Model),
            BunkersDown = state.BunkersDown.Add(e.Bunker),
            BlownThisTurn = state.BlownThisTurn.Add(e.Bunker),
            Actions = state.Actions | ActionsTaken.Demolition,
            Explosions = e.Hit.IsEmpty ? state.Explosions : state.Explosions.Add(new Explosion(e.Bunker, centre, e.Model, Gas: false, Started: true, e.Hit)),
        };
    }

    private static MatchState OnDemolitionsScored(MatchState state, DemolitionsScored e)
    {
        Require(DontBreathe.Is(state.Setup) && state.Phase == Phase.Morale && !state.TurnEnded && state.Pending is null && e.Turn == state.Turn
            && state.DemolitionsScoredTurn < state.Turn && !state.BlownThisTurn.IsEmpty && state.Attacker == e.Seat
            && e.Points == DontBreathe.DemolitionPoints * state.BlownThisTurn.Length, "The attacker scores 2 VP per Bunker destroyed this Turn, once, at its end.");
        var seat = state.SeatFor(e.Seat);
        return TurnRules.WithSeat(state, e.Seat, seat with { VictoryPoints = seat.VictoryPoints + e.Points }) with { DemolitionsScoredTurn = e.Turn };
    }

    // One BLOOD MARKER from the gas (up to 6); the Sacrificial Lamb keeps off the first one, as for any other.
    private static ModelState Gassed(MatchState state, ModelState model) =>
        Wards(state, model, 1) ? model with { WardSpent = true } : model with { BloodMarkers = Math.Min(BloodMarkers.Max, model.BloodMarkers + 1) };

    private static MatchState OnGasCloudRose(MatchState state, GasCloudRose e)
    {
        Require(DontBreathe.Is(state.Setup) && state.GasOwed is { } mine && mine.Id == e.Mine && mine.At == e.At && e.Cloud == DontBreathe.GasId(e.Mine)
            && state.Pending is null, "A Gas Cloud Marker takes the place of the live Gas Mine that just went off.");
        Require(!e.Breathers.IsDefault && e.Breathers.SequenceEqual(DontBreathe.InGas(state, e.At)), "Every model within 6\" of the cloud's centre breathes the gas.");
        var next = state with { GasOwed = null, GasClouds = state.GasClouds.Add(new GasCloud(e.Cloud, e.At)) };
        foreach (var id in e.Breathers)
        {
            next = TurnRules.WithModel(next, Gassed(next, next.FindModel(id)!));
        }
        return next;
    }

    private static MatchState OnGasBreathed(MatchState state, GasBreathed e)
    {
        Require(DontBreathe.Is(state.Setup) && state.ActiveModel == e.Model && state.Pending is null && state.InProgress is null
            && state.Actions == ActionsTaken.None && state.FindModel(e.Model) is { } model && DontBreathe.Breathes(state, model),
            "A model Activated within 6\" of a Gas Cloud's centre breathes the gas, as its activation starts.");
        return TurnRules.WithModel(state, Gassed(state, state.FindModel(e.Model)!));
    }

    // The game is over (after the last Turn and its game-length roll) and the Bunkers have not been scored yet. It comes
    // after TurnEnded, since the roll at the end of Turn 5 may end the game.
    internal static bool BunkersOwed(MatchState state) =>
        DontBreathe.Is(state.Setup) && !state.BunkersScored && state.Phase == Phase.Morale && state.TurnEnded && state.Pending is null
        && state.Turn >= state.FinalTurn && !LengthRollOwed(state) && !state.One.Fled && !state.Two.Fled;

    private static MatchState OnBunkersScored(MatchState state, BunkersScored e)
    {
        Require(BunkersOwed(state), "The Bunkers are scored once, at the end of the last Turn.");
        Require(DontBreathe.BunkerPointsNow(state) == (e.One, e.Two), "The points must match who controls each Bunker.");
        return state with
        {
            BunkersScored = true,
            One = state.One with { VictoryPoints = state.One.VictoryPoints + e.One },
            Two = state.Two with { VictoryPoints = state.Two.VictoryPoints + e.Two },
        };
    }

    // U172 (core rules p. 41): a jump down of 3" or more: an Injury Roll with +1 INJURY DICE for every full 3", the
    // model's armour as usual, no Blood Markers spent (there is no attacker).
    private static MatchState OnModelFell(MatchState state, ModelFell e)
    {
        // U175: or the model that just failed its ledge roll (it Falls, then is Down: the roll is not against a Down model).
        var ledge = state.LedgeFall is { } lf && lf.Model == e.Model && lf.Tower == e.Tower && lf.Drop == e.Drop && state.Pending is null;
        // U191: or the model pushed into a pit.
        var pushed = state.PitFall is { } pf && pf.Model == e.Model && pf.Pit == e.Tower && pf.Drop == e.Drop && state.Pending is null;
        Require(ledge || pushed || (state.MineStop is { Revealed: true, Live: true } stop && stop.Model == e.Model && stop.Current.Fall > Length.Zero
            && stop.Current.Marker == e.Tower && stop.Current.Fall == e.Drop && state.Pending is null),
            "Only the model that just jumped down 3\" or more Falls.");
        var model = state.FindModel(e.Model)!;
        var armour = state.Setup!.ProfileOf(e.Model)!.Armour;
        Require(e.Injury.NetDice == Towers.FallDice(e.Drop) && !e.Injury.Deadly && e.Injury.Modifier == InjuryRoll.CombineModifiers([armour]) && e.Injury.TargetAlreadyDown == (!ledge && model.Status == ModelStatus.Down),
            "A Fall's Injury Roll has +1 INJURY DICE for every full 3\" and only the model's armour.");
        Require(e.Tough == ToughSaves(state, model, e.Injury.Outcome), "TOUGH turns the model's first Out of Action result into Down, and nothing else.");
        Require(e.Spared == MementoSaves(state, model, e.Injury.Outcome), "Memento Mori turns the model's first Out of Action result into No Effect, and nothing else.");
        Require(e.Warded == Wards(state, model, e.ResultMarkers), "The Sacrificial Lamb keeps off the first BLOOD MARKER placed on the model, and only that one.");
        var markers = Math.Min(BloodMarkers.Max, model.BloodMarkers + e.PlacedMarkers);
        var hurt = Hurt(model, e.Result, markers, e.Tough || e.Spared) with { WardSpent = model.WardSpent || e.Warded };
        if (pushed)
        {
            return TurnRules.WithModel(state, hurt) with { PitFall = null, MustEndActivation = state.MustEndActivation && hurt.Status == ModelStatus.Standing };
        }
        if (ledge)
        {
            // Then taken Down, whatever the roll said short of Out of Action.
            var down = hurt.Status == ModelStatus.OutOfAction ? hurt : hurt with { Status = ModelStatus.Down };
            return TurnRules.WithModel(state, down) with { LedgeFall = null };
        }
        return TurnRules.WithModel(state, hurt) with
        {
            MineStop = hurt.Status == ModelStatus.Standing ? state.MineStop! with { Live = false } : null,
        };
    }

    private static MatchState OnMoveResumed(MatchState state, MoveResumed e)
    {
        Require(state.MineStop is { Revealed: true, Live: false } stop && stop.Model == e.Model && state.Pending is null && state.Phase == Phase.Activation,
            "A halted move carries on only once its Mine Marker has been dealt with.");
        var halted = state.MineStop!;
        var model = state.FindModel(e.Model)!;
        Require(model.Status == ModelStatus.Standing, "Only a standing model carries on.");
        var next = halted.Index + 1 < halted.Stops.Length ? halted.Stops[halted.Index + 1] : null;
        Require(Mines.Between(halted.Path, halted.Current, next).SequenceEqual(e.Path), "The model carries on along the rest of its path.");
        var at = next?.At ?? halted.Path[^1];
        return TurnRules.WithModel(state, Board.Placed(state, model, halted.Path, at)) with
        {
            MineStop = next is null ? null : halted with { Index = halted.Index + 1, Revealed = next.Known, Live = next.Known },
            MustEndActivation = next is null && halted.EndsActivation,
        };
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidEventException(message);
        }
    }

    // ---- Supply Raid (U176) ----

    private static MatchState OnRaidRolesSet(MatchState state, RaidRolesSet e)
    {
        Require(SupplyRaid.Is(state.Setup) && state.Phase == Phase.Deployment && state.Raid is null && state.One.ZoneId is not null && Enum.IsDefined(e.Attacker),
            "The Supply Raid roles are set once, after the zones are chosen.");
        if (state.Pending is { Kind: DecisionKind.ChooseAttacker })
        {
            Require(SupplyRaid.AttackerBySize(state) is null, "Only equal warbands choose the roles.");
        }
        else
        {
            Require(state.Pending is null && SupplyRaid.AttackerBySize(state) == e.Attacker, "The warband with more models is the attacker.");
        }
        return state with { Pending = null, Raid = new RaidState(e.Attacker) };
    }

    private static MatchState OnCachePlaced(MatchState state, CachePlaced e)
    {
        Require(state.Pending == new PendingDecision(DecisionKind.PlaceCache, e.Seat), "No Supply Cache is waiting on that seat.");
        Require(SupplyRaid.CacheRefusal(state, e.At) is null, "A Supply Cache must be set up at a legal point.");
        var raid = state.Raid!;
        return state with { Pending = null, Raid = raid with { Caches = raid.Caches.Add(new SupplyCache(SupplyRaid.CacheId(raid.Caches.Length), e.At)) } };
    }

    private static MatchState OnRaidCapRolled(MatchState state, RaidCapRolled e)
    {
        if (DontBreathe.Is(state.Setup))
        {
            // Don't Breathe (U179): the attacker's D3, once, after the Gas Mine Markers and before deployment.
            Require(state.Phase == Phase.Deployment && state.Pending is null && state.DeploymentFirst is null && state.Attacker is not null
                && state.MinesLaid && state.GasExtra == 0, "The attacker's D3 is rolled once, after the Gas Mine Markers are set up.");
            Require(e.Extra is >= 1 and <= 3, "A D3 is 1 to 3.");
            return state with { GasExtra = e.Extra };
        }
        var raid = state.Raid;
        Require(SupplyRaid.Is(state.Setup) && state.Phase == Phase.Deployment && state.Pending is null && state.DeploymentFirst is null
            && raid is { AttackerExtra: 0 } && (SupplyRaid.NextCachePlacer(raid) is null || !SupplyRaid.CachePoints(state).Any()),
            "The attacker's D3 is rolled once, after the caches are set up.");
        Require(e.Extra is >= 1 and <= 3, "A D3 is 1 to 3.");
        return state with { Raid = raid! with { AttackerExtra = e.Extra } };
    }

    private static MatchState OnReinforcementsRolled(MatchState state, ReinforcementsRolled e)
    {
        Require(state.Phase == Phase.Initiative && state.Pending is null && e.Turn == state.Turn && Reinforcements.Owed(state)
            && state.Reinforcing.Wave is null, "The reinforcements are rolled once, at the start of each Turn.");
        Require(state.RollOff == new RollOffResult(RollOffPurpose.Reinforcements, e.First), "The winner of the reinforcements roll-off rolls and sets up first.");
        Require(e.Limit is >= 1 and <= 3, "A D3 is 1 to 3.");
        return state with { RollOff = null, Reinforcing = state.Reinforcing with { Wave = new ReinforcementWave(e.Limit, e.First) } };
    }

    private static MatchState OnReinforcementPlaced(MatchState state, ReinforcementPlaced e)
    {
        Require(state.Pending == new PendingDecision(DecisionKind.Reinforce, e.Seat), "No reinforcement is waiting on that seat.");
        var model = state.FindModel(e.Model);
        Require(model is not null && model.Seat == e.Seat && !model.Deployed && model.Status != ModelStatus.OutOfAction, "That is not one of the seat's reinforcements.");
        Require(Reinforcements.Refusal(state, e.Seat, model!, e.At) is null, "A reinforcement must be set up at a legal point.");
        var wave = state.Reinforcing.Wave!;
        wave = e.Seat == Seat.One ? wave with { One = wave.One + 1, Last = e.Seat } : wave with { Two = wave.Two + 1, Last = e.Seat };
        return TurnRules.WithModel(state, model! with { Deployed = true, Position = e.At, BlessingMarkers = Math.Max(model!.BlessingMarkers, state.Setup!.ProfileOf(model.Id)?.Blessed ?? 0) }) with { Pending = null, Reinforcing = state.Reinforcing with { Wave = wave } };
    }

    private static MatchState OnReinforcementsDone(MatchState state, ReinforcementsDone e)
    {
        Require(state.Phase == Phase.Initiative && state.Pending is null && e.Turn == state.Turn && Reinforcements.Owed(state),
            "The reinforcements end once per Turn.");
        Require(state.Reinforcing.Wave is null
            ? !Reinforcements.CanReinforce(state, Seat.One) && !Reinforcements.CanReinforce(state, Seat.Two)
            : Reinforcements.NextReinforcer(state) is null, "The reinforcements are over only when nobody may set up another.");
        return state with { Reinforcing = new ReinforcementState(state.Turn) };
    }

    private static MatchState OnCacheAttacked(MatchState state, CacheAttacked e)
    {
        Require(SupplyRaid.Is(state.Setup) && state.Phase == Phase.Activation && state.Pending is null && state.ActiveModel == e.Model && state.InProgress is null,
            "Only the active model attacks a Supply Cache.");
        var attacker = state.FindModel(e.Model)!;
        Require(SupplyRaid.AttackRefusal(state, attacker, e.Cache, e.Kind, e.Weapon) is null, "That attack at the Supply Cache is not allowed.");
        Require(!e.Check.Risky && e.Check.NetDice == SupplyRaid.AttackDice(state, attacker, e.Cache, e.Kind, e.Weapon), "The roll must use the attack's DICE.");
        var raid = state.Raid!;
        var caches = e.Destroyed ? raid.Caches.Select(c => c.Id == e.Cache ? c with { Destroyed = true } : c).ToImmutableArray() : raid.Caches;
        return state with
        {
            Actions = state.Actions | (e.Kind == AttackKind.Ranged ? ActionsTaken.Shoot : ActionsTaken.Fight),
            Raid = raid with { Caches = caches },
        };
    }

    // Don't Breathe (U179): a shot at a Gas Cloud; a Success or Critical Success sets it off (its explosion comes next).
    private static MatchState OnCloudShot(MatchState state, CloudShot e)
    {
        Require(DontBreathe.Is(state.Setup) && state.Phase == Phase.Activation && state.Pending is null && state.ActiveModel == e.Model && state.InProgress is null,
            "Only the active model shoots at a Gas Cloud.");
        var attacker = state.FindModel(e.Model)!;
        Require(DontBreathe.CloudShotRefusal(state, attacker, e.Cloud, e.Weapon) is null, "That shot at the Gas Cloud is not allowed.");
        Require(!e.Check.Risky && e.Check.NetDice == DontBreathe.CloudShotDice(state, attacker, e.Cloud, e.Weapon), "The roll must use the shot's DICE.");
        // RELOAD ends the activation after the shot, as after any Ranged Attack.
        var shot = state with
        {
            Actions = state.Actions | ActionsTaken.Shoot,
            ShotWeapon = e.Weapon,
            ReloadEnds = ActionLimits.Reloads(Elemental(state, e.Model, AttackKind.Ranged, e.Weapon), AttackKind.Ranged),
        };
        if (!e.Ignited)
        {
            return shot;
        }
        var cloud = state.GasClouds.First(c => c.Id == e.Cloud);
        return shot with
        {
            Explosions = shot.Explosions.Add(new Explosion(cloud.Id, cloud.At, e.Model, Gas: true, Started: false, [],
                Far: attacker.Position is { } p && !ExactMath.Near(p, cloud.At, DontBreathe.BurningSightReach, strict: false))),
        };
    }

    private static MatchState OnCachesScored(MatchState state, CachesScored e)
    {
        var raid = state.Raid;
        Require(SupplyRaid.Is(state.Setup) && raid is { Scored: false } && state.Phase == Phase.Morale && !state.TurnEnded && state.Pending is null
            && state.Turn >= state.FinalTurn && TurnRules.MoraleRemaining(state).Count == 0, "The Supply Caches score once, at the end of the last Turn.");
        Require(SupplyRaid.EndPoints(raid!) == (e.AttackerPoints, e.DefenderPoints), "The points must match the caches destroyed and intact.");
        var next = TurnRules.WithSeat(state, raid!.Attacker, state.SeatFor(raid.Attacker) with { VictoryPoints = state.SeatFor(raid.Attacker).VictoryPoints + e.AttackerPoints });
        next = TurnRules.WithSeat(next, raid.Defender, next.SeatFor(raid.Defender) with { VictoryPoints = next.SeatFor(raid.Defender).VictoryPoints + e.DefenderPoints });
        return next with { Raid = raid with { Scored = true } };
    }

    // Relic Hunt (U177): each Turn's claims score once, at its end.
    private static MatchState OnRelicsScored(MatchState state, RelicsScored e)
    {
        Require(RelicHunt.Is(state.Setup) && state.Phase == Phase.Morale && !state.TurnEnded && state.Pending is null && e.Turn == state.Turn
            && state.RelicsScoredTurn < state.Turn && TurnRules.MoraleRemaining(state).Count == 0, "The Reliquaries score once, at the end of each Turn.");
        Require(e.One == RelicHunt.PointsFor(state, Seat.One) && e.Two == RelicHunt.PointsFor(state, Seat.Two), "The points must match the Reliquaries claimed.");
        var next = TurnRules.WithSeat(state, Seat.One, state.One with { VictoryPoints = state.One.VictoryPoints + e.One });
        next = TurnRules.WithSeat(next, Seat.Two, next.Two with { VictoryPoints = next.Two.VictoryPoints + e.Two });
        return next with { RelicsScoredTurn = e.Turn };
    }

    // ---- Hunt for Heroes (pp. 154-156, U178) ----

    private static MatchState OnMarkChosen(MatchState state, MarkChosen e)
    {
        Require(HuntForHeroes.Is(state.Setup) && state.Pending == new PendingDecision(DecisionKind.HuntPicks, e.Seat), "No Mark is waiting to be named by that seat.");
        var seat = state.SeatFor(e.Seat);
        Require(seat.MarkCount < HuntForHeroes.MaxMarks, $"At most {HuntForHeroes.MaxMarks} Marks are named.");
        // The other seat's copy carries no model (MatchHost); the full log names it, and it must be a legal Mark.
        Require(e.Model is null || HuntForHeroes.MarkCandidates(state, e.Seat).Contains(e.Model.Value), "A Mark is an enemy ELITE model not already named.");
        var marks = HuntForHeroes.MarksOf(seat);
        seat = seat with { MarkCount = seat.MarkCount + 1, Marks = e.Model is { } m ? marks.Add(m) : marks };
        return TurnRules.WithSeat(state with { Pending = null }, e.Seat, seat);
    }

    private static MatchState OnAssetChosen(MatchState state, AssetChosen e)
    {
        Require(HuntForHeroes.Is(state.Setup) && state.Pending == new PendingDecision(DecisionKind.HuntPicks, e.Seat), "No Asset is waiting to be named by that seat.");
        Require(e.Model is null || HuntForHeroes.AssetCandidates(state, e.Seat).Contains(e.Model.Value), "The Asset is one of the seat's ELITE models.");
        var seat = state.SeatFor(e.Seat) with { HuntPicked = true, Asset = e.Model, Marks = HuntForHeroes.MarksOf(state.SeatFor(e.Seat)) };
        return TurnRules.WithSeat(state with { Pending = null }, e.Seat, seat);
    }

    private static MatchState OnUnforeseenRolled(MatchState state, UnforeseenRolled e)
    {
        Require(HuntForHeroes.Is(state.Setup) && state.Phase == Phase.Initiative && state.InitiativeHolder is null && state.Pending is null
            && e.Turn == state.Turn && state.Turn >= 2 && state.UnforeseenTurn < state.Turn, "The Unforeseen Event roll is made once, at the start of each Turn after the first.");
        Require(e.Roll is >= 1 and <= 6 && (e.Roll < HuntForHeroes.EventFrom ? e.Table is null : e.Table is >= 1 and <= 3), "A D6, and on a 5 or 6 a D3.");
        return e.Event switch
        {
            UnforeseenEvent.RisingFog => state with { UnforeseenTurn = e.Turn, FogUntil = e.Turn + 1 },
            UnforeseenEvent.RainMudAndGuts => state with { UnforeseenTurn = e.Turn, MudUntil = e.Turn + 1 },
            UnforeseenEvent.DeepCraters => state with { UnforeseenTurn = e.Turn, CratersOwed = true },
            _ => state with { UnforeseenTurn = e.Turn },
        };
    }

    private static MatchState OnHeroesScored(MatchState state, HeroesScored e)
    {
        Require(HuntForHeroes.Is(state.Setup) && state.Phase == Phase.Morale && !state.TurnEnded && state.Pending is null && e.Turn == state.Turn
            && state.ScoredTurn < state.Turn && TurnRules.MoraleRemaining(state).Count == 0, "The Objectives score once, at the end of each Turn.");
        Require(e.One == HuntForHeroes.TurnPoints(state, Seat.One) && e.Two == HuntForHeroes.TurnPoints(state, Seat.Two), "The points must match who is near and who controls each Objective.");
        var next = TurnRules.WithSeat(state, Seat.One, state.One with { VictoryPoints = state.One.VictoryPoints + e.One });
        next = TurnRules.WithSeat(next, Seat.Two, next.Two with { VictoryPoints = next.Two.VictoryPoints + e.Two });
        return next with { ScoredTurn = e.Turn };
    }

    private static MatchState OnMarksScored(MatchState state, MarksScored e)
    {
        Require(HuntForHeroes.Is(state.Setup) && !state.MarksRevealed && state.Phase == Phase.Morale && !state.TurnEnded && state.Pending is null
            && state.Turn >= state.FinalTurn && state.ScoredTurn == state.Turn, "The Marks and Assets are revealed once, at the end of the last Turn.");
        bool Fits(Seat side, ImmutableArray<ModelId> marks, ModelId? asset)
        {
            var seat = state.SeatFor(side);
            return !marks.IsDefault && marks.Length == seat.MarkCount && marks.Distinct().Count() == marks.Length
                && marks.All(m => HuntForHeroes.IsElite(state, m) && state.FindModel(m) is { } x && x.Seat != side)
                && (HuntForHeroes.MarksOf(seat).IsEmpty || HuntForHeroes.MarksOf(seat).SequenceEqual(marks))
                && (asset is null || HuntForHeroes.IsElite(state, asset.Value) && state.FindModel(asset.Value)?.Seat == side)
                && (seat.Asset is null || seat.Asset == asset);
        }
        Require(Fits(Seat.One, e.OneMarks, e.OneAsset) && Fits(Seat.Two, e.TwoMarks, e.TwoAsset), "The revealed picks are the ones each player made.");
        Require(e.OnePoints == HuntForHeroes.EndPoints(state, e.OneMarks, e.OneAsset) && e.TwoPoints == HuntForHeroes.EndPoints(state, e.TwoMarks, e.TwoAsset),
            "The points must match the Marks taken Out of Action and the Assets that were not.");
        return state with
        {
            MarksRevealed = true,
            One = state.One with { Marks = e.OneMarks, Asset = e.OneAsset, VictoryPoints = state.One.VictoryPoints + e.OnePoints },
            Two = state.Two with { Marks = e.TwoMarks, Asset = e.TwoAsset, VictoryPoints = state.Two.VictoryPoints + e.TwoPoints },
        };
    }

    // 1 VP to the opponent for each model this event took Out of Action.
    private static MatchState RaidScore(MatchState before, MatchState next)
    {
        if (!SupplyRaid.Is(next.Setup) || before.Models == next.Models)
        {
            return next;
        }
        foreach (var model in next.Models)
        {
            if (model.Status == ModelStatus.OutOfAction && before.FindModel(model.Id) is { Status: not ModelStatus.OutOfAction })
            {
                var scorer = next.SeatFor(model.Seat.Opponent());
                next = TurnRules.WithSeat(next, model.Seat.Opponent(), scorer with { VictoryPoints = scorer.VictoryPoints + 1 });
            }
        }
        return next;
    }
}
