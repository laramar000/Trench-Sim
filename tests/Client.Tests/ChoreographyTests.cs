using Client.Core;
using Rules.Core;
using Rules.Core.Events;
using Rules.Core.State;

namespace Client.Tests;

// Animation stage A1: the battlefield plays each update's events in order and only what they say. Over the simulated
// matches, cut into updates of a few events each: every line is shown once, in order; every beat names only models of its
// own event; a glide follows the event's own path from where the model was drawn; a shot's flash and tracer come before
// its hit or miss, which comes with the roll's line and follows the rules' verdict; what follows a move waits for it to
// arrive; an update never plays longer than MaxSeconds; Fast takes half the time or less and Off plays nothing.
public class ChoreographyTests
{
    private const double Eps = 1e-9;

    // The matches as updates: each a run of up to `size` events with the lines the client makes of them, and where each
    // model stood before the update.
    private static IEnumerable<(List<LogLine> Lines, List<GameEvent> Events, Dictionary<ModelId, TablePoint> Before)> Updates(int size)
    {
        foreach (var (_, log) in ClientCoreTests.Matches.Value)
        {
            var state = MatchState.None;
            var statuses = new StatusTracker();
            for (var i = 0; i < log.Count; i += size)
            {
                var before = state.Models.Where(m => m.Position is not null).ToDictionary(m => m.Id, m => TablePoint.Of(m.Position!.Value));
                var lines = new List<LogLine>();
                var events = log.Skip(i).Take(size).ToList();
                foreach (var (e, k) in events.Select((e, k) => (e, k)))
                {
                    state = Reducer.Apply(state, e);
                    lines.Add(new LogLine(i + k + 1, "", null, Motion: Motions.Of(e, state), Models: EventModels.Of(e)) { Effects = EffectCues.Of(e), Changes = statuses.Next(state) });
                }
                yield return (lines, events, before);
            }
        }
    }

    private static Func<ModelId, TablePoint?> At(Dictionary<ModelId, TablePoint> before) => id => before.TryGetValue(id, out var p) ? p : null;

