namespace Roster;

// The campaign's numbers (docs/campaign.md): scenarios, experience, skills, injuries and what exploring finds.
public static class CampaignTables
{
    public const int WinPoints = 15, DrawPoints = 10, LossPoints = 7;
    public const int StartingStrength = 10, DucatsPerMatch = 100, MostModels = 22;
    public const int MaximumScars = 3, FailsUntilSure = 5, CareCost = 10;
    public const int LimitedXp = 7;
    public const string FinalScenario = "great-war";

    public static IReadOnlyList<int> Lengths { get; } = [3, 5, 8, 12];

    // Experience that earns a skill.
    public static IReadOnlyList<int> SkillAt { get; } = [2, 4, 7, 10, 13, 17];

    private static readonly string[] Early = ["claim-no-mans-land", "hunt-for-heroes", "high-ground", "relic-hunt", "supply-raid"];
    private static readonly string[] Middle = ["hunt-for-heroes", "armoured-train", "trench-warfare", "claim-no-mans-land", "dragon-hunt"];
    private static readonly string[] Late = ["trench-warfare", "dragon-hunt", "from-below", "fields-of-glory", "dont-breathe"];

    // The scenarios of match n (from 1) of a campaign: a shorter one walks through the same three tables faster.
    public static IReadOnlyList<string> Scenarios(int match, int length)
    {
        if (match >= length)
            return [FinalScenario];
        var place = 1 + (int)Math.Round((match - 1) * 11.0 / (length - 1), MidpointRounding.AwayFromZero);
        return place <= 3 ? Early : place <= 8 ? Middle : Late;
    }

    // Exploration: how many dice, and which tables, after a number of matches.
    public static int ExplorationDice(int played) => played <= 2 ? 3 : played <= 5 ? 4 : played <= 9 ? 5 : 6;

    public static IReadOnlyList<string> ExplorationTables(int played) =>
        played <= 2 ? ["common"] : played <= 5 ? ["common", "rare"] : played <= 9 ? ["rare"] : ["rare", "legendary"];

    // Skills by table and 2D6. Totals the engine cannot play are left out: the roll goes to the next one below, else above.
    public static IReadOnlyList<(string Id, string Name, IReadOnlyDictionary<int, string> Skills)> Skills { get; } =
    [
        ("melee", "Melee", new Dictionary<int, string> { [7] = "melee-proficiency", [8] = "mighty", [10] = "surgical-strike", [11] = "champion" }),
        ("ranged", "Ranged", new Dictionary<int, string> { [3] = "hunter", [4] = "gunslinger", [5] = "far-shot", [6] = "sharp-eyes", [7] = "ranged-proficiency", [10] = "hip-shot" }),
        ("stealth", "Stealth", new Dictionary<int, string> { [6] = "athletic", [7] = "sprinter", [9] = "incoming", [10] = "nimble", [11] = "dodge" }),
        ("wild", "Wildcard", new Dictionary<int, string> { [3] = "war-luck", [4] = "only-a-scratch", [5] = CampaignMarks.BadCompany, [6] = "scavenger", [8] = "show-off", [9] = "high-friends", [10] = "glory-hound", [11] = "war-stories" }),
    ];

    // An ELITE's injury by D66; the rest of the table is a full recovery. (12 captured, 35 out of the next match, 36
    // robbed, 65 experience: Campaign knows them; 25 and 33 cannot be played and are rolled again.)
    public static IReadOnlyDictionary<int, string> Injuries { get; } = new Dictionary<int, string>
    {
        [13] = "frayed-nerves", [14] = "hand-wound", [15] = "lost-eye", [16] = "chest-wound", [21] = "sleepless",
        [22] = "head-wound", [23] = "shell-shock", [24] = "dark-memory", [26] = "lost-arm", [31] = "leg-wound",
        [32] = "costly-care", [34] = "torn-muscle", [64] = "hardened", [66] = "grudge",
    };

    public static bool Scars(string injury) => injury is not ("hardened" or "grudge");

