using System.Collections.Immutable;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Sim;

// The computer opponent: for every choice it lists what it could do, asks the rules what would come of each (moves are
// set down as they would end; attacks and other dice are tried a few times with dice of its own through
// TurnSequence.Decide), and prefers the state SmartValue likes best. Its commands come best first and end with the plain
// Bot's, so it can always go on; the rules still decide what is legal. The same seed and states give the same commands.
// The plain Bot stays the simulator's: records and pins depend on how it plays.
public sealed class SmartBot
{
    private const int Tries = 10;

    private static readonly (int X, int Y)[] Directions =
    [
        (1000, 0), (924, 383), (707, 707), (383, 924), (0, 1000), (-383, 924), (-707, 707), (-924, 383),
        (-1000, 0), (-924, -383), (-707, -707), (-383, -924), (0, -1000), (383, -924), (707, -707), (924, -383),
    ];

    private readonly Seat _seat;
    private readonly int _seed;
    private readonly Random _random;
    private readonly Bot _plain;
    private readonly SmartValue _value;
    private int _asked;

    public SmartBot(Seat seat, int seed)
    {
        _seat = seat;
        _seed = seed;
        _random = new Random(seed);
        _plain = new Bot(new Random(seed ^ 0x51ab));
        _value = new SmartValue(seat);
    }

    // Whose move it is; null before the match and after it, or when either seat may go on.
    public static Seat? Turn(MatchState state) =>
        state.Pending is { } pending ? pending.Seat
        : state.Phase switch
        {
            Phase.Deployment => TurnSequence.NextDeployer(state),
            Phase.Activation when state.ActiveModel is { } active => state.FindModel(active)!.Seat,
            Phase.Activation => TurnSequence.NextActivator(state),
            _ => null,
        };

    public IEnumerable<Command> Propose(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _asked++;
        if (Turn(state) == _seat && state.Setup?.Scenario is not null)
        {
            var chosen = state.Pending is { } pending ? Answer(state, pending)
                : state.Phase == Phase.Deployment ? Deploy(state)
                : state.ActiveModel is { } active ? Act(state, state.FindModel(active)!)
                : Activate(state);
            foreach (var command in chosen)
            {
                yield return command;
            }
        }
        foreach (var command in _plain.Propose(state))
        {
            yield return command;
        }
    }

    // ---- trying a command out ----

    // The average value after the command, its later questions answered simply. Null when the rules refuse it.
    private double? Try(MatchState state, Command command, int tries = Tries)
    {
        if (TurnSequence.Check(state, command) is not null)
        {
            return null;
        }
        double sum = 0;
        var done = 0;
        for (var i = 0; i < tries; i++)
        {
            // The same dice for every command compared in one choice.
            if (Outcome(state, command, new SeededDice(_seed * 31 + _asked * 1009 + i)) is not { } after)
            {
                continue;
            }
            sum += _value.Of(after);
            done++;
        }
        return done == 0 ? null : sum / done;
    }

    private static MatchState? Outcome(MatchState state, Command command, IDiceSource dice)
    {
        try
        {
            var next = TurnSequence.Decide(state, command, dice).State;
            for (var i = 0; next?.Pending is { } pending && i < 20 && !Pauses(pending.Kind); i++)
            {
                next = TurnSequence.Decide(next, Quick(next, pending), dice).State;
            }
            return next;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or NullReferenceException)
        {
            // This seat's view leaves the opponent's secrets out, so some outcomes cannot be worked out.
            return null;
        }
    }

    // Questions that belong to the next Turn rather than to this command.
    private static bool Pauses(DecisionKind kind) => kind is DecisionKind.ChooseFirstActivation or DecisionKind.ChooseMoraleOrder or DecisionKind.FailedMorale
        or DecisionKind.Reinforce or DecisionKind.PlaceCrater or DecisionKind.PlaceCache or DecisionKind.HuntPicks or DecisionKind.TopPriority;

    private static Command Quick(MatchState state, PendingDecision pending)
    {
        if (pending.Kind == DecisionKind.ChooseScatterPoint && TurnSequence.FirstScatterPoint(state) is { } lands)
        {
            return new ScatterAttack(pending.Seat, lands);
        }
        var legal = TurnSequence.LegalCommands(state);
        return pending.Kind switch
        {
            DecisionKind.SpendMarkersOnInjuryRoll => legal.Last(c => c is SpendMarkers { Bloodbath: false }),
            DecisionKind.SpendBlessings or DecisionKind.Perversion or DecisionKind.Burst => legal[^1],
            _ => legal[0],
        };
    }

    // ---- questions ----

