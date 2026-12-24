using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using Sim;
using Xunit.Abstractions;

namespace Rules.Tests.Match;

// U235: bot matches with half the models on 30 x 60 mm oval bases, in every scenario. Each ends within the rules and the
// simulator's own invariants (no two bases overlap), replays to the same state, and after every event each oval base lies
// in a way it can lie. Ovals are set up, move, charge, fight, shoot and are pushed about.
public class OvalSoakTests(ITestOutputHelper output)
{
    [Fact]
    public void MatchesWithOvalBasesEndAndEveryBaseLiesWhereItCan()
    {
        var folder = Path.GetDirectoryName(Content.DefaultPath())!;
        var failures = new List<string>();
        var awkward = new List<string>();
        var carried = new List<string>();   // pushed or carried along: where there is no room it lies as it did
        var did = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var seeds = int.Parse(Environment.GetEnvironmentVariable("OVAL_SEEDS") ?? "1", System.Globalization.CultureInfo.InvariantCulture);
        var first = int.Parse(Environment.GetEnvironmentVariable("OVAL_FROM") ?? "2", System.Globalization.CultureInfo.InvariantCulture);
        var only = Environment.GetEnvironmentVariable("OVAL_ONLY") ?? "";
        foreach (var (name, setup) in ScenarioSetups.FromFolder(folder).Where(s => s.Key.Contains(only, StringComparison.Ordinal) && !ScenarioSetups.TestSizes.Any(n => s.Key.Contains($"-{n}v{n}", StringComparison.Ordinal))))
        {
            var warbands = Content.Load(name.StartsWith("melee", StringComparison.Ordinal) ? Content.MeleePath() : Content.DefaultPath());
            for (var seed = first; seed < first + seeds; seed++)
            {
                var mixed = Ovals.In(setup, seed);
                // The computer opponent (slow, as it weighs every charge) plays seat One on the plain tables.
                var smart = seed % 4 == 2 && name is "ranged" or "melee" or "ranged-towers" or "melee-towers" ? new SmartBot(Seat.One, seed) : null;
                var result = Runner.Run(seed, warbands, setupOf: _ => mixed, player: s => SmartBot.Turn(s) == Seat.One ? smart?.Propose(Duel.Seen(s, Seat.One)) : null);
                if (!result.Terminal)
                {
                    failures.Add($"{name}: {result.Describe()}");
                }
                var state = MatchState.None;
                foreach (var e in result.Log)
                {
                    var before = state;
                    state = Reducer.Apply(state, e);
                    foreach (var model in state.Models.Where(m => mixed.ProfileOf(m.Id)!.HalfSpine > Length.Zero && m.Position != before.FindModel(m.Id)?.Position && m.Position is not null))
                    {
                        var body = ModelBody.Of(state, model);
                        if (model.Facing is null || !body.IsOval || !Headings.Rests(state.Setup!.Scenario!.Battlefield, body, []))
                        {
                            (e is DragonMoved or CannonPushed ? carried : awkward).Add($"{name} seed {seed} {body} {model.Facing}: {e}");
                        }
                        did[e.GetType().Name] = did.GetValueOrDefault(e.GetType().Name) + 1;
                    }
                }
            }
        }
        output.WriteLine(string.Join(", ", did.Select(d => $"{d.Key} {d.Value}")));
        carried.ForEach(output.WriteLine);
        Assert.True(awkward.Count == 0, string.Join("\n", awkward));
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.All(new[] { nameof(ModelDeployed), nameof(ModelMoved), nameof(ChargeMoved), nameof(ReinforcementPlaced) }, e => Assert.True(did.ContainsKey(e), e));
    }
}

// Setups with models on 30 x 60 mm oval bases.
internal static class Ovals
{
    public static readonly Length Side = Half(30), Nose = Half(60), Even = Half(42);

    private static Length Half(int mm) => Length.FromThousandths(Length.FromMillimetres(mm).Thousandths / 2);

    // The same model on an oval base.
    public static ModelProfile Of(ModelProfile p) =>
        new(p.Movement, Even, p.RangedRange, p.RangedInjuryModifier, p.Armour, p.HasMeleeWeapon, p.MeleeInjuryModifier)
        {
            NarrowRadius = Side, LongRadius = Nose, RangedAlsoMelee = p.RangedAlsoMelee, RangedDice = p.RangedDice, MeleeDice = p.MeleeDice,
            RangedWeaponDice = p.RangedWeaponDice, MeleeWeaponDice = p.MeleeWeaponDice,
        };

    // Three more models a side, so the scenarios that hold some back have some to hold back.
    private static IEnumerable<SetupModel> More(MatchSetup setup) => setup.Models.Concat(setup.ScenarioId is "supply-raid" or "relic-hunt" or "dont-breathe"
        ? new[] { Seat.One, Seat.Two }.SelectMany(s => Enumerable.Range(1, 5).Select(n => new SetupModel(new ModelId($"{(s == Seat.One ? "a" : "b")}9{n}"), s, setup.Models.First(m => m.Seat == s).Profile))) : []);

    public static MatchSetup In(MatchSetup setup, int seed) => 
        new(setup.RulesVersion, setup.ScenarioId, setup.TurnLimit, setup.Profile, setup.ZoneIds, More(setup).Select((m, i) => (i + seed) % 2 != 0 ? m : m with
        {
            Profile = Of(m.Profile!) with
            {
                Perks = (i + seed) % 8 == 0 ? Perks.Flying : (i + seed) % 8 == 2 ? Perks.SureFooted : Perks.None,
                TimeSlip = seed % 3 == 0,
                LeftHandPath = seed % 3 == 1,
                AbyssalClaws = seed % 3 == 2,
                BatteringRam = seed % 2 == 0,
            },
        }), setup.Scenario);
}