    [Fact]
    public void EveryUpdatePlaysItsOwnEventsInOrder()
    {
        var seen = new Dictionary<BeatKind, int>();
        var waitedForAMove = 0;
        var charges = 0;
        var reachedCharges = 0;
        var blows = 0;
        var statusBeats = new Dictionary<BeatKind, int>();
        var turnsAlongTheWay = 0;
        foreach (var size in new[] { 3, 8 })
        {
            foreach (var (lines, events, before) in Updates(size))
            {
                var plan = Choreography.Of(lines, At(before));
                // Every line once, in order, never earlier than the one before it.
                Assert.Equal(lines.Select(l => l.Seq), plan.Lines.Select(c => c.Line.Seq));
                Assert.True(plan.Lines.Zip(plan.Lines.Skip(1)).All(p => p.First.At <= p.Second.At + Eps));
                Assert.True(plan.Length <= Choreography.MaxSeconds + Eps, $"length {plan.Length}");
                var reached = new Dictionary<ModelId, TablePoint>(before);
                foreach (var (line, e) in lines.Zip(events))
                {
                    var mine = plan.Beats.Where(b => b.Seq == line.Seq).ToList();
                    var models = line.Models ?? [];
                    Assert.All(mine, b => Assert.True(b.Seconds > 0 && b.Start >= 0, b.ToString()));
                    foreach (var b in mine)
                    {
                        seen[b.Kind] = seen.GetValueOrDefault(b.Kind) + 1;
                        Assert.True(b.Kind == BeatKind.Glide ? b.Model == line.Motion!.Model : models.Contains(b.Model), $"{b} not a model of {e}");
                        Assert.True(b.Other is null || models.Contains(b.Other.Value), $"{b} not a model of {e}");
                    }
                    var at = plan.Lines.Single(c => c.Line.Seq == line.Seq).At;
                    if (line.Motion is { } motion && reached.TryGetValue(motion.Model, out var from))
                    {
                        Assert.Equal(e switch { ChargeMoved c => c.Target, ChargeCarriedOn c => c.Target, _ => (ModelId?)null }, motion.Charging);
                        var glide = mine.SingleOrDefault(b => b.Kind == BeatKind.Glide);
                        if (glide is not null)
                        {
                            Assert.Equal(motion, glide.Motion);
                            Assert.Equal(from, glide.From);
                            // (Below the least seconds only when a long update is played faster to fit.)
                            Assert.True(glide.Seconds <= (motion.Charging is null ? Choreography.GlideMaxSeconds : Choreography.ChargeMaxSeconds) + Eps, glide.ToString());
                            if (motion.Charging is not { } target)
                            {
                                Assert.Equal(at, glide.Start, 9);
                                // Stage A5: at most a turn along its way as it sets off, within the glide.
                                Assert.DoesNotContain(mine, b => b.Kind is not (BeatKind.Glide or BeatKind.Turn));
                                if (mine.SingleOrDefault(b => b.Kind == BeatKind.Turn) is { } face)
                                {
                                    Assert.Equal((motion.Model, glide.Start, (TablePoint?)from), (face.Model, face.Start, face.From));
                                    Assert.True(face.At is not null && face.Other is null && face.End <= glide.End + Eps, face.ToString());
                                    turnsAlongTheWay++;
                                }
                            }
                            else
                            {
                                // A charge: (a turn to the target first, unless it already faces it,) a glide with a
                                // lean; one that reaches drives into contact, and its line comes with the impact.
                                charges++;
                                var turn = mine.SingleOrDefault(b => b.Kind == BeatKind.Turn);
                                Assert.True(turn is null || (turn.Model, turn.Other, turn.From) == (motion.Model, target, from) && turn.End <= glide.Start + Eps, $"{turn} {glide}");
                                var lean = mine.Single(b => b.Kind == BeatKind.Lean);
                                Assert.Equal((motion.Model, (ModelId?)target), (lean.Model, lean.Other));
                                Assert.Equal(glide.Start, lean.Start, 9);
                                if (motion.Reached)
                                {
                                    var lunge = mine.Single(b => b.Kind == BeatKind.Lunge);
                                    var hitHome = mine.Single(b => b.Kind == BeatKind.Impact);
                                    var knock = mine.Single(b => b.Kind == BeatKind.Flinch);
                                    Assert.Equal((motion.Model, (ModelId?)target), (lunge.Model, lunge.Other));
                                    Assert.Equal((target, (ModelId?)motion.Model), (hitHome.Model, hitHome.Other));
                                    Assert.Equal((target, (ModelId?)motion.Model), (knock.Model, knock.Other));
                                    Assert.Equal(glide.End, lunge.Start, 9);
                                    Assert.True(hitHome.Start > lunge.Start && hitHome.Start < lunge.End && knock.Start == hitHome.Start, $"{lunge} {hitHome}");
                                    Assert.Equal(at, hitHome.Start, 9);
                                    Assert.Equal(lunge.End, lean.End, 9);
                                    reachedCharges++;
                                }
                                else
                                {
                                    Assert.DoesNotContain(mine, b => b.Kind is BeatKind.Lunge or BeatKind.Impact or BeatKind.Flinch);
                                    Assert.Equal(at, glide.End, 9);
                                    Assert.Equal(glide.End, lean.End, 9);
                                }
                            }
                            // Whatever comes after the move in this update waits for the model to arrive.
                            foreach (var later in plan.Lines.Where(c => c.Line.Seq > line.Seq))
                            {
                                Assert.True(later.At >= glide.End - Eps && later.At >= at - Eps, $"[{later.Line.Seq}] at {later.At} before the move [{line.Seq}] ends at {glide.End}");
                                waitedForAMove += later.Line.Effects.Count > 0 ? 1 : 0;
                            }
                        }
                        else
                        {
                            Assert.Empty(mine);
                        }
                        reached[motion.Model] = motion.Path[^1];
                        continue;
                    }
                    if (line.Effects.Count == 0)
                    {
                        // Stage A3: one beat per status change, starting with the line; what follows waits for a fall or
                        // a rise (an Out of Action model sinks meanwhile).
                        Assert.Equal(line.Changes.Count, mine.Count);
                        foreach (var (change, b) in line.Changes.Zip(mine))
                        {
                            var kind = change switch
                            {
                                { From: ModelStatus.Standing, To: ModelStatus.Down } => BeatKind.Fall,
                                { From: ModelStatus.Down, To: ModelStatus.Standing } => BeatKind.Rise,
                                _ => BeatKind.Casualty,
                            };
                            Assert.Equal((kind, change.Model), (b.Kind, b.Model));
                            Assert.Equal(at, b.Start, 9);
                            Assert.True(b.Other is null || b.Other != change.Model, b.ToString());
                            var falls = kind != BeatKind.Casualty || change.From == ModelStatus.Standing;
                            Assert.Equal(kind == BeatKind.Casualty && falls, kind == BeatKind.Casualty && b.Hit);
                            var fallEnd = b.Start + (falls ? b.Seconds - (kind == BeatKind.Casualty ? b.Seconds * Choreography.SinkSeconds / (Choreography.FallSeconds + Choreography.SinkSeconds) : 0) : 0);
                            foreach (var later in plan.Lines.Where(c => c.Line.Seq > line.Seq))
                            {
                                Assert.True(later.At >= fallEnd - Eps, $"[{later.Line.Seq}] at {later.At} before the fall of [{line.Seq}] ends at {fallEnd}");
                            }
                            statusBeats[kind] = statusBeats.GetValueOrDefault(kind) + 1;
                        }
                        continue;
                    }
                    // A shot or a blow: the rules' verdict on the roll decides hit or miss; the flash and tracer come
                    // first, the hit or miss and the roll's line together, and a flinch only on a hit.
                    var hit = DiceRolls.Of(e)?.Verdict is RollVerdict.Pass or RollVerdict.Critical;
                    var impact = mine.Single(b => b.Kind is BeatKind.HitPuff or BeatKind.DirtPuff);
                    Assert.Equal(hit ? BeatKind.HitPuff : BeatKind.DirtPuff, impact.Kind);
                    Assert.All(mine, b => Assert.Equal(hit, b.Hit));
                    Assert.Equal(at, impact.Start, 9);
                    Assert.Equal(hit ? 1 : 0, mine.Count(b => b.Kind == BeatKind.Flinch));
                    // The attacker turns to the target first, unless it already faces it in this update.
                    var attackTurn = mine.SingleOrDefault(b => b.Kind == BeatKind.Turn);
                    Assert.True(attackTurn is null || attackTurn.Model == impact.Other && attackTurn.Other == impact.Model
                        && mine.Where(b => b != attackTurn).All(b => b.Start >= attackTurn.End - Eps), $"{attackTurn}");
                    if (e is RangedSuccessRolled shot)
                    {
                        var flash = mine.Single(b => b.Kind == BeatKind.MuzzleFlash);
                        var tracer = mine.Single(b => b.Kind == BeatKind.Tracer);
                        Assert.Equal((shot.Attacker, shot.Target), (flash.Model, flash.Other));
                        Assert.Equal((shot.Attacker, shot.Target), (tracer.Model, tracer.Other));
                        Assert.True(flash.Start <= tracer.Start && tracer.End <= impact.Start + Eps, $"{flash} {tracer} {impact}");
                        Assert.Equal(shot.Target, impact.Model);
                    }
                    else
                    {
                        var blow = Assert.IsType<MeleeSuccessRolled>(e);
                        Assert.DoesNotContain(mine, b => b.Kind is BeatKind.MuzzleFlash or BeatKind.Tracer);
                        Assert.Equal((blow.Target, (ModelId?)blow.Attacker), (impact.Model, impact.Other));
                        // A lunge at the target, the blow landing at its peak with a strike between them.
                        var lunge = mine.Single(b => b.Kind == BeatKind.Lunge);
                        var strike = mine.Single(b => b.Kind == BeatKind.Strike);
                        Assert.Equal((blow.Attacker, (ModelId?)blow.Target), (lunge.Model, lunge.Other));
                        Assert.Equal((blow.Target, (ModelId?)blow.Attacker), (strike.Model, strike.Other));
                        Assert.True(impact.Start > lunge.Start && impact.Start < lunge.End && strike.Start == impact.Start, $"{lunge} {strike} {impact}");
                        blows++;
                    }
                }
            }
        }
        // Stage A4's kinds (grenades, blasts, markers) need armed models: BattleEffectsTests covers them.
        Assert.All(Enum.GetValues<BeatKind>().Where(k => k < BeatKind.Lob), k => Assert.True(seen.GetValueOrDefault(k) > 0, $"{k}: {string.Join(", ", seen)}"));
        Assert.True(waitedForAMove > 0, "no shot or blow came after a move in the same update");
        Assert.True(charges > 0 && reachedCharges > 0 && blows > 0 && turnsAlongTheWay > 0, $"charges {charges}, reached {reachedCharges}, blows {blows}, turns along the way {turnsAlongTheWay}");
    }

