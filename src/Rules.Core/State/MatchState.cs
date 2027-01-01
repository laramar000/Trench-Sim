using System.Collections.Immutable;
using Rules.Core.Dice;
using Rules.Core.Geometry;

namespace Rules.Core.State;

public enum DecisionKind
{
    ChooseDeploymentZone,
    ChooseFirstActivation,
    ChooseMoraleOrder,
    FailedMorale,
    SpendMarkersOnSuccessRoll, // the rolling model's opponent may spend its Blood Markers for -1 DICE each (p. 28)
    SpendMarkersOnInjuryRoll,  // the attacker may spend the target's Blood Markers for +1 INJURY DICE each (p. 28)
    FreeFight,                 // a model retreats: its opponent may attack it with each engaged model (p. 37)
    ChooseFriendlyTarget,      // a shot into melee rolled 1-3: the shooter picks which of its own models is the target (p. 42)
    ChooseAttacker,            // Trench Warfare: the roles roll-off winner chooses who attacks (p. 161)
    LayMines,                  // Trench Warfare: the defender sets up the Mine Markers and secretly picks the duds (p. 162)
    ChooseScatterPoint,        // a SCATTER attack missed: the attacker's opponent picks where it lands (p. 57, roster stage R4c)
    UseTalisman,               // a Risky roll failed: the model's player may use a Talisman so the activation goes on (roster stage R5k)
    CarryOnCharge,             // a charge stopped in contact: its player may carry on to within 1" of another enemy (p. 37, U124)
    Bodyguard,                 // a single model's hit: its player may have a friend with Bodyguard within 1" take it instead (rules 1.1, U142)
    SpendBlessings,            // a roll of (or against) a model with BLESSING MARKERS: its player may spend them (rules 1.1, U145)
    TimeSlip,                  // an attack at a model with Time Slip failed: its player may redeploy it within 6" (rules 1.1, U143)
    PuppetMove,                // a Puppet Master ACTION succeeded: its player picks where the model goes (rules 1.1, U147)
    Perversion,                // BLOOD MARKERS were placed by a Court DEMONIC model with SIN MARKERS: SIN off instead? (rules 1.1, U150)
    CastSpell,                 // a model with Black Heart or Blood Magic may cast it before its roll (rules 1.1, U151)
    SerpentMoon,               // an Injury Roll against a model with Blessing of the Serpent Moon: cast it, at 2, 4 or 6? (rules 1.1, U152)
    FiendOrder,                // Slavemaster was cast on a Chain Fiend: which command it is given (rules 1.1, U153)
    ClawMove,                  // Abyssal Claws took a target Down or Out of Action: may the model move 3"? (rules 1.1, U158)
    Burst,                     // an enemy ended a move within 3" of a Bursting Gut: its player chooses whether it bursts (rules 1.1, U164)
    VanishTo,                  // Left-Hand Path was cast for a Move or Dash: where the model reappears (rules 1.1, U161)
    OracleCloak,               // an Injury Roll for a model with Oracle Beast Cloak was rolled: cast it so the result is No Effect? (rules 1.1, U159)
    DivingCharge,              // a charge jumping down 3" or more into contact: make it a Diving Charge? (U173)
    // The High Ground (U174): after deployment the seat secretly picks its Top Priority Objective.
    TopPriority,
    PlaceCache,                // Supply Raid (U176): the seat sets up the next Supply Cache Marker
    Reinforce,                 // Supply Raid (U176): the seat sets up its next reinforcement this Turn
    HuntPicks,                 // Hunt for Heroes (U178): after deployment the seat secretly names its Marks, then its Asset
    SplitTarget,               // a Temporal Assassin's Charge Bonus is rolled: name a second target (split through time)? (rules 1.1, U149)
    SplitPlace,                // a Temporal Assassin's first Fight is over: where it reappears by its second target (rules 1.1, U149)
    TooProud,                  // a model with Too Proud to Fall is about to be taken Down: cast it to stay standing (rules 1.1, U181)
    ForbiddenPleasures,        // before deployment, a model with Forbidden Pleasures picks a non-DEMONIC friend for 3 BLOOD MARKERS (rules 1.1, U185)
    Gear,                      // battlekit or an ability asks its player whether, where or on whom it is used (rules 1.1, U209)
    PlaceShrine,               // a model with a Field Shrine has deployed: where its shrine goes, if anywhere (rules 1.1, U189)
    PlaceCrater,               // Hunt for Heroes Deep Craters: where this seat places the next Crater Marker (U191)
    PlaceTerrain,              // before the match: this seat places a piece of the terrain, or stops (U199)
}

// A choice only one player can make. While one is pending, nothing else may happen.
// Blood Marker spending uses the same slot.
public sealed record PendingDecision(DecisionKind Kind, Seat Seat);

public enum OutcomeReason
{
    OpponentFled,
    FinalTurnComplete,       // M2 setups without a battlefield: nothing scores, so there is no winner
    AllEnemiesOutOfAction,   // no enemy model is left on the battlefield (Scenario I, p. 153)
    VictoryPoints,           // the last turn ended; a null winner is a draw on equal points (provisional)
}

// Winner is null for a draw, and for FinalTurnComplete where no scoring exists.
public sealed record MatchOutcome(Seat? Winner, OutcomeReason Reason);

