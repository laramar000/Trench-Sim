using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario IX, "Fields of Glory" (Digital Rulebook 1.0.2, pp. 185-186; U169).
//
// Built: the Trench Lines battlefield archetype with two deployment zones 24" apart; no Objectives; four Turns; the
// usual deployment (zone roll-off, then alternating); Victory Points only from Glorious Deeds, 1 each, 1 more for Elite
// Hunter, Personal Revenge and Risk It All, 2 more for Trench Raider (Deeds.PointsFor); a warband with no model on the
// battlefield, or one that flees, loses at once.
// Not built: the Death From Above deed (the Diving Charge is not in the engine) and Risk It All (no single record of
// every Risky roll yet); the terrain roll-off (the map is fixed or generated).
public static class FieldsOfGlory
{
    public const string ScenarioId = CampaignTables.FieldsOfGlory;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const int TurnLimit = 4;

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 0, Archetype.TrenchLines));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;
}
