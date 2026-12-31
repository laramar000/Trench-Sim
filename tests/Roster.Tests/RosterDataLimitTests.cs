using Roster;

namespace Roster.Tests;

public class RosterDataLimitTests
{
    private static readonly RosterData Data = RosterData.Load(Path.Combine(AppContext.BaseDirectory, "content", "roster")).Value!;

    private static string Wide()
    {
        var models = new List<RosterModel> { new("lieutenant", null, [], []) };
        for (var i = 0; i < 22; i++)
        {
            models.Add(new RosterModel("yeoman", null, [], []));
        }
        return new WarbandRoster("Wide Line", "principality", null, 900, 0, models).ToJson();
    }

    [Fact]
    public void ARaisedRosterIsLegalAtItsOwnBudgetAndRefusedAtASmallerMatch()
    {
        var json = Wide();
        Assert.Null(Data.Check(json).Problem);
        Assert.Contains("over this match's limit", Data.Check(json, MatchLimit.Default).Problem);
        Assert.Null(Data.Check(json, new MatchLimit(900, 0)).Problem);
    }
}