    // Entries that never become ELITE, and those whose experience stops early.
    private static readonly string[] NoPromotion = ["wretched", "assault-beast", "plague-thrall", "amalgam", "plague-hound", "ecclesiastic-prisoner", "reliquary-walker", "chain-fiend"];
    private static readonly string[] Limited = ["brazen-bull", "alchemical-lion", "homunculus", "bombard-witch", "sanctified-giant", "fallen-saint", "pit-locust"];

    public static bool MayBePromoted(ModelEntry e) => !IsMercenary(e) && !NoPromotion.Contains(e.Id) && !e.Id.EndsWith("-thrall", StringComparison.Ordinal);
    public static bool IsMercenary(ModelEntry e) => e.HasKeyword("MERCENARY");
    public static int MostXp(ModelEntry e) => Limited.Contains(e.Id) ? LimitedXp : SkillAt[^1];

    // One thing a place offers. Effect: words joined by '+', read by Campaign.Take.
    public sealed record Offer(string Text, string Effect);

    public sealed record Place(string Table, int Total, string Name, IReadOnlyList<Offer> Offers)
    {
        public string Id => $"{Table}-{Total}";
    }

    public static IReadOnlyList<Place> Places { get; } =
    [
        new("common", 4, "Hidden Still", [new("Two ELITES gain 1 XP", "xp:2"), new("30 ducats", "ducats:30")]),
        new("common", 5, "Heavy Crate", [new("One piece of HEAVY battlekit", "pick:heavy:999:999:1")]),
        new("common", 6, "Wayside Chapel", [new("A Field Shrine", "give:field-shrine"), new("2 Glory", "glory:2")]),
        new("common", 8, "Dropped Satchel", [new("One piece of equipment, up to 30 ducats", "pick:equipment:30:30:1")]),
        new("common", 9, "Straggler", [new("A free recruit, up to 30 ducats", "pick:recruit:30:30:1")]),
        new("common", 10, "Fallen Patrol", [new("Helmet, armour, one gun up to 15 ducats", "give:combat-helmet,standard-armour+maybe:medi-kit,mountaineer-kit,shovel+pick:ranged:15:15:1")]),
        new("common", 11, "Old Battlefield", [new("2 Glory", "glory:2")]),
        new("common", 14, "Drill Yard", [new("One ELITE rolls its last skill again", "pick:drill:0:0:1")]),
        new("common", 16, "Marksman's Perch", [new("One rifle, up to 35 ducats", "pick:rifle:35:35:1")]),
        new("common", 18, "Fallen Officer", [new("Reinforced armour, helmet, shield, axe", "give:reinforced-armour,combat-helmet,trench-shield,sword-axe"), new("2 Glory", "glory:2")]),
        new("common", 20, "Supply Dump", [new("Battlekit up to 120 ducats in all", "pick:any:120:120:99")]),
        new("rare", 9, "Observation Post", [new("+1 exploration die from now on", "die")]),
        new("rare", 11, "Merchant's Cellar", [new("+10 ducats from every exploration", "loot:10")]),
        new("rare", 12, "Field Surgery", [new("Remove one scar", "pick:scar:0:0:1")]),
        new("rare", 19, "Lost Standard", [new("4 Glory", "glory:4")]),
        new("rare", 21, "Ruined Abbey", [new("4 Glory", "glory:4"), new("120 ducats", "ducats:120")]),
        new("rare", 25, "Officers' Vault", [new("4 Glory", "glory:4"), new("100 ducats", "ducats:100")]),
        new("rare", 32, "Strange Machine", [new("Heal one injury and its scar", "pick:injury:0:0:1")]),
        new("legendary", 6, "Royal Armoury", [new("Two pieces, up to 100 ducats each", "pick:any:100:200:2")]),
        new("legendary", 8, "Buried Treasury", [new("6D6 x 10 ducats", "hoard"), new("3 + D3 Glory", "honours")]),
        new("legendary", 12, "Paymaster's Wagon", [new("150 ducats", "ducats:150"), new("5 Glory", "glory:5")]),
        new("legendary", 16, "Captured Banner", [new("D3 campaign points", "points")]),
        new("legendary", 23, "Hall of Heroes", [new("Trade up to 10 Glory for campaign points", "trade:10")]),
    ];
}
