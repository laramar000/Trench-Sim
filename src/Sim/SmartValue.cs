using Rules.Core;
using Rules.Core.Dice;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Sim;

// How good a state is for one seat, in "models" (an average model alive is worth about 1): Victory Points held and to
// come, what each side has left, what each side threatens next, and the scenario's own goals. It reads only what the seat
// may know: the opponent's secret picks and the duds are never looked at.
internal sealed class SmartValue(Seat me)
{
    private const double VictoryPoint = 0.5;
    private const double Later = 0.38;     // an attack a model could make when it next activates
    private const double Now = 0.9;        // an attack the active model can still make
    private const double ChargeOdds = 0.75;

    private readonly Dictionary<(ModelId, Point2, ModelId, Point2, int), (bool Sees, bool Cover, bool Elevated)> _sights = [];
    private readonly Dictionary<Rect, WalkField> _fields = [];
    private Battlefield? _table;
    private MatchSetup? _setup;
    private const double Winning = 3;
    private bool _open;
    private double _averageCost;

    // A place worth going to. Control: shared out by who has more there; otherwise a visit is enough.
    public sealed record Goal(Rect Area, double Reach, double Points, bool Control, Seat? For = null, Func<ModelState, bool>? Who = null)
    {
        public Point2 Centre => new(Length.FromThousandths((Area.Min.X.Thousandths + Area.Max.X.Thousandths) / 2), Length.FromThousandths((Area.Min.Y.Thousandths + Area.Max.Y.Thousandths) / 2));
    }

    public double Of(MatchState state)
    {
        if (state.Phase == Phase.Ended && state.Outcome is { } outcome)
        {
            return (outcome.Winner == me ? 100 : outcome.Winner is null ? 0 : -100) + VictoryPoint * Lead(state);
        }
        Look(state);
        var limit = Math.Max(1, state.FinalTurn);
        var left = Math.Max(0.0, limit - state.Turn);
        // With no places to hold, the fight itself is the match.
        var alive = _open ? 1.2 : 0.45 + 0.75 * left / limit;
        var value = VictoryPoint * Lead(state);
        foreach (var model in state.Models)
        {
            value += Side(model.Seat) * alive * Worth(state, model) * Health(state, model);
        }
        value += Morale(state, me) - Morale(state, me.Opponent());
        value += Scenario(state, left);
        value += Attacks(state, me) - Attacks(state, me.Opponent());
        return value;
    }

    private double Lead(MatchState state) => state.SeatFor(me).VictoryPoints - state.SeatFor(me.Opponent()).VictoryPoints;

    private double Side(Seat seat) => seat == me ? 1 : -1;

    private void Look(MatchState state)
    {
        var table = TurnSequence.TableNow(state);
        if (!ReferenceEquals(table, _table) || _sights.Count > 30_000)
        {
            _table = table;
            _sights.Clear();
        }
        if (!ReferenceEquals(_setup, state.Setup))
        {
            _setup = state.Setup;
            _open = FieldsOfGlory.Is(_setup) || GreatWar.Is(_setup);
            _fields.Clear();
            _averageCost = state.Setup!.Models.Average(m => Cost(m.Profile!));
        }
    }

    private static double Cost(ModelProfile p) => p.CostDucats + 25 * p.CostGlory;

    private double Worth(MatchState state, ModelState model)
    {
        var worth = _averageCost <= 0 ? 1 : Math.Clamp(Cost(state.Setup!.ProfileOf(model.Id)!) / _averageCost, 0.45, 2.5);
        // Hunt for Heroes: this seat's own secret Marks and Asset.
        var seat = state.SeatFor(me);
        if (!seat.Marks.IsDefaultOrEmpty && seat.Marks.Contains(model.Id))
        {
            worth += HuntForHeroes.MarkPoints * VictoryPoint;
        }
        return seat.Asset == model.Id ? worth + HuntForHeroes.AssetPoints * VictoryPoint : worth;
    }

    private static double Health(MatchState state, ModelState model) => model.Status switch
    {
        ModelStatus.OutOfAction => ArmouredTrain.Escaped(state, model.Id) ? 0.8 : 0,
        ModelStatus.Down => 1 - Odds.DownWorth,
        _ => 1.0,
    } * (1 - Odds.MarkerWorth * Math.Min(6, model.Markers)) + 0.05 * Math.Min(3, model.BlessingMarkers) + 0.03 * Math.Min(3, model.SinMarkers);

