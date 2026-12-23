using Client.Core;

namespace Client.Tests;

// The match screen's unit card lists a unit's abilities with what each does.
public sealed class UnitAbilitiesTests
{
    [Fact]
    public void AListUnitHasItsAbilitiesWithTheirSummaries()
    {
        var abilities = RosterBuilder.AbilitiesOfUnit("Shock Trooper");

        Assert.NotEmpty(abilities);
        Assert.All(abilities, a => Assert.False(string.IsNullOrWhiteSpace(a.Summary)));
    }

    [Fact]
    public void AnUnknownUnitHasNone()
    {
        Assert.Empty(RosterBuilder.AbilitiesOfUnit("Sharpshooter"));
        Assert.Empty(RosterBuilder.AbilitiesOfUnit(null));
    }
}
