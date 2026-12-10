using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario XII, "Great War" (Digital Rulebook 1.0.2, p. 195; U171).
//
// Built: two deployment zones 24" apart on any battlefield archetype (the map picks it); no Objectives; five Turns; the
// usual deployment (zone roll-off, then alternating); no Morale Checks, so no warband can flee; no Glorious Deeds; a
// warband with no model on the battlefield loses at once; otherwise the warband with more Victory Points after Turn 5
// wins. Victory Points: each enemy model taken Out of Action scores its Cost (Battlekit and upgrades included) divided
// by 10 for ducats and by 3 for Glory, each rounded up and added together (PointsFor).
// Not built: the terrain roll-off (the map is fixed or generated). Warbands without prices (the practice warbands)
// score nothing for their models, so their matches are won by elimination or drawn.
public static class GreatWar
{
    public const string ScenarioId = CampaignTables.GreatWar;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const int TurnLimit = 5;

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 0, null));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    // What an enemy model taken Out of Action scores.
    public static int PointsFor(ModelProfile? profile) =>
        profile is null ? 0 : (profile.CostDucats + 9) / 10 + (profile.CostGlory + 2) / 3;
}
