using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Commands;

// A player's (or the host's) intent. A command is only a request: TurnSequence.Decide checks it
// against the state and either rejects it or turns it into events.
public abstract record Command;

public sealed record StartMatch : Command;

public sealed record ChooseDeploymentZone(Seat Seat, string ZoneId) : Command;

public sealed record DeployModel(Seat Seat, ModelId Model) : Command;

public sealed record ChooseFirstActivation(Seat Seat, Seat First) : Command;

public sealed record ActivateModel(Seat Seat, ModelId Model) : Command;

public sealed record EndActivation(Seat Seat) : Command;

public enum MoraleFailureChoice
{
    BecomeShaken,
    SoundRetreat,
}

public sealed record ResolveFailedMorale(Seat Seat, MoraleFailureChoice Choice) : Command;

public sealed record ChooseMoraleOrder(Seat Seat, Seat First) : Command;

// Trench Warfare (p. 161): the roles roll-off winner chooses which seat attacks; the other defends.
public sealed record ChooseAttacker(Seat Seat, Seat Attacker) : Command;

// Trench Warfare (p. 162): the defender sets up the Mine Markers (ids Mines.IdOf(0) onwards, in this order) and names
// the duds among them. Only the defender's seat sees the duds.
public sealed record LayMines(Seat Seat, ImmutableArray<Point2> Markers, ImmutableArray<string> Duds) : Command;

// ---- M4: commands that need a battlefield (a MatchSetup with a Scenario) ----

// Sets a model up at a point inside its deployment zone (Scenario I, p. 152). Replaces DeployModel when there is a battlefield.
public sealed record PlaceModel(Seat Seat, ModelId Model, Point2 At) : Command;

// A Move ACTION (p. 34): the active model's centre follows the waypoints in order. At most MaxWaypoints of them.
public sealed record MoveModel(Seat Seat, ModelId Model, ImmutableArray<Point2> Path) : Command;

// A Dash ACTION: a Risky Success Roll first, then a move like an ordinary Move (p. 34).
public sealed record DashModel(Seat Seat, ModelId Model, ImmutableArray<Point2> Path) : Command;

// A Shoot ACTION: a Ranged Attack by the active model against one enemy model (pp. 42-44).
public sealed record Shoot(Seat Seat, ModelId Attacker, ModelId Target) : Command
{
    // Roster stage R3 (U100): which of the model's weapons of that kind attacks: 0, or 1 for its second weapon.
    // Left off the wire when 0.
    public int Weapon { get; init; }
}

// Answers a pending Blood Marker decision (p. 28): spend this many markers, or none (Count 0).
// Bloodbath (p. 47, U123): before an Injury Roll, spend 6 markers (3 if the target is Down) for a Bloodbath Roll, which
// keeps one more die. Left off the wire when false.
public sealed record SpendMarkers(Seat Seat, int Count) : Command
{
    public bool Bloodbath { get; init; }
}

// ---- M4 Slice B: Charge, Retreat, Fight and the choices around them ----

// A Charge ACTION (pp. 34, 36-37): declare the target; the Charge Bonus D6 and the charge move follow.
public sealed record ChargeModel(Seat Seat, ModelId Model, ModelId Target) : Command;

// A Retreat ACTION (pp. 35, 37): the path is fixed now, the move happens after the opponent's free attacks.
public sealed record RetreatModel(Seat Seat, ModelId Model, ImmutableArray<Point2> Path) : Command;

// A Fight ACTION (pp. 34, 45-46): one Melee Attack with the model's Melee Weapon against one enemy within 1".
public sealed record FightModel(Seat Seat, ModelId Model, ModelId Target) : Command
{
    // Roster stage R3 (U100): which of the model's weapons of that kind attacks: 0, or 1 for its second weapon.
    // Left off the wire when 0.
    public int Weapon { get; init; }
}

// The opponent of a retreating model attacks it with one engaged model (p. 37). Answers the FreeFight decision.
public sealed record FreeFight(Seat Seat, ModelId Attacker) : Command
{
    // Roster stage R3 (U100): which of the model's weapons of that kind attacks: 0, or 1 for its second weapon.
    // Left off the wire when 0.
    public int Weapon { get; init; }
}

// The opponent declines the remaining free attacks (p. 37). Answers the FreeFight decision.
public sealed record DeclineFreeFights(Seat Seat) : Command;