    // Half a warband down means Morale Checks, and a second failure loses the match.
    private static double Morale(MatchState state, Seat seat)
    {
        if (GreatWar.Is(state.Setup) || RelicHunt.Is(state.Setup))
        {
            return 0;
        }
        var (all, down) = (0, 0);
        foreach (var model in state.Models)
        {
            if (model.Seat == seat)
            {
                all++;
                down += model.Status == ModelStatus.Standing ? 0 : 1;
            }
        }
        return -(2 * down >= all ? 0.8 : 0) - (state.SeatFor(seat).Shaken ? 1.2 : 0);
    }

    // ---- attacks ----

    // What the seat's models threaten: each its best attack from where it stands.
    private double Attacks(MatchState state, Seat seat)
    {
        var sum = 0.0;
        foreach (var model in state.Models)
        {
            if (model.Seat == seat && model.Position is not null && model.Status != ModelStatus.OutOfAction)
            {
                sum += Threat(state, model);
            }
        }
        return sum;
    }

    public double Threat(MatchState state, ModelState model)
    {
        Look(state);
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var active = state.ActiveModel == model.Id;
        var from = ModelBody.Of(state, model);
        double best = 0, nearest = 99;
        var engaged = false;
        foreach (var target in state.Models)
        {
            if (target.Seat != model.Seat && target.Position is not null && target.Status != ModelStatus.OutOfAction && Gap(from, state, target) <= 1)
            {
                engaged = true;
                break;
            }
        }
        foreach (var target in state.Models)
        {
            if (target.Seat == model.Seat || target.Position is null || target.Status == ModelStatus.OutOfAction)
            {
                continue;
            }
            var gap = Gap(from, state, target);
            nearest = Math.Min(nearest, gap);
            var worth = Worth(state, target);
            var next = Math.Max(Shot(state, model, profile, from, target, gap, engaged, false), Blow(state, model, profile, target, gap, engaged, false)) * worth;
            // One activated already waits for next Turn, when much may have changed.
            var chance = model.Status == ModelStatus.Down ? 0.6 : 1;
            best = Math.Max(best, next * chance * (model.ActivatedThisTurn && !active ? 0.7 : 1) * (state.Turn >= state.FinalTurn && (model.ActivatedThisTurn || active) ? 0 : 1) * Later);
            if (active)
            {
                best = Math.Max(best, Math.Max(Shot(state, model, profile, from, target, gap, engaged, true), Blow(state, model, profile, target, gap, engaged, true)) * worth * Now);
            }
        }
        // A model with nothing in reach wants to be nearer the enemy.
        return nearest == 99 ? best : best - (_open ? 0.02 : profile.HasRangedWeapon || profile.CanMakeMeleeAttack ? 0.004 : 0.0015) * nearest;
    }

    private static double Gap(ModelBody from, MatchState state, ModelState target) => Measure.Gap(from, ModelBody.Of(state, target)).Thousandths / 1000.0;

