using Rules.Core;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;

namespace Client.Core;

// Proposal J, stage J1a: why a roll had the dice and modifier it had, and what one action came to, read only from the
// server's events and the match's setup. Each part is named from the event that caused it and sized by the rules' own
// functions (AttackDice, InjuryRoll.CombineModifiers); the client rolls nothing and decides nothing. When the named parts
// do not add up exactly to the server's numbers, the breakdown is not shown: Explained is false and only the server's
// totals are given.

// One reason a roll had more or fewer dice ("Long Range", -1), or one Injury modifier ("weapon", +1).
public sealed record ResolutionPart(string Label, int Value)
{
    public string Text(string unit) => $"{Value:+0;-0} {unit} {Label}".Replace("  ", " ", StringComparison.Ordinal);
}

public sealed record RollWhy(IReadOnlyList<ResolutionPart> Dice, int NetDice, IReadOnlyList<ResolutionPart> Modifiers, int? Modifier, bool Explained)
{
    public const string NotAvailable = "breakdown not available";

    // "-1 DICE Long Range · -1 DICE Cover (obj-2) · weapon +1, Armour -1"; empty when nothing changed the roll.
    public string Text
    {
        get
        {
            if (!Explained)
            {
                var totals = new List<string>();
                if (NetDice != 0)
                {
                    totals.Add($"{NetDice:+0;-0} DICE");
                }
                if (Modifier is { } m && m != 0)
                {
                    totals.Add($"modifier {m:+0;-0}");
                }
                return string.Join(" · ", totals.Append(NotAvailable));
            }
            var parts = Dice.Where(p => p.Value != 0).Select(p => p.Text("DICE")).ToList();
            var modifiers = Modifiers.Where(p => p.Value != 0).ToList();
            if (modifiers.Count > 0)
            {
                var sum = modifiers.Sum(p => p.Value);
                var capped = Modifier is { } total && total != sum ? $" (negatives capped: {total:+0;-0})" : "";
                parts.Add(string.Join(", ", modifiers.Select(p => $"{p.Label} {p.Value:+0;-0}")) + capped);
            }
            return string.Join(" · ", parts);
        }
    }
}

// One action that rolled dice (a Dash, a Ranged Attack, a Melee Attack, a Charge), as its events came: who did what to
// whom, each step as a short line, and how it ended. Outcome separates the roll ("HIT ✓ 9") from what it did ("injury 8
// → DOWN, +1 Blood Marker").
public sealed record ActionResolution(int FirstSeq, ModelId Actor, string Headline, IReadOnlyList<string> Steps, string Outcome);

public sealed class ResolutionLog
{
    private readonly Dictionary<int, RollWhy> _why = [];
    private readonly List<Builder> _actions = [];
    private Builder? _current;

    // Roster stage R6b (U118): the model whose Aim ACTION succeeded this activation (+2 DICE on its shots).
    private ModelId? _aiming;

    private sealed class Builder(int seq, ModelId actor, string headline, AttackKind? kind, ModelId? target)
    {
        public int Seq { get; } = seq;
        public ModelId Actor { get; } = actor;
        public string Headline { get; set; } = headline;
        public AttackKind? Kind { get; } = kind;
        public ModelId? Target { get; set; } = target;
        public List<ResolutionPart> Dice { get; } = [];
        public bool Critical { get; set; }
        public bool FreeFight { get; set; }
        public bool Climb { get; set; }
        public int ShotgunInjury { get; set; }
        public bool Failed { get; set; }
        public int Weapon { get; set; }

        // Roster stage R4b: the model a BLAST attack was aimed at, once the blast has hit (only its roll is critical).
        public ModelId? BlastAimed { get; set; }

        // Roster stage R5a: a blast has hit (at a model, at a point or where a missed attack scattered to), so each
        // model it hit has its own Injury Roll.
        public bool Blasting { get; set; }

        // Roster stage R5j: a Martyrdom Device detonated; the other models within 1" of it get +1 INJURY DICE.
        public System.Collections.Immutable.ImmutableArray<ModelId>? MartyrClose { get; set; }
        public List<string> Steps { get; } = [];
        public List<string> Outcome { get; } = [];

        public ActionResolution Build() => new(Seq, Actor, Headline, [.. Steps], Outcome.Count == 0 ? "…" : string.Join(" → ", Outcome));
    }

    public void Clear()
    {
        _why.Clear();
        _actions.Clear();
        _owner.Clear();
        _current = null;
        _aiming = null;
        _last = -1;
    }