    [Fact]
    public void FastTakesHalfTheTimeOrLessAndOffPlaysNothing()
    {
        foreach (var (lines, _, before) in Updates(8))
        {
            var full = Choreography.Of(lines, At(before));
            var fast = Choreography.Of(lines, At(before), AnimationSpeed.Fast);
            var off = Choreography.Of(lines, At(before), AnimationSpeed.Off);
            // (Less where something travels, gets up or strikes a blow: Full gives that time to look right, Fast does not.)
            Assert.True(fast.Length <= full.Length / 2 + Eps && fast.Length <= Choreography.QuickMaxUpdateSeconds / 2 + Eps, $"{fast.Length} of {full.Length}");
            if (full.Length <= Choreography.QuickMaxUpdateSeconds && !full.Beats.Any(b => b.Kind is BeatKind.Glide or BeatKind.Rise or BeatKind.Lunge))
            {
                Assert.Equal(full.Length / 2, fast.Length, 9);
            }
            Assert.Equal(full.Beats.Select(b => (b.Seq, b.Kind, b.Model)), fast.Beats.Select(b => (b.Seq, b.Kind, b.Model)));
            // Stage A5: Off shows nothing moving; it only turns models at once (zero-second turns).
            Assert.All(off.Beats, b => Assert.True(b.Kind == BeatKind.Turn && b.Seconds == 0 && b.Start == 0, b.ToString()));
            Assert.Equal(lines.Select(l => l.Seq), off.Lines.Select(c => c.Line.Seq));
            Assert.All(off.Lines, c => Assert.Equal(0, c.At));
        }
    }