// MustFlee: the warband failed its Morale Check while already Shaken, so it flees next (p. 50). The state cannot
// show this otherwise: a warband that chose to become Shaken after failing looks the same once it has chosen.
public sealed record SeatState(
    Seat Seat,
    string? ZoneId = null,
    bool Shaken = false,
    bool Fled = false,
    bool MoraleChecked = false,
    SuccessOutcome? MoraleOutcome = null,
    int VictoryPoints = 0,
    bool MustFlee = false,
    bool PriorityChosen = false,
    string? Priority = null,
    bool HuntPicked = false,
    int MarkCount = 0,
    ImmutableArray<ModelId> Marks = default,
    ModelId? Asset = null)
{
    // Whip of God (U233): +DICE to the next Morale Check.
    public int MoraleDice { get; init; }
}

// The result of a roll-off, kept until the event it decides has used it: the zone choice, the deployment order or
// the Initiative. The winner is worked out from the recorded dice, never taken from the event.
public sealed record RollOffResult(Events.RollOffPurpose Purpose, Seat Winner);

[Flags]
public enum ActionsTaken : long
{
    None = 0,
    Move = 1,
    Dash = 2,
    Shoot = 4,
    Charge = 8,
    Retreat = 16,
    Fight = 32,
    Treat = 64,   // roster stage R5h (U113): a Medi-kit's Treat ACTION
    Grind = 128,  // roster stage R5i (U114): Piston Legs' Grind to Dust ACTION
    Trigger = 256, // roster stage R5j (U115): a Trigger Martyrdom Device ACTION
    Aim = 512,     // roster stage R6b (U118): an Aim ACTION
    Fortify = 1024, // roster stage R6b (U118): a Fortify ACTION
    Trample = 2048, // roster stage R6d (U120): a Trample ACTION
    Orthodoxy = 4096, // roster stage R6e (U121): an Enforced Orthodoxy ACTION
    LayingOnHands = 8192, // roster stage R6e (U121): a Laying on of Hands ACTION
    Hide = 16384, // Hide ACTION (U126)
    Ram = 32768, // rules 1.1 Living Battering Ram ACTION (U139)
    SetMine = 65536, // rules 1.1 Set Mine ACTION (U146)
    Defuse = 131072, // rules 1.1 Defuse Mine (U146), once per activation
    PuppetMaster = 262144, // rules 1.1 Puppet Master ACTION (U147)
    Loudspeakers = 524288, // rules 1.1 Loudspeakers ACTION (U148)
    Split = 1048576, // rules 1.1 Temporal Assassin (U149): it has split through time this activation
    RainingBlood = 2097152, // rules 1.1 Raining Blood, a Cast Spell ACTION (U151)
    Inferno = 4194304, // rules 1.1 Burning Inferno, a Cast Spell ACTION (U151)
    Slavemaster = 8388608, // rules 1.1 Slavemaster, a Cast Spell ACTION (U153)
    ElementalChange = 16777216, // rules 1.1 Elemental Change ACTION (U157)
    Mend = 33554432, // rules 1.1 the Al-inbiq Kit's Mend ACTION (U163)
    WhatIsYours = 67108864, // rules 1.1 What is Yours is Mine, a Cast Spell ACTION (U166)
    ExquisitePain = 134217728, // rules 1.1 Exquisite Pain, a Cast Spell ACTION (U166)
    CovetedPosition = 268435456, // rules 1.1 Coveted Position, a Cast Spell ACTION (U166)
    ClaimRelic = 536870912, // Relic Hunt Claim Reliquary ACTION (U177)
    Demolition = 1073741824, // Don't Breathe Place or Detonate Demo Charge ACTION (U179)
    LightOfSamael = 1L << 31, // rules 1.1 Light of Samael, a Cast Spell ACTION (U182)
    CharmOfAcedia = 1L << 32, // rules 1.1 Charm of Acedia, a Cast Spell ACTION (U184)
    CallOfTheFlesh = 1L << 33, // rules 1.1 Call of the Flesh, a Cast Spell ACTION (U187)
    TakeSample = 1L << 34,   // From Below sample ACTIONS (U192)
    TradeSample = 1L << 35,
    StealSample = 1L << 36,
    SecureSample = 1L << 37,
    UnlockWagon = 1L << 38,  // Armoured Train ACTIONS (U193)
    DrawSupplies = 1L << 39,
    CarryCrate = 1L << 40,
    DropCrate = 1L << 41,
    EscapeCrate = 1L << 42,
    SpeakBlessing = 1L << 43, // rules 1.1 ACTIONs of abilities and battlekit (U204, U205)
    GodIsWithUs = 1L << 44,
    Arise = 1L << 45,
    AwaySerpents = 1L << 46,
    GoeticGaze = 1L << 47,
    BlessedPsalm = 1L << 48,
    BreakVessel = 1L << 49,
    Word = 1L << 50,
    TriggerMine = 1L << 51,  // U211
    SetBarricade = 1L << 52, // U216
    PlaceAltar = 1L << 53,   // U217
    Gluttony = 1L << 55,     // U220
    FoughtFirst = 1L << 56,  // U222: an Annihilator's Fight with its first Melee Weapon, with its second
    FoughtSecond = 1L << 57,
    Sacrament = 1L << 58,    // U223
    Medicine = 1L << 59,     // U224
    VoiceOfGod = 1L << 60,   // U225
    GoeticPortal = 1L << 61, // U226
    SetOff = 1L << 54,       // U218: no ACTION, but something the model has done
}