    private double Shot(MatchState state, ModelState model, ModelProfile profile, ModelBody from, ModelState target, double gap, bool engaged, bool now)
    {
        if ((!profile.HasRangedWeapon && profile.Rites == Rites.None) || target.Hidden)
        {
            return 0;
        }
        var best = 0.0;
        for (var weapon = 0; weapon <= ModelProfile.WordWeapon; weapon++)
        {
            // Its guns and grenades, and an attack that is an ACTION of its own (Word), which being engaged does not stop.
            var word = weapon == ModelProfile.WordWeapon;
            if ((weapon > ModelProfile.GrenadeWeapon && !word) || (engaged && !word) || !profile.Has(AttackKind.Ranged, weapon)
                || (now && (word ? state.Actions.HasFlag(ActionsTaken.Word) : ActionLimits.ShootTaken(state, weapon) || ActionLimits.ShootExcluded(state, model.Id, weapon) is not null)))
            {
                continue;
            }
            var gun = now && !word ? RiteRules.Drive(state, model.Id, profile.Using(AttackKind.Ranged, weapon)) : profile.Using(AttackKind.Ranged, weapon);
            var range = gun.RangedRange.Thousandths / 1000.0 / (HuntForHeroes.Foggy(state) ? 2 : 1);
            if (gap > range + (now ? 0 : profile.Movement.Thousandths / 1000.0))
            {
                continue;
            }
            var sight = See(state, from, target);
            // Out of sight or range now: it may still move first (not a HEAVY gun).
            var ready = (sight.Sees || gun.RangedWeaponKeywords.HasFlag(WeaponKeywords.Unseen)) && gap <= range;
            var later = gun.RangedWeaponKeywords.HasFlag(WeaponKeywords.Heavy) && !profile.Traits.HasFlag(ModelTraits.NegateHeavy) ? 0 : 0.45;
            if (now && !ready)
            {
                continue;
            }
            var (bonus, penalty, carried) = AttackDice.Shot(gun, gap > range / 2, sight.Sees ? sight.Cover || TurnSequence.HasCover(state, target.Id) : true, sight.Sees && sight.Elevated,
                state.Setup!.ProfileOf(target.Id), aim: now ? TurnSequence.AimedDice(state, model.Id) : 0);
            var dodges = word ? 0 : Odds.Dodges(state.Setup.ProfileOf(target.Id)!, AttackKind.Ranged);
            var worth = Odds.Attack(gun, state.Setup.ProfileOf(target.Id)!, AttackKind.Ranged, bonus - penalty - dodges - Math.Min(2, model.Markers), carried, target.Status == ModelStatus.Down, target.Markers);
            if (gun.RangedWeaponBlast > 0)
            {
                worth *= 1.3;
            }
            // AUTOMATIC: each further attack is worth what the ones before it have left.
            var shots = now && state.Volley is { } volley && volley.Weapon == weapon ? volley.Left : PerkRules.Shots(gun.RangedWeaponKeywords);
            if (shots > 1)
            {
                worth = 1 - Math.Pow(1 - Math.Min(0.95, worth), shots);
            }
            best = Math.Max(best, worth * (ready ? 1 : later));
        }
        return best;
    }

    private double Blow(MatchState state, ModelState model, ModelProfile profile, ModelState target, double gap, bool engaged, bool now)
    {
        if (!profile.CanMakeMeleeAttack)
        {
            return 0;
        }
        var reach = 1.0;
        if (gap > 1)
        {
            // A charge: Movement and about half a die, at most 12".
            const ActionsTaken no = ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat | ActionsTaken.Shoot | ActionsTaken.Fight;
            if (engaged || target.Hidden || gap > 12 || (now && (state.Actions & no) != 0))
            {
                return 0;
            }
            var move = profile.ChargeOfHatred ? 12 : (now ? RiteRules.MovementOf(state, model.Id) : profile.Movement).Thousandths / 1000.0 * (now && state.MovementHalved ? 0.5 : 1);
            var need = gap - move;
            reach = need <= 0 ? ChargeOdds : need >= 6 || profile.NoChargeBonus ? 0 : ChargeOdds * (6 - need) / 6;
            if (reach <= 0)
            {
                return 0;
            }
        }
        else if (now && (ActionLimits.FightTaken(state, model.Id, 0) && (profile.Weapons(AttackKind.Melee) < 2 || ActionLimits.FightTaken(state, model.Id, 1)) || (state.Actions.HasFlag(ActionsTaken.Shoot) && !profile.RangedWeaponKeywords.HasFlag(WeaponKeywords.Assault))))
        {
            return 0;
        }
        var other = state.Setup!.ProfileOf(target.Id)!;
        var sum = 0.0;
        for (var weapon = 0; weapon < profile.Weapons(AttackKind.Melee); weapon++)
        {
            var arm = profile.Using(AttackKind.Melee, weapon);
            var dice = AttackDice.OwnDice(arm, AttackKind.Melee) - (AttackDice.Fears(profile, other) ? 1 : 0) - (weapon > 0 ? 1 : 0)
                - Odds.Dodges(other, AttackKind.Melee) - (HuntForHeroes.Muddy(state) ? HuntForHeroes.MudPenalty : 0) - Math.Min(2, model.Markers);
            sum += Odds.Attack(arm, other, AttackKind.Melee, dice, 0, target.Status == ModelStatus.Down, target.Markers) * profile.MeleeAttacksWith(weapon);
        }
        return Math.Min(1, sum) * reach;
    }

    public bool Sees(MatchState state, ModelState model, ModelState target)
    {
        Look(state);
        return See(state, ModelBody.Of(state, model), target).Sees;
    }