    // Animation suite, phase 2: in Full a move takes about twice as long as it did (the page plays Full at half speed: 6" in a
    // little over a second), and a dash and a charge are quicker than a walk; Fast is as quick as ever; a spell is waited for.
    [Fact]
    public void FullGivesAMoveTheTimeItsLegsNeedAndFastDoesNot()
    {
        static double Full(double inches, StageAct act = StageAct.Move) => Choreography.TravelSeconds(inches, act, AnimationSpeed.Full);
        static double Fast(double inches, StageAct act = StageAct.Move) => Choreography.TravelSeconds(inches, act, AnimationSpeed.Fast);
        foreach (var inches in new[] { 3.0, 6, 8, 12 })
        {
            Assert.InRange(Full(inches) / Fast(inches), 1.4, 2.6);
            Assert.True(Full(inches, StageAct.Charge) <= Full(inches, StageAct.Dash) && Full(inches, StageAct.Dash) < Full(inches) && Full(inches) <= Full(inches, StageAct.Climb), $"{inches}");
        }
        Assert.Equal(0.25, Fast(6), 9);
        Assert.Equal(0.7, Fast(40), 9);
        Assert.Equal(Choreography.GlideMaxSeconds, Full(40), 9);

        var a = new ModelId("a1");
        LogLine Go(StageAct act) => new(1, "", null, Motion: new Motion(a, [new TablePoint(8, 0)]), Models: [a]) { Stage = [new(a, act)] };
        Choreography Plan(LogLine line, AnimationSpeed speed = AnimationSpeed.Full) => Choreography.Of([line, new LogLine(2, "", null)], _ => new TablePoint(0, 0), speed);
        Assert.Equal(Full(8, StageAct.Dash), Plan(Go(StageAct.Dash)).Beats.Single(b => b.Kind == BeatKind.Glide).Seconds, 9);
        Assert.Equal(Full(8), Plan(Go(StageAct.Move)).Beats.Single(b => b.Kind == BeatKind.Glide).Seconds, 9);
        Assert.Equal(Fast(8) / 2, Plan(Go(StageAct.Move), AnimationSpeed.Fast).Beats.Single(b => b.Kind == BeatKind.Glide).Seconds, 9);

        // What follows a cast waits while it is gathered; an act without a hold plays beside what follows.
        var cast = Plan(new LogLine(1, "", null, Models: [a]) { Stage = [new(a, StageAct.Cast)] });
        Assert.Equal((BeatKind.Act, a, StageCues.HoldOf(StageAct.Cast)), (cast.Beats.Single().Kind, cast.Beats.Single().Model, cast.Beats.Single().Seconds));
        Assert.Equal([0, StageCues.HoldOf(StageAct.Cast)], cast.Lines.Select(l => l.At));
        Assert.Empty(Plan(new LogLine(1, "", null, Models: [a]) { Stage = [new(a, StageAct.Shaken)] }).Beats);

        // It turns to the one it is done to first; the one a curse is laid on does not turn.
        var b = new ModelId("b1");
        Assert.Equal([BeatKind.Turn, BeatKind.Act], Plan(new LogLine(1, "", null, Models: [a, b]) { Stage = [new(a, StageAct.Sanctify, b)] }).Beats.Select(x => x.Kind));
        Assert.Equal([BeatKind.Act], Plan(new LogLine(1, "", null, Models: [a, b]) { Stage = [new(b, StageAct.Hexed, a)] }).Beats.Select(x => x.Kind));
        // One that is suddenly elsewhere: from where, to where; a move after it starts there.
        var gone = Choreography.Of([new LogLine(1, "", null, Models: [a]) { Stage = [new(a, StageAct.Vanish, From: new(0, 0), To: new(6, 0))] }, Go(StageAct.Move) with { Seq = 2 }], _ => new TablePoint(0, 0));
        Assert.Equal((new TablePoint(0, 0), new TablePoint(6, 0)), (gone.Beats[0].From, gone.Beats[0].At));
        Assert.Equal(Full(2), gone.Beats.Single(x => x.Kind == BeatKind.Glide).Seconds, 9);
    }