public enum RollStage
{
    DashRoll,    // the Risky Success Roll of a Dash, then the move itself
    DashMove,    // the roll succeeded; the move follows
    ShotRoll,    // the Success Roll of a Ranged Attack
    InjuryRoll,  // the attack hit; the Injury Roll follows
    ChargeRoll,  // the Charge Bonus D6
    ChargeMove,  // the charge move itself
    TargetRoll,  // the D6 of a Ranged Attack at a target within 1" of a friendly model (p. 42)
    TargetChoice, // that D6 was 1-3: the shooter chooses which friendly model is hit
    FightRoll,   // the Success Roll of a Melee Attack
    ClimbRoll,   // the Risky Success Roll of a climb up or down a tower's side (towers stage T6)
    ClimbMove,   // that roll succeeded: the whole move follows
    ClimbStop,   // it failed: the model moves only to where the climb starts, then its activation ends
    Blast,       // a BLAST attack hit: who the blast hits follows, then an Injury Roll for each (roster stage R4b)
    TreatRoll,   // the Risky Success Roll of a Treat ACTION (roster stage R5h); Target is the model treated
    SelfRoll,    // the Risky Success Roll of an Aim or Fortify ACTION (roster stage R6b); SelfAction says which
    Scatter,     // a SCATTER attack missed: the opponent picks where it lands, or it is a miss after all (roster stage R4c)
    ChargeCarryOn, // the charge stopped in contact and may carry on (p. 37, U124); DashPath holds the legs, its player chooses
    DiveRoll,    // the Risky Success Roll of a Diving Charge (U173); the charge move follows
    GearRoll,    // rules 1.1 (U208): a Success Roll a piece of battlekit asks for (RollInProgress.Gear)
    HatredRoll,  // rules 1.1 Charge of Hatred (U183): the Risky Success Roll before a charge not at the nearest enemy in sight
}

// Roster stage R5h (U113): what a successful Treat ACTION does (p. 84).
public enum TreatChoice
{
    RemoveMarker,
    StandUp,
}

// Roster stage R6b (U118): the ACTIONS a model takes on itself alone with a Risky Success Roll (TakeSelfAction).
// Roster stage R6e (U121): and Enforced Orthodoxy (Risky, every Down friend within 8"), and Laying on of Hands (a Success
// Roll, Risky only for a Shaken warband, on a friend within 6").
public enum SelfActionKind
{
    Aim,
    Fortify,
    EnforcedOrthodoxy, // roster stage R6e (U121)
    LayingOnHands,     // roster stage R6e (U121): with a Target
    Hide,              // U126: against terrain at least 1/2" high
    Ram,               // rules 1.1 (U139): Living Battering Ram, right after a Charge ACTION
    SetMine,           // rules 1.1 (U146): Set Mine ACTION, against a terrain piece up to 8" by 8"
    Defuse,            // rules 1.1 (U146): Defuse Mine, against a MINED piece it touches
    PuppetMaster,      // rules 1.1 (U147): with a Target, another model within 12" in sight
    Loudspeakers,      // rules 1.1 (U148): with Movers, the friends within 8" that answer the call
    ElementFire,       // rules 1.1 (U157): Elemental Change ACTION, to FIRE
    ElementGas,        // rules 1.1 (U157): Elemental Change ACTION, to GAS
    ElementShrapnel,   // rules 1.1 (U157): Elemental Change ACTION, to SHRAPNEL
    Mend,              // rules 1.1 (U163): the Al-inbiq Kit, with a Target: itself or a friendly ARTIFICIAL model within 1"
    ClaimRelic,        // Relic Hunt (U177): Claim Reliquary ACTION, any model within 1" of a Reliquary
    UnlockWagon,       // Armoured Train (U193): any model at a locked wagon's door
    DrawSupplies,      // Armoured Train (U193): any model within 1" of a Supply Crate
    SpeakBlessing,     // rules 1.1 (U204, RiteRules), each with a Target: a Book of Battle Prayers
    GodIsWithUs,
    Arise,
    AwaySerpents,
    GoeticGaze,
    Torture,           // rules 1.1 (U210): instead of a Fight, on a friend within 1"
    TriggerMine,       // rules 1.1 (U211): the Sarcophagus Mine, with no Target
    SetBarricade,      // rules 1.1 (U216): a Combat Deployment, with no Target
    SacramentHit,      // rules 1.1 (U223): Ammunition Sacrament's three gifts to a Target within 1"
    SacramentBurst,
    SacramentWound,
    Medicine,          // rules 1.1 (U224): Medicine's three uses: 2 BLOOD MARKERS off the Target, 1 INFECTION MARKER off it, or it stands up
    Cure,
    Revive,
    VoiceOfGod,        // rules 1.1 (U225): the Target activates next, at once
    GoeticPortal,      // rules 1.1 (U226), with no Target
}

public enum AttackKind
{
    Ranged,
    Melee,
}