    private IEnumerable<Command> Answer(MatchState state, PendingDecision pending)
    {
        switch (pending.Kind)
        {
            case DecisionKind.LayMines:
                return [];
            case DecisionKind.PlaceTerrain:
                return [];
            case DecisionKind.FailedMorale:
                return [new ResolveFailedMorale(_seat, MoraleFailureChoice.BecomeShaken)];
            case DecisionKind.ChooseFirstActivation:
                return [new ChooseFirstActivation(_seat, _seat)];
            case DecisionKind.ChooseAttacker:
                // The defender starts with what scores: the caches still standing, or the trenches behind its mines.
                return [new ChooseAttacker(_seat, SupplyRaid.Is(state.Setup) || TrenchWarfare.Is(state.Setup) ? _seat.Opponent() : _seat)];
            case DecisionKind.PlaceCache:
                return Cache(state);
            case DecisionKind.TopPriority:
                return TurnSequence.LegalCommands(state).OfType<ChoosePriority>()
                    .OrderBy(c => state.Models.Where(m => m.Position is not null)
                        .Sum(m => (m.Seat == _seat ? 1 : -0.5) * _value.Field(Bounds(state, c.Objective)).From(m.Position!.Value)));
            case DecisionKind.HuntPicks:
                // Every Mark it may name; its Asset is the ELITE model farthest from the enemy.
                return TurnSequence.LegalCommands(state).OrderBy(c => c is ChooseMark ? -1000 : c is ChooseAsset { Model: { } own } ? -NearestEnemy(state, state.FindModel(own)!) : 0);
        }
        var legal = TurnSequence.LegalCommands(state);
        if (legal.Count <= 1)
        {
            return legal;
        }
        // Long lists of places: a spread of them.
        const int most = 14;
        var some = legal.Count <= most ? legal : [.. Enumerable.Range(0, most).Select(i => legal[i * (legal.Count - 1) / (most - 1)])];
        return Best(some.Select(c => (c, Try(state, c, 2 * Tries))));
    }

    private static IEnumerable<Command> Best(IEnumerable<(Command Command, double? Value)> tried) =>
        tried.Where(t => t.Value is not null).OrderByDescending(t => t.Value).Select(t => t.Command).ToList();

    private IEnumerable<Command> Cache(MatchState state)
    {
        // The attacker wants the caches near its own models' side, the defender near its own.
        var points = SupplyRaid.CachePoints(state).ToList();
        if (points.Count == 0)
        {
            return [];
        }
        var field = state.Setup!.Scenario!.Battlefield;
        double From(Seat seat, Point2 at) => state.SeatFor(seat).ZoneId is { } zone && field.Zone(zone) is { } area ? Away(area.Area.Bounds, at) : 0;
        return Enumerable.Range(0, 40).Select(_ => points[_random.Next(points.Count)])
            .OrderBy(p => From(_seat, p) - From(_seat.Opponent(), p)).Take(5).Select(p => (Command)new PlaceCache(_seat, p)).ToList();
    }