    // A trench on the way: getting down into it and out of it takes its own time, a charge's too; a slope, a small step and the
    // rules' own climb and jump take none; what follows waits for it.
    [Fact]
    public void ClimbsAndDropsOnTheWayTakeTimeOfTheirOwn()
    {
        var a = new ModelId("a1");
        var b = new ModelId("b1");
        PathHeight[] trench = [new(0, 0), new(2, 0), new(2.1, -1.25), new(5, -1.25), new(5.1, 0), new(8, 0)];
        PathHeight[] bank = [new(0, 0), new(2, 0), new(5, 2), new(8, 2)];
        PathHeight[] kerb = [new(0, 0), new(2, 0), new(2.1, 0.25), new(8, 0.25)];
        var both = 1.25 * (Choreography.DropSecondsPerInch + Choreography.RiseSecondsPerInch);
        Assert.Equal(both, Choreography.EdgeSeconds(trench, StageAct.Move, AnimationSpeed.Full), 9);
        Assert.Equal(both / 2, Choreography.EdgeSeconds(trench, StageAct.Move, AnimationSpeed.Fast), 9);
        Assert.Equal(Choreography.EdgeMaxInches * Choreography.RiseSecondsPerInch, Choreography.EdgeSeconds([new(0, 0), new(0.1, 4)], StageAct.Move, AnimationSpeed.Full), 9);
        Assert.Equal(Choreography.EdgesMaxSeconds, Choreography.EdgeSeconds([.. Enumerable.Range(0, 12).Select(i => new PathHeight(i * 0.1, i % 2))], StageAct.Move, AnimationSpeed.Full), 9);
        foreach (var level in new IReadOnlyList<PathHeight>[] { bank, kerb, [] })
        {
            Assert.Equal(0, Choreography.EdgeSeconds(level, StageAct.Move, AnimationSpeed.Full));
        }
        foreach (var own in new[] { StageAct.Climb, StageAct.Jump, StageAct.Dive })
        {
            Assert.Equal(0, Choreography.EdgeSeconds(trench, own, AnimationSpeed.Full));
        }

        foreach (var charging in new ModelId?[] { null, b })
        {
            var line = new LogLine(1, "", null, Motion: new Motion(a, [new TablePoint(8, 0)], charging), Models: [a]);
            Choreography Plan(IReadOnlyList<PathHeight>? heights) => Choreography.Of([line, new LogLine(2, "", null)], _ => new TablePoint(0, 0), AnimationSpeed.Full, heights is null ? null : (_, _, _) => heights);
            Beat Glide(Choreography plan) => plan.Beats.Single(x => x.Kind == BeatKind.Glide);
            Assert.Equal(Glide(Plan(null)).Seconds, Glide(Plan(bank)).Seconds, 9);
            Assert.Equal(Glide(Plan(null)).Seconds + both, Glide(Plan(trench)).Seconds, 9);
            Assert.Equal(Plan(null).Lines[^1].At + both, Plan(trench).Lines[^1].At, 9);
        }
    }