    // The breakdown of the roll in the event with this number, or null for an event that is not a Success or Injury Roll.
    public RollWhy? WhyOf(int seq) => _why.GetValueOrDefault(seq);

    public IReadOnlyList<ActionResolution> Actions => [.. _actions.Select(a => a.Build())];

    // Animation stage A4: the kind and weapon of the attack the event with this number belongs to (null and 0 outside one).
    public (AttackKind? Kind, int Weapon) AttackAt(int seq) =>
        _owner.TryGetValue(seq, out var first) && _actions.FirstOrDefault(a => a.Seq == first) is { } action ? (action.Kind, action.Weapon) : (null, 0);

    // The action the event with this number belongs to, or null.
    public ActionResolution? ActionAt(int seq) => _owner.TryGetValue(seq, out var first) ? _actions.First(a => a.Seq == first).Build() : null;

    private readonly Dictionary<int, int> _owner = [];
    private int _last = -1;

    // setup: the match's setup (model profiles); events must come in the server's order, each once.
    public void Add(int seq, GameEvent e, MatchSetup? setup)
    {
        ArgumentNullException.ThrowIfNull(e);
        // An event the log already has (sent again on rejoining) changes nothing.
        if (seq <= _last)
        {
            return;
        }
        _last = seq;
        switch (e)
        {
            case DashDeclared d:
                Start(seq, d.Model, $"{Id(d.Model)} DASHES", null, null);
                // Roster stage R6c (U119): Agile and the Dash abilities.
                if (setup?.ProfileOf(d.Model) is { } dasher)
                {
                    if (dasher.Agile)
                    {
                        _current!.Dice.Add(new("Agile", 1));
                    }
                    if (dasher.SwiftDash)
                    {
                        _current!.Dice.Add(new("its Dash ability", 1));
                    }
                }
                break;
            case MartyrdomTriggered mt:
                // Roster stage R5j (U115): each model within 3" has an Injury Roll, the bearer last.
                Start(seq, mt.Model, $"{Id(mt.Model)} DETONATES ITS MARTYRDOM DEVICE", null, null);
                _current!.Blasting = true;
                _current!.MartyrClose = mt.Close;
                _current!.Steps.Add($"Hits {string.Join(", ", mt.Hit.Select(Id))}{(mt.Close.IsEmpty ? "" : $"; +1 INJURY DICE within 1\": {string.Join(", ", mt.Close.Select(Id))}")}");
                _current!.Outcome.Add($"hits {mt.Hit.Length}");
                break;
            case TreatDeclared t:
                // Roster stage R5h (U113): a Treat ACTION, with Holy Water's +1 DICE.
                Start(seq, t.Model, $"{Id(t.Model)} TREATS {Id(t.Target)}", null, t.Target);
                if (setup?.ProfileOf(t.Model) is { HealingWaters: true })
                {
                    _current!.Dice.Add(new("Holy Water of Lalibela", 1));
                }
                break;
            case SelfActionDeclared s:
                // Roster stage R6b (U118): an Aim (+2 DICE on its roll) or Fortify ACTION.
                Start(seq, s.Model, $"{Id(s.Model)} {Words.SelfActionVerb(s.Action)}{(s.Target is { } on ? $" {Id(on)}" : "")}", null, s.Target);
                if (s.Action == SelfActionKind.Aim)
                {
                    _current!.Dice.Add(new("Aim ACTION", Rules.Core.TurnSequence.SelfActionDice(SelfActionKind.Aim)));
                }
                // Roster stage R6e (U121): Enforced Orthodoxy's +1 DICE; Holy Water's on a Laying on of Hands.
                if (s.Action == SelfActionKind.EnforcedOrthodoxy)
                {
                    _current!.Dice.Add(new("Enforced Orthodoxy", 1));
                }
                if (s.Action == SelfActionKind.LayingOnHands && setup?.ProfileOf(s.Model) is { HealingWaters: true })
                {
                    _current!.Dice.Add(new("Holy Water of Lalibela", 1));
                }
                break;
            case SideClimbDeclared c:
                // Towers stage T6: a Move or Dash that climbs a tower's side is its own action with its own roll.
                Start(seq, c.Model, $"{Id(c.Model)} {(c.Jump ? "JUMPS A GAP" : "CLIMBS A TOWER'S SIDE")}", null, null);
                _current!.Climb = true;
                // Roster stage R5d (U108).
                if (setup?.ProfileOf(c.Model) is { ClimbDice: > 0 } climber && !c.Jump)
                {
                    _current!.Dice.Add(new("Mountaineer Kit", climber.ClimbDice));
                }
                // Roster stage R6c (U119).
                if (setup?.ProfileOf(c.Model) is { Agile: true })
                {
                    _current!.Dice.Add(new("Agile", 1));
                }
                break;
            case RangedAttackDeclared r:
                Start(seq, r.Attacker, $"{Id(r.Attacker)} {(r.Weapon == ModelProfile.GrenadeWeapon ? "THROWS A GRENADE AT" : "SHOOTS")} {Id(r.Target)}{(r.Weapon == 1 ? " (2nd weapon)" : "")}", AttackKind.Ranged, r.Target);
                _current!.Weapon = r.Weapon;
                OwnParts(setup, r.Attacker, AttackKind.Ranged);
                ShotParts(setup, r.Attacker, r.LongRange, r.CoverTerrainId, r.Elevated, r.Target);
                break;
            case PointAttackDeclared p:
                // Roster stage R5a (U105): a BLAST attack aimed at a point.
                Start(seq, p.Attacker, $"{Id(p.Attacker)} {(p.Weapon == ModelProfile.GrenadeWeapon ? "THROWS A GRENADE AT" : "SHOOTS AT")} {TablePoint.Of(p.At)}{(p.Weapon == 1 ? " (2nd weapon)" : "")}", AttackKind.Ranged, null);
                _current!.Weapon = p.Weapon;
                OwnParts(setup, p.Attacker, AttackKind.Ranged);
                ShotParts(setup, p.Attacker, p.LongRange, null, false);
                break;
            case MeleeAttackDeclared m:
                Start(seq, m.Attacker, $"{Id(m.Attacker)} {(m.FreeFight ? "MAKES A FREE ATTACK ON" : m.Weapon == ModelProfile.GrindWeapon ? "GRINDS TO DUST" : m.Weapon == ModelProfile.TrampleWeapon ? "TRAMPLES" : "FIGHTS")} {Id(m.Target)}{(m.Weapon == 1 ? " (2nd weapon)" : "")}", AttackKind.Melee, m.Target);
                _current!.FreeFight = m.FreeFight;
                _current!.Weapon = m.Weapon;
                OwnParts(setup, m.Attacker, AttackKind.Melee);
                if (m.DefendedObstacleId is { } obstacle)
                {
                    _current!.Dice.Add(new($"Defended obstacle ({(obstacle == Rules.Core.TurnSequence.CoverKeyword ? "its COVER keyword" : obstacle)})", -AttackDice.FightPenalty(true)));
                }
                // Roster stage R3 (U100): Off-Hand weapon and BLOCK after a charge.
                if (m.OffHand)
                {
                    _current!.Dice.Add(new("Off-Hand weapon", -AttackDice.FightPenalty(true)));
                }
                if (m.Block)
                {
                    _current!.Dice.Add(new("BLOCK after a charge", -AttackDice.FightPenalty(true)));
                }
                // Roster stage R5b (U106): the target has FEAR.
                if (m.Fear)
                {
                    _current!.Dice.Add(new("target has FEAR", -AttackDice.FightPenalty(true)));
                }
                // U178: Hunt for Heroes' Rain, Mud and Guts.
                if (m.Mud)
                {
                    _current!.Dice.Add(new("Rain, Mud and Guts", -Rules.Core.Scenarios.HuntForHeroes.MudPenalty));
                }
                break;
            case ChargeDeclared c:
                Start(seq, c.Model, $"{Id(c.Model)} CHARGES {Id(c.Target)}", null, c.Target);
                break;
            case ActivationEnded or TurnEnded or MatchEnded or RetreatDeclared:
                _current = null;
                _aiming = e is RetreatDeclared ? _aiming : null;
                break;
        }
        if (_current is not { } action)
        {
            return;
        }
        _owner[seq] = action.Seq;
        switch (e)
        {
            case ShootingTargetRolled t:
                action.Steps.Add($"Into melee: target roll {t.Die} ({(t.HitsFriend ? "1-3, a friend must be the target" : "4-6, the enemy may be the target")})");
                if (t.HitsFriend)
                {
                    action.Outcome.Add($"target roll {t.Die}: FRIENDLY FIRE");
                }
                break;
            case FriendlyTargetChosen f:
                action.Target = f.Victim;
                action.Dice.Clear();
                OwnParts(setup, f.Attacker, AttackKind.Ranged);
                ShotParts(setup, f.Attacker, f.LongRange, f.CoverTerrainId, f.Elevated, f.Victim);
                action.Steps.Add($"Friendly target: {Id(f.Victim)}");
                action.Outcome.Add($"shoots {Id(f.Victim)}");
                break;
            case MarkersSpent { Count: 0 } none:
                action.Steps.Add($"{Words.Seat(none.Spender)} spends no Blood Markers of {Id(none.Model)}");
                break;
            case MarkersSpent spent:
                var markers = $"{spent.Count} Blood Marker{(spent.Count == 1 ? "" : "s")}";
                if (spent.Purpose == MarkerSpendPurpose.ReduceSuccessRoll)
                {
                    action.Dice.Add(new($"{markers} of {Id(spent.Model)} spent by {Words.Seat(spent.Spender)}", -spent.Count));
                    action.Steps.Add($"{Words.Seat(spent.Spender)} spends {markers} of {Id(spent.Model)}: {-spent.Count} DICE on the Success Roll");
                }
                else if (spent.Purpose == MarkerSpendPurpose.Bloodbath)
                {
                    // U123: the markers buy the Bloodbath Roll; they are not INJURY DICE.
                    action.Steps.Add($"{Words.Seat(spent.Spender)} spends {markers} of {Id(spent.Model)} for a Bloodbath Roll: the Injury Roll keeps one more die");
                }
                else
                {
                    action.Dice.Add(new($"{markers} of {Id(spent.Model)} spent by {Words.Seat(spent.Spender)}", spent.Count));
                    action.Steps.Add($"{Words.Seat(spent.Spender)} spends {markers} of {Id(spent.Model)}: +{spent.Count} DICE on the Injury Roll");
                }
                break;
            case DashRolled d:
                // Roster stage R5d (U108): the Dash roll's die from a Musical Instrument within 4" (worked out from the
                // positions by the rules; here it is what the roll has beyond the markers).
                // Rules 1.1 (U135): with Mehteran, 2 dice: the instrument's and Mehteran's.
                var dashExtra = d.Check.NetDice - action.Dice.Sum(p => p.Value);
                var mehteran = setup?.Models.FirstOrDefault(x => x.Id == d.Model)?.Profile?.Mehteran == true;
                if (dashExtra == (mehteran ? 2 : 1) && setup is not null
                    && setup.Models.Any(m => m.Seat == setup.Models.First(x => x.Id == d.Model).Seat && m.Profile?.Fanfare == true))
                {
                    action.Dice.Add(new("Musical Instrument within 4\"", 1));
                    if (mehteran)
                    {
                        action.Dice.Add(new("Mehteran", 1));
                    }
                }
                Success(seq, action, d.Check, setup, "Risky roll", "DASH", "DASH FAILED");
                break;
            case TreatRolled t:
                Success(seq, action, t.Check, setup, "Risky roll", "TREATED", "TREAT FAILED");
                if (t.Check.Outcome != SuccessOutcome.Failure)
                {
                    action.Outcome.Add(!t.Treated ? "nothing left to treat" : t.Choice == TreatChoice.StandUp ? $"{Id(t.Target)} stands up" : $"1 Blood Marker off {Id(t.Target)}");
                }
                break;
            case SelfActionRolled s:
                Success(seq, action, s.Check, setup, s.Check.Risky ? "Risky roll" : "Success Roll", Words.SelfActionVerdicts(s.Action).Pass, Words.SelfActionVerdicts(s.Action).Fail);
                if (s.Succeeded)
                {
                    action.Outcome.Add(s.Action switch { SelfActionKind.Aim => "+2 DICE on its shots this activation", SelfActionKind.Fortify => "COVER until it moves", _ => Words.SelfActionResult(s) });
                    _aiming = s.Action == SelfActionKind.Aim ? s.Model : _aiming;
                }
                break;
            case SideClimbRolled c:
                Success(seq, action, c.Check, setup, "Risky roll", c.Jump ? "JUMP" : "CLIMB", c.Jump ? "FALLS" : "CLIMB FAILED");
                action.Failed = c.Check.Outcome == SuccessOutcome.Failure;
                break;
            case RangedSuccessRolled r:
                // Roster stage R5e (U109): the Urn of the Bitter Ashes' -1 DICE (worked out from the positions by the
                // rules; here it is what the roll has beyond the known parts).
                if (r.Check.NetDice - action.Dice.Sum(p => p.Value) == -1 && setup is not null && setup.Models.Any(m => m.Profile?.SinisterWhispers == true))
                {
                    action.Dice.Add(new("Urn of the Bitter Ashes within 3\"", -1));
                }
                Success(seq, action, r.Check, setup, "Hit roll", "HIT", r.Fumbled ? "FUMBLE" : "MISSED");
                break;
            case PointSuccessRolled r:
                Success(seq, action, r.Check, setup, "Hit roll", "HIT", "MISSED");
                break;
            case PointBlastHit b:
                // No model was the target, so a Critical Success adds no dice to anyone (U105).
                action.Blasting = true;
                action.Critical = false;
                action.Steps.Add(b.Hit.IsEmpty ? "BLAST hits nobody" : $"BLAST hits {string.Join(", ", b.Hit.Select(Id))}");
                action.Outcome.Add(b.Hit.IsEmpty ? "BLAST hits nobody" : $"BLAST hits {b.Hit.Length}");
                break;
            case MeleeSuccessRolled m:
                // Roster stage R6c (U119): Counter-Charge's +1 DICE (worked out by the rules from the activation; here it is
                // what the roll has beyond the known parts).
                // Roster stage R6d (U120): Overwhelming Horde's DICE on its attack without a weapon, the same way (no model has
                // both).
                var beyond = m.Check.NetDice - action.Dice.Sum(p => p.Value);
                if (beyond > 0 && action.Weapon == 0 && setup?.ProfileOf(m.Attacker) is { Horde: true })
                {
                    action.Dice.Add(new("Overwhelming Horde", beyond));
                }
                else if (beyond == 1 && setup?.ProfileOf(m.Attacker) is { CounterCharge: true })
                {
                    action.Dice.Add(new("Counter-Charge", 1));
                }
                Success(seq, action, m.Check, setup, "Hit roll", "HIT", "MISSED");
                break;
            case BlastHit b:
                action.BlastAimed = b.Target;
                action.Blasting = true;
                action.Steps.Add($"BLAST hits {string.Join(", ", b.Hit.Select(Id))}");
                action.Outcome.Add($"BLAST hits {b.Hit.Length}");
                break;
            case AttackScattered s:
                // Roster stage R4c: the attack missed and scatters; no Critical Success, so no model gets extra dice.
                action.BlastAimed = s.Target;
                action.Blasting = true;
                action.Steps.Add($"Scatters {s.Inches}\" to {TablePoint.Of(s.At)}: {(s.Hit.IsEmpty ? "hits nobody" : "BLAST hits " + string.Join(", ", s.Hit.Select(Id)))}");
                action.Outcome.Add(s.Hit.IsEmpty ? $"scatters {s.Inches}\", hits nobody" : $"scatters {s.Inches}\", BLAST hits {s.Hit.Length}");
                break;
            case TalismanUsed:
                // Roster stage R5k (U116).
                action.Steps.Add("Uses a Talisman: the activation goes on");
                action.Outcome.Add("Talisman used: the activation goes on");
                break;
            case ScatterMissed s:
                action.Steps.Add($"Nowhere to scatter {s.Inches}\": misses");
                action.Outcome.Add("nowhere to scatter");
                break;
            case InjuryRolled i:
                Injury(seq, action, i, setup);
                if (action.Blasting)
                {
                    // Each model the blast hit has its own Injury Roll, with its own spent markers.
                    action.Dice.Clear();
                }
                break;
            case ChargeRolled c:
                action.Steps.Add(c.Dropped == 0 ? $"Charge roll {c.Die}: +{c.Die}\" to the charge move"
                    : $"Charge roll {c.Die} and {c.Dropped} (Shock Charge keeps the highest): +{c.Die}\" to the charge move");
                action.Outcome.Add($"charge +{c.Die}\"");
                break;
            case ChargeMoved m:
                action.Steps.Add(m.Reached ? $"Reaches {Id(m.Target)}" : $"Stops short of {Id(m.Target)}");
                action.Outcome.Add(m.Reached ? "REACHED ✓" : "STOPS SHORT ✗");
                break;
            case ChargeCarriedOn c:
                action.Steps.Add($"Carries on round {Id(c.Target)} to within 1\" of another enemy");
                break;
            case ChargeStopped:
                action.Steps.Add("Stops where it made contact");
                break;
            case HitTakenByGuard g:
                // Rules 1.1 (U142).
                action.Steps.Add($"{Id(g.Guard)} takes the hit (Bodyguard)");
                action.Outcome.Add($"Bodyguard {Id(g.Guard)}");
                break;
            case ClawMoved c:
                // Rules 1.1 (U158).
                action.Steps.Add($"{Id(c.Model)} moves on with its Abyssal Claws{(c.FightsAgain ? " and may fight again" : "")}");
                break;
            case TimeSlipped t:
                // Rules 1.1 (U143).
                action.Steps.Add($"{Id(t.Model)} slips through time");
                action.Outcome.Add("Time Slip");
                break;
            case PuppetRolled p:
                // Rules 1.1 (U147-U149).
                action.Steps.Add($"Puppet Master: up to {p.Die}\" for {Id(p.Model)}");
                break;
            case PuppetMoved p:
                action.Steps.Add(p.At == p.From ? $"{Id(p.Model)} is left where it is" : $"{Id(p.Model)} is pushed");
                break;
            case RallyMoved r:
                action.Steps.Add(r.Towards is null ? $"{Id(r.Model)} sees no enemy" : $"{Id(r.Model)} advances{(r.Charged ? " and counts as charging" : "")}");
                break;
            case TimeSplit t:
                action.Steps.Add($"Splits through time to {Id(t.Target)}");
                action.Outcome.Add("Temporal Assassin");
                break;
            case SplitDeclared s:
                action.Steps.Add($"Will split through time: {Id(s.First)}, then {Id(s.Second)}");
                break;
            case ModelMoved when action.Climb:
                action.Steps.Add(action.Failed ? "Moves to where the climb starts and stops" : "Moves, up or down the side");
                break;
            case ModelMoved { Kind: MoveKind.Dash }:
                action.Steps.Add("Moves");
                break;
        }
    }

