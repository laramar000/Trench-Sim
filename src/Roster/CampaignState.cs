using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roster;

// A campaign as it is kept between matches (docs/campaign.md): two warbands, their strongboxes and where each stands in
// the steps after a match. Plain data with setters, saved as JSON by the source-generated context below (the browser
// build is trimmed). Campaign holds the rules; nothing else changes this.
public sealed class CampaignState
{
    public const string FormatName = "trench-sim.campaign";
    public const int CurrentVersion = 1;

    public string Format { get; set; } = FormatName;
    public int Version { get; set; } = CurrentVersion;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    // Dice come from the seed and how many were rolled, so loading a campaign again never changes a roll.
    public uint Seed { get; set; }
    public uint Rolls { get; set; }

    public int Length { get; set; }
    public int Played { get; set; }

    // The next match: its scenario, who may choose it (-1: it was rolled) and a random battlefield's id ("": its own map).
    public string Scenario { get; set; } = "";
    public int Chooser { get; set; } = -1;
    public string Map { get; set; } = "";

    // The match being fought: a result is taken once, for this ticket only.
    public string Ticket { get; set; } = "";

    public List<CampaignSide> Sides { get; set; } = [];
    public List<CampaignMatch> History { get; set; } = [];
}

public sealed class CampaignMatch
{
    public string Scenario { get; set; } = "";
    public int Winner { get; set; } = -1;
    public List<int> Points { get; set; } = [];
}

public sealed class CampaignSide
{
    public string Name { get; set; } = "";
    public string Faction { get; set; } = "";
    public string? Variant { get; set; }
    public int Ducats { get; set; }
    public int Glory { get; set; }
    public int Points { get; set; }
    public int Wins { get; set; }
    public int NextModel { get; set; } = 1;
    public List<CampaignModel> Models { get; set; } = [];
    public List<CampaignKit> Arsenal { get; set; } = [];

    // Who is fighting, in the order of the match's models.
    public List<int> Fighting { get; set; } = [];

    // The step this side is at: promote, explore, reroll, found or camp.
    public string Step { get; set; } = "camp";
    public int PromotionDice { get; set; }
    public int FailedPromotions { get; set; }

    public List<int> Dice { get; set; } = [];
    public List<int> Rerolled { get; set; } = [];
    public int Rerolls { get; set; }
    public string Table { get; set; } = "";
    public bool Won { get; set; }
    public int ExtraDice { get; set; }
    public int LootBonus { get; set; }
    public List<string> Places { get; set; } = [];

    // What the place found lets this side choose: how many picks and ducats are left ("" until an option is taken).
    public string Pick { get; set; } = "";
    public int Picks { get; set; }
    public int PickBudget { get; set; }

    // Reinforcement money only hires.
    public bool Reinforcing { get; set; }

    public List<string> News { get; set; } = [];
}

public sealed class CampaignModel
{
    public int Id { get; set; }
    public string Entry { get; set; } = "";
    public string Name { get; set; } = "";
    public List<CampaignKit> Kit { get; set; } = [];
    public List<string> Upgrades { get; set; } = [];
    public bool Promoted { get; set; }
    public int Xp { get; set; }
    public int Advances { get; set; }
    public int Scars { get; set; }
    public List<string> Injuries { get; set; } = [];
    public List<string> Skills { get; set; } = [];

    // An advancement being rolled: the tables picked, then the skills on offer.
    public List<string> Tables { get; set; } = [];
    public List<string> Offers { get; set; } = [];

    public int Misses { get; set; }
    public int Ransom { get; set; }
    public bool Shaken { get; set; }
    public bool Benched { get; set; }

    // Hired in this camp: dismissing it gives the whole price back.
    public bool Fresh { get; set; }
    public List<string> FreshUpgrades { get; set; } = [];

    // The last match: whether it fought and did a Glorious Deed.
    public bool Fought { get; set; }
    public bool Deed { get; set; }
}

public sealed class CampaignKit
{
    public string Id { get; set; } = "";

    // Found, not bought: it does not count towards the force's cost.
    public bool Free { get; set; }

    // Bought in this camp: it sells for what it cost.
    public bool Fresh { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, MaxDepth = 16)]
[JsonSerializable(typeof(CampaignState))]
internal sealed partial class CampaignJson : JsonSerializerContext;