    [Fact]
    public void ACaughtUpEventPlaysNoEffectsAndAnUndrawnModelDoesNotTravel()
    {
        var a = new ModelId("a1");
        var b = new ModelId("b1");
        var shot = new LogLine(5, "", null, Models: [a, b], Replayed: true) { Effects = [new(EffectKind.MuzzleFlash, a), new(EffectKind.HitPuff, b)] };
        var move = new LogLine(6, "", null, Motion: new Motion(a, [new TablePoint(20, 20)]), Models: [a]);
        var plan = Choreography.Of([shot, move], _ => null);
        Assert.Empty(plan.Beats);
        Assert.Equal([0.0, 0.0], plan.Lines.Select(c => c.At));
        // Live, the same shot plays (the shooter turns and steadies first), and the move of a model drawn at (0, 0) waits for the hit's pause.
        var live = Choreography.Of([shot with { Replayed = false }, move], id => id == a ? new TablePoint(0, 0) : null);
        var glide = live.Beats.Single(x => x.Kind == BeatKind.Glide);
        Assert.Equal(Choreography.TurnSeconds + Choreography.SteadySeconds + Choreography.ImpactAt + Choreography.AfterImpact, glide.Start, 9);
        Assert.Equal(Choreography.GlideMaxSeconds, glide.Seconds, 9);
    }

    // Animation suite, phase 2: in Full a blow is drawn back before it is struck, a great weapon's for longer; Fast does not wait.
    [Theory]
    [InlineData(null, Choreography.WindUpSeconds)]
    [InlineData(WeaponClass.Blade, Choreography.WindUpSeconds)]
    [InlineData(WeaponClass.HeavyMelee, Choreography.HeavyWindUpSeconds)]
    public void FullGivesABlowItsWindUpAndFastDoesNot(WeaponClass? weapon, double windUp)
    {
        var a = new ModelId("a1");
        var b = new ModelId("b1");
        var blow = new LogLine(1, "", null, Models: [a, b]) { Effects = [new(EffectKind.HitPuff, b)], Weapon = weapon };
        foreach (var (speed, wait, pace) in new[] { (AnimationSpeed.Full, windUp, 1.0), (AnimationSpeed.Fast, 0.0, 0.5) })
        {
            var plan = Choreography.Of([blow], _ => null, speed);
            var turned = plan.Beats.SingleOrDefault(x => x.Kind == BeatKind.Turn)?.End ?? 0;
            var lunge = plan.Beats.Single(x => x.Kind == BeatKind.Lunge);
            Assert.Equal(turned + wait, lunge.Start, 9);
            Assert.Equal(lunge.Start + Choreography.LungePeak * pace, plan.Beats.Single(x => x.Kind == BeatKind.Strike).Start, 9);
        }
    }

