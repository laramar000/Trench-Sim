using Roster;

namespace Roster.Tests;

public class MatchLimitTests
{
    [Theory]
    [InlineData(700, 6)]
    [InlineData(800, 6)]
    [InlineData(900, 8)]
    [InlineData(1000, 10)]
    public void GloryWhenOnFollowsTheUsualOneOffSizes(int ducats, int glory) =>
        Assert.Equal(glory, MatchLimit.GloryWhenOn(ducats));

    [Fact]
    public void AMissingLimitIsTheFirstGameSize()
    {
        Assert.Equal(MatchLimit.Default, MatchLimit.FromWire(null, null));
        Assert.Null(MatchLimit.Default.WireProblem());
        Assert.Equal("700 ducats, no Glory", MatchLimit.Default.Words);
    }

    [Fact]
    public void AnUnknownSizeOrGloryAmountIsRefused()
    {
        Assert.Contains("700, 800, 900, 1000", new MatchLimit(750, 0).WireProblem());
        Assert.Contains("0 or 6", new MatchLimit(800, 4).WireProblem());
        Assert.Null(new MatchLimit(900, 8).WireProblem());
    }

    [Fact]
    public void AWarbandOverTheMatchLimitIsNamed()
    {
        Assert.Contains("more than this match's 700", MatchLimit.Default.Over(701, 0));
        Assert.Contains("Glory", MatchLimit.Default.Over(700, 1));
        Assert.Null(new MatchLimit(900, 8).Over(850, 8));
    }
}