    private static double Away(Rect area, Point2 at)
    {
        var dx = Math.Max(0, Math.Max(area.Min.X.Thousandths - at.X.Thousandths, at.X.Thousandths - area.Max.X.Thousandths)) / 1000.0;
        var dy = Math.Max(0, Math.Max(area.Min.Y.Thousandths - at.Y.Thousandths, at.Y.Thousandths - area.Max.Y.Thousandths)) / 1000.0;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static Rect Bounds(MatchState state, string terrain) => state.Setup!.Scenario!.Battlefield.Terrain.First(t => t.Id == terrain).Footprint.Bounds;

    private static double NearestEnemy(MatchState state, ModelState model)
    {
        var body = ModelBody.Of(state, model);
        return state.Models.Where(m => m.Seat != model.Seat && m.Position is not null).Select(m => Measure.Gap(body, ModelBody.Of(state, m)).Thousandths / 1000.0).DefaultIfEmpty(99).Min();
    }

    // ---- deployment ----

    private IEnumerable<Command> Deploy(MatchState state)
    {
        var model = state.Models.First(m => m.Seat == _seat && !m.Deployed && Reinforcements.MayDeploy(state, m));
        var zone = state.Setup!.Scenario!.Battlefield.Zone(state.SeatFor(_seat).ZoneId!)!.Area.Bounds;
        var radius = state.Setup.ProfileOf(model.Id)!.SideRadius.Thousandths;
        var tried = new List<(Command, double?)>();
        // One that may set up ahead of its zone looks there too; the rules refuse what is too far.
        var profile = state.Setup.ProfileOf(model.Id)!;
        var ahead = profile.ForwardPositions || profile.Traits.HasFlag(ModelTraits.Infiltrator) ? 6000 : 0;
        var field = state.Setup.Scenario.Battlefield;
        long Low(Length edge) => Math.Max(0, edge.Thousandths - ahead) + radius;
        long High(Length edge, Length table) => Math.Min(table.Thousandths, edge.Thousandths + ahead) - radius;
        for (var i = 0; i < 200 && tried.Count < 36; i++)
        {
            var at = At(_random.NextInt64(Low(zone.Min.X), High(zone.Max.X, field.Width) + 1), _random.NextInt64(Low(zone.Min.Y), High(zone.Max.Y, field.Height) + 1));
            var place = new PlaceModel(_seat, model.Id, at);
            if (TurnSequence.Check(state, place) is null)
            {
                tried.Add((place, _value.Of(With(state, model with { Position = at, Deployed = true }))));
            }
        }
        // Flanking (U230): the battlefield's edges too.
        foreach (var place in profile.Gear.HasFlag(Gear.Flanks) ? GearRules.EdgeSpots(state, model.Id).Select(p => new PlaceModel(_seat, model.Id, p)).Where(p => TurnSequence.Check(state, p) is null) : [])
        {
            tried.Add((place, _value.Of(With(state, model with { Position = place.At, Deployed = true }))));
        }
        return Best(tried);
    }

    private static Point2 At(long x, long y) => new(Length.FromThousandths(x), Length.FromThousandths(y));

    private static MatchState With(MatchState state, ModelState model)
    {
        for (var i = 0; i < state.Models.Length; i++)
        {
            if (state.Models[i].Id == model.Id)
            {
                return state with { Models = state.Models.SetItem(i, model) };
            }
        }
        return state;
    }

    // ---- which model next ----

    // The one with most to do now and most to lose by waiting; one with nothing in reach waits for the enemy to come.
    private IEnumerable<Command> Activate(MatchState state)
    {
        var danger = new Dictionary<ModelId, double>();
        foreach (var enemy in state.Models.Where(m => m.Seat != _seat && m.Position is not null && m.Status != ModelStatus.OutOfAction && !m.ActivatedThisTurn))
        {
            var threat = _value.Threat(state, enemy);
            var near = state.Models.Where(m => m.Seat == _seat && m.Position is not null)
                .OrderBy(m => Measure.Gap(ModelBody.Of(state, enemy), ModelBody.Of(state, m)).Thousandths).ThenBy(m => m.Id.Value, StringComparer.Ordinal).FirstOrDefault();
            if (near is not null)
            {
                danger[near.Id] = danger.GetValueOrDefault(near.Id) + threat;
            }
        }
        return Best(state.Models.Where(m => m.Seat == _seat && m.Deployed && m.Status != ModelStatus.OutOfAction && !m.ActivatedThisTurn).Select(m =>
        {
            // Hold Your Fire! named who must be next.
            if (TurnSequence.Check(state, new ActivateModel(_seat, m.Id)) is not null)
            {
                return ((Command)new ActivateModel(_seat, m.Id), (double?)null);
            }
            var gain = m.Position is null ? 0 : _value.Threat(With(state, m) with { ActiveModel = m.Id }, m);
            return (new ActivateModel(_seat, m.Id), gain + 0.6 * danger.GetValueOrDefault(m.Id) + 0.05 * m.Markers + Claims(state, m));
        }));
    }

    // Relic Hunt: a Reliquary goes to whoever claims it first in the Turn.
    private double Claims(MatchState state, ModelState model)
    {
        if (!RelicHunt.Is(state.Setup) || model.Position is not { } at || model.Status != ModelStatus.Standing)
        {
            return 0;
        }
        var move = state.Setup!.ProfileOf(model.Id)!.Movement.Thousandths / 1000.0;
        var far = _value.Goals(state).Where(g => !g.Control).Select(g => _value.Field(g.Area).From(at) - g.Reach).DefaultIfEmpty(99).Min();
        return far <= 0 ? 0.8 : far <= move ? 0.7 : far <= 2 * move ? 0.35 : 0;
    }

    // ---- an activation ----

    private IEnumerable<Command> Act(MatchState state, ModelState model)
    {
        if (state.MustCharge is not null || model.Position is null)
        {
            return [];
        }
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var tried = new List<(Command, double?)> { (new EndActivation(_seat), _value.Of(state with { ActiveModel = null })) };
        var going = TurnSequence.NextFightAttack(state, model.Id);
        foreach (var command in Attacks(state, model, profile, going))
        {
            tried.Add((command, Try(state, command) + 0.02));
        }
        // An AUTOMATIC weapon with RELOAD shoots on or stops: the rules allow nothing else.
        if (state.Volley is { Reload: true })
        {
            return Best(tried);
        }
        // At most a few of each kind, so one with many targets leaves the others their chance.
        var kinds = new Dictionary<(Type, int), int>();
        foreach (var command in Special(state, model, going is not null))
        {
            var kind = (command.GetType(), command switch { TakeSelfAction a => (int)a.Action, UseRite u => (int)u.Rite, CastHex h => (int)h.Spell, Shoot shot => shot.Weapon, _ => 0 });
            if ((kinds[kind] = kinds.GetValueOrDefault(kind) + 1) <= 4)
            {
                tried.Add((command, Try(state, command, 8) + Leaning(state, model, command)));
            }
        }
        Charges(state, model, profile, tried);
        Moves(state, model, profile, tried);
        Engine(state, model, tried);
        return Best(tried);
    }

    // What the state after a command does not show: most things are worth doing when nothing is lost by them.
    private double Leaning(MatchState state, ModelState model, Command command)
    {
        switch (command)
        {
            // Passing a marker on, or trading one for one, only when it is worth something by itself.
            case UseRite { Rite: Rites.BlessedPsalm or Rites.SelfSacrifice }:
                return -0.005;
            // Once a match: kept for when it brings something into reach, until the match is half over.
            case UseRite { Rite: Rites.WindAmulet }:
                return 2 * state.Turn > state.FinalTurn ? 0.04 : -0.06;
            // Only a friend is told to go at once.
            case TakeSelfAction { Action: SelfActionKind.VoiceOfGod, Target: { } told } when state.FindModel(told)!.Seat != model.Seat:
                return -1;
            // Weighed with the Dash it is for (Engine).
            case UseRite { Rite: Rites.DieselEngine }:
                return -1;
            // Hold Your Fire!: the enemy with least to do goes next, not the one with most.
            case UseRite { Rite: Rites.HoldFire, Target: { } called }:
                var waiting = state.Models.Where(m => m.Seat != model.Seat && m.Position is not null && m.Status != ModelStatus.OutOfAction && !m.ActivatedThisTurn).Select(m => (m.Id, Threat: _value.Threat(state, m))).ToList();
                return waiting.Count < 2 ? -0.05 : 0.5 * (waiting.Max(w => w.Threat) - waiting.Where(w => w.Id == called).Select(w => w.Threat).FirstOrDefault()) - 0.05;
            default:
                return 0.04;
        }
    }

    // The Holy Diesel Engine: +2 DICE for the best Dash found, for a BLOOD MARKER when it Dashes.
    private void Engine(MatchState state, ModelState model, List<(Command Command, double? Value)> tried)
    {
        var engine = new UseRite(_seat, model.Id, Rites.DieselEngine);
        if (TurnSequence.Check(state, engine) is not null || tried.Where(t => t.Command is DashModel).Max(t => t.Value) is not { } dash)
        {
            return;
        }
        var stay = _value.Of(state with { ActiveModel = null });
        double Chance(int more) => Odds.AtLeast(SuccessRoll.SuccessFrom, TurnSequence.DashDice(state, model.Id) + more - Math.Min(1, model.Markers));
        var end = stay + (dash - stay) / Chance(0);
        tried.Add((engine, stay + Chance(2) * (end - stay) - Odds.MarkerWorth));
    }

    // Charges are weighed without the rules' route planner (it is by far the slowest question to ask): how far it is on
    // foot against Movement and a die, and what the model could do once there. One the rules refuse is passed over.
    private void Charges(MatchState state, ModelState model, ModelProfile profile, List<(Command, double?)> tried)
    {
        if ((state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat | ActionsTaken.Shoot)) != 0 || !profile.CanMakeMeleeAttack)
        {
            return;
        }
        var body = ModelBody.Of(state, model);
        var from = model.Position!.Value;
        var targets = state.Models.Where(m => m.Seat != _seat && m.Position is not null && m.Status != ModelStatus.OutOfAction)
            .Select(m => (Model: m, Gap: Measure.Gap(body, ModelBody.Of(state, m)).Thousandths / 1000.0)).OrderBy(t => t.Gap).ThenBy(t => t.Model.Id.Value, StringComparer.Ordinal).ToList();
        if (targets.Count == 0 || targets[0].Gap <= 1)
        {
            return;
        }
        var after = state with { Actions = state.Actions | ActionsTaken.Charge };
        foreach (var (target, gap) in targets.TakeWhile(t => t.Gap <= 12).Take(4))
        {
            if (target.Hidden || !_value.Sees(state, model, target))
            {
                continue;
            }
            var at = target.Position!.Value;
            var line = Leg(from, at);
            var round = Math.Max(0, _value.Field(Around(at)).From(from) - line / 1000 * 1.08);
            var need = gap + round - (profile.ChargeOfHatred ? 12 : RiteRules.MovementOf(state, model.Id).Thousandths / 1000.0) / (state.MovementHalved ? 2 : 1);
            var reached = need <= 0 ? 1 : profile.NoChargeBonus || need > 6 ? 0 : (7 - Math.Ceiling(need)) / 6;
            if (reached <= 0)
            {
                continue;
            }
            Point2 Towards(double inches) => At(from.X.Thousandths + (long)((at.X.Thousandths - from.X.Thousandths) * inches * 1000 / line), from.Y.Thousandths + (long)((at.Y.Thousandths - from.Y.Thousandths) * inches * 1000 / line));
            var there = _value.Of(With(after, model with { Position = Towards(gap), Hidden = false, DugInAt = null }));
            var shortOf = reached >= 1 ? 0 : _value.Of(With(after, model with { Position = Towards(Math.Max(0, gap - 2)), Hidden = false, DugInAt = null }) with { ActiveModel = null });
            tried.Add((new ChargeModel(_seat, model.Id, target.Id), reached * there + (1 - reached) * shortOf));
        }
    }