// A Dash or Ranged Attack that is part-way through, between the player's command and its last die. It exists
// only while a Blood Marker decision is pending or inside one Decide call; no dice are rolled early.
// BonusDice and PenaltyDice are the dice for the next roll (Success or Injury), including spent markers.
// A climb up a tower's side (Climb* stages) keeps its whole path in DashPath and its action (Move or Dash) in ClimbAction.
// InjuryDiceLater: injury dice decided when the attack was declared, added at the Injury Roll (SHOTGUN at Long Range, R2).
// Roster stage R4b (U102): a BLAST attack that hit keeps the model it was aimed at in Aimed (only its Injury Roll gets a
// Critical Success's extra dice) and the models still to roll for in BlastQueue, in order; Target is the one now.
// Roster stage R4c (U103): a SCATTER attack that missed keeps how far it scatters (ScatterInches, 7 - the roll), where it
// landed once chosen (BlastAt), and whether its roll was a failed Risky one, so the activation ends once it is over
// (RiskyEnds).
// Roster stage R5j (U115): a Martyrdom Device's detonation (Martyrdom) rolls for the models in BlastQueue, its bearer last;
// MartyrClose are the other models within 1" of it (+1 INJURY DICE each).
// Roster stage R6b (U118): SelfAction, which ACTION a SelfRoll is for.
// U123: Bloodbath, the Injury Roll to come is a Bloodbath Roll (p. 47).
public sealed record RollInProgress(
    RollStage Stage,
    ModelId Actor,
    ModelId? Target = null,
    int BonusDice = 0,
    int PenaltyDice = 0,
    bool Critical = false,
    ImmutableArray<Point2> DashPath = default,
    bool MarkersAsked = false,
    AttackKind Kind = AttackKind.Ranged,
    bool FreeFight = false,
    bool FriendlyFire = false,
    int ChargeDie = 0,
    ActionsTaken ClimbAction = ActionsTaken.None,
    int InjuryDiceLater = 0,
    int Weapon = 0,
    bool OffHand = false,
    ModelId? Aimed = null,
    ImmutableArray<ModelId> BlastQueue = default,
    int ScatterInches = 0,
    Point2? BlastAt = null,
    bool RiskyEnds = false,
    bool TreatStandUp = false,
    bool Martyrdom = false,
    ImmutableArray<ModelId> MartyrClose = default,
    bool Gut = false, // rules 1.1 (U156): the detonation is a Bursting Gut
    SelfActionKind SelfAction = SelfActionKind.Aim,
    bool Bloodbath = false,
    bool GuardAsked = false,
    bool BlessingsAsked = false,
    bool SpellAsked = false,
    bool BloodMagic = false,
    bool MoonAsked = false,
    int Moon = 0,
    bool DiveAsked = false, // U173: the charge's player was asked whether it is a Diving Charge
    bool Diving = false,    // U173: it is one
    bool DiveFailed = false, // U173: its Risky Success Roll failed
    bool DiveAttack = false, // U173: a Melee Attack with the Diving Charge modifier (its +1 DICE)
    bool SplitAsked = false, // U149: the Temporal Assassin's player was asked whether it splits through time
    Gear Gear = Gear.None)  // U208: what a GearRoll is for; U218: what a Martyrdom roll of battlekit is about
{
    // The bearer of a device that goes off, whose own roll is 4D6 added together.
    public bool Wears(ModelId model) => Martyrdom && Gear == Gear.None && model == Actor;
}

// A Retreat that is part-way through: the opponent's free attacks come before the move (p. 37). Fought lists the
// models that have attacked; Closed means the opponent declined the rest.
// Roster stage R3 (U100): the Melee Attacks still to come of one Fight ACTION (Free false: the active model's) or one
// free attack (Free true), in order: each with its weapon (0, or 1 for the second Melee Weapon) and whether it is the
// Off-Hand weapon (-1 DICE, p. 45). The active model's are optional: anything else it does ends them. A free attack's
// CLEAVE attacks follow one after another against the retreating model.
// Rules 1.1 (U203): Left more Ranged Attacks with that weapon, after ones at Targets; Reload: the weapon has RELOAD, so nothing
// else may be done but shoot on or end the activation.
public sealed record ShotsLeft(int Weapon, int Left, ImmutableArray<ModelId> Targets, bool Reload);

public sealed record MeleeAttacksLeft(ModelId Attacker, bool Free, ImmutableArray<MeleeAttackSlot> Next)
{
    // Tenderiser Maul (U207): the models its Fight has attacked, each only once; empty for other weapons.
    public ImmutableArray<ModelId> Swung { get; init; } = [];
}

public sealed record MeleeAttackSlot(int Weapon, bool OffHand);

// Roster stage R5g (U112): 1 BLOOD MARKER owed to each of Targets (enemy models within 1" of Source, in the setup's order).
public sealed record OwedMarkers(ModelId Source, ImmutableArray<ModelId> Targets);

// Rules 1.1 (U150): the model whose SIN MARKERS may replace BLOOD MARKERS just placed by it, and at most how many.
public sealed record SinOffer(ModelId Model, int Most);

// Rules 1.1 (U151): the Goetic spells the engine plays. Black Heart (+1 DICE on the caster's Success Roll) and Blood Magic
// (+1 INJURY DICE on its attack's Injury Rolls) are cast before a roll; Raining Blood and Burning Inferno are Cast Spell
// ACTIONS.
public enum SpellKind
{
    BlackHeart,
    BloodMagic,
    RainingBlood,
    BurningInferno,
    SerpentMoon, // rules 1.1 (U152)
    Slavemaster, // rules 1.1 (U153)
    ShadowWalker, // rules 1.1 (U155)
    OracleCloak, // rules 1.1 (U159)
    LeftHandPath, // rules 1.1 (U161)
    WhatIsYours, // rules 1.1 Envy (U166)
    ExquisitePain, // rules 1.1 Lust (U166)
    CovetedPosition, // rules 1.1 Envy (U166)
    TooProud, // rules 1.1 Pride, Too Proud to Fall (U181)
    LightOfSamael, // rules 1.1 Pride (U182)
    CharmOfAcedia, // rules 1.1 Sloth (U184)
    CallOfTheFlesh, // rules 1.1 Lust (U187)
    UncaringGluttony, // rules 1.1 Gluttony (U220)
}