    private (bool Sees, bool Cover, bool Elevated) See(MatchState state, ModelBody from, ModelState target)
    {
        var to = ModelBody.Of(state, target);
        var key = (new ModelId(from.Id), from.Centre, target.Id, to.Centre, (from.Under ? 1 : 0) + (to.Under ? 2 : 0));
        if (!_sights.TryGetValue(key, out var seen))
        {
            var cover = Cover.Of(_table!, from, to);
            seen = (cover.Sight.Visibility != Visibility.None, cover.InCover, SightHeights.IsElevated(_table!, from, to));
            _sights[key] = seen;
        }
        return seen;
    }

    // ---- the scenario ----

    // Inches on foot, a little guide: how near is this place, as a share (1 there, a half one move away, a fifth two away).
    private double Nearness(MatchState state, ModelState model, Goal goal)
    {
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var far = Math.Max(0, Field(goal.Area).From(model.Position!.Value) - goal.Reach) / Math.Max(1, profile.Movement.Thousandths / 1000.0);
        return 1 / (1 + far * far * (far < 1 ? 1 : 1.2)) * (model.Status == ModelStatus.Down ? 0.6 : 1);
    }

    public WalkField Field(Rect area)
    {
        if (!_fields.TryGetValue(area, out var field))
        {
            // Squares round the models come and go; the scenario's own places are few.
            if (_fields.Count > 400)
            {
                _fields.Clear();
            }
            _fields[area] = field = WalkField.To(_setup!.Scenario!.Battlefield, area);
        }
        return field;
    }

    private double Scenario(MatchState state, double left)
    {
        var value = 0.0;
        var turnShare = TurnShare(state);
        foreach (var goal in Goals(state))
        {
            if (goal.Control)
            {
                double mine = 0, theirs = 0;
                foreach (var model in state.Models)
                {
                    if (model.Position is null || model.Status == ModelStatus.OutOfAction)
                    {
                        continue;
                    }
                    var near = Nearness(state, model, goal);
                    if (model.Seat == me)
                    {
                        mine += near * near;
                    }
                    else
                    {
                        theirs += near * near;
                    }
                }
                value += VictoryPoint * goal.Points * (left + 0.5 * (1 - turnShare)) * (mine - theirs) / (mine + theirs + 0.35);
            }
            else
            {
                var side = goal.For is { } only ? [only] : new[] { me, me.Opponent() };
                foreach (var seat in side)
                {
                    var missed = 1.0;
                    foreach (var model in state.Models)
                    {
                        if (model.Seat == seat && model.Position is not null && model.Status != ModelStatus.OutOfAction && goal.Who?.Invoke(model) != false)
                        {
                            missed *= 1 - 0.8 * Nearness(state, model, goal);
                        }
                    }
                    value += Side(seat) * VictoryPoint * goal.Points * (1 - missed);
                }
            }
        }
        var now = ScoredNow(state);
        var held = Held(state);
        // Late in the match who leads matters more than by how much.
        var done = 1 - (left + 0.5 * (1 - turnShare)) / Math.Max(1, state.FinalTurn);
        var lead = Lead(state) + now + held / VictoryPoint;
        return value + VictoryPoint * (0.5 + 0.5 * turnShare) * now + held + Winning * done * done * lead / (Math.Abs(lead) + 1);
    }

    // How much of this Turn's activations are over.
    private static double TurnShare(MatchState state)
    {
        int done = 0, all = 0;
        foreach (var model in state.Models)
        {
            if (model.Status != ModelStatus.OutOfAction && model.Deployed)
            {
                all++;
                done += model.ActivatedThisTurn ? 1 : 0;
            }
        }
        return all == 0 ? 0 : (double)done / all;
    }

    // Victory Points this seat leads by if the Turn ended now (not yet in the seats' totals).
    private double ScoredNow(MatchState state)
    {
        var setup = state.Setup!;
        if (state.Turn == 0 || state.ScoredTurn >= state.Turn)
        {
            return 0;
        }
        if (HuntForHeroes.Is(setup))
        {
            return HuntForHeroes.TurnPoints(state, me) - HuntForHeroes.TurnPoints(state, me.Opponent());
        }
        if (RelicHunt.Is(setup))
        {
            return 0; // claims are certain: Held
        }
        if (TrenchWarfare.Rules(setup) && state.Attacker is { } attacker)
        {
            var lead = TrenchScores.Now(state).Sum(t => t.AttackerPoints - t.DefenderPoints);
            return attacker == me ? lead : -lead;
        }
        return setup.Scenario!.ObjectiveIds.Sum(id => Objectives.ControllerNow(state, id) is { } owner ? Side(owner) * Objectives.PointsPerObjective : 0);
    }