    private void Start(int seq, ModelId actor, string headline, AttackKind? kind, ModelId? target)
    {
        _current = new Builder(seq, actor, headline, kind, target);
        _actions.Add(_current);
    }

    // Roster stage R3: the attacker's profile as the action's weapon sees it (ModelProfile.Using).
    private static ModelProfile? Armed(MatchSetup? setup, ModelId attacker, AttackKind kind, int weapon) =>
        setup?.ProfileOf(attacker) is { } p ? weapon > 0 && p.Has(kind, weapon) ? p.Using(kind, weapon) : p : null;

    // Roster stage R1: the attacker's own dice on the Success Roll, its characteristic and its weapon's DICE.
    private void OwnParts(MatchSetup? setup, ModelId attacker, AttackKind kind)
    {
        if (Armed(setup, attacker, kind, _current!.Weapon) is not { } profile)
        {
            return;
        }
        var (characteristic, weapon) = DicePreview.OwnSplit(profile, kind);
        if (characteristic != 0)
        {
            _current!.Dice.Add(new(DicePreview.CharacteristicWord(profile, kind), characteristic));
        }
        if (weapon != 0)
        {
            _current!.Dice.Add(new(DicePreview.WeaponWord(profile, kind), weapon));
        }
    }

    // The shot's modifiers as they apply with the weapon's keywords (roster stage R2: IGNORE ..., SHOTGUN).
    // Roster stage R5d (U108), rules 1.1 (U135): a target with a Cloak of the Mountain in Cover: -1 DICE more.
    private void ShotParts(MatchSetup? setup, ModelId attacker, bool longRange, string? coverId, bool elevated, ModelId? target = null)
    {
        var keywords = Armed(setup, attacker, AttackKind.Ranged, _current!.Weapon)?.RangedWeaponKeywords ?? WeaponKeywords.None;
        var cloaked = target is { } t && setup?.ProfileOf(t)?.BlendsIn == true;
        var applied = AttackDice.ShotModifiers(keywords, longRange, coverId is not null, elevated, cloaked);
        // Roster stage R6b (U118).
        if (_aiming == attacker)
        {
            _current!.Dice.Add(new("Aim ACTION", Rules.Core.TurnSequence.SelfActionDice(SelfActionKind.Aim)));
        }
        // Roster stage R6c (U119): a target with a Stealth Generator.
        if (target is { } hidden && setup?.ProfileOf(hidden)?.Stealthy == true)
        {
            _current!.Dice.Add(new("Stealth Generator", -1));
        }
        if (applied.Elevated != 0)
        {
            _current!.Dice.Add(new("Elevated position", applied.Elevated));
        }
        if (applied.LongRange != 0)
        {
            _current!.Dice.Add(new("Long Range", -applied.LongRange));
        }
        if (applied.Cover != 0)
        {
            _current!.Dice.Add(new($"Cover ({(coverId == Rules.Core.TurnSequence.CoverKeyword ? "its COVER keyword" : coverId)}){(cloaked ? (applied.Cover > 1 ? ", Cloak of the Mountain" : ": ignored, Cloak of the Mountain") : "")}", -applied.Cover));
        }
        _current!.ShotgunInjury = applied.ShotgunInjury;
    }