    // The table square a point is in.
    private static Rect Around(Point2 at)
    {
        var (x, y) = (at.X.Thousandths / 1000 * 1000, at.Y.Thousandths / 1000 * 1000);
        return new Rect(At(x + 1, y + 1), At(x + 999, y + 999));
    }

    private IEnumerable<Command> Attacks(MatchState state, ModelState model, ModelProfile profile, MeleeAttackSlot? going)
    {
        var body = ModelBody.Of(state, model);
        var targets = state.Models.Where(m => m.Seat != _seat && m.Position is not null && m.Status != ModelStatus.OutOfAction)
            .Select(m => (Model: m, Gap: Measure.Gap(body, ModelBody.Of(state, m)).Thousandths / 1000.0)).OrderBy(t => t.Gap).ThenBy(t => t.Model.Id.Value, StringComparer.Ordinal).ToList();
        foreach (var (target, gap) in targets.TakeWhile(t => t.Gap <= 1))
        {
            for (var weapon = 0; weapon < Math.Max(1, profile.Weapons(AttackKind.Melee)); weapon++)
            {
                if (going is null ? !ActionLimits.FightTaken(state, model.Id, weapon) : going.Weapon == weapon)
                {
                    yield return new FightModel(_seat, model.Id, target.Id) { Weapon = weapon };
                }
            }
        }
        // An AUTOMATIC weapon's attacks still to come are the same ACTION (the rules say with which weapon, at whom).
        if (state.Actions.HasFlag(ActionsTaken.Shoot) && state.Volley is null)
        {
            yield break;
        }
        foreach (var shot in Shots(state, model, profile, targets.Select(t => t.Model)).Take(10))
        {
            yield return shot;
        }
        foreach (var weapon in new[] { 0, 1, ModelProfile.GrenadeWeapon, ModelProfile.InfernoWeapon, ModelProfile.InfernoWeapon + 1, ModelProfile.InfernoWeapon + 2 })
        {
            if (profile.Has(AttackKind.Ranged, weapon) && !profile.Flames(weapon)
                && RiteRules.Drive(state, model.Id, profile.Using(AttackKind.Ranged, weapon)) is { RangedWeaponBlast: > 0 } gun)
            {
                var within = (gun.RangedRange.Thousandths / 1000.0) + gun.RangedWeaponBlast;
                foreach (var shot in BlastPoints(state, model.Id, weapon, gun.RangedWeaponBlast, [.. targets.Where(t => t.Gap <= within).Take(8).Select(t => t.Model.Position!.Value)]))
                {
                    yield return shot;
                }
            }
        }
    }

