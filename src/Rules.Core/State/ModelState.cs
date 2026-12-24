using Rules.Core.Geometry;

namespace Rules.Core.State;

public enum ModelStatus
{
    Standing,
    Down,
    OutOfAction,
}

// One model. Position is null before deployment, in M2 setups (no battlefield) and once Out of Action (taken off
// the table). Out-of-Action models stay in the list: the Morale Phase counts them (p. 50).
public sealed record ModelState(
    ModelId Id,
    Seat Seat,
    ModelStatus Status = ModelStatus.Standing,
    bool Deployed = false,
    bool ActivatedThisTurn = false,
    Point2? Position = null,
    int BloodMarkers = 0,
    bool ToughSpent = false,
    bool WardSpent = false,
    Point2? DugInAt = null,
    bool MartyrdomSpent = false,
    int TalismansUsed = 0,
    bool Hidden = false,
    int InfectionMarkers = 0,
    int BlessingMarkers = 0,
    int SinMarkers = 0,
    WeaponKeywords Element = WeaponKeywords.None)
{
    // Rules 1.1 (U144): INFECTION MARKERS are spent as BLOOD MARKERS are (Blood Markers first, then Infection); these are
    // all the markers that can be spent on its rolls.
    public int Markers => BloodMarkers + InfectionMarkers;

    // Rules 1.1 (U203): the ranged weapons used once per game that it has used, one bit for each weapon number.
    public int WeaponsSpent { get; init; }

    // Rules 1.1 (U204): battlekit it has used once per game or per Turn, and how many of its Piece of Silver's three 6s.
    public KitUses KitSpent { get; init; }
    public int LuckSpent { get; init; }

    // The way an oval base points (U235): from its centre to the front end of its spine. Null for a round base.
    public Point2? Facing { get; init; }

    // Rules 1.1 (U209): its Gear that is under way or spent in this match.
    public Gear GearOn { get; init; }

    // Under a bridge, not on its deck (U197); false anywhere else.
    public bool Under { get; init; }
}

// Rules 1.1 Elemental Change (U157): Element, the element a successful Elemental Change switched its weapons to (none:
// still the one chosen in the roster, ModelProfile.Element).

// Rules 1.1 (U150): SinMarkers, the Court's SIN MARKERS on the model (0-6), removed to pay for Goetic spells.

// Hide ACTION (U126): Hidden, the model hid with a successful Hide ACTION: enemies cannot choose it as the target of a Ranged
// Attack or a Charge until it moves, charges, retreats or makes a Ranged Attack, or an enemy model moves within 1.5" of it.

// Roster stage R5b (U106): ToughSpent, the model's TOUGH has already turned an Out of Action result into Down (p. 57).
// Roster stage R5e (U109): WardSpent, its Sacrificial Lamb's blood has already kept off the first BLOOD MARKER.
// Roster stage R5j (U115): MartyrdomSpent, its Martyrdom Device has detonated and cannot be used again.
// Roster stage R5k (U116): TalismansUsed, how many of its Talismans it has used (each once per game).
// Roster stage R5f (U110): DugInAt, where a model with a Shovel started the game on Open terrain, until it moves away.
// Roster stage R6b (U118): or where a Fortify ACTION succeeded, until it moves away.
