using Rules.Core;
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
