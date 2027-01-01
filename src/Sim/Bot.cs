using System.Collections.Immutable;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Sim;

// A deliberately simple player. It proposes commands in order of preference and the runner offers each to the rules
// until one is accepted; the rules, not the bot, decide what is legal. All of its randomness comes from one seeded
// generator and all of its geometry is integer arithmetic, so a seed always plays the same match.
public sealed class Bot(Random rng)
{
    // Sixteen directions in 22.5-degree steps as integer vectors (thousandths of a unit).
    private static readonly (int X, int Y)[] Directions =
    [
        (1000, 0), (924, 383), (707, 707), (383, 924), (0, 1000), (-383, 924), (-707, 707), (-924, 383),
        (-1000, 0), (-924, -383), (-707, -707), (-383, -924), (0, -1000), (383, -924), (707, -707), (924, -383),
    ];

    // Slightly under the allowance so a diagonal vector (a hair longer than one unit) still fits.
    private static readonly int[] Fractions = [990, 750, 500, 250];

    public IEnumerable<Command> Propose(MatchState state)
    {
        if (state.Pending is { } pending)
        {
            return Decide(state, pending);
        }
        return state.Phase switch
        {
            Phase.PreGame => [new StartMatch()],
            Phase.Deployment => Deploy(state),
            Phase.Activation when state.ActiveModel is { } active => Act(state, state.FindModel(active)!),
            Phase.Activation => TurnSequence.LegalCommands(state).OrderBy(_ => rng.Next()),
            _ => [],
        };
    }

    // ---- decisions ----

    private IEnumerable<Command> Decide(MatchState state, PendingDecision pending)
    {
        var legal = TurnSequence.LegalCommands(state);
        return pending.Kind switch
        {
            // Retreating ends the match in a loss, so do it only now and then.
            DecisionKind.FailedMorale => rng.Next(100) < 25
                ? legal.OrderByDescending(c => c is ResolveFailedMorale { Choice: MoraleFailureChoice.SoundRetreat })
                : legal.OrderByDescending(c => c is ResolveFailedMorale { Choice: MoraleFailureChoice.BecomeShaken }),
            // Most opponents take their free attacks on a retreating model.
            DecisionKind.FreeFight => rng.Next(100) < 85
                ? legal.OrderBy(c => c is FreeFight ? 0 : 1)
                : legal.OrderBy(_ => rng.Next()),
            // Trench Warfare: Mine Markers at random spots in the Mine Placement Area, 4 of them duds at random.
            DecisionKind.LayMines => RandomMines(state, pending.Seat).Concat(legal),
            // Roster stage R5k: a Talisman is there to be used.
            DecisionKind.UseTalisman => legal.OrderBy(c => c is UseTalisman ? 0 : 1),
            // Rules 1.1 (U142, U143): a Bodyguard is there to take hits; a Time Slip is taken, to the first place offered.
            DecisionKind.Bodyguard => legal.OrderBy(c => c is GuardHit ? 0 : 1),
            DecisionKind.SpendBlessings => legal.OrderByDescending(c => c is SpendBlessings b ? b.Count : 0),
            // Rules 1.1 (U150, U151): Sin Markers are taken off whenever possible; a spell offered is cast.
            DecisionKind.Perversion => legal.OrderByDescending(c => c is PervertLaw p ? p.Count : 0),
            DecisionKind.CastSpell => legal.OrderBy(c => c is CastSpell ? 0 : 1),
            // Rules 1.1 (U152, U153): the Serpent Moon with the most it can pay; a commanded Chain Fiend fights when an
            // enemy is within 1", else shoots or moves; now and then it is sacrificed.
            // Rules 1.1 (U161): reappear as near the nearest enemy as offered.
            DecisionKind.VanishTo => legal.OrderBy(c => c is VanishTo v ? NearestEnemyDistance(state, v.At) : long.MaxValue),
            DecisionKind.OracleCloak => legal.OrderBy(c => c is CloakInjury ? 0 : 1),
            // Rules 1.1 (U185): the first friend offered.
            // Rules 1.1 (U189): its shrine at the first place offered (nearest the model).
            DecisionKind.PlaceShrine => legal.OrderBy(c => c is PlaceShrine { At: null } ? 1 : 0),
            DecisionKind.ForbiddenPleasures => legal.OrderBy(c => c is GivePleasures { Target: null } ? 1 : 0),
            DecisionKind.TooProud => legal.OrderBy(c => c is StandProud ? 0 : 1),
            DecisionKind.SerpentMoon => legal.OrderByDescending(c => c is InvokeSerpentMoon m ? m.Cost : 0),
            DecisionKind.FiendOrder => legal.OrderBy(c => FiendPreference(state, c)),
            DecisionKind.TimeSlip => legal.OrderBy(c => c is SlipAway ? 0 : 1),
            // Rules 1.1 (U158): a claw move that lets it fight again first, then any move, else stay.
            // Rules 1.1 (U164): burst when it would hit more enemies than friends.
            DecisionKind.Burst => legal.OrderBy(c => c is BurstGut == GutPays(state) ? 0 : 1),
            DecisionKind.Gear => legal.OrderBy(c => c is UseGear { Use: true } && rng.Next(100) < 85 ? rng.Next(100) : 100),
            DecisionKind.DivingCharge => legal.OrderBy(c => c is DiveCharge ? 0 : 1),
            // Rules 1.1 (U149): a Temporal Assassin always splits when it can; it reappears at the first place offered.
            DecisionKind.SplitTarget => legal.OrderBy(c => c is NameSplitTarget ? 0 : 1),
            // U178: name every Mark it can, then the Asset.
            DecisionKind.HuntPicks => legal.OrderBy(c => c is ChooseMark ? 0 : 1),
            DecisionKind.ClawMove => legal.OrderBy(c => c is ClawStep step && Rules.Core.TurnSequence.ClawFightsAgainAt(state, state.ClawsOwed!, step.At) ? 0 : c is ClawStep ? 1 : 2),
            // Rules 1.1 (U147): a Puppet Master's pull goes to a random place offered.
            DecisionKind.PuppetMove => legal.OrderBy(_ => rng.Next()),
            // Supply Raid (U176): caches at random legal points; reinforcements at random legal places offered.
            DecisionKind.PlaceTerrain => SomeTerrain(state, pending.Seat).Concat(legal),
            DecisionKind.PlaceCache => Rules.Core.Scenarios.SupplyRaid.CachePoints(state).OrderBy(_ => rng.Next()).Take(20)
                .Select(at => (Command)new PlaceCache(pending.Seat, at)).Concat(legal),
            _ => legal.OrderBy(_ => rng.Next()),
        };
    }

