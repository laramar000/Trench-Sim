using System.Text.Json;
using Client.Core;
using Match.Protocol;
using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// U220: oval bases on the screen: what a preview shows (whether it is legal, and which way the base will lie) is what the
// server does; the scene carries the base's outline and picks by it; and the wire carries the shape only for oval bases.
public class OvalBaseClientTests
{
    private static Length Half(int mm) => Length.FromThousandths(Length.FromMillimetres(mm).Thousandths / 2);

    private static ModelProfile Oval(ModelProfile p) =>
        new(p.Movement, Half(42), p.RangedRange, p.RangedInjuryModifier, p.Armour, p.HasMeleeWeapon, p.MeleeInjuryModifier) { NarrowRadius = Half(30), LongRadius = Half(60) };

    private static MatchState Start(int seed, bool towers)
    {
        var warbands = Content.Load(Path.Combine(Repository.Root, "content", seed % 2 == 0 ? "test-warbands.json" : "melee-warbands.json"));
        var models = warbands[0].Models.Select((m, i) => new SetupModel(new ModelId($"a{i + 1}"), Seat.One, i % 2 == 0 ? Oval(m.Profile) : m.Profile))
            .Concat(warbands[1].Models.Select((m, i) => new SetupModel(new ModelId($"b{i + 1}"), Seat.Two, i % 2 == 1 ? Oval(m.Profile) : m.Profile)));
        return Reducer.Apply(MatchState.None, new MatchCreated(towers ? ClaimNoMansLand.CreateTowersSetup(models) : ClaimNoMansLand.CreateSetup(models)));
    }

    [Fact]
    public void PreviewsOfOvalBasesAgreeWithTheServer()
    {
        int legal = 0, refused = 0, charges = 0;
        for (var seed = 0; seed < 4; seed++)
        {
            var state = Start(seed, towers: seed % 4 >= 2);
            var (bot, dice, random) = (new Bot(new Random(seed)), new SeededDice(seed * 31 + 5), new Random(seed + 100));
            for (var step = 0; step < 3000 && state.Phase != Phase.Ended; step++)
            {
                foreach (var preview in state.Phase == Phase.Deployment || step % 2 == 0 ? Tried(state, random) : [])
                {
                    var decided = TurnSequence.Decide(state, preview.Command, new SeededDice(1));
                    Assert.Equal(decided.Rejection, preview.Refusal);
                    if (!decided.IsAccepted)
                    {
                        refused++;
                        continue;
                    }
                    legal++;
                    if (decided.Events.OfType<ChargeDeclared>().Any())
                    {
                        charges++; // where it ends depends on the die
                    }
                    else if (decided.Events.Any(e => e is ModelDeployed or ModelMoved))
                    {
                        Assert.NotNull(preview.Facing);
                        if (decided.State!.FindModel(preview.Model)!.Position is { } p && TablePoint.Of(p) == preview.Path[^1].At)
                        {
                            Assert.Equal(decided.State.FindModel(preview.Model)!.Facing, preview.Facing);
                        }
                    }
                }
                state = bot.Propose(state).Select(c => TurnSequence.Decide(state, c, dice)).First(r => r.IsAccepted).State!;
            }
            Assert.Equal(Phase.Ended, state.Phase);
        }
        Assert.True(legal > 150 && refused > 150 && charges > 10, $"{legal} {refused} {charges}");
    }

    private static IEnumerable<Preview> Tried(MatchState state, Random random)
    {
        Point2 Near(Point2 p, int reach) => new(Clamp(p.X, random.Next(-reach, reach)), Clamp(p.Y, random.Next(-reach, reach)));
        if (state.Phase == Phase.Deployment && state.Setup!.Scenario is not null)
        {
            foreach (var model in state.Models.Where(m => !m.Deployed && state.Setup.ProfileOf(m.Id)!.LongRadius is not null))
            {
                yield return Previews.Place(state, model.Seat, model.Id, Previews.PointAt(random.Next(0, 145) / 4d, random.Next(0, 145) / 4d));
            }
        }
        if (state is { Phase: Phase.Activation, Pending: null, ActiveModel: { } id } && state.FindModel(id) is { Position: { } at, Facing: not null } active)
        {
            foreach (var kind in new[] { PreviewKind.Move, PreviewKind.Dash, PreviewKind.Retreat })
            {
                yield return Previews.Path(state, active.Seat, kind, id, [Near(at, 4000)]);
                var first = Near(at, 2500);
                yield return Previews.Path(state, active.Seat, kind, id, [first, Near(first, 2500)]);
            }
            foreach (var enemy in state.Models.Where(m => m.Seat != active.Seat && m.Position is not null))
            {
                yield return Previews.Target(state, active.Seat, PreviewKind.Charge, id, enemy.Id);
                yield return Previews.Target(state, active.Seat, PreviewKind.Shoot, id, enemy.Id);
            }
        }
    }

    private static Length Clamp(Length v, int by) => Length.FromThousandths(Math.Clamp(v.Thousandths + by, 0, 36000));

    [Fact]
    public void TheSceneShowsAndPicksTheOval()
    {
        var shape = new OvalShape(0.59, 0, 0.591);
        Assert.True(shape.Holds(0, 1.15));
        Assert.True(shape.Holds(0.58, 0.5));
        Assert.False(shape.Holds(0.8, 0));
        Assert.False(shape.Holds(0, 1.2));
    }

    [Fact]
    public void TheWireCarriesTheShapeOfAnOvalBaseOnly()
    {
        var state = Start(0, towers: false);
        var created = new MatchCreated(state.Setup!);
        var json = JsonSerializer.Serialize<GameEvent>(created, Wire.Options);
        Assert.Contains("longRadius", json);
        var back = (MatchCreated)JsonSerializer.Deserialize<GameEvent>(json, Wire.Options)!;
        Assert.Equal(StateHash.Compute(state), StateHash.Compute(Reducer.Apply(MatchState.None, back)));

        var round = new MatchCreated(ClaimNoMansLand.CreateSetup(state.Setup!.Models.Select(m => m with { Profile = new ModelProfile(m.Profile!.Movement, Half(32), m.Profile.RangedRange) })));
        Assert.DoesNotContain("longRadius", JsonSerializer.Serialize<GameEvent>(round, Wire.Options));
    }
}