    // Points scored only later, for what is held or done already.
    private double Held(MatchState state)
    {
        var value = 0.0;
        if (state.Raid is { Scored: false, Caches.IsEmpty: false } raid)
        {
            var (attack, defend) = SupplyRaid.EndPoints(raid);
            value += (raid.Attacker == me ? 1 : -1) * (attack - defend);
        }
        if (RelicHunt.Is(state.Setup) && state.Turn > 0 && state.RelicsScoredTurn < state.Turn)
        {
            value += 2.4 * (RelicHunt.PointsFor(state, me) - RelicHunt.PointsFor(state, me.Opponent()));
        }
        if (DontBreathe.Is(state.Setup) && !state.BunkersScored)
        {
            var (one, two) = DontBreathe.BunkerPointsNow(state);
            value += 0.4 * (me == Seat.One ? one - two : two - one);
            if (state.Attacker is { } attacker)
            {
                value += Side(attacker) * (DontBreathe.DemolitionPoints * state.BlownThisTurn.Length + 1.6 * state.Demos.Length);
            }
        }
        foreach (var carried in state.Below?.Carried ?? [])
        {
            value += Side(state.FindModel(carried.Model)!.Seat) * carried.Count * (0.65 + 0.3 * EdgeNearness(state, carried.Model));
        }
        foreach (var model in FromBelow.Is(state.Setup) ? state.Models : [])
        {
            // Ending an activation in a live pit costs an Injury Roll; one that can still Dash out may stand in it.
            if (model.Position is not null && model.Status != ModelStatus.OutOfAction && FromBelow.InLivePit(state, model))
            {
                value -= Side(model.Seat) * (state.ActiveModel == model.Id && !state.Actions.HasFlag(ActionsTaken.Dash) ? 0.15 : 0.6);
            }
        }
        foreach (var crate in state.Train?.Carried ?? [])
        {
            value += Side(state.FindModel(crate.Model)!.Seat) * ArmouredTrain.EscapePoints * (0.55 + 0.4 * EdgeNearness(state, crate.Model));
        }
        foreach (var unlock in state.Train?.Unlocks ?? [])
        {
            value += 0.8 * Side(state.FindModel(unlock.Model)!.Seat);
        }
        if (state.Dragon is { Slain: false } dragon)
        {
            // Its wounds: whoever strikes next profits, so they count a little for whoever has more attackers left by it.
            value += 0.1 * (dragon.Markers + (dragon.Down ? 2 : 0));
        }
        return VictoryPoint * value;
    }

    private double EdgeNearness(MatchState state, ModelId id)
    {
        if (state.FindModel(id) is not { Position: { } at } model)
        {
            return 0;
        }
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var width = state.Setup.Scenario!.Battlefield.Width.Thousandths;
        var far = (Math.Min(at.X.Thousandths, width - at.X.Thousandths) - profile.BaseRadius.Thousandths) / (double)profile.Movement.Thousandths;
        return 1 / (1 + Math.Max(0, far) * 0.5);
    }

