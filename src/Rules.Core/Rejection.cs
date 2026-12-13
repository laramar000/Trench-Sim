namespace Rules.Core;

public enum ReasonCode
{
    MatchNotCreated,
    MatchNotStarted,
    MatchEnded,
    WrongPhase,
    NotYourTurn,
    DecisionPending,
    NoDecisionPending,
    WrongDecision,
    UnknownModel,
    NotYourModel,
    ModelOutOfAction,
    ModelAlreadyActivated,
    ModelAlreadyDeployed,
    ActivationInProgress,
    NoActivationInProgress,
    UnknownZone,
    InvalidChoice,
    // M4
    PositionRequired,
    NoBattlefield,
    PlacementIllegal,
    TooManyWaypoints,
    MoveIllegal,
    ActionAlreadyTaken,
    ModelNotStanding,
    ModelNotOnTable,
    NoRangedWeapon,
    TargetNotEnemy,
    TargetNotOnTable,
    AttackerEngaged,
    TargetOutOfRange,
    NoLineOfSight,
    InvalidMarkerCount,
    // M4 Slice B
    AlreadyEngaged,
    NotEngaged,
    NoMeleeWeapon,
    TargetNotInMelee,
    ChargeRouteBlocked,
    RetreatEndsEngaged,
    ActionExcluded,
    NotAFreeFighter,
    NotACandidate,
    // M4 reducer hardening
    UnknownCommand,
    // Trench Warfare's Mine Markers (p. 162)
    MinesIllegal,
    // Roster stage R3: a Fight's next attack is with another weapon
    WrongWeapon,
    // Roster stage R5h: an ACTION the model's kit does not give it, and a Treat with nothing to treat
    NoSuchAction,
    NothingToTreat,
    // Roster stage R5i: a Grind to Dust target that is not Down, or on a base larger than 32 mm
    TargetNotDown,
    TargetTooLarge,
    MustCharge, // Hateful (U125): the activation must begin with its Charge ACTION
    TargetHidden, // Hide ACTION (U126): the target is hidden
    NotAgainstTerrain, // Hide ACTION (U126): not in contact with terrain at least 1/2" high
    SpellNotReady,
    TargetSpurned, // rules 1.1 Call of the Flesh (U187): a lured model cannot attack the caster this Turn
    NotCommanded, // rules 1.1 (U153): a commanded Chain Fiend takes only the ACTION it was given // rules 1.1 (U151): a spell already cast this activation, or too few SIN MARKERS to pay for it
}

// Why a command was refused, in a form a player can read, with the rulebook reference behind it.
public sealed record Rejection(ReasonCode Code, string Text, string RuleRef);