    // Animation stage A2: a charge that reaches, then the blow in the same update: the charger turns once (it already faces
    // the target when it strikes), the blow waits for the charge's impact, and the lunge lands the blow at its peak.
    [Fact]
    public void AChargeThatReachesThenABlowTurnsOnceAndStrikesAfterTheImpact()
    {
        var a = new ModelId("a1");
        var b = new ModelId("b1");
        var charge = new LogLine(1, "", null, Motion: new Motion(a, [new TablePoint(9, 0)], b, Reached: true), Models: [a, b]);
        var blow = new LogLine(2, "", null, Models: [a, b]) { Effects = [new(EffectKind.HitPuff, b)] };
        var plan = Choreography.Of([charge, blow], id => id == a ? new TablePoint(0, 0) : null);
        Assert.Single(plan.Beats, x => x.Kind == BeatKind.Turn);
        var turn = plan.Beats.Single(x => x.Kind == BeatKind.Turn);
        Assert.Equal((0.0, a, (ModelId?)b, (TablePoint?)new TablePoint(0, 0)), (turn.Start, turn.Model, turn.Other, turn.From));
        var glide = plan.Beats.Single(x => x.Kind == BeatKind.Glide);
        Assert.Equal(Choreography.TurnSeconds, glide.Start, 9);
        Assert.Equal(Choreography.SettleSeconds / 2 + 9 / Choreography.ChargeInchesPerSecond, glide.Seconds, 9);
        var impact = plan.Beats.Single(x => x.Kind == BeatKind.Impact);
        Assert.Equal(glide.End + Choreography.LungePeak, impact.Start, 9);
        var lunges = plan.Beats.Where(x => x.Kind == BeatKind.Lunge).ToList();
        Assert.Equal(2, lunges.Count);
        var strike = plan.Beats.Single(x => x.Kind == BeatKind.Strike);
        Assert.Equal(impact.Start + Choreography.AfterImpact + Choreography.WindUpSeconds + Choreography.LungePeak, strike.Start, 9);
        Assert.Equal(lunges[1].Start + Choreography.LungePeak, strike.Start, 9);
        Assert.Equal([impact.Start, strike.Start], plan.Lines.Select(c => c.At));
        // Two flinches of the target: the charge's impact and the blow.
        Assert.Equal(2, plan.Beats.Count(x => x.Kind == BeatKind.Flinch && x.Model == b));
    }

    [Fact]
    public void AChargeThatFallsShortLeansButStrikesNothing()
    {
        var a = new ModelId("a1");
        var b = new ModelId("b1");
        var charge = new LogLine(1, "", null, Motion: new Motion(a, [new TablePoint(9, 0)], b), Models: [a, b]);
        var plan = Choreography.Of([charge], id => id == a ? new TablePoint(0, 0) : null);
        Assert.Equal([BeatKind.Turn, BeatKind.Glide, BeatKind.Lean], plan.Beats.Select(x => x.Kind));
        Assert.Equal(plan.Beats[1].End, plan.Lines.Single().At, 9);
    }

    // Animation stage A5: Full, Fast and Off leave the same picture: over the simulated matches, every model ends an
    // update facing the same way (the last model or point it turned to, a downed model to the model that downed it).
    [Fact]
    public void OffLeavesEveryModelFacingAsFullDoes()
    {
        static Dictionary<ModelId, (ModelId? Model, TablePoint? Point)> Final(Choreography plan)
        {
            var facing = new Dictionary<ModelId, (ModelId?, TablePoint?)>();
            foreach (var b in plan.Beats.Select((b, i) => (b, i)).OrderBy(x => x.b.Start).ThenBy(x => x.i).Select(x => x.b))
            {
                if (b.Kind == BeatKind.Turn || b.Kind == BeatKind.Fall && b.Other is not null)
                {
                    facing[b.Model] = (b.Other, b.At);
                }
            }
            return facing;
        }
        var compared = 0;
        foreach (var (lines, _, before) in Updates(8))
        {
            var full = Final(Choreography.Of(lines, At(before)));
            var off = Final(Choreography.Of(lines, At(before), AnimationSpeed.Off));
            Assert.Equal(full.OrderBy(f => f.Key.Value), off.OrderBy(f => f.Key.Value));
            compared += full.Count;
        }
        Assert.True(compared > 100, compared.ToString());
    }

    // Animation stage A5: several explosions of one event go off one after another, BlastStagger apart; the line comes
    // with the first and what follows waits for the last.
    [Fact]
    public void SeveralExplosionsOfOneEventGoOffOneAfterAnother()
    {
        var a = new ModelId("a1");
        var blasts = new LogLine(1, "", null, Models: [a])
        {
            Fx = new BattleFx(false, null, [new BlastCue(BlastStyle.Weapon, new TablePoint(5, 5), 2), new BlastCue(BlastStyle.Weapon, new TablePoint(9, 5), 2)], []),
        };
        var after = new LogLine(2, "", null, Models: [a]);
        var plan = Choreography.Of([blasts, after], _ => null);
        var booms = plan.Beats.Where(b => b.Kind == BeatKind.Explosion).ToList();
        Assert.Equal([0, Choreography.BlastStagger], booms.Select(b => b.Start));
        Assert.Equal([0, Choreography.BlastStagger + Choreography.BlastHold], plan.Lines.Select(c => c.At));
    }
}