    private void Success(int seq, Builder action, SuccessRollResult check, MatchSetup? setup, string what, string pass, string fail)
    {
        var parts = action.Dice.ToList();
        Rest(parts, check.NetDice, setup);
        var why = new RollWhy(parts, check.NetDice, [], null, parts.Sum(p => p.Value) == check.NetDice);
        _why[seq] = why;
        var outcome = check.Outcome switch
        {
            SuccessOutcome.CriticalSuccess => $"CRITICAL {pass} ✓✓ {check.Dice.Total}",
            SuccessOutcome.Success => $"{pass} ✓ {check.Dice.Total}",
            _ => $"{fail} ✗ {check.Dice.Total}",
        };
        action.Steps.Add($"{what} {check.Dice.Total}: {outcome}{(why.Text.Length > 0 ? $" ({why.Text})" : "")}");
        action.Outcome.Add(outcome);
        if (check.RiskyFailure && !action.FreeFight)
        {
            // Roster stage R5d (U108): not for a model with a Pontiff's Crucifix.
            // Roster stage R5k (U116): a model with a Talisman may use it; the TalismanUsed event says when it does.
            action.Outcome.Add(setup?.ProfileOf(action.Actor) is { KeepsGoingAfterRisky: true } ? "RISKY: the Crucifix keeps the activation going"
                : setup?.ProfileOf(action.Actor) is { Talismans: > 0 } ? "RISKY: the activation ends unless a Talisman is used" : "RISKY: the activation ends");
        }
        action.Critical = check.Outcome == SuccessOutcome.CriticalSuccess;
        // The Injury Roll starts afresh: its dice come from the hit and the target's markers.
        action.Dice.Clear();
    }