// A shot into melee rolled 1-3: the shooter picks which of its own models within 1" of the target is shot (p. 42).
public sealed record ChooseFriendlyTarget(Seat Seat, ModelId Victim) : Command;

// Roster stage R4c (U103): a SCATTER attack missed; the attacker's opponent picks the point it lands at, exactly the
// scatter distance from the target and in Line of Sight of it (p. 57). Answers the ChooseScatterPoint decision.
public sealed record ScatterAttack(Seat Seat, Point2 At) : Command;

// Roster stage R5a (U105): a Shoot ACTION with a BLAST weapon aimed at a visible point on the battlefield instead of a
// model (p. 53). Weapon as for Shoot.
public sealed record ShootPoint(Seat Seat, ModelId Attacker, Point2 At) : Command
{
    public int Weapon { get; init; }
}

// Roster stage R5h (U113): a Treat ACTION with a Medi-kit (p. 84): a Risky Success Roll, and on a Success, Choice: remove
// 1 BLOOD MARKER from the model itself or a friendly model within 1" (Target), or stand up a Down friendly model within 1".
public sealed record TreatModel(Seat Seat, ModelId Model, ModelId Target, TreatChoice Choice) : Command;

// Roster stage R5j (U115): a Trigger Martyrdom Device ACTION (Warbands p. 58): the device detonates, once per game.
public sealed record TriggerMartyrdom(Seat Seat, ModelId Model) : Command;

// Roster stage R5k (U116): answers the UseTalisman decision after the active model's Risky Success Roll failed: use one of
// its Talismans (a Blessed Icon or an Unholy Trinket) so the activation does not end, or let the activation end.
public sealed record UseTalisman(Seat Seat) : Command;
public sealed record DeclineTalisman(Seat Seat) : Command;

// U124: answers the CarryOnCharge decision: the charging model carries on round its target to within 1" of another
// enemy model (p. 37), or stops where it made contact.
public sealed record CarryOnCharge(Seat Seat) : Command;
public sealed record StopCharge(Seat Seat) : Command;

// Rules 1.1 (U142): answers the Bodyguard decision: Guard, a friend with Bodyguard within 1" of the hit model, takes the
// hit (the Injury Roll is made against it), or the hit stays where it is.
public sealed record GuardHit(Seat Seat, ModelId Guard) : Command;
public sealed record DeclineGuard(Seat Seat) : Command;

// Rules 1.1 (U143): answers the TimeSlip decision: the model is redeployed at At (within 6" of where it stands, centre to
// centre, and more than 1" from every enemy), or stays where it is.
public sealed record SlipAway(Seat Seat, Point2 At) : Command;
public sealed record StayPut(Seat Seat) : Command;

// Rules 1.1 (U158): answers the ClawMove decision: the model moves in a straight line to At, up to 3" (no free strikes);
// HoldClaws: it stays.
public sealed record ClawStep(Seat Seat, Point2 At) : Command;
public sealed record HoldClaws(Seat Seat) : Command;

// Rules 1.1 (U164): an enemy ended a move within 3" of a Bursting Gut: BurstGut bursts it now, HoldGut keeps it.
public sealed record BurstGut(Seat Seat) : Command;

// U173: a charge jumping down 3" or more into contact: DiveCharge makes it a Diving Charge (a Risky Success Roll), JumpCharge
// a plain jump (the Falling Injury Roll where it lands).
public sealed record DiveCharge(Seat Seat) : Command;

public sealed record JumpCharge(Seat Seat) : Command;
public sealed record HoldGut(Seat Seat) : Command;

// Rules 1.1 (U159): an Injury Roll for a model with Oracle Beast Cloak was rolled; its player casts the spell (the result
// becomes No Effect, 3 SIN MARKERS) or keeps the roll.
public sealed record CloakInjury(Seat Seat) : Command;
public sealed record KeepInjury(Seat Seat) : Command;

// Rules 1.1 (U181): answers to DecisionKind.TooProud: cast Too Proud to Fall (2 SIN MARKERS) and stay standing, or fall.
public sealed record StandProud(Seat Seat) : Command;

// Rules 1.1 (U185): the answer to DecisionKind.ForbiddenPleasures: the friend (not DEMONIC) that takes 3 BLOOD MARKERS,
// or null for none.
public sealed record GivePleasures(Seat Seat, ModelId? Target) : Command;

