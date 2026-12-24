using Rules.Core.State;

namespace Rules.Core;

// Roster stage R2b (U99): which ACTIONs exclude each other in one activation, with the ranged weapon's ASSAULT and
// HEAVY. One place for the rules, Decide's checks, the reducer and the client's previews.
// - pp. 34, 52: a Shoot ACTION and a Charge or Fight ACTION exclude each other, unless the weapon has ASSAULT.
// - p. 55: a HEAVY ranged weapon cannot make a Ranged Attack in an activation with a Move, Charge, Retreat or Dash.
public static class ActionLimits
{
    public const string ShootAndMeleeText = "A model cannot take a Shoot ACTION and a Charge or Fight ACTION in the same activation, unless its weapon has ASSAULT.";
    public const string HeavyText = "A HEAVY ranged weapon cannot shoot in an activation with a Move, Charge, Retreat or Dash ACTION.";
    public const string Ref = "1.0.2 pp. 34, 42, 52, 55";

    public const ActionsTaken HeavyMoves = ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat | ActionsTaken.Dash;

    private static bool Assault(ModelProfile? p) => p is not null && p.RangedWeaponKeywords.HasFlag(WeaponKeywords.Assault);

    // Roster stage R5b: NEGATE HEAVY (STRONG) lifts HEAVY's limits (pp. 56, 57).
    private static bool HeavyGun(ModelProfile? p) => p is not null && p.RangedWeaponKeywords.HasFlag(WeaponKeywords.Heavy) && !p.Traits.HasFlag(ModelTraits.NegateHeavy);

    // Roster stage R3: the ranged weapon a Shoot ACTION would use, or used this activation (state.ShotWeapon). ASSAULT
    // and HEAVY are that weapon's (pp. 52, 55).
    // A weapon the model does not have reads as its first one; the attack's own checks refuse it.
    public static ModelProfile? Gun(MatchState state, ModelId id, int? weapon = null) =>
        state.Setup?.ProfileOf(id) is { } p && (weapon ?? state.ShotWeapon) is var w && w > 0 && p.Has(AttackKind.Ranged, w) ? p.Using(AttackKind.Ranged, w) : state.Setup?.ProfileOf(id);

    // Why a Shoot ACTION with that weapon is excluded by what the model has done, or null.
    public static string? ShootExcluded(MatchState state, ModelId id, int weapon = 0) =>
        (((state.FindModel(id)?.WeaponsSpent ?? 0) >> weapon) & 1) != 0 ? SpentText
        : ShootExcluded(state.Actions, Gun(state, id, weapon));

    // Whether the model's one Shoot ACTION of the activation is taken, for a shot with that weapon (U203: an AUTOMATIC weapon
    // shoots on with its own attacks that are left).
    public static bool ShootTaken(MatchState state, int weapon) => state.Actions.HasFlag(ActionsTaken.Shoot) && !(state.Volley is { Left: > 0 } volley && volley.Weapon == weapon);

    public const string VolleyTargetText = "The targets of an AUTOMATIC weapon must all be within 6\" of each other.";
    public const string SameTargetText = "This weapon's attacks must all be at the same model.";
    public const string VolleyReloadText = "The weapon has RELOAD: the model may only go on shooting with it, or end its activation.";

    public const string SpentText = "That weapon is used once per game, and it has been used.";

    public static string? ShootExcluded(ActionsTaken done, ModelProfile? gun) =>
        !Assault(gun) && (done & (ActionsTaken.Charge | ActionsTaken.Fight)) != 0 ? ShootAndMeleeText
        : HeavyGun(gun) && (done & HeavyMoves) != 0 ? HeavyText
        : null;

    // Whether the model's Fight ACTION with that Melee Weapon is taken: one Fight in an activation, one with each weapon for an
    // Annihilator (U222).
    public static bool FightTaken(MatchState state, ModelId id, int weapon) =>
        state.Actions.HasFlag(PerkRules.Has(state, id, Perks.Annihilates) ? FightWith(weapon) : ActionsTaken.Fight);

    internal static ActionsTaken FightWith(int weapon) => weapon == 0 ? ActionsTaken.FoughtFirst : ActionsTaken.FoughtSecond;

    // Why a Charge or Fight ACTION is excluded by a Shoot ACTION already taken, or null.
    public static string? MeleeExcluded(MatchState state, ModelId id, ActionsTaken action) => MeleeExcluded(state.Actions, Gun(state, id), action);

    public static string? MeleeExcluded(ActionsTaken done, ModelProfile? gun, ActionsTaken action) =>
        !done.HasFlag(ActionsTaken.Shoot) ? null
        : !Assault(gun) ? ShootAndMeleeText
        : action == ActionsTaken.Charge && HeavyGun(gun) ? HeavyText
        : null;

    // Why a Move, Dash or Retreat is excluded by a Shoot ACTION with a HEAVY ranged weapon, or null.
    public static string? MoveExcluded(MatchState state, ModelId id) => MoveExcluded(state.Actions, Gun(state, id));

    public static string? MoveExcluded(ActionsTaken done, ModelProfile? gun) =>
        done.HasFlag(ActionsTaken.Shoot) && HeavyGun(gun) ? HeavyText : null;

    // RELOAD on the weapon of an attack the active model makes in its own activation (p. 56).
    public static bool Reloads(ModelProfile p, AttackKind kind) => p.AttackKeywords(kind).HasFlag(WeaponKeywords.Reload);
}