    // The places of this scenario worth going to now.
    public List<Goal> Goals(MatchState state)
    {
        var goals = new List<Goal>();
        var setup = state.Setup!;
        var scenario = setup.Scenario!;
        var terrain = scenario.Battlefield.Terrain;
        if (RelicHunt.Is(setup))
        {
            var turn = Math.Max(1, state.Turn);
            foreach (var (id, at) in RelicHunt.Active(turn))
            {
                if (!state.RelicClaims.Any(c => c.Relic == id))
                {
                    goals.Add(new(Spot(at), 1, turn >= RelicHunt.TurnLimit ? 2.4 : 1.5, false) { Who = m => m.Id == state.ActiveModel ? !state.Actions.HasFlag(ActionsTaken.ClaimRelic) : !m.ActivatedThisTurn });
                }
            }
            foreach (var (_, at) in turn < RelicHunt.TurnLimit ? RelicHunt.Active(turn + 1) : [])
            {
                goals.Add(new(Spot(at), 1, 0.7, true));
            }
            return goals;
        }
        if (SupplyRaid.Is(setup))
        {
            foreach (var cache in state.Raid?.Caches ?? [])
            {
                if (!cache.Destroyed)
                {
                    goals.Add(new(Spot(cache.At), 1.2, 2.4, false, state.Raid!.Attacker) { Who = m => setup.ProfileOf(m.Id)!.CanMakeMeleeAttack || Heavy(setup.ProfileOf(m.Id)!) });
                    goals.Add(new(Spot(cache.At), 3, 0.5, false, state.Raid.Defender));
                }
            }
            return goals;
        }
        if (FromBelow.Is(setup))
        {
            foreach (var pit in FromBelow.Pits(state))
            {
                if (FromBelow.SamplesIn(state, pit.Id) > 0)
                {
                    goals.Add(new(pit.Footprint.Bounds, 0.4, 0.5, false) { Who = m => FromBelow.Carried(state, m.Id) == 0 });
                }
            }
            foreach (var loose in state.Below?.Loose ?? [])
            {
                goals.Add(new(Spot(loose.At), 0.5, 0.5 * loose.Count, false) { Who = m => FromBelow.Carried(state, m.Id) == 0 });
            }
            return goals;
        }
        if (ArmouredTrain.Is(setup))
        {
            Func<ModelState, bool> free = m => ArmouredTrain.CarriedBy(state, m.Id) is null;
            foreach (var crate in state.Train?.Loose ?? [])
            {
                goals.Add(new(Spot(crate.At), 1.2, 1.1, false) { Who = free });
            }
            foreach (var wagon in ArmouredTrain.Wagons(state))
            {
                if (state.Train?.Unlocked.Contains(wagon.Id) != true)
                {
                    goals.Add(new(wagon.Footprint.Bounds, 1.4, 0.8, false) { Who = free });
                }
            }
            return goals;
        }
        if (DragonHunt.Is(setup))
        {
            if (DragonHunt.Present(state))
            {
                goals.Add(new(Spot(state.Dragon!.At), 3.3, 2, false));
            }
            return goals;
        }
        if (FieldsOfGlory.Is(setup))
        {
            // Trench Raider: a trench section by the enemy's zone, worth as much as three other deeds.
            foreach (var seat in state.Deeds.Done(GloriousDeed.TrenchRaider) ? [] : new[] { me, me.Opponent() })
            {
                if (state.SeatFor(seat.Opponent()).ZoneId is { } zone && scenario.Battlefield.Zone(zone)?.Area.Bounds is { } area)
                {
                    foreach (var trench in terrain.Where(t => t.IsTrench && TrenchWarfare.LengthOf(t) >= Length.FromInches(6) && Beside(t.Footprint.Bounds, area, 8000)))
                    {
                        goals.Add(new(trench.Footprint.Bounds, 0, 3, false, seat));
                    }
                }
            }
            return goals;
        }
        if (TrenchWarfare.Rules(setup))
        {
            foreach (var trench in TrenchWarfare.ScoringSections(scenario.Battlefield))
            {
                goals.Add(new(trench.Footprint.Bounds, 0, 2, true));
            }
            if (DontBreathe.Is(setup))
            {
                foreach (var bunker in DontBreathe.Bunkers(state))
                {
                    goals.Add(new(bunker.Footprint.Bounds, 1.2, 1, true));
                    if (state.Attacker is { } attacker)
                    {
                        goals.Add(new(bunker.Footprint.Bounds, 0.7, 1.2, false, attacker) { Who = m => DontBreathe.HasCharge(state, m) });
                    }
                }
            }
            return goals;
        }
        var high = HighGround.Is(setup);
        foreach (var id in scenario.ObjectiveIds)
        {
            var points = 2.0 + (high && state.SeatFor(me).Priority == id ? 1.2 : 0);
            goals.Add(new(terrain.First(t => t.Id == id).Footprint.Bounds, high || HuntForHeroes.Is(setup) ? 1.2 : 0, points, true));
        }
        return goals;
    }

    private static bool Heavy(ModelProfile p) => p.HasRangedWeapon && p.RangedWeaponKeywords.HasFlag(WeaponKeywords.Heavy);

    private static bool Beside(Rect part, Rect area, long reach) =>
        part.Min.X.Thousandths >= area.Min.X.Thousandths - reach && part.Max.X.Thousandths <= area.Max.X.Thousandths + reach
        && part.Min.Y.Thousandths >= area.Min.Y.Thousandths - reach && part.Max.Y.Thousandths <= area.Max.Y.Thousandths + reach;

    private static Rect Spot(Point2 at)
    {
        var half = Length.FromThousandths(100);
        return new Rect(new Point2(at.X - half, at.Y - half), new Point2(at.X + half, at.Y + half));
    }
}