// Rules 1.1 (U153): the Slavemaster's commands to a Chain Fiend.
public enum FiendOrder
{
    Fight,
    Move,
    Shoot,
    Sacrifice,
}

// Rules 1.1 (U153): a Slavemaster spell under way. Order is null until its player chooses; then (not Sacrifice) the Fiend
// is the active model for that one ACTION and the caster's activation state waits here to be given back.
public sealed record FiendCommand(ModelId Caster, ModelId Fiend, FiendOrder? Order = null)
{
    public ActionsTaken Actions { get; init; }
    public bool Aiming { get; init; }
    public bool CounterCharging { get; init; }
    public bool MovementHalved { get; init; }
    public ActionsTaken ActionsAtCharge { get; init; }
    public TimeSplitState? Split { get; init; }
    public ModelId? MustCharge { get; init; }
    public int ShotWeapon { get; init; }

    // Abyssal Claws after a free strike (U246) lend the activation the same way: Fiend is the model with the claws, for one
    // Fight with them, and Caster the model whose Retreat was struck. Hashed when set.
    public bool Claws { get; init; }
}

// Rules 1.1 (U151): a spell paid for, whose effect is the next event.
public sealed record SpellUnderway(SpellKind Spell, ModelId Caster, int Cost);

// Rules 1.1 (U151): SIN MARKERS removed from one friendly DEMONIC model to pay for a spell.
public sealed record SinPayment(ModelId Model, int Count);

// Rules 1.1 (U155): SpellAsked, its player was offered Shadow-walker; Unseen, it was cast: no free strikes.
public sealed record RetreatInProgress(ModelId Model, ImmutableArray<Point2> Path, ImmutableArray<ModelId> Fought, bool Closed = false, bool SpellAsked = false, bool Unseen = false);

// A move halted by a Mine Marker (Trench Warfare, p. 162; U93), between the move event and the rest of the move. Path is
// the move's whole path, Stops every halt on it in order, Index the halt the model is at. Revealed: the marker there has
// been revealed; Live: it was live and its Injury Roll is still to come. EndsActivation: the move ends the activation
// once it is finished (a failed side climb, U75).
// Rules 1.1 (U147): the model a Puppet Master ACTION moves, by the Priest, and the D6 rolled (0 before it is rolled).
public sealed record PuppetPull(ModelId Priest, ModelId Model, int Die = 0);

// Rules 1.1 (U158): Abyssal Claws' Model took Target Down or Out of Action; its player is asked whether it moves.
public sealed record ClawsDue(ModelId Model, ModelId Target);

// Rules 1.1 (U149): see MatchState.Split. Named with the charge (First its target, Second the other one picked); Fought
// once the first Fight's last attack is declared, with that Fight's Weapon (-1 before).
public sealed record TimeSplitState(ModelId Model, ModelId First, ModelId Second, int Weapon = -1, bool Fought = false);

public sealed record MineStop(
    ModelId Model,
    ImmutableArray<Point2> Path,
    ImmutableArray<MineStopPoint> Stops,
    int Index = 0,
    bool Revealed = false,
    bool Live = false,
    bool EndsActivation = false)
{
    public MineStopPoint Current => Stops[Index];
}

// The whole match at one moment. Immutable: only Reducer.Apply produces a new one, one event at a time.
// ImmutableArray fields compare by reference, so compare states by StateHash, not by ==.
public sealed partial record MatchState
{
    public static MatchState None { get; } = new();

    public MatchSetup? Setup { get; init; }
    public Phase Phase { get; init; } = Phase.None;
    public int Turn { get; init; }
    public bool TurnEnded { get; init; }
    public ImmutableArray<ModelState> Models { get; init; } = [];
    public SeatState One { get; init; } = new(Seat.One);
    public SeatState Two { get; init; } = new(Seat.Two);
    public Seat? DeploymentFirst { get; init; }
    public Seat? LastDeployer { get; init; }
    public Seat? InitiativeHolder { get; init; }
    public Seat? FirstActivator { get; init; }
    public Seat? LastActivator { get; init; }
    public ModelId? ActiveModel { get; init; }
    public Seat? MoraleFirst { get; init; }
    public PendingDecision? Pending { get; init; }
    public ActionsTaken Actions { get; init; } = ActionsTaken.None;
    public bool MovementHalved { get; init; }
    public RollInProgress? InProgress { get; init; }
    public RetreatInProgress? Retreat { get; init; }
    public int ScoredTurn { get; init; }
    public MatchOutcome? Outcome { get; init; }

    // Trench Warfare (trench-maps stage S6): the attacking seat once chosen, and the last Turn once the game-length
    // roll has decided it. Null in every other scenario.
    public Seat? Attacker { get; init; }
    public int? LastTurn { get; init; }

    // Trench Warfare's Mine Markers (p. 162): those still on the table, whether they have been set up, and the duds. The
    // duds are secret: a view that does not know them (the attacker's) has DudsKnown false and Duds empty, and the state
    // hash leaves both out, so every view hashes the same.
    public ImmutableArray<MineMarker> Mines { get; init; } = [];

    // Rules 1.1 (U146): the terrain pieces (by id) that have the MINED keyword from a Set Mine ACTION, in the order they got it.
    public ImmutableArray<string> Mined { get; init; } = [];
    public bool MinesLaid { get; init; }

    // Supply Raid (U176): the roles, the caches, the attacker's deployment D3 and this Turn's reinforcements. Null in
    // every other scenario, and before the roles are known.
    public RaidState? Raid { get; init; }