    private const string OwnRulesWord = "abilities and battlekit";

    // Rules 1.1 (U200): the dice the models' abilities and battlekit gave this roll beside the ones named above.
    private static void Rest(List<ResolutionPart> parts, int net, MatchSetup? setup)
    {
        if (setup is not null && net - parts.Sum(p => p.Value) is not 0 and var rest && PerkRules.Play(setup))
        {
            parts.Add(new(OwnRulesWord, rest));
        }
    }

    private void Injury(int seq, Builder action, InjuryRolled i, MatchSetup? setup)
    {
        var injury = i.Injury;
        var dice = new List<ResolutionPart>();
        var own = action.Kind is { } armedKind ? Armed(setup, i.Attacker, armedKind, action.Weapon) : setup?.ProfileOf(i.Attacker);
        if (action.Critical && (action.BlastAimed is null || action.BlastAimed == i.Target))
        {
            var critical = own is not null && action.Kind is { } k ? AttackDice.CriticalInjuryDice(own.AttackKeywords(k)) : AttackDice.InjuryBonus(true, false);
            dice.Add(new(critical == 2 ? "critical hit (CRITICAL)" : "critical hit", critical));
        }
        if (action.ShotgunInjury != 0 && action.Kind == AttackKind.Ranged)
        {
            dice.Add(new("SHOTGUN at Long Range", action.ShotgunInjury));
        }
        if (action.Kind == AttackKind.Melee && injury.TargetAlreadyDown)
        {
            dice.Add(new("Melee Attack on a Down model", AttackDice.InjuryBonus(false, true)));
            // Roster stage R6a (U117): Finish the Fallen, not against a CULT or DEMONIC model.
            if (setup?.ProfileOf(i.Attacker) is { FinishesTheFallen: true } && setup.ProfileOf(i.Target) is { } fallen
                && (fallen.Traits & (ModelTraits.Cult | ModelTraits.Demonic)) == 0)
            {
                dice.Add(new("Finish the Fallen", 1));
            }
        }
        if (own is not null && action.Kind is { } attackKind && AttackDice.OwnInjuryDice(own, attackKind) is var weaponDice and not 0)
        {
            dice.Add(new(DicePreview.WeaponWord(own, attackKind), weaponDice));
        }
        // Roster stage R5c (U107): the target's Holy Smoke or Zealot's Draught.
        // Roster stage R6c (U119): and its abilities (Corpulent, Artificial Life, Undead Fortitude, Abiotic Life), and
        // Mubarizun against a TOUGH target.
        if (setup?.ProfileOf(i.Target) is { } struck)
        {
            var keywords = own is not null && action.Kind is { } hitKind ? own.AttackKeywords(hitKind) : WeaponKeywords.None;
            if (AttackDice.TakenDice(struck, keywords) is var taken and not 0)
            {
                dice.Add(new("target's battlekit and abilities", taken));
            }
            if (own is not null && action.MartyrClose is null && AttackDice.HuntDice(own, struck) is var hunt and not 0)
            {
                dice.Add(new("Mubarizun, a TOUGH target", hunt));
            }
        }
        dice.AddRange(action.Dice);
        var modifiers = new List<ResolutionPart>();
        int? combined = null;
        if (action.MartyrClose is { } close && setup?.ProfileOf(i.Attacker) is { } bearer && setup.ProfileOf(i.Target) is { } blasted)
        {
            // Roster stage R5j (U115): no weapon; +1 INJURY DICE within 1"; the bearer's own roll is 4D6 added together.
            if (close.Contains(i.Target))
            {
                dice.Insert(0, new("within 1\" of the Martyrdom Device", 1));
            }
            if (injury.AllFour)
            {
                dice.Clear();
                action.Steps.Add($"{Id(i.Target)} rolls 4D6 added together (its own Martyrdom Device)");
            }
            var values = AttackDice.InjuryModifiers(new ModelProfile(bearer.Movement, bearer.BaseRadius, Rules.Core.Geometry.Length.Zero), blasted, AttackKind.Ranged);
            modifiers.Add(new("Armour", values[1]));
            combined = InjuryRoll.CombineModifiers(values);
        }
        else if (own is { } attacker && setup?.ProfileOf(i.Target) is { } target && action.Kind is { } kind)
        {
            var values = AttackDice.InjuryModifiers(attacker, target, kind);
            modifiers.Add(new(kind == AttackKind.Melee ? "melee weapon" : "ranged weapon", values[0]));
            var k2 = attacker.AttackKeywords(kind);
            modifiers.Add(new(k2.HasFlag(WeaponKeywords.IgnoreArmour) && values[1] != 0 ? "Armour (IGNORE ARMOUR; IMPERVIOUS counts)" : k2.HasFlag(WeaponKeywords.IgnoreArmour) ? "Armour (IGNORE ARMOUR)" : k2.HasFlag(WeaponKeywords.ArmourPiercing) && values[1] != target.Armour ? "Armour (ARMOUR PIERCING)" : "Armour", values[1]));
            if (values.Length > 2)
            {
                modifiers.Add(new("Grovelling Devotees", values[2]));
            }
            combined = InjuryRoll.CombineModifiers(values);
        }
        Rest(dice, injury.NetDice, setup);
        if (combined is { } known && injury.Modifier is { } all && known != all && setup is not null && PerkRules.Play(setup))
        {
            modifiers.Add(new(OwnRulesWord, all - known));
            combined = all;
        }
        var explained = dice.Sum(p => p.Value) == injury.NetDice && combined == injury.Modifier;
        var why = new RollWhy(dice, injury.NetDice, modifiers, injury.Modifier, explained);
        _why[seq] = why;
        var result = DiceRolls.Of(i)!.Result.TrimStart('✓', '•', ' ');
        action.Steps.Add($"Injury roll on {Id(i.Target)}: {result}{(why.Text.Length > 0 ? $" ({why.Text})" : "")}");
        if (i.ExtraMarkers > 0 && own is not null && action.Kind is { } markerKind)
        {
            var words = string.Join(", ", new[] { WeaponKeywords.Shrapnel, WeaponKeywords.Gas, WeaponKeywords.Fire }
                .Where(k => own.AttackKeywords(markerKind).HasFlag(k)).Select(k => k.ToString().ToUpperInvariant()));
            action.Steps.Add($"+{i.ExtraMarkers} Blood Marker{(i.ExtraMarkers == 1 ? "" : "s")} on {Id(i.Target)} ({words})");
        }
        action.Outcome.Add($"injury {result}");
    }

    private static string Id(ModelId id) => UnitPanel.ShortId(id);
}