    // Rules 1.1 (U164): a burst now would hit more enemies than friends (the Thrall itself not counted).
    private static bool GutPays(MatchState state)
    {
        return BlastPays(state, state.FindModel(state.GutsOwed[0])!);
    }

    private static bool BlastPays(MatchState state, ModelState thrall)
    {
        var (hit, _) = Rules.Core.TurnSequence.MartyrdomHits(state, thrall.Id);
        return Pays(state, thrall, hit);
    }

    private static bool Pays(MatchState state, ModelState thrall, IEnumerable<ModelId> hit)
    {
        var others = hit.Where(h => h != thrall.Id).Select(h => state.FindModel(h)!).ToList();
        return others.Count(m => m.Seat != thrall.Seat) > others.Count(m => m.Seat == thrall.Seat);
    }

    private static long NearestEnemyDistance(MatchState state, Point2 at) =>
        state.Vanishing is { } who && state.FindModel(who) is { } model
            ? state.Models.Where(m => m.Seat != model.Seat && m.Position is not null).Select(m => Distance2(at, m.Position!.Value)).DefaultIfEmpty(long.MaxValue).Min()
            : long.MaxValue;

    private int FiendPreference(MatchState state, Command command)
    {
        if (command is not OrderFiend order || state.Commanded is not { } commanded || state.FindModel(commanded.Fiend) is not { } fiend)
        {
            return 9;
        }
        if (rng.Next(100) < 10)
        {
            return order.Order == FiendOrder.Sacrifice ? 0 : 5;
        }
        var engaged = fiend.Position is not null && NearestEnemy(state, fiend) is { } near && Gap(state, fiend, near) <= Length.Inch;
        return order.Order switch
        {
            FiendOrder.Fight => engaged ? 1 : 4,
            FiendOrder.Shoot => engaged ? 4 : 2,
            FiendOrder.Move => engaged ? 5 : 3,
            _ => 6,
        };
    }

    // U199: a random piece at a few random spots, then the rules' own.
    private IEnumerable<Command> SomeTerrain(MatchState state, Seat seat)
    {
        var scenario = state.Setup!.Scenario!;
        for (var i = 0; i < 12; i++)
        {
            var piece = scenario.Kit[rng.Next(scenario.Kit.Length)];
            var at = At(1000 * rng.Next((int)(scenario.Battlefield.Width.Thousandths / 1000)), 1000 * rng.Next((int)(scenario.Battlefield.Height.Thousandths / 1000)));
            yield return new PlaceTerrain(seat, piece.Id, at, rng.Next(2) == 1);
        }
    }