    // Reinforcements (U176, U177): whose Turn's reinforcements are over, and this Turn's wave.
    public ReinforcementState Reinforcing { get; init; } = new();

    // Relic Hunt (U177): the Reliquaries claimed this Turn (cleared when a Turn starts); RelicsScoredTurn the last Turn
    // whose claims have scored.
    public ImmutableArray<RelicClaim> RelicClaims { get; init; } = [];

    // From Below (U192): the samples; null until something happens to them.
    public BelowState? Below { get; init; }

    // Armoured Train (U193): doors and crates; null until something happens to them.
    public TrainState? Train { get; init; }

    // Dragon Hunt (U194): the Dragon, once it has arrived.
    public DragonState? Dragon { get; init; }
    public int RelicsScoredTurn { get; init; }

    // Hunt for Heroes (U178): the last Turn whose Unforeseen Event roll was made; the last Turn Rising Fog and Rain, Mud
    // and Guts last; whether the Marks and Assets have been revealed and scored.
    public int UnforeseenTurn { get; init; }
    public int FogUntil { get; init; }
    public int MudUntil { get; init; }
    public bool MarksRevealed { get; init; }

    // Don't Breathe (U179): the Gas Cloud Markers on the table; the attacker's D3 for its deployment cap (0 = not yet
    // rolled); the Bunkers destroyed by Demo Charges; whether the Bunkers have been scored at the end of the game.
    public ImmutableArray<Scenarios.GasCloud> GasClouds { get; init; } = [];
    public int GasExtra { get; init; }
    public ImmutableArray<string> BunkersDown { get; init; } = [];
    public bool BunkersScored { get; init; }

    // Don't Breathe (U179): the live Gas Mine that just went off, owed its Gas Cloud Marker (GasCloudRose).
    public MineMarker? GasOwed { get; init; }

    // Don't Breathe stage B (U179): explosions waiting to be resolved, first first; the Demo Charges placed and not yet
    // detonated; the models that have placed theirs; the Bunkers destroyed this Turn (2 VP each to the attacker at its
    // end) and the last Turn whose demolitions were scored.
    public ImmutableArray<Scenarios.Explosion> Explosions { get; init; } = [];
    public ImmutableArray<Scenarios.DemoCharge> Demos { get; init; } = [];
    public ImmutableArray<ModelId> DemosUsed { get; init; } = [];
    public ImmutableArray<string> BlownThisTurn { get; init; } = [];
    public int DemolitionsScoredTurn { get; init; }

    // The High Ground (U174): both Top Priority picks have been revealed and scored, at the end of the game.
    public bool PrioritiesRevealed { get; init; }
    public ImmutableArray<string> Duds { get; init; } = [];
    public bool DudsKnown { get; init; }
    public MineStop? MineStop { get; init; }

    // Glorious Deeds (U96): those completed, those just completed and still to be announced, and what they need to know.
    public DeedState Deeds { get; init; } = new();

    // The Turn after which the game ends: the game-length roll's answer, else the setup's turn limit.
    public int FinalTurn => LastTurn ?? Setup?.TurnLimit ?? 0;

    // A roll-off that has been rolled but not yet used (see RollOffResult).
    public RollOffResult? RollOff { get; init; }

    // A Risky roll of the active model failed (a Dash, or a Shaken warband's attack): its activation ends next.
    public bool MustEndActivation { get; init; }

    // Roster stage R2b: the active model attacked with a RELOAD weapon and that ACTION is done, so its activation ends
    // next (p. 56). Hashed only when set.
    public bool ReloadEnds { get; init; }

    // Roster stage R3 (U100), each hashed only when set: the weapon the active model's Shoot ACTION used (ASSAULT and
    // HEAVY are the shooting weapon's, pp. 52, 55); the Melee Attacks still to come of a Fight (a second weapon, CLEAVE)
    // or of a free attack (CLEAVE); and, only in matches with a BLOCK model, the models that made a Charge ACTION this
    // turn (p. 53).
    public int ShotWeapon { get; init; }

    public MeleeAttacksLeft? AttacksLeft { get; init; }

    // Rules 1.1 (U203): the Ranged Attacks an AUTOMATIC weapon (or a Submachine Gun) may still make this activation; null
    // when there are none.
    public ShotsLeft? Volley { get; init; }

    // Rules 1.1 (U204): what changes the active model's Movement or next Dash in this activation; null for nothing.
    public Boost? Boost { get; init; }
    public Struck? Struck { get; init; }

    // Hold Your Fire! (U207): the model its player must activate next, while it can be activated.
    public ModelId? Called { get; init; }

    // Voice of God (U225), Faithful Followers (U227): Called activates at once, whoever's turn it would be.
    public bool CalledNow { get; init; }

    // Broken on the Wheel (U231): the walkers changed by it, as they were.
    public ImmutableArray<SetupModel> Wheeled { get; init; } = [];

    // Mercy Dog (U234): the Down friend the active model drags.
    public ModelId? Dragging { get; init; }

    // Eye of God (U228): the failed roll being asked about, or already kept or to be made again.
    public EyeRoll? EyeRoll { get; init; }

    // Faithful Followers (U227): the friend that activates as soon as the active model's activation ends.
    public ModelId? Together { get; init; }

    // Rules 1.1 (U204): the quarters of the battlefield swathed in smoke, bits 1 to 8 (west or east, south or north).
    public int SmokeQuarters { get; init; }

    public ImmutableArray<ModelId> ChargedThisTurn { get; init; } = [];

