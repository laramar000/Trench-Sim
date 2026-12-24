using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;
using Xunit.Abstractions;

namespace Rules.Tests;

// The computer player (SmartBot): it plays every scenario to the end, beats the plain Bot clearly, and does the same
// again for the same seed.
public class SmartBotTests(ITestOutputHelper output)
{
    private static string Folder => Path.GetDirectoryName(Content.DefaultPath())!;

    [Fact]
    public void ItFinishesEveryScenarioAndBeatsThePlainBot()
    {
        int won = 0, lost = 0, played = 0;
        var unfinished = new List<string>();
        foreach (var (name, setup) in ScenarioSetups.FromFolder(Folder).Where(s => !ScenarioSetups.TestSizes.Any(n => s.Key.Contains($"-{n}v{n}", StringComparison.Ordinal))))
        {
            var melee = name.StartsWith("melee", StringComparison.Ordinal);
            var score = Duel.Play(name, setup, Content.Load(melee ? Content.MeleePath() : Content.DefaultPath()), 2, melee ? 11 : 1);
            output.WriteLine(score.ToString());
            unfinished.AddRange(score.Unfinished);
            (won, lost, played) = (won + score.Won, lost + score.Lost, played + score.Played);
        }
        output.WriteLine($"won {won} lost {lost} of {played}");
        Assert.Empty(unfinished);
        Assert.True(won >= 3 * lost, $"won {won}, lost {lost} of {played}");
    }

    // An AUTOMATIC weapon fires on, and the ACTIONs that abilities and battlekit give are taken: in each activation that could.
    [Fact]
    public void ItUsesWhatItsGearLetsItDo()
    {
        var warbands = Content.Load(Content.DefaultPath()).Select(w => w with
        {
            Models = [.. w.Models.Select((m, i) => m with
            {
                Profile = m.Profile with
                {
                    RangedWeaponKeywords = m.Profile.RangedWeaponKeywords | (i % 2 == 0 ? WeaponKeywords.Automatic3 : WeaponKeywords.None),
                    Rites = i % 2 == 0 ? Rites.HoldFire : Rites.VengefulScripture | Rites.SpeakBlessing | Rites.GoeticGaze | Rites.DieselEngine | Rites.WindAmulet,
                },
            })],
        }).ToList();
        var could = new HashSet<(int, int, ModelId, string)>();
        var did = new HashSet<(int, int, ModelId, string)>();
        for (var seed = 1; seed <= 6; seed++)
        {
            var smart = new SmartBot(Seat.One, seed);
            var result = Runner.Run(seed, warbands, player: s =>
            {
                if (s is { ActiveModel: { } active, Pending: null } && s.FindModel(active)!.Seat == Seat.One)
                {
                    foreach (var open in RiteRules.Open(s, Seat.One, active))
                    {
                        could.Add((seed, s.Turn, active, open is Shoot ? "Word" : open is TakeSelfAction a ? $"{a.Action}" : $"{((UseRite)open).Rite}"));
                    }
                    if (s.Volley is { } volley && s.Models.Any(m => TurnSequence.Check(s, new Shoot(Seat.One, active, m.Id) { Weapon = volley.Weapon }) is null))
                    {
                        could.Add((seed, s.Turn, active, "Volley"));
                    }
                }
                return SmartBot.Turn(s) == Seat.One ? smart.Propose(Duel.Seen(s, Seat.One)) : null;
            });
            Assert.True(result.Terminal, result.Describe());
            var state = MatchState.None;
            foreach (var e in result.Log)
            {
                var what = e switch
                {
                    RangedAttackDeclared { Weapon: ModelProfile.WordWeapon } => "Word",
                    RangedAttackDeclared when state.Volley is not null => "Volley",
                    SelfActionDeclared d => $"{d.Action}",
                    RiteUsed u => $"{u.Rite}",
                    _ => null,
                };
                if (what is not null && state.ActiveModel is { } active)
                {
                    did.Add((seed, state.Turn, active, what));
                }
                state = Reducer.Apply(state, e);
            }
        }
        foreach (var kind in could.GroupBy(c => c.Item4))
        {
            output.WriteLine($"{kind.Key}: {kind.Count(did.Contains)} of {kind.Count()}");
        }
        foreach (var always in new[] { "Volley", "Word", "SpeakBlessing", "GoeticGaze" })
        {
            var chances = could.Where(c => c.Item4 == always).ToList();
            Assert.True(chances.Count > 5 && 3 * chances.Count(did.Contains) >= 2 * chances.Count, $"{always}: {chances.Count(did.Contains)} of {chances.Count}");
        }
    }

    [Fact]
    public void TheSameSeedPlaysTheSameMatch()
    {
        string Play()
        {
            var smart = new SmartBot(Seat.One, 8);
            return Runner.Run(8, Content.Load(Content.MeleePath()), player: s => SmartBot.Turn(s) == Seat.One ? smart.Propose(Duel.Seen(s, Seat.One)) : null).FinalHash;
        }
        Assert.Equal(Play(), Play());
    }

    [Theory]
    [InlineData(0, 0, 2)]
    [InlineData(7, 0, 2)]
    [InlineData(9, 1, 2)]
    [InlineData(7, -2, 2)]
    [InlineData(8, 0, 3)]
    public void ItsOddsAreTheDices(int total, int net, int keep)
    {
        // Counted over every throw: `keep` best (or worst) of the dice.
        var dice = keep + Math.Abs(net);
        int hits = 0, all = (int)Math.Pow(6, dice);
        for (var n = 0; n < all; n++)
        {
            var faces = Enumerable.Range(0, dice).Select(i => n / (int)Math.Pow(6, i) % 6 + 1).Order().ToList();
            hits += (net >= 0 ? faces.TakeLast(keep) : faces.Take(keep)).Sum() >= total ? 1 : 0;
        }
        Assert.Equal((double)hits / all, Odds.AtLeast(total, net, keep), 9);
    }
}