    private IEnumerable<Command> RandomMines(MatchState state, Seat seat)
    {
        var field = state.Setup!.Scenario!.Battlefield;
        if (Mines.PlacementArea(field, state.SeatFor(seat).ZoneId!, state.SeatFor(seat.Opponent()).ZoneId!,
            Rules.Core.Scenarios.DontBreathe.Is(state.Setup) ? Rules.Core.Scenarios.DontBreathe.PlacementDepth : null) is not { } area)
        {
            yield break;
        }
        var r = Mines.MarkerRadius.Thousandths;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var placed = new List<Point2>();
            for (var i = 0; i < 2000 && placed.Count < Mines.Count; i++)
            {
                var at = At(rng.NextInt64(area.Min.X.Thousandths + r, area.Max.X.Thousandths - r + 1), rng.NextInt64(area.Min.Y.Thousandths + r, area.Max.Y.Thousandths - r + 1));
                if (Mines.Problem(field, area, at, placed) is null)
                {
                    placed.Add(at);
                }
            }
            if (placed.Count == Mines.Count)
            {
                var duds = Enumerable.Range(0, Mines.Count).OrderBy(_ => rng.Next()).Take(Mines.DudsFor(state.Setup)).Order().Select(Mines.IdOf);
                yield return new LayMines(seat, [.. placed], [.. duds]);
            }
        }
    }

    // ---- deployment ----

    private IEnumerable<Command> Deploy(MatchState state)
    {
        var scenario = state.Setup!.Scenario!;
        var seat = NextDeployer(state);
        var model = state.Models.First(m => m.Seat == seat && !m.Deployed && Rules.Core.Scenarios.Reinforcements.MayDeploy(state, m));
        var zone = scenario.Battlefield.Zone(state.SeatFor(seat).ZoneId!)!.Area.Bounds;
        var radius = state.Setup.ProfileOf(model.Id)!.SideRadius.Thousandths;
        var lowX = zone.Min.X.Thousandths + radius;
        var highX = zone.Max.X.Thousandths - radius;
        var lowY = zone.Min.Y.Thousandths + radius;
        var highY = zone.Max.Y.Thousandths - radius;
        // Flanking (U230): now and then at the battlefield's edge.
        foreach (var at in state.Setup.ProfileOf(model.Id)!.Gear.HasFlag(Gear.Flanks) && rng.Next(2) == 0 ? Rules.Core.GearRules.EdgeSpots(state, model.Id).OrderBy(_ => rng.Next()).ToList() : [])
        {
            yield return new PlaceModel(seat, model.Id, at);
        }
        // Hallucinogen Disguise (U244): now and then anywhere.
        for (var i = 0; state.Setup.ProfileOf(model.Id)!.Gear.HasFlag(Gear.Disguised) && i < 20; i++)
        {
            yield return new PlaceModel(seat, model.Id, At(rng.NextInt64(radius, scenario.Battlefield.Width.Thousandths - radius + 1), rng.NextInt64(radius, scenario.Battlefield.Height.Thousandths - radius + 1)));
        }
        for (var i = 0; i < 60; i++)
        {
            yield return new PlaceModel(seat, model.Id, At(rng.NextInt64(lowX, highX + 1), rng.NextInt64(lowY, highY + 1)));
        }
        // A grid sweep that cannot miss a free spot while one exists.
        for (var y = lowY; y <= highY; y += 500)
        {
            for (var x = lowX; x <= highX; x += 500)
            {
                yield return new PlaceModel(seat, model.Id, At(x, y));
            }
        }
    }

    private static Point2 At(long x, long y) => new(Length.FromThousandths(x), Length.FromThousandths(y));

    // The rules' own order, which also knows Supply Raid's deployment caps (U176).
    private static Seat NextDeployer(MatchState state) => TurnSequence.NextDeployer(state)!.Value;

    // ---- an activation ----

    private IEnumerable<Command> Act(MatchState state, ModelState model)
    {
        var seat = model.Seat;
        // Hateful (U125): the rules allow nothing but its charge at that enemy first.
        if (state.MustCharge is { } hated)
        {
            yield return new ChargeModel(seat, model.Id, hated);
            yield break;
        }
        // Roster stage R3: a Fight with attacks still to come (an Off-Hand weapon, CLEAVE) goes on with them first. Only
        // a model with a second Melee Weapon or CLEAVE has any, so older setups draw the same random numbers as before.
        if (TurnSequence.NextFightAttack(state, model.Id) is { } next)
        {
            foreach (var target in Targets(state, model).Take(3))
            {
                yield return new FightModel(seat, model.Id, target.Id) { Weapon = next.Weapon };
            }
        }
        var profile = state.Setup!.ProfileOf(model.Id)!;
        // Rules 1.1 (U204, U205): whatever its abilities and battlekit let it do now, the first of each kind (a Blessed Psalm
        // only when it can bless again).
        foreach (var rite in Rules.Core.RiteRules.Open(state, seat, model.Id).Where(c => c is not UseRite { Rite: Rites.BlessedPsalm } || profile.Rites.HasFlag(Rites.GodIsWithUs))
            // Hold Your Fire! ends its activation, so only once it has done something else.
            .Where(c => c is not (UseRite { Rite: Rites.HoldFire } or TakeSelfAction { Action: SelfActionKind.VoiceOfGod }) || state.Actions != ActionsTaken.None)
            // Rules 1.1 (U210, U211): a friend is tortured only now and then, a mine triggered when it hits more enemies than friends.
            .Where(c => c is not TakeSelfAction s || s.Action != SelfActionKind.Torture || rng.Next(100) < 5)
            .Where(c => c is not UseRite { Rite: Rites.Drag } || rng.Next(100) < 10)
            .Where(c => c is not ShootPoint cloud || Pays(state, model, Rules.Core.TurnSequence.CloudHits(state, model.Id, cloud.Weapon)))
            .Where(c => c is not TakeSelfAction { Action: SelfActionKind.TriggerMine } || BlastPays(state, model))
            .Where(c => c is not UseRite { Rite: Rites.Detonate } || Rules.Core.GearRules.ChargesOf(state, model.Id)?.Terrain is { } mined && Pays(state, model, Rules.Core.GearRules.BlownUp(state, mined, model.Id))))
        {
            yield return rite;
        }
        // Relic Hunt (U177): claim a Reliquary within reach first (the rules refuse it elsewhere).
        if (Rules.Core.Scenarios.RelicHunt.Is(state.Setup) && !state.Actions.HasFlag(ActionsTaken.ClaimRelic))
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.ClaimRelic);
        }
        // Dragon Hunt (U194): attack the Dragon when it can.
        if (Rules.Core.Scenarios.DragonHunt.Present(state))
        {
            yield return new AttackDragon(seat, model.Id, AttackKind.Ranged, 0);
            yield return new AttackDragon(seat, model.Id, AttackKind.Melee, 0);
        }
        // Armoured Train (U193): open, draw, carry and escape when it can.
        if (Rules.Core.Scenarios.ArmouredTrain.Is(state.Setup))
        {
            yield return new HandleCrate(seat, model.Id, CrateKind.Escape);
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.UnlockWagon);
            if (rng.Next(100) < 30)
            {
                yield return new TakeSelfAction(seat, model.Id, SelfActionKind.DrawSupplies);
            }
            yield return new HandleCrate(seat, model.Id, CrateKind.Carry);
        }
        // From Below (U192): handle samples whenever it can (no trading: it would only pass them round).
        if (Rules.Core.Scenarios.FromBelow.Is(state.Setup))
        {
            foreach (var kind in new[] { SampleKind.Secure, SampleKind.Take, SampleKind.Steal })
            {
                foreach (var other in kind == SampleKind.Steal ? state.Models.Where(m => m.Seat != seat).Cast<ModelState?>() : [null])
                {
                    var count = Rules.Core.Scenarios.FromBelow.Available(state, model, kind, other);
                    if (count > 0 && !state.Actions.HasFlag(kind == SampleKind.Secure ? ActionsTaken.SecureSample : kind == SampleKind.Take ? ActionsTaken.TakeSample : ActionsTaken.StealSample))
                    {
                        yield return new HandleSamples(seat, model.Id, kind, count) { Target = other?.Id };
                    }
                }
            }
        }
        // Roster stage R5h (U113): a model with a Medi-kit treats itself or a friend first, when it can (no random
        // numbers are drawn here, so setups without one play as before).
        if (profile.Treats && !state.Actions.HasFlag(ActionsTaken.Treat))
        {
            foreach (var friend in state.Models.Where(m => m.Seat == seat && m.Position is not null))
            {
                yield return new TreatModel(seat, model.Id, friend.Id, TreatChoice.StandUp);
                yield return new TreatModel(seat, model.Id, friend.Id, TreatChoice.RemoveMarker);
            }
        }
        // Roster stage R6b (U118): a model with Aim aims before it shoots, and one with Fortify fortifies first (no random
        // numbers, so setups without them play as before).
        if (profile.Aims && (state.Actions & (ActionsTaken.Aim | ActionsTaken.Shoot)) == 0)
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.Aim);
        }
        if (profile.Fortifies && !state.Actions.HasFlag(ActionsTaken.Fortify))
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.Fortify);
        }
        // Roster stage R6e (U121): Enforced Orthodoxy when a Down friend is within 8", Laying on of Hands on a friend with a
        // BLOOD MARKER (no random numbers).
        if (profile.EnforcesOrthodoxy && !state.Actions.HasFlag(ActionsTaken.Orthodoxy) && TurnSequence.OrthodoxyStands(state, model.Id).Count > 0)
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.EnforcedOrthodoxy);
        }
        if (profile.LaysOnHands && !state.Actions.HasFlag(ActionsTaken.LayingOnHands))
        {
            foreach (var friend in state.Models.Where(m => m.Seat == seat && m.BloodMarkers > 0))
            {
                yield return new TakeSelfAction(seat, model.Id, SelfActionKind.LayingOnHands) { Target = friend.Id };
            }
        }
        // Rules 1.1 (U163): Mend an ARTIFICIAL friend with markers (the rules refuse the others).
        if (profile.Mends && !state.Actions.HasFlag(ActionsTaken.Mend))
        {
            foreach (var friend in state.Models.Where(m => m.Seat == seat && m.Markers > 0))
            {
                yield return new TakeSelfAction(seat, model.Id, SelfActionKind.Mend) { Target = friend.Id };
            }
        }
        // Hide (U126): hide when it can and is not hidden yet (the rules refuse it away from terrain).
        if (profile.Hides && !model.Hidden && !state.Actions.HasFlag(ActionsTaken.Hide))
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.Hide);
        }
        // Rules 1.1 (U139): ram right after charging when only enemies are within 1".
        if (profile.BatteringRam && Rules.Core.TurnSequence.RamTargets(state, model.Id) is { Count: > 0 } rammed && rammed.All(t => state.FindModel(t)!.Seat != seat))
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.Ram);
        }
        // Rules 1.1 (U146): defuse a MINED piece it touches, and mine a piece it touches (the rules refuse what is not there).
        if (profile.Defuses && !state.Actions.HasFlag(ActionsTaken.Defuse) && Rules.Core.TurnSequence.MinePiece(state, model.Id, SelfActionKind.Defuse) is not null)
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.Defuse);
        }
        if (profile.SetsMines && !state.Actions.HasFlag(ActionsTaken.SetMine) && Rules.Core.TurnSequence.MinePiece(state, model.Id, SelfActionKind.SetMine) is not null)
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.SetMine);
        }
        // Rules 1.1 (U157): switch the element when another is NEGATEd by fewer enemies on the table.
        if (profile.ElementalChange && !state.Actions.HasFlag(ActionsTaken.ElementalChange))
        {
            int Negating(WeaponKeywords element) => state.Models.Count(m => m.Seat != seat && m.Position is not null && m.Status != ModelStatus.OutOfAction
                && state.Setup!.ProfileOf(m.Id)!.Negates.HasFlag(element));
            var now = Rules.Core.TurnSequence.ElementNow(state, model.Id);
            var best = new[] { SelfActionKind.ElementFire, SelfActionKind.ElementGas, SelfActionKind.ElementShrapnel }
                .Where(a => Rules.Core.TurnSequence.ElementOf(a) != now).OrderBy(a => Negating(Rules.Core.TurnSequence.ElementOf(a))).First();
            if (Negating(Rules.Core.TurnSequence.ElementOf(best)) < Negating(now))
            {
                yield return new TakeSelfAction(seat, model.Id, best);
            }
        }
        // Rules 1.1 (U148): Loudspeakers when friends are in reach to rally.
        if (profile.Loudspeakers && !state.Actions.HasFlag(ActionsTaken.Loudspeakers)
            && Rules.Core.TurnSequence.RallyCandidates(state, model.Id) is { Count: > 0 } movers)
        {
            yield return new TakeSelfAction(seat, model.Id, SelfActionKind.Loudspeakers) { Movers = [.. movers] };
        }
        // Rules 1.1 (U151): Raining Blood on as many of the nearest enemies as the Sin Markers pay for (up to 3); Burning
        // Inferno with the most Sin Markers it can pay, at the nearest enemies (the rules refuse what is out of sight).
        if (profile.RainingBlood && !state.Actions.HasFlag(ActionsTaken.RainingBlood))
        {
            for (var cost = 3; cost >= 1; cost--)
            {
                var near = Targets(state, model).Take(cost).Select(t => t.Id).ToList();
                if (near.Count == cost && Rules.Core.TurnSequence.SpellRefusal(state, model.Id, SpellKind.RainingBlood, cost) is null)
                {
                    yield return new RainBlood(seat, model.Id, [.. near]);
                    break;
                }
            }
        }
        // Rules 1.1 Court variant spells (U166): take a BLESSING MARKER from an enemy, else a BLOOD MARKER off a friend;
        // Exquisite Pain on the nearest enemy at the most it can pay; Coveted Position is not cast (the rules refuse what
        // is out of sight or unpaid).
        if (profile.StealsMarkers && !state.Actions.HasFlag(ActionsTaken.WhatIsYours))
        {
            foreach (var other in state.Models.Where(m => m.Id != model.Id && m.Status != ModelStatus.OutOfAction && m.Position is not null))
            {
                if (other.Seat != seat && other.BlessingMarkers > 0)
                {
                    yield return new CastHex(seat, model.Id, SpellKind.WhatIsYours, other.Id, Blessing: true);
                }
            }
        }
        if (profile.ExquisitePain && !state.Actions.HasFlag(ActionsTaken.ExquisitePain) && Targets(state, model).FirstOrDefault() is { } pained)
        {
            yield return new CastHex(seat, model.Id, SpellKind.ExquisitePain, pained.Id, 2);
            yield return new CastHex(seat, model.Id, SpellKind.ExquisitePain, pained.Id, 1);
        }
        // Rules 1.1 (U220): Uncaring Gluttony on the nearest enemy with something to ruin.
        if (profile.Perks.HasFlag(Perks.Gluttonous) && !state.Actions.HasFlag(ActionsTaken.Gluttony))
        {
            foreach (var other in Targets(state, model).Where(m => !m.ActivatedThisTurn))
            {
                foreach (var piece in state.Setup!.ProfileOf(other.Id)!.KitPieces())
                {
                    yield return new CastHex(seat, model.Id, SpellKind.UncaringGluttony, other.Id, 2) { Piece = piece.Id };
                }
            }
        }
        // Rules 1.1 (U161): Left-Hand Path as its Move (the rules refuse it when engaged or unpaid).
        if (profile.LeftHandPath && !state.Actions.HasFlag(ActionsTaken.Move))
        {
            yield return new VanishModel(seat, model.Id, false);
        }
        // Rules 1.1 (U153): Slavemaster on a friendly Chain Fiend (the rules refuse one out of reach).
        if (profile.Slavemaster && !state.Actions.HasFlag(ActionsTaken.Slavemaster) && state.Commanded is null)
        {
            foreach (var fiend in state.Models.Where(m => m.Seat == seat && m.Id != model.Id && m.Position is not null && state.Setup.ProfileOf(m.Id) is { ChainFiend: true }))
            {
                yield return new CommandFiend(seat, model.Id, fiend.Id);
            }
        }
        if (profile.BurningInferno && !state.Actions.HasFlag(ActionsTaken.Inferno))
        {
            for (var cost = 3; cost >= 1; cost--)
            {
                if (Rules.Core.TurnSequence.SpellRefusal(state, model.Id, SpellKind.BurningInferno, cost) is null)
                {
                    foreach (var target in Targets(state, model).Take(3))
                    {
                        yield return new Shoot(seat, model.Id, target.Id) { Weapon = ModelProfile.InfernoWeapon + cost - 1 };
                    }
                    break;
                }
            }
        }
        // Rules 1.1 (U147): Puppet Master pulls the nearest enemy in reach (the rules refuse what is out of sight).
        if (profile.PuppetMaster && !state.Actions.HasFlag(ActionsTaken.PuppetMaster))
        {
            foreach (var target in Targets(state, model).Take(2))
            {
                yield return new TakeSelfAction(seat, model.Id, SelfActionKind.PuppetMaster) { Target = target.Id };
            }
        }
        // Roster stage R5j (U115): a Martyrdom Device is triggered when an enemy is within 3" (no random numbers).
        if ((profile.Martyrdom || profile.BurstingGut) && !model.MartyrdomSpent
            && Rules.Core.TurnSequence.MartyrdomHits(state, model.Id).Hit.Any(h => state.FindModel(h)!.Seat != seat))
        {
            yield return new TriggerMartyrdom(seat, model.Id);
        }
        // Roster stage R5i (U114): a model with Piston Legs grinds a Down enemy first, when it can (no random numbers).
        if (profile.GrindsToDust && !state.Actions.HasFlag(ActionsTaken.Grind))
        {
            foreach (var target in Targets(state, model).Where(t => t.Status == ModelStatus.Down).Take(3))
            {
                yield return new FightModel(seat, model.Id, target.Id) { Weapon = ModelProfile.GrindWeapon };
            }
        }
        // Roster stage R6d (U120): a model with Trample tramples a Down enemy first, when it can (no random numbers).
        if (profile.Tramples && !state.Actions.HasFlag(ActionsTaken.Trample))
        {
            foreach (var target in Targets(state, model).Where(t => t.Status == ModelStatus.Down).Take(3))
            {
                yield return new FightModel(seat, model.Id, target.Id) { Weapon = ModelProfile.TrampleWeapon };
            }
        }
        // Don't Breathe (U179): detonate a placed charge (even from inside its 3"), else place one when touching a Bunker.
        if (Rules.Core.Scenarios.DontBreathe.Is(state.Setup) && !state.Actions.HasFlag(ActionsTaken.Demolition))
        {
            yield return new DetonateDemo(seat, model.Id);
            yield return new PlaceDemo(seat, model.Id);
        }
        // Don't Breathe (U179): a FIRE shot at a Gas Cloud with an enemy within 3" of it and no friend (the rules refuse what
        // the weapon cannot do).
        if (Rules.Core.Scenarios.DontBreathe.Is(state.Setup) && !state.Actions.HasFlag(ActionsTaken.Shoot))
        {
            foreach (var cloud in state.GasClouds)
            {
                var caught = Rules.Core.Scenarios.DontBreathe.InBlast(state, cloud.At).Select(id => state.FindModel(id)!).ToList();
                if (caught.Any(m => m.Seat != seat) && caught.All(m => m.Seat != seat))
                {
                    yield return new ShootCloud(seat, model.Id, cloud.Id, 0);
                    yield return new ShootCloud(seat, model.Id, cloud.Id, 1);
                }
            }
        }
        // Supply Raid (U176): the attacker attacks any cache it can reach (the rules refuse the rest).
        if (state.Raid is { } raid && raid.Attacker == seat)
        {
            foreach (var cache in raid.Caches.Where(c => !c.Destroyed))
            {
                if (!state.Actions.HasFlag(ActionsTaken.Fight))
                {
                    for (var w = 0; w < profile.Weapons(AttackKind.Melee); w++)
                    {
                        yield return new AttackCache(seat, model.Id, cache.Id, AttackKind.Melee, w);
                    }
                }
                if (!state.Actions.HasFlag(ActionsTaken.Shoot))
                {
                    for (var w = 0; w < profile.Weapons(AttackKind.Ranged); w++)
                    {
                        yield return new AttackCache(seat, model.Id, cache.Id, AttackKind.Ranged, w);
                    }
                }
            }
        }
        var kinds = new List<string>();
        var melee = state.Setup!.ProfileOf(model.Id)!.CanMakeMeleeAttack;
        var engaged = melee && NearestEnemy(state, model) is { } nearest && Gap(state, model, nearest) <= Length.Inch;
        // Melee actions are only ever proposed for a model that has a Melee Weapon, so a ranged-only warband plays
        // exactly as it did before Slice B.
        if (melee && engaged && !(ActionLimits.FightTaken(state, model.Id, 0) && (state.Setup.ProfileOf(model.Id)!.Weapons(AttackKind.Melee) < 2 || ActionLimits.FightTaken(state, model.Id, 1))) && rng.Next(100) < 85)
        {
            kinds.Add("fight");
        }
        if (melee && engaged && (state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat)) == 0 && rng.Next(100) < 35)
        {
            kinds.Add("retreat");
        }
        if (melee && !engaged && (state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat | ActionsTaken.Shoot)) == 0 && rng.Next(100) < 70)
        {
            kinds.Add("charge");
        }
        if (!state.Actions.HasFlag(ActionsTaken.Dash) && rng.Next(100) < 30)
        {
            kinds.Add("dash");
        }
        if (!state.Actions.HasFlag(ActionsTaken.Move))
        {
            kinds.Add("move");
        }
        if (!state.Actions.HasFlag(ActionsTaken.Shoot) || state.Volley is not null)
        {
            kinds.Add("shoot");
        }
        // Order the actions randomly, and sometimes stop after the first (the model simply ends its activation).
        var order = kinds.OrderBy(_ => rng.Next()).ToList();
        if (rng.Next(100) < 10)
        {
            order.Clear();
        }
        // On a tower with an enemy in charge range below (U173), the charge comes first: the high ground is there to be
        // dived from. Decided after the random draws, so the draws stay as they were.
        if (melee && !engaged && (state.Actions & (ActionsTaken.Move | ActionsTaken.Charge | ActionsTaken.Retreat | ActionsTaken.Shoot)) == 0
            && OnTowerWithPrey(state, model))
        {
            order.Remove("charge");
            order.Insert(0, "charge");
        }
        // Rules 1.1 (U203): an AUTOMATIC weapon shoots on before anything else.
        if (state.Volley is not null)
        {
            order.Remove("shoot");
            order.Insert(0, "shoot");
        }
        foreach (var kind in order)
        {
            switch (kind)
            {
                case "dash":
                    foreach (var path in MovePaths(state, model))
                    {
                        yield return new DashModel(seat, model.Id, path);
                    }
                    break;
                case "move":
                    foreach (var path in MovePaths(state, model))
                    {
                        yield return new MoveModel(seat, model.Id, path);
                    }
                    break;
                case "fight":
                    foreach (var target in Targets(state, model).Take(3))
                    {
                        yield return new FightModel(seat, model.Id, target.Id);
                        if (profile.Weapons(AttackKind.Melee) == 2)
                        {
                            yield return new FightModel(seat, model.Id, target.Id) { Weapon = 1 };
                        }
                    }
                    break;
                case "charge":
                    foreach (var target in Targets(state, model).Take(3))
                    {
                        yield return new ChargeModel(seat, model.Id, target.Id);
                    }
                    break;
                case "retreat":
                    foreach (var path in RetreatPaths(state, model))
                    {
                        yield return new RetreatModel(seat, model.Id, path);
                    }
                    break;
                default:
                    foreach (var target in Targets(state, model))
                    {
                        // Hunt for Heroes (U190): a defence works' gun within reach first; the rules refuse it elsewhere.
                        if (Rules.Core.Scenarios.HuntForHeroes.Is(state.Setup))
                        {
                            yield return new Shoot(seat, model.Id, target.Id) { Weapon = ModelProfile.BatteryWeapon };
                            yield return new Shoot(seat, model.Id, target.Id) { Weapon = ModelProfile.EmplacementWeapon };
                        }
                        yield return new Shoot(seat, model.Id, target.Id);
                        if (profile.Weapons(AttackKind.Ranged) == 2)
                        {
                            yield return new Shoot(seat, model.Id, target.Id) { Weapon = 1 };
                        }
                        if (profile.Has(AttackKind.Ranged, ModelProfile.GrenadeWeapon))
                        {
                            yield return new Shoot(seat, model.Id, target.Id) { Weapon = ModelProfile.GrenadeWeapon };
                        }
                        // Rules 1.1 (U160): the Flame Cannon's line, aimed at the target.
                        if (profile.FlameWeapon > 0 && target.Position is { } flameAt
                            && Rules.Core.TurnSequence.FlameHitsAt(state, model.Id, flameAt, profile.FlameWeapon - 1) is var burnt
                            && burnt.Count(h => state.FindModel(h)?.Seat != seat) > burnt.Count(h => state.FindModel(h)?.Seat == seat))
                        {
                            yield return new ShootPoint(seat, model.Id, flameAt) { Weapon = profile.FlameWeapon - 1 };
                        }
                    }
                    break;
            }
        }
        yield return new EndActivation(seat);
    }

    private IEnumerable<ModelState> Targets(MatchState state, ModelState model)
    {
        var from = model.Position!.Value;
        return state.Models
            .Where(m => m.Seat != model.Seat && m.Position is not null)
            .OrderBy(m => Distance2(from, m.Position!.Value))
            .ThenBy(m => m.Id.Value, StringComparer.Ordinal);
    }

    private ModelState? NearestEnemy(MatchState state, ModelState model) => Targets(state, model).FirstOrDefault();

    // The model stands on a tower and an enemy on the battlefield is within charge range of it (12", as the rules measure).
    private static bool OnTowerWithPrey(MatchState state, ModelState model) =>
        state.Setup?.Scenario is { } scenario && model.Position is { } at && Towers.TowerAt(scenario.Battlefield, at) is not null
        && state.Models.Any(m => m.Seat != model.Seat && m.Position is not null && m.Status != ModelStatus.OutOfAction && Gap(state, model, m) <= Board12);

    private static readonly Length Board12 = Length.FromInches(12);

    private static Length Gap(MatchState state, ModelState a, ModelState b) =>
        Measure.Gap(
            ModelBody.Of(state, a),
            ModelBody.Of(state, b));

    // Retreat paths: the legal candidates that end farthest from the nearest enemy, best first.
    private IEnumerable<ImmutableArray<Point2>> RetreatPaths(MatchState state, ModelState model)
    {
        var scenario = state.Setup!.Scenario!;
        var profile = state.Setup.ProfileOf(model.Id)!;
        var allowance = state.MovementHalved ? Length.FromThousandths(profile.Movement.Thousandths / 2) : profile.Movement;
        var body = ModelBody.Of(state, model);
        var others = state.Models
            .Where(m => m.Id != model.Id && m.Position is not null)
            .Select(m => new Obstacle(
                ModelBody.Of(state, m),
                m.Seat == model.Seat ? Relation.Friendly : Relation.Enemy))
            .ToList();
        var from = model.Position!.Value;
        var enemy = NearestEnemy(state, model)!.Position!.Value;
        var candidates = new List<ImmutableArray<Point2>>();
        foreach (var (dx, dy) in Directions)
        {
            foreach (var fraction in Fractions)
            {
                var length = allowance.Thousandths * fraction / 1000;
                candidates.Add([At(from.X.Thousandths + length * dx / 1000, from.Y.Thousandths + length * dy / 1000)]);
            }
        }
        return candidates
            .OrderByDescending(path => Distance2(path[^1], enemy))
            .Where(path => Movement.CheckPath(scenario.Battlefield, body, path, allowance, others, retreat: true).IsLegal)
            .Take(6)
            .ToList();
    }

    private static long Distance2(Point2 a, Point2 b)
    {
        var dx = a.X.Thousandths - b.X.Thousandths;
        var dy = a.Y.Thousandths - b.Y.Thousandths;
        return dx * dx + dy * dy;
    }

    // Where this model would like to be: an Objective piece, or the nearest enemy.
    private Point2 Goal(MatchState state, ModelState model)
    {
        var scenario = state.Setup!.Scenario!;
        // Relic Hunt (U177): most of the time, the nearest Reliquary nobody has claimed this Turn.
        if (Rules.Core.Scenarios.RelicHunt.Is(state.Setup) && rng.Next(100) < 60
            && Rules.Core.Scenarios.RelicHunt.Active(state.Turn).Where(r => !state.RelicClaims.Any(c => c.Relic == r.Id)).Select(r => r.At).ToList() is { Count: > 0 } relics)
        {
            return relics.OrderBy(r => Distance2(r, model.Position!.Value)).First();
        }
        // Dragon Hunt (U194): often close in on the Dragon.
        if (Rules.Core.Scenarios.DragonHunt.Present(state) && rng.Next(100) < 40)
        {
            return state.Dragon!.At;
        }
        // Armoured Train (U193): a carrier heads for the nearer edge, others for a crate or a locked door.
        if (Rules.Core.Scenarios.ArmouredTrain.Is(state.Setup) && rng.Next(100) < 70)
        {
            var at = model.Position!.Value;
            var width = scenario.Battlefield.Width;
            if (Rules.Core.Scenarios.ArmouredTrain.CarriedBy(state, model.Id) is not null)
            {
                var radius = state.Setup.ProfileOf(model.Id)!.SideRadius;
                return new Point2(at.X.Thousandths * 2 < width.Thousandths ? radius : width - radius, at.Y);
            }
            var trainGoals = (state.Train?.Loose.Select(c => c.At) ?? []).Concat(Rules.Core.Scenarios.ArmouredTrain.Wagons(state)
                .Where(w => state.Train?.Unlocked.Contains(w.Id) != true).SelectMany(w => w.Climb!.Ladders).Select(l => l.At))
                .Select(p => new Point2(Length.FromThousandths(p.X.Thousandths + (p.X.Thousandths * 2 < width.Thousandths ? -700 : 700)), p.Y)).ToList();
            if (trainGoals.Count > 0)
            {
                return trainGoals.OrderBy(p => Distance2(p, at)).First();
            }
        }
        // From Below (U192): a carrier heads for the nearer table edge, others for a pit that still has samples.
        if (Rules.Core.Scenarios.FromBelow.Is(state.Setup) && rng.Next(100) < 70)
        {
            var at = model.Position!.Value;
            if (Rules.Core.Scenarios.FromBelow.Carried(state, model.Id) > 0)
            {
                var width = scenario.Battlefield.Width;
                return new Point2(at.X.Thousandths * 2 < width.Thousandths ? Length.Zero : width, at.Y);
            }
            var pits = Rules.Core.Scenarios.FromBelow.Pits(state).Where(p => Rules.Core.Scenarios.FromBelow.SamplesIn(state, p.Id) > 0)
                .Select(p => new Point2(Length.FromThousandths(p.Footprint.Bounds.Min.X.Thousandths - 400), Length.FromThousandths((p.Footprint.Bounds.Min.Y.Thousandths + p.Footprint.Bounds.Max.Y.Thousandths) / 2))).ToList();
            if (pits.Count > 0)
            {
                return pits.OrderBy(p => Distance2(p, at)).First();
            }
        }
        // Don't Breathe (U179): a model still carrying its Demo Charge heads for the nearest Bunker most of the time.
        if (Rules.Core.Scenarios.DontBreathe.Is(state.Setup) && Rules.Core.Scenarios.DontBreathe.HasCharge(state, model)
            && Rules.Core.Scenarios.DontBreathe.Bunkers(state) is { Length: > 0 } bunkers && rng.Next(100) < 70)
        {
            return bunkers.Select(Rules.Core.Scenarios.DontBreathe.CentreOf).OrderBy(c => Distance2(c, model.Position!.Value)).First();
        }
        // Supply Raid (U176): the attacker heads for the nearest intact cache most of the time.
        if (state.Raid is { } raid && raid.Attacker == model.Seat && raid.Caches.Any(c => !c.Destroyed) && rng.Next(100) < 60)
        {
            return raid.Caches.Where(c => !c.Destroyed).OrderBy(c => Distance2(c.At, model.Position!.Value)).First().At;
        }
        var enemies = Targets(state, model).ToList();
        if (enemies.Count > 0 && ((state.Setup.ProfileOf(model.Id)!.HasRangedWeapon || state.Setup.ProfileOf(model.Id)!.CanMakeMeleeAttack) && rng.Next(100) < 40))
        {
            return enemies[0].Position!.Value;
        }
        // Trench Warfare has no Objectives: its trench sections score (trench-maps stage S6). Without either, the enemy.
        var goals = scenario.ObjectiveIds.IsEmpty
            ? [.. Rules.Core.Scenarios.TrenchWarfare.ScoringSections(scenario.Battlefield).Select(t => t.Id)]
            : scenario.ObjectiveIds;
        if (goals.IsEmpty)
        {
            return enemies.Count > 0 ? enemies[0].Position!.Value : model.Position!.Value;
        }
        var id = goals[rng.Next(goals.Length)];
        var bounds = scenario.Battlefield.Terrain.First(t => t.Id == id).Footprint.Bounds;
        return At((bounds.Min.X.Thousandths + bounds.Max.X.Thousandths) / 2, (bounds.Min.Y.Thousandths + bounds.Max.Y.Thousandths) / 2);
    }

    // Legal single- and two-leg paths toward the goal, best first. Legality is asked of Movement.CheckPath; the rules
    // check it again when the command is decided.
    private IEnumerable<ImmutableArray<Point2>> MovePaths(MatchState state, ModelState model)
    {
        var scenario = state.Setup!.Scenario!;
        var profile = state.Setup.ProfileOf(model.Id)!;
        var allowance = state.MovementHalved ? Length.FromThousandths(profile.Movement.Thousandths / 2) : profile.Movement;
        var body = ModelBody.Of(state, model);
        var others = state.Models
            .Where(m => m.Id != model.Id && m.Position is not null)
            .Select(m => new Obstacle(
                ModelBody.Of(state, m),
                m.Seat == model.Seat ? Relation.Friendly : Relation.Enemy))
            .ToList();
        var goal = Goal(state, model);
        var from = model.Position!.Value;
        // Dragon Hunt (U196): a model on the Dragon mostly stays there to strike it again.
        if (Rules.Core.TurnSequence.OnDragon(state, model.Id) && rng.Next(100) < 80)
        {
            return [];
        }

        var candidates = new List<ImmutableArray<Point2>>();
        foreach (var (dx, dy) in Directions)
        {
            foreach (var fraction in Fractions)
            {
                var length = allowance.Thousandths * fraction / 1000;
                candidates.Add([At(from.X.Thousandths + length * dx / 1000, from.Y.Thousandths + length * dy / 1000)]);
            }
        }
        if (rng.Next(100) < 30)
        {
            for (var i = 0; i < 24; i++)
            {
                var a = Directions[rng.Next(Directions.Length)];
                var b = Directions[rng.Next(Directions.Length)];
                var leg = allowance.Thousandths * 450 / 1000;
                var mid = At(from.X.Thousandths + leg * a.X / 1000, from.Y.Thousandths + leg * a.Y / 1000);
                candidates.Add([mid, At(mid.X.Thousandths + leg * b.X / 1000, mid.Y.Thousandths + leg * b.Y / 1000)]);
            }
        }

        // Armoured Train (U193): a carrier steps exactly to the edge when it can.
        if (Rules.Core.Scenarios.ArmouredTrain.CarriedBy(state, model.Id) is not null)
        {
            candidates.Add([goal]);
        }

        // Dragon Hunt (U196): onto the Dragon's back.
        if (Rules.Core.Scenarios.DragonHunt.Present(state) && goal == state.Dragon!.At)
        {
            candidates.Add([goal]);
            candidates.AddRange(Directions.Select(d => (ImmutableArray<Point2>)[At(goal.X.Thousandths + 1200 * d.X / 1000, goal.Y.Thousandths + 1200 * d.Y / 1000)]));
        }

        var field = Rules.Core.TurnSequence.MoveTable(state, model.Id)!;
        bool Legal(ImmutableArray<Point2> path) => Movement.CheckPath(field, body, path, allowance, others).IsLegal;
        // A gap to the next top (U198): half the time it jumps.
        var jumps = JumpPaths(scenario.Battlefield, from, profile.FarRadius).Where(path => Movement.CheckPath(field, body, path, allowance, others, sideClimb: true).IsLegal).ToList();
        if (jumps.Count > 0 && rng.Next(100) < 50)
        {
            return jumps;
        }
        // On a tower with an enemy in charge range it stays up there (to charge or shoot from it); with none, it may come
        // down as before.
        if (OnTowerWithPrey(state, model))
        {
            return [];
        }
        // On a battlefield with towers (towers proposal, stage T3), half the time head for the nearest ladder and climb
        // it (or come down), so simulated tower matches use the towers. Without towers no die is drawn here, so those
        // matches play exactly as before.
        // On The High Ground (U174) the towers are the Objectives, so three times in four.
        if (scenario.Battlefield.Terrain.Any(t => t.IsTower) && Rules.Core.Scenarios.ArmouredTrain.CarriedBy(state, model.Id) is null && rng.Next(100) < (Rules.Core.Scenarios.HighGround.Is(state.Setup) ? 75 : 50))
        {
            var climbs = ClimbPaths(scenario.Battlefield, from, profile.FarRadius).ToList();
            var ladder = climbs.Count > 0 ? climbs[0][0] : goal;
            return climbs.Where(path => Movement.CheckPath(field, body, path, allowance, others, sideClimb: true).IsLegal).Take(3)
                .Concat(candidates.OrderBy(path => Distance2(path[^1], ladder)).Where(Legal).Take(3))
                .ToList();
        }
        return candidates
            .OrderBy(path => Distance2(path[^1], goal))
            .Where(Legal)
            .Take(6)
            .ToList();
    }

    // From the edge nearest another top straight across the gap (U198).
    internal static IEnumerable<ImmutableArray<Point2>> JumpPaths(Battlefield field, Point2 from, Length radius)
    {
        if (Towers.TowerAt(field, from) is not { } on)
        {
            yield break;
        }
        foreach (var other in field.Terrain.Where(t => t.IsTower && t.Id != on.Id))
        {
            var edge = Inside(on.Footprint.Bounds, radius, Inside(other.Footprint.Bounds, radius, from));
            var over = Inside(other.Footprint.Bounds, radius, edge);
            yield return edge == from ? [over] : [edge, over];
        }
    }

    private static Point2 Inside(Rect rect, Length radius, Point2 p) => new(
        Length.FromThousandths(Math.Clamp(p.X.Thousandths, (rect.Min.X + radius).Thousandths, Math.Max((rect.Min.X + radius).Thousandths, (rect.Max.X - radius).Thousandths))),
        Length.FromThousandths(Math.Clamp(p.Y.Thousandths, (rect.Min.Y + radius).Thousandths, Math.Max((rect.Min.Y + radius).Thousandths, (rect.Max.Y - radius).Thousandths))));

    // Paths up or down a ladder: from the ground to a ladder's foot, up to its top and one step on; or from a platform
    // to a ladder's top, down to its foot and one step away.
    internal static IEnumerable<ImmutableArray<Point2>> ClimbPaths(Battlefield field, Point2 from, Length radius)
    {
        var on = Towers.TowerAt(field, from);
        var paths = new List<ImmutableArray<Point2>>();
        foreach (var tower in field.Terrain.Where(t => t.IsTower && (on is null || t == on)))
        {
            var rect = tower.Footprint.Bounds;
            // A sheer hill (U198): straight up its nearest side, or a jump down.
            if (tower.Climb!.Ladders.IsEmpty)
            {
                var beside = Inside(rect, radius, from);
                foreach (var (foot, top) in new[]
                {
                    (new Point2(rect.Min.X - radius, beside.Y), new Point2(rect.Min.X + radius, beside.Y)), (new Point2(rect.Max.X + radius, beside.Y), new Point2(rect.Max.X - radius, beside.Y)),
                    (new Point2(beside.X, rect.Min.Y - radius), new Point2(beside.X, rect.Min.Y + radius)), (new Point2(beside.X, rect.Max.Y + radius), new Point2(beside.X, rect.Max.Y - radius)),
                })
                {
                    paths.Add(on is null ? [foot, top] : [top, foot]);
                }
            }
            foreach (var ladder in tower.Climb!.Ladders)
            {
                var foot = Climb.Foot(rect, ladder, radius);
                var top = Climb.Top(rect, ladder, radius);
                var inward = new Point2(top.X + (top.X - foot.X), top.Y + (top.Y - foot.Y));
                var outward = new Point2(foot.X + (foot.X - top.X), foot.Y + (foot.Y - top.Y));
                paths.Add(on is null ? [foot, top, inward] : [top, foot, outward]);
                // Up a ladder as tall as the whole move allows: stop on its top (the step on would cost too much).
                if (on is null)
                {
                    paths.Add([foot, top]);
                }
            }
        }
        // Nearest first (ties keep id order); a path that starts where the model stands drops that point.
        return paths.OrderBy(path => Distance2(from, path[0])).Select(path => path[0] == from ? path[1..] : path);
    }
}