// Rules 1.1 Field Shrine (U189): the answer to DecisionKind.PlaceShrine (null: not set up); and an attack at an enemy
// shrine, the model's Shoot or Fight ACTION.
public sealed record PlaceShrine(Seat Seat, Point2? At) : Command;

// Hunt for Heroes Deep Craters (U191): the answer to DecisionKind.PlaceCrater.
public sealed record PlaceCrater(Seat Seat, Point2 At) : Command;
// Rules 1.1 (U204): an ability or battlekit used with no roll (RiteRules.UseRefusal); only a Blessed Psalm has a Target.
public sealed record UseRite(Seat Seat, ModelId Model, Rites Rite) : Command
{
    public ModelId? Target { get; init; }
}

public sealed record AttackShrine(Seat Seat, ModelId Model, string Shrine, AttackKind Kind, int Weapon = 0) : Command;
public sealed record FallDown(Seat Seat) : Command;

// Rules 1.1 (U161): Left-Hand Path cast for the model's Move ACTION (Dash false) or Dash ACTION (true): it vanishes; then
// its player says where it reappears (VanishTo: within 24", more than 1" from every enemy).
public sealed record VanishModel(Seat Seat, ModelId Model, bool Dash) : Command;
public sealed record VanishTo(Seat Seat, Point2 At) : Command;

// Rules 1.1 (U145): answers the SpendBlessings decision: spend Count of the model's BLESSING MARKERS (0 for none): +1
// DICE each on its own Success Roll, -1 INJURY DICE each on an Injury Roll against it.
public sealed record SpendBlessings(Seat Seat, int Count) : Command;

// Rules 1.1 (U150): Perversion of God's Law: of the BLOOD MARKERS just placed by a Court DEMONIC model with SIN MARKERS,
// Count (0 to the offer's Most) take a SIN MARKER off it instead.
public sealed record PervertLaw(Seat Seat, int Count) : Command;

// Rules 1.1 (U151): before its roll, the model casts the spell it was offered (Black Heart or Blood Magic), or does not.
public sealed record CastSpell(Seat Seat) : Command;

public sealed record DeclineSpell(Seat Seat) : Command;

// Rules 1.1 (U151): a Raining Blood ACTION: 1 BLOOD MARKER on each target (1 to 3 enemies within 18"), paid with as many
// SIN MARKERS.
public sealed record RainBlood(Seat Seat, ModelId Model, ImmutableArray<ModelId> Targets) : Command;

// Rules 1.1 Court variant spells (U166): a Cast Spell ACTION aimed at one model: What is Yours is Mine (Blessing: take a
// BLESSING MARKER, else a BLOOD MARKER), Exquisite Pain (Cost 1 or 2) or Coveted Position.
public sealed record CastHex(Seat Seat, ModelId Caster, SpellKind Spell, ModelId Target, int Cost = 1, bool Blessing = false) : Command
{
    // Uncaring Gluttony (U220): the piece of the target's Equipment.
    public string? Piece { get; init; }
}

// Rules 1.1 (U152): Blessing of the Serpent Moon, cast before the Injury Roll against the model at 2, 4 or 6 SIN MARKERS
// (0: not cast).
public sealed record InvokeSerpentMoon(Seat Seat, int Cost) : Command;

// Rules 1.1 (U153): a Slavemaster Cast Spell ACTION by Caster, on a friendly Chain Fiend within 18".
public sealed record CommandFiend(Seat Seat, ModelId Caster, ModelId Fiend) : Command;

// Rules 1.1 (U153): the command the Chain Fiend is given.
public sealed record OrderFiend(Seat Seat, FiendOrder Order) : Command;

// Roster stage R6b (U118): an ACTION the model takes on itself alone, a Risky Success Roll: Aim (+2 DICE to the roll; on
// a Success its Ranged Attacks get +2 DICE for the rest of the activation) or Fortify (on a Success it has COVER until it
// moves).
// Roster stage R6e (U121): Target, the friend a Laying on of Hands ACTION is taken on (the model itself included); no other
// ACTION has one.
public sealed record TakeSelfAction(Seat Seat, ModelId Model, SelfActionKind Action) : Command
{
    public ModelId? Target { get; init; }

    // Rules 1.1 (U148): for Loudspeakers, the friends within 8" that move if it succeeds; left out when empty.
    public ImmutableArray<ModelId> Movers { get; init; } = [];