    // Roster stage R5g (U112): BLOOD MARKERS the last event owes nearby enemies (a Crown of Hellfire's bearer ended its
    // activation, a Damned Pact's bearer was taken Out of Action), each placed by the next event (BloodMarkersPlaced),
    // in order. Hashed only when set.
    public ImmutableArray<OwedMarkers> MarkersOwed { get; init; } = [];

    // Roster stage R6b (U118): the active model's Aim ACTION succeeded: its Ranged Attacks get +2 DICE for the rest of the
    // activation. Hashed only when set.
    public bool Aiming { get; init; }

    // Roster stage R6c (U119): the active model's first ACTION was a Charge and it has Counter-Charge: +1 DICE to its Melee
    // Attacks for the rest of the activation. Hashed only when set.
    public bool CounterCharging { get; init; }

    // Hateful (U125): the enemy the active model must take a Charge ACTION at before anything else this activation; null
    // when it need not.
    public ModelId? MustCharge { get; init; }

    // Rules 1.1 (U139): the ACTIONS taken when this activation's Charge ACTION was declared, Charge included; a Living
    // Battering Ram ACTION may follow only while no other ACTION has been taken since. None otherwise; hashed when set.
    public ActionsTaken ActionsAtCharge { get; init; }

    // Rules 1.1 (U143): an attack at this model with Time Slip just failed its Success Roll: its player is asked next
    // whether it slips away. Null otherwise; hashed when set.
    public ModelId? SlipOwed { get; init; }

    // Rules 1.1 (U158): Abyssal Claws just took a target Down or Out of Action: its player is asked next whether the model
    // moves up to 3". ClawsUsed: the models that have made that move this Turn (once per Turn). Hashed when set.
    public ClawsDue? ClawsOwed { get; init; }

    public ImmutableArray<ModelId> ClawsUsed { get; init; } = [];

    // Rules 1.1 (U164): an enemy just ended a move within 3" of these Thralls with an unspent Bursting Gut: each one's
    // player is asked, in order, whether it bursts. Hashed when set.
    public ImmutableArray<ModelId> GutsOwed { get; init; } = [];

    // U175: models just taken Down by a ledge, in order, each with the enemy model that took it Down (if one did); each
    // makes its ledge Success Roll next. LedgeFall: a model that failed it and dropped 3" or more, whose Fall's Injury
    // Roll comes next.
    public ImmutableArray<LedgeOwed> LedgesOwed { get; init; } = [];

    // Rules 1.1 (U208): the rolls battlekit still asks for, in order.
    public ImmutableArray<GearCheck> GearChecks { get; init; } = [];

    // Rules 1.1 (U215): the shot that waits for its target's Plague Shield roll. Hashed when set.
    public RollInProgress? HeldShot { get; init; }

    // Rules 1.1 (U209): the questions it still asks, in order; and the ones asked once a match that have been.
    public ImmutableArray<GearChoice> GearChoices { get; init; } = [];
    public ImmutableArray<GearCheck> GearAsked { get; init; } = [];

    public LedgeFall? LedgeFall { get; init; }

    // U173: models whose Diving Charge succeeded: +1 DICE to the Success Roll of their next Melee Attack. Hashed when set.
    public ImmutableArray<ModelId> DiveBonus { get; init; } = [];

    // Rules 1.1 (U159): an Injury Roll already rolled for a model with Oracle Beast Cloak, waiting for its player to cast
    // the spell or not (InjuryForeseen); the InjuryRolled that follows keeps these dice. CloaksUsed: the models that cast
    // it this Turn (once per Turn). Hashed when set.
    public Foresight? Foreseen { get; init; }

    // Rules 1.1 Charm of Acedia (U184): the caster whose next ACTION's first Success Roll is an automatic Success, and the
    // ACTIONs it had taken when it cast it (any later ACTION finished without such a roll uses the charm up). CharmUsed:
    // the charm has just been used; the next event is the automatic roll.
    public CharmState? Charm { get; init; }

    // Rules 1.1 Forbidden Pleasures (U185): the models whose pick has been made, before deployment.
    public ImmutableArray<ModelId> PleasuresGiven { get; init; } = [];

    // Rules 1.1 Field Shrine (U189): the shrines on the battlefield (Impassable terrain on a 40 mm base, Board.ScenarioOf),
    // the models whose player has been asked where theirs goes, and the shrines a BLAST caught, to be removed next.
    public ImmutableArray<FieldShrine> Shrines { get; init; } = [];

    // Hunt for Heroes (U190): the defence works used this Turn (each once per Turn).
    public ImmutableArray<string> WorksUsed { get; init; } = [];

    // The players place the terrain (U199): whose turn it is, and whether the other player has stopped.
    public (Seat Next, bool Stopped)? TerrainRound { get; init; }

    // Hunt for Heroes Deep Craters (U191): the pits on the battlefield; CratersOwed, the event was rolled and the
    // roll-off for who places first is next; CraterRound, the Markers still to place and whose turn it is; PitFall, a
    // model pushed into a pit (Cause: the enemy model whose rule pushed it, for Dangerous Fall), whose Fall comes next.
    public ImmutableArray<Pit> Craters { get; init; } = [];

    public bool CratersOwed { get; init; }

    public (int Left, Seat Next)? CraterRound { get; init; }

    public PitFall? PitFall { get; init; }

    // U198: a jump that failed, before the model falls.
    public (ModelId Model, Geometry.JumpFall Fall)? JumpFall { get; init; }

    // Hunt for Heroes (U190): Unstoppable Object: a model a Gun Battery hit and did not take Out of Action, pushed next
    // (From: where the attacking model stands).
    public (ModelId Model, Point2 From, bool Far)? PushOwed { get; init; }