    // Shoot ACTIONs at a model (the Flame Cannon's line is aimed where it stands), nearest targets first.
    private IEnumerable<Command> Shots(MatchState state, ModelState model, ModelProfile profile, IEnumerable<ModelState> targets)
    {
        var works = HuntForHeroes.Is(state.Setup) || ArmouredTrain.Is(state.Setup);
        foreach (var target in targets)
        {
            for (var weapon = 0; weapon <= ModelProfile.EmplacementWeapon; weapon++)
            {
                if (ModelProfile.IsWorks(weapon) ? !works : weapon > ModelProfile.GrenadeWeapon || !profile.Has(AttackKind.Ranged, weapon))
                {
                    continue;
                }
                Command shot = profile.Flames(weapon) ? new ShootPoint(_seat, model.Id, target.Position!.Value) { Weapon = weapon } : new Shoot(_seat, model.Id, target.Id) { Weapon = weapon };
                if (TurnSequence.Check(state, shot) is null)
                {
                    yield return shot;
                }
            }
        }
    }

    // A BLAST aimed at a point (U105): on an enemy, halfway between two that one blast could catch, and the radius off
    // each. The few that catch the most of the enemy, never more of its own than that, and only what the rules accept;
    // points that catch the same models are one choice.
    private IEnumerable<Command> BlastPoints(MatchState state, ModelId shooter, int weapon, int radius, Point2[] enemies)
    {
        var reach = radius * 1000L;
        var points = new List<Point2>(enemies);
        for (var i = 0; i < enemies.Length; i++)
        {
            for (var j = i + 1; j < enemies.Length; j++)
            {
                if (Leg(enemies[i], enemies[j]) <= 2 * reach + 2000)
                {
                    points.Add(At((enemies[i].X.Thousandths + enemies[j].X.Thousandths) / 2, (enemies[i].Y.Thousandths + enemies[j].Y.Thousandths) / 2));
                }
            }
        }
        foreach (var at in enemies)
        {
            points.AddRange(Directions.Where((_, i) => i % 2 == 0).Select(d => At(at.X.Thousandths + reach * d.X / 1000, at.Y.Thousandths + reach * d.Y / 1000)));
        }
        var ranked = points.Distinct()
            .Select(at => (At: at, Hit: TurnSequence.BlastHitsAt(state, shooter, at, weapon)))
            .Select(p => (p.At, p.Hit, Enemies: p.Hit.Count(id => state.FindModel(id)!.Seat != _seat)))
            .Where(p => p.Enemies > 0 && 2 * p.Enemies >= p.Hit.Count)
            .OrderByDescending(p => 2 * p.Enemies - p.Hit.Count).ThenByDescending(p => p.Enemies)
            .ThenBy(p => TurnSequence.CheckPoint(state, shooter, p.At, weapon).LongRange);
        var offered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (at, hit, _) in ranked)
        {
            var caught = string.Join(',', hit.Select(id => id.Value));
            var shot = new ShootPoint(_seat, shooter, at) { Weapon = weapon };
            if (!offered.Contains(caught) && TurnSequence.Check(state, shot) is null)
            {
                offered.Add(caught);
                yield return shot;
                if (offered.Count == 3)
                {
                    yield break;
                }
            }
        }
    }

    // Everything else the plain bot knows how to do (scenario ACTIONS, abilities, spells), without its moves and attacks.
    private IEnumerable<Command> Special(MatchState state, ModelState model, bool fighting)
    {
        if (ArmouredTrain.Is(state.Setup))
        {
            yield return new TakeSelfAction(_seat, model.Id, SelfActionKind.DrawSupplies);
        }
        foreach (var spell in Hexes(state, model))
        {
            yield return spell;
        }
        foreach (var command in _plain.Propose(state))
        {
            switch (command)
            {
                case FightModel { Weapon: <= 1 } when fighting:
                    continue;
                case MoveModel or DashModel or RetreatModel or ChargeModel or EndActivation or FightModel { Weapon: <= 1 } or Shoot { Weapon: < ModelProfile.InfernoWeapon or > ModelProfile.InfernoWeapon + 2 and not ModelProfile.WordWeapon } or ShootPoint:
                    yield break;
                default:
                    yield return command;
                    break;
            }
        }
    }

    // The Court's spells the plain bot leaves alone, nearest models first (the rules refuse what is out of reach or unpaid).
    private IEnumerable<Command> Hexes(MatchState state, ModelState model)
    {
        var profile = state.Setup!.ProfileOf(model.Id)!;
        if (profile.CharmOfAcedia)
        {
            yield return new CastHex(_seat, model.Id, SpellKind.CharmOfAcedia, model.Id);
        }
        if (profile.CallOfTheFlesh)
        {
            yield return new CastHex(_seat, model.Id, SpellKind.CallOfTheFlesh, model.Id, 2);
        }
        if (profile.Perks.HasFlag(Perks.Gluttonous))
        {
            foreach (var spell in state.Models.Where(m => m.Seat != _seat && m.Position is not null).SelectMany(m => state.Setup.ProfileOf(m.Id)!.KitPieces().Select(k => new CastHex(_seat, model.Id, SpellKind.UncaringGluttony, m.Id, 2) { Piece = k.Id })).Where(c => TurnSequence.Check(state, c) is null))
            {
                yield return spell;
            }
        }
        if (!profile.LightOfSamael && !profile.CovetedPosition && !profile.StealsMarkers)
        {
            yield break;
        }
        foreach (var other in state.Models.Where(m => m.Id != model.Id && m.Position is not null && m.Status != ModelStatus.OutOfAction).OrderBy(m => Leg(model.Position!.Value, m.Position!.Value)).ThenBy(m => m.Id.Value, StringComparer.Ordinal))
        {
            foreach (var spell in new[] { new CastHex(_seat, model.Id, SpellKind.LightOfSamael, other.Id, 2), new CastHex(_seat, model.Id, SpellKind.CovetedPosition, other.Id, 2), new CastHex(_seat, model.Id, SpellKind.WhatIsYours, other.Id) })
            {
                if ((spell.Spell != SpellKind.LightOfSamael || other.Seat != _seat) && TurnSequence.Check(state, spell) is null)
                {
                    yield return spell;
                }
            }
        }
    }

    // ---- moves ----

    private void Moves(MatchState state, ModelState model, ModelProfile profile, List<(Command, double?)> tried)
    {
        var from = model.Position!.Value;
        // An Unstoppable model walks on from enemies that cannot hold it.
        var engaged = NearestEnemy(state, model) <= 1 && !PerkRules.Unheld(state, model);
        var moves = new List<(bool Dash, Func<ImmutableArray<Point2>, Command> Make)>();
        if (engaged)
        {
            if ((state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat)) == 0)
            {
                Retreats(state, model, profile, tried);
            }
            return;
        }
        if (!state.Actions.HasFlag(ActionsTaken.Move))
        {
            moves.Add((false, path => new MoveModel(_seat, model.Id, path)));
        }
        if (!state.Actions.HasFlag(ActionsTaken.Dash))
        {
            moves.Add((true, path => new DashModel(_seat, model.Id, path)));
        }
        if (moves.Count == 0)
        {
            return;
        }
        // The ways are the same for a Move and a Dash; so are the places they end.
        var allowance = RiteRules.MovementOf(state, model.Id).Thousandths / (state.MovementHalved ? 2 : 1);
        var ends = new Dictionary<Point2, double>();
        var stay = _value.Of(state with { ActiveModel = null });
        var chance = Odds.AtLeast(SuccessRoll.SuccessFrom, TurnSequence.DashDice(state, model.Id) - Math.Min(1, model.Markers));
        var ways = Ways(state, model, profile, from, allowance);
        var burns = RiteRules.BoostOf(state, model.Id).HasFlag(Boosts.Fired) ? Odds.MarkerWorth : 0; // the engine's price
        foreach (var (dash, make) in moves)
        {
            var seen = new HashSet<Point2>();
            foreach (var options in ways)
            {
                foreach (var path in options)
                {
                    if (seen.Contains(path[^1]))
                    {
                        break;
                    }
                    var command = make(path);
                    if (TurnSequence.Check(state, command) is not null)
                    {
                        continue;
                    }
                    seen.Add(path[^1]);
                    var stops = TurnSequence.MineStops(state, model.Id, path).Length;
                    var after = state with { Actions = state.Actions | (dash ? ActionsTaken.Dash : ActionsTaken.Move) };
                    var end = _value.Of(With(after, model with { Position = path[^1], Hidden = false, DugInAt = null, Under = TurnSequence.UnderAt(state, model, path[^1]) })) - 0.4 * stops;
                    tried.Add((command, dash ? chance * end + (1 - chance) * stay - 0.02 - burns : end));
                    break;
                }
            }
            // Ladders, climbs and jumps carry dice of their own.
            var table = TurnSequence.TableNow(state)!;
            if (table.Terrain.Any(t => t.IsTower))
            {
                foreach (var path in Bot.JumpPaths(table, from, profile.FarRadius).Concat(Bot.ClimbPaths(table, from, profile.FarRadius)).Where(p => Leg(from, p[0]) <= allowance).Take(12))
                {
                    var command = make(path);
                    tried.Add((command, Try(state, command, 6)));
                }
            }
        }
        // Onto the Dragon.
        if (DragonHunt.Present(state) && moves[0].Make([state.Dragon!.At]) is var onto && Leg(from, state.Dragon.At) <= allowance)
        {
            tried.Add((onto, Try(state, onto, 6)));
        }
    }

    private static double Leg(Point2 a, Point2 b)
    {
        double dx = a.X.Thousandths - b.X.Thousandths, dy = a.Y.Thousandths - b.Y.Thousandths;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    // Places to end a move, each with the paths to try in turn: all round at three lengths, and along the way on foot to
    // each of the scenario's places and to the nearest enemy.
    private List<List<ImmutableArray<Point2>>> Ways(MatchState state, ModelState model, ModelProfile profile, Point2 from, long allowance)
    {
        var field = state.Setup!.Scenario!.Battlefield;
        var radius = profile.SideRadius.Thousandths;
        var ways = new List<List<ImmutableArray<Point2>>>();
        long X(double x) => Math.Clamp((long)x, radius, field.Width.Thousandths - radius);
        long Y(double y) => Math.Clamp((long)y, radius, field.Height.Thousandths - radius);
        var goals = _value.Goals(state).Where(g => (g.For ?? _seat) == _seat && g.Who?.Invoke(model) != false)
            .Select(g => (g.Area, g.Reach)).Distinct().Select(g => (g.Area, g.Reach, Far: _value.Field(g.Area).From(from))).OrderBy(g => g.Far).Take(4).ToList();
        foreach (var (area, reach, _) in goals)
        {
            // The nearest spot from which it counts: on the place, or beside it.
            var beside = reach > 0 ? radius + reach * 500 : -600;
            var spot = At(
                X(Between(from.X.Thousandths, area.Min.X.Thousandths - beside, area.Max.X.Thousandths + beside)),
                Y(Between(from.Y.Thousandths, area.Min.Y.Thousandths - beside, area.Max.Y.Thousandths + beside)));
            if (Leg(from, spot) is > 100 and var far && far <= allowance)
            {
                ways.Add([[spot]]);
            }
            Along(area);
        }
        if (state.Models.Where(m => m.Seat != _seat && m.Position is not null).OrderBy(m => Leg(from, m.Position!.Value)).ThenBy(m => m.Id.Value, StringComparer.Ordinal).FirstOrDefault() is { } enemy)
        {
            Along(Around(enemy.Position!.Value));
        }
        // The nearest fire steps (U237), to shoot from.
        foreach (var step in field.Terrain.Where(field.IsFireStep).Select(t => t.Footprint.Bounds)
            .Select(b => At((b.Min.X.Thousandths + b.Max.X.Thousandths) / 2, (b.Min.Y.Thousandths + b.Max.Y.Thousandths) / 2))
            .Where(p => Leg(from, p) is > 100 and var far && far <= allowance).OrderBy(p => Leg(from, p)).Take(2))
        {
            ways.Add([[step]]);
        }
        // A load goes off by the nearer edge.
        if (FromBelow.Carried(state, model.Id) > 0 || ArmouredTrain.CarriedBy(state, model.Id) is not null)
        {
            foreach (var x in new[] { radius, field.Width.Thousandths - radius })
            {
                var edge = Math.Abs(x - from.X.Thousandths) <= allowance ? x : from.X.Thousandths + Math.Sign(x - from.X.Thousandths) * allowance;
                foreach (var turn in new[] { 0, 1500, -1500, 3000, -3000 })
                {
                    ways.Add([[At(edge, Y(from.Y.Thousandths + turn))]]);
                }
            }
        }
        foreach (var share in new[] { 990, 620, 300 })
        {
            foreach (var (dx, dy) in Directions)
            {
                var end = At(X(from.X.Thousandths + allowance * share / 1000 * dx / 1000), Y(from.Y.Thousandths + allowance * share / 1000 * dy / 1000));
                if (end != from)
                {
                    ways.Add([[end]]);
                }
            }
        }
        return ways;

        void Along(Rect area)
        {
            var route = _value.Field(area).Route(from, allowance / 1000.0);
            var options = new List<ImmutableArray<Point2>>();
            foreach (var end in new[] { route.Count - 1, route.Count - 2, route.Count - 3 }.Where(i => i >= 0))
            {
                options.Add([route[end]]);
                foreach (var mid in new[] { end / 2, end / 3, end * 2 / 3 }.Distinct().Where(m => m < end))
                {
                    options.Add([route[mid], route[end]]);
                }
            }
            if (options.Count > 0)
            {
                ways.Add(options);
            }
        }
    }

    private static double Between(double v, double min, double max) => min > max ? (min + max) / 2 : Math.Clamp(v, min, max);

    private void Retreats(MatchState state, ModelState model, ModelProfile profile, List<(Command, double?)> tried)
    {
        var from = model.Position!.Value;
        var allowance = RiteRules.MovementOf(state, model.Id).Thousandths / (state.MovementHalved ? 2 : 1);
        var after = state with { Actions = state.Actions | ActionsTaken.Retreat };
        var ways = Directions.Select(d => At(from.X.Thousandths + allowance * 99 / 100 * d.X / 1000, from.Y.Thousandths + allowance * 99 / 100 * d.Y / 1000))
            .Where(p => p.X >= Length.Zero && p.Y >= Length.Zero)
            .Select(p => new RetreatModel(_seat, model.Id, [p])).Where(c => TurnSequence.Check(state, c) is null)
            .Select(c => (Command: c, Value: _value.Of(With(after, model with { Position = c.Path[0] })))).OrderByDescending(c => c.Value).Take(3).ToList();
        foreach (var (command, _) in ways)
        {
            tried.Add((command, Try(state, command, 6)));
        }
    }
}