    public bool Equals(TakeSelfAction? other) =>
        other is not null && Seat == other.Seat && Model == other.Model && Action == other.Action && Target == other.Target && Movers.SequenceEqual(other.Movers);

    public override int GetHashCode() => HashCode.Combine(Seat, Model, Action, Target, Movers.Length);
}

// Rules 1.1 (U147): answers the PuppetMove decision: the Puppet Master's model goes to At, in a straight line no further
// than the D6 rolled (its own place: it stays).
public sealed record PullStrings(Seat Seat, Point2 At) : Command;

// From Below (U192): a sample ACTION: Count markers taken, passed to or from Target, stolen or secured.
public sealed record HandleSamples(Seat Seat, ModelId Model, SampleKind Kind, int Count) : Command
{
    public ModelId? Target { get; init; }
}

// Dragon Hunt (U194): the model's Shoot or Fight ACTION at the Dragon.
public sealed record AttackDragon(Seat Seat, ModelId Model, AttackKind Kind, int Weapon) : Command;

// Armoured Train (U193): pick up, set down or carry off a Supply Crate.
public sealed record HandleCrate(Seat Seat, ModelId Model, CrateKind Kind) : Command;

// Rules 1.1 (U149): answers the SplitTarget decision (asked once the Temporal Assassin's Charge Bonus is rolled): it splits
// through time, Target its second target (a model it could have chosen for the Charge).
public sealed record NameSplitTarget(Seat Seat, ModelId Target) : Command;

// Rules 1.1 (U149): answers the SplitTarget decision: no split; the charge goes on as normal.
public sealed record DeclineSplit(Seat Seat) : Command;

// Rules 1.1 (U149): answers the SplitPlace decision (asked once the Fight with its first target is over): the Temporal
// Assassin Model is redeployed to At, within 1" of Target (its second target), for a second Fight with the same weapon.
public sealed record SplitThroughTime(Seat Seat, ModelId Model, ModelId Target, Point2 At) : Command;

// The answers to DecisionKind.PlaceTerrain (U199): a piece with its low corner at a point, perhaps turned a quarter; or no more.
public sealed record PlaceTerrain(Seat Seat, string Piece, Point2 At, bool Turned = false) : Command;

public sealed record FinishTerrain(Seat Seat) : Command;

// The High Ground (U174): the seat's secret Top Priority Objective, picked after deployment.
public sealed record ChoosePriority(Seat Seat, string Objective) : Command;

// Hunt for Heroes (U178): name an enemy ELITE model as one of the seat's secret Marks (up to three).
public sealed record ChooseMark(Seat Seat, ModelId Model) : Command;

// Hunt for Heroes (U178): name a friendly ELITE model as the seat's secret Asset (null only with no ELITE model), which
// ends its picks.
public sealed record ChooseAsset(Seat Seat, ModelId? Model) : Command;

// Supply Raid (U176): set up the next Supply Cache Marker at a point.
public sealed record PlaceCache(Seat Seat, Point2 At) : Command;

// Supply Raid (U176): set up a reinforcement touching the table edge in the seat's zone.
public sealed record Reinforce(Seat Seat, ModelId Model, Point2 At) : Command;

// Supply Raid (U176): the active model attacks a Supply Cache: a HEAVY Ranged Attack (its Shoot ACTION) or a Melee
// Attack (its Fight ACTION), with that weapon.
public sealed record AttackCache(Seat Seat, ModelId Model, string Cache, AttackKind Kind, int Weapon = 0) : Command;

// Don't Breathe (U179): an attacking ELITE model in contact with a Bunker places its Demo Charge; later it detonates it.
public sealed record PlaceDemo(Seat Seat, ModelId Model) : Command;

public sealed record DetonateDemo(Seat Seat, ModelId Model) : Command;

// Don't Breathe (U179): the active model's Shoot ACTION with a FIRE weapon (not BLAST) at a Gas Cloud; a Success sets
// it off.
public sealed record ShootCloud(Seat Seat, ModelId Model, string Cloud, int Weapon = 0) : Command;

// Rules 1.1 (U209 on): answers DecisionKind.Gear: battlekit or an ability is used (on Target, at At, on the terrain Terrain) or not.
public sealed record UseGear(Seat Seat, bool Use) : Command
{
    public Point2? At { get; init; }
    public ModelId? Target { get; init; }
    public string? Terrain { get; init; }
}