    public ImmutableArray<ModelId> ShrinesAsked { get; init; } = [];

    public ImmutableArray<string> ShrinesCaught { get; init; } = [];

    // Rules 1.1 Call of the Flesh (U187): Lure, the caster whose spell waits for the next enemy model to activate;
    // Lured, that model, while its first ACTION is still to come; Spurned, the models that cannot target their caster with
    // a Ranged or Melee Attack for the rest of the Turn (model, caster).
    public ModelId? Lure { get; init; }

    public ModelId? Lured { get; init; }

    public ImmutableArray<(ModelId Model, ModelId Caster)> Spurned { get; init; } = [];

    public bool CharmUsed { get; init; }

    public ImmutableArray<ModelId> CloaksUsed { get; init; } = [];

    // Rules 1.1 (U161): the model that cast Left-Hand Path for its Move or Dash, until its player says where it reappears.
    // Hashed when set.
    public ModelId? Vanishing { get; init; }

    // Rules 1.1 (U147): a successful Puppet Master ACTION: its model is moved Die" (0 until the D6 is rolled), then its
    // player chooses where, in a straight line.
    public PuppetPull? Puppet { get; init; }

    // Rules 1.1 (U148): a successful Loudspeakers ACTION: the friends still to move up to 3" towards the nearest enemy
    // each can see, in this order.
    public ImmutableArray<ModelId> Rallying { get; init; } = [];

    // Rules 1.1 (U149): a Temporal Assassin's split through time this activation, named with its charge: the charge's
    // target and the second one, then the first Fight's weapon once made; ActionsTaken.Split once it is redeployed.
    public TimeSplitState? Split { get; init; }

    // Rules 1.1 (U150): an Injury Roll just placed BLOOD MARKERS by a Court DEMONIC model that has SIN MARKERS: the
    // attacker's player is asked next how many of them (at most Most) take a SIN MARKER off it instead (Perversion of
    // God's Law). Null otherwise; hashed when set.
    public SinOffer? PervertOwed { get; init; }

    // Rules 1.1 (U151): the Goetic spells cast this activation (each at most once), and a spell paid for whose effect
    // comes next. Hashed when set.
    public ImmutableArray<SpellKind> SpellsCast { get; init; } = [];

    public SpellUnderway? Casting { get; init; }

    // Rules 1.1 (U153): a Slavemaster spell under way; hashed when set.
    public FiendCommand? Commanded { get; init; }

    public SeatState SeatFor(Seat seat) => seat == Seat.One ? One : Two;

    public ModelState? FindModel(ModelId id)
    {
        foreach (var model in Models)
        {
            if (model.Id == id)
            {
                return model;
            }
        }
        return null;
    }

    // Success Rolls for a Shaken warband are Risky (p. 50); M4 reads this when it rolls for a model.
    public bool IsShaken(Seat seat) => SeatFor(seat).Shaken;
}

// Rules 1.1 (U159): the Injury Roll rolled for Target before its player answers the Oracle Beast Cloak question; Asked
// once answered, Cloaked when the spell was cast (the result becomes No Effect).
// Rules 1.1 (U181): ProudAsked, Too Proud to Fall has been asked about this roll; Proud, it was cast (the Down result is
// ignored, its markers stay).
public sealed record CharmState(ModelId Model, ActionsTaken At);

public sealed record FieldShrine(string Id, Seat Seat, ModelId Owner, Point2 At);

public sealed record PitFall(ModelId Model, string Pit, Length Drop, ModelId? Cause);

public sealed record Foresight(ModelId Target, InjuryRollResult Injury, bool Asked = false, bool Cloaked = false, bool ProudAsked = false, bool Proud = false);

// U175: a model taken Down within 1" of a ledge, owed its ledge Success Roll; Cause is the enemy model that took it Down.
public sealed record LedgeOwed(ModelId Model, ModelId? Cause)
{
    // U196: the Dragon it stands on has moved: it rolls standing.
    public bool Thrown { get; init; }
}

// U175: a ledge Fall of 3" or more, owed its Injury Roll. OnObjective: the tower it fell from is an Objective (Back to the
// Mud).
public sealed record LedgeFall(ModelId Model, string Tower, Length Drop, ModelId? Cause, bool OnObjective);

// Supply Raid (U176). AttackerExtra is the attacker's D3 of extra models at deployment (0 until rolled).
public sealed record RaidState(Seat Attacker)
{
    public Seat Defender => Attacker.Opponent();
    public ImmutableArray<SupplyCache> Caches { get; init; } = [];
    public int AttackerExtra { get; init; }
    public bool Scored { get; init; }
}

// Reinforcements (Supply Raid U176, Relic Hunt U177): ReinforcedTurn the last Turn whose reinforcements are over; Wave
// this Turn's reinforcements while they are set up.
public sealed record ReinforcementState(int ReinforcedTurn = 0, ReinforcementWave? Wave = null);

// Relic Hunt (U177): a Reliquary claimed this Turn, by which seat and model.
public sealed record RelicClaim(string Relic, Seat Seat, ModelId Model);

public sealed record SupplyCache(string Id, Point2 At, bool Destroyed = false);

// Each player may set up Limit reinforcements this Turn, alternately, First first; Last set up the latest one.
public sealed record ReinforcementWave(int Limit, Seat First, int One = 0, int Two = 0, Seat? Last = null)
{
    public int Placed(Seat seat) => seat == Seat.One ? One : Two;
}
