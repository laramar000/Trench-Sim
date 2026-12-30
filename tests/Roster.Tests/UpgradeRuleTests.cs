using Roster;

namespace Roster.Tests;

// Roster stage R6f (U122): upgrade rules the builder checks: the two Legionnaire upgrades and Kavass with Light Skirmisher
// exclude each other on one model, and a warband never has more Legionnaires than plain Heretic Troopers (Warbands pp. 112,
// 84).
public class UpgradeRuleTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "content", "roster");
    private static readonly KeywordVocabulary Vocabulary = KeywordVocabulary.Load(KeywordVocabulary.DefaultPath()).Value!;
    private static readonly Catalogue Catalogue = Roster.Catalogue.Load(Path.Combine(Folder, "catalogue.json"), Vocabulary).Value!;

    private static RosterCheck Check(string faction, string? variant, params RosterModel[] models)
    {
        var loaded = Faction.Load(Path.Combine(Folder, "factions", faction + ".json"), Catalogue, Vocabulary);
        Assert.True(loaded.Ok, string.Join("\n", loaded.Problems));
        return RosterValidator.Check(new WarbandRoster("Test", faction, variant, 2000, 0, models), loaded.Value!, Catalogue);
    }

    private static RosterModel M(string entry, params string[] upgrades) => new(entry, null, [], upgrades);

    private static bool Has(RosterCheck check, string words) => check.Problems.Any(p => p.Contains(words, StringComparison.Ordinal));

    [Fact]
    public void NeverMoreLegionnairesThanPlainTroopers()
    {
        const string ratio = "never have more Legionnaires than plain Troopers";
        Assert.False(Has(Check("heretics", null, M("heretic-trooper", "legionnaire-ranged"), M("heretic-trooper")), ratio));
        Assert.True(Has(Check("heretics", null, M("heretic-trooper", "legionnaire-ranged"), M("heretic-trooper", "legionnaire-melee"), M("heretic-trooper")), ratio));
        Assert.True(Has(Check("heretics", null, M("heretic-trooper", "legionnaire-melee")), ratio));
        Assert.False(Has(Check("heretics", null, M("heretic-trooper")), ratio));
    }

    [Fact]
    public void ExclusiveUpgradesCannotShareAModel()
    {
        const string both = "cannot both be bought for one model";
        Assert.True(Has(Check("heretics", null, M("heretic-trooper", "legionnaire-ranged", "legionnaire-melee"), M("heretic-trooper"), M("heretic-trooper")), both));
        Assert.True(Has(Check("sultanate", "house-of-wisdom", M("azeb", "kavass", "light-skirmisher")), both));
        Assert.False(Has(Check("sultanate", "house-of-wisdom", M("azeb", "kavass"), M("azeb", "light-skirmisher")), both));
    }

    // U168: one Mamluk Faris in all, whichever loadout.
    [Fact]
    public void OnlyOneMamlukFarisInAnyLoadout()
    {
        const string one = "at most 1 Mamluk Faris";
        var two = Check("sultanate", null, M("mamluk-faris-greatsword"), M("mamluk-faris-pistol"));
        Assert.True(Has(two, one));
        Assert.False(Has(Check("sultanate", null, M("mamluk-faris-polearm")), one));
        Assert.False(Has(Check("principality", null, M("mamluk-faris-polearm")), "mamluk"));
    }

    // U168: a mercenary's fixed battlekit is the book's, so the carrying limits do not refuse it (two ranged weapons, or a
    // 2-handed one with a shield).
    [Theory]
    [InlineData("mamluk-faris-greatsword")]
    [InlineData("mamluk-faris-polearm")]
    [InlineData("mamluk-faris-pistol")]
    public void EveryMamlukFarisLoadoutIsLegal(string entry)
    {
        foreach (var faction in new[] { "principality", "sultanate" })
        {
            var loaded = Faction.Load(Path.Combine(Folder, "factions", faction + ".json"), Catalogue, Vocabulary).Value!;
            // A campaign roster, so that the list's mandatory models are not needed.
            var check = RosterValidator.Check(new WarbandRoster("Test", faction, null, 0, 4, [M(entry)]) { Campaign = true }, loaded, Catalogue);
            Assert.True(check.Legal, string.Join("\n", check.Problems));
        }
    }

    [Fact]
    public void BoughtKitStillHasToFitTheHands()
    {
        const string hands = "two 1-handed ranged weapons";
        Assert.True(Has(Check("principality", null, new RosterModel("yeoman", null, ["bolt-action-rifle", "bolt-action-rifle"], [])), hands));
        // A mercenary that buys weapons is checked as before.
        Assert.True(Has(Check("court", null, new RosterModel("scripture-guardian", null, ["great-hammer-maul", "great-hammer-maul"], [])),
            "two 1-handed melee weapons"));
    }
}
