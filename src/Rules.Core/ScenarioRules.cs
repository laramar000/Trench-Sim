using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Rules.Core;

// Read-only, for the client (proposal J, stage J3a, approved by Jason on 2026-10-20): what the scenario being played
// says about scoring and how the match ends, in words, built from the numbers the rules use (Scoring, the setup's turn
// limit and objective ids, Reducer.TerminalReason's three endings). Only scenarios the rules implement have one; any
// other gives null, so the client never shows a made-up or generic text. Nothing here changes a rule or a state.
public sealed record ScenarioRules(
    string Id,
    string Name,
    string Pages,
    IReadOnlyList<string> ObjectiveIds,
    int PointsPerObjective,
    int TurnLimit,
    IReadOnlyList<string> Scoring,
    IReadOnlyList<string> MatchEnds,
    IReadOnlyList<string> Provisional)
{
    public static ScenarioRules? Of(MatchSetup? setup)
    {
        if (setup?.Scenario is not null && DontBreathe.Is(setup))
        {
            return DontBreatheRules(setup);
        }
        if (setup?.Scenario is { } trenches && TrenchWarfare.Is(setup))
        {
            return TrenchWarfareRules(setup, trenches);
        }
        if (setup?.Scenario is not null && FieldsOfGlory.Is(setup))
        {
            return FieldsOfGloryRules(setup);
        }
        if (setup?.Scenario is not null && GreatWar.Is(setup))
        {
            return GreatWarRules(setup);
        }
        if (setup?.Scenario is { } hunt && HuntForHeroes.Is(setup))
        {
            return HuntForHeroesRules(setup, hunt);
        }
        if (setup?.Scenario is not null && DragonHunt.Is(setup))
        {
            return DragonHuntRules(setup);
        }
        if (setup?.Scenario is not null && ArmouredTrain.Is(setup))
        {
            return ArmouredTrainRules(setup);
        }
        if (setup?.Scenario is not null && FromBelow.Is(setup))
        {
            return FromBelowRules(setup);
        }
        if (setup?.Scenario is not null && RelicHunt.Is(setup))
        {
            return RelicHuntRules(setup);
        }
        if (setup?.Scenario is not null && SupplyRaid.Is(setup))
        {
            return SupplyRaidRules(setup);
        }
        if (setup?.Scenario is { } heights && HighGround.Is(setup))
        {
            return HighGroundRules(setup, heights);
        }
        if (setup?.Scenario is not { } scenario || setup.ScenarioId != ClaimNoMansLand.ScenarioId)
        {
            return null;
        }
        var points = Rules.Core.Scoring.PointsPerObjective;
        return new ScenarioRules(
            ClaimNoMansLand.ScenarioId,
            "Claim No Man's Land (Scenario I)",
            "1.0.2 pp. 151-153",
            [.. scenario.ObjectiveIds],
            points,
            setup.TurnLimit,
            [
                $"At the end of each Turn, each Objective a warband controls scores {points} Victory Points.",
                "A warband controls an Objective when more of its models than enemy models are on or in the piece; being within 1\" of it does not count (rules 1.1). Down models count; Out of Action models do not.",
                DeedsLine(setup),
            ],
            [
                $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
                "A warband with no model left on the battlefield loses at once.",
                "A warband that flees (a failed Morale test while Shaken, or choosing to Sound the Retreat) loses at once (p. 50).",
            ],
            [
                "The table, deployment zones and terrain are a fixed layout: the book does not print them (U32).",
                "What counts as \"on\" an Objective is an interpretation (U36).",
                "Equal Victory Points are a draw (p. 148, U40).",
                DeedsCounted,
                "Rules 1.1 removed the Sniper and Cast Them Down deeds from this scenario.",
            ]);
    }

    // Glorious Deeds (U96): the scenario's deeds, each worth 1 VP to the warband that completes it first.
    private static string DeedsLine(MatchSetup setup) =>
        $"Glorious Deeds: each scores {Deeds.VictoryPoints} VP for the warband that completes it first, once per game: {string.Join(", ", Deeds.For(setup).Select(Deeds.Name))}.";

    private const string DeedsCounted = "A Glorious Deed's Victory Point is counted when the deed is completed, not at the end of the game; the final total is the same (U96).";

    // U169: Scenario IX.
    private static ScenarioRules FieldsOfGloryRules(MatchSetup setup) => new(
        FieldsOfGlory.ScenarioId,
        "Fields of Glory (Scenario IX)",
        "1.0.2 pp. 185-186",
        [],
        0,
        setup.TurnLimit,
        [
            "There are no Objectives: Victory Points come only from Glorious Deeds.",
            $"Each deed scores 1 VP for the warband that completes it first, once per game; Elite Hunter and Personal Revenge score 1 more, Trench Raider 2 more: {string.Join(", ", Deeds.For(setup).Select(Deeds.Name))}.",
            $"Trench Raider: a trench section at least {Deeds.RaidLength} long and wholly within {Deeds.RaidReach} of the enemy deployment zone is captured with a friendly model in it and no enemy model within 1\" of it.",
        ],
        [
            $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model left on the battlefield loses at once.",
            "A warband that flees (a failed Morale test while Shaken, or choosing to Sound the Retreat) loses at once (p. 50).",
        ],
        [
            "The table and terrain are a fixed Trench Lines layout made by the map generator; the terrain roll-off is not played.",
            "Trench Raider is checked whenever an activation ends (U169).",
            "Equal Victory Points are a draw (p. 148, U40).",
            DeedsCounted,
        ]);

    // U176: Scenario VII.
    private static ScenarioRules SupplyRaidRules(MatchSetup setup) => new(
        SupplyRaid.ScenarioId,
        "Supply Raid (Scenario VII)",
        SupplyRaid.Ref,
        [],
        0,
        setup.TurnLimit,
        [
            "The warband with more models attacks; with equal warbands the winner of a roll-off chooses.",
            $"Before deployment the players set up {SupplyRaid.CacheCount} Supply Caches, alternately, the defender first: each more than 6\" from the table edge and from the other caches, more than 1\" from Impassable terrain, at most one in the defender's zone and none within 12\" of the attacker's zone.",
            $"The defender sets up at most {SupplyRaid.DefenderCap} models and the attacker at most {SupplyRaid.AttackerBaseCap} + D3; the rest are reinforcements.",
            "At the start of each Turn the roll-off winner rolls a D3: each player may set up that many reinforcements, alternately, the winner first, touching the table edge, wholly within its zone and more than 8\" from every enemy model.",
            "A HEAVY Ranged Attack (a Shoot ACTION) or any Melee Attack (a Fight ACTION) at a Supply Cache destroys it on a Success.",
            $"Each enemy model taken Out of Action scores 1 VP. At the end of the game the attacker scores {SupplyRaid.AttackerPointsPerCache} VP per destroyed cache and the defender {SupplyRaid.DefenderPointsPerCache} VP per intact cache.",
            DeedsLine(setup),
        ],
        [
            $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model on the battlefield once the Turn's reinforcements are in loses at once.",
            "A warband that flees (a failed Morale test while Shaken, or choosing to Sound the Retreat) loses at once (p. 50).",
        ],
        [
            "The table and terrain are a fixed No Man's Land layout; the terrain roll-off is not played (U176).",
            "The roles are settled after the zone roll-off; they never depend on the zones (U176).",
            "A cache is a point. Its attack's Success Roll uses the model's and the weapon's own DICE and Long Range for a shot; no Blood Markers are offered and it is not Risky (U176).",
            "Rampage is the attacker's second destroyed cache; Stop Them! counts an enemy partly or wholly in the defender's zone (U176).",
            "Not built: Victory or Death (campaigns only).",
            "Equal Victory Points are a draw (p. 148, U40).",
            DeedsCounted,
        ]);

    // U177: Scenario III.
    private static ScenarioRules RelicHuntRules(MatchSetup setup) => new(
        RelicHunt.ScenarioId,
        "Relic Hunt (Scenario III)",
        RelicHunt.Ref,
        [],
        0,
        setup.TurnLimit,
        [
            "Six Reliquary Markers: Reliquaries 1 and 2 are removed at the end of Turn 1, 3 and 4 at the end of Turn 2.",
            "Claim Reliquary ACTION: a model within 1\" of a Reliquary makes a Success Roll; on a Success it is claimed for its side for the rest of the Turn, and no one may claim it again that Turn.",
            $"Each player sets up at most {RelicHunt.DeployCap} models (a base of 40 mm or larger counts as 2); the rest are reinforcements. INFILTRATORS deploy normally.",
            "At the start of each Turn the roll-off winner rolls a D3: each player may set up that many reinforcements, alternately, the winner first, touching the table edge, wholly within its zone and more than 8\" from every enemy model.",
            "To the Death: neither side takes Morale Checks or may flee.",
            $"At the end of Turns 1 to 3 each Reliquary claimed scores 1 VP (at most {RelicHunt.MaxEarlyPoints} a Turn); at the end of Turn 4, {RelicHunt.LatePoints} VP each.",
            DeedsLine(setup),
        ],
        [
            $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model on the battlefield once the Turn's reinforcements are in loses at once.",
        ],
        [
            "The table and terrain are a fixed No Man's Land layout; the terrain roll-off is not played (U177).",
            "A Reliquary is a point; within 1\" is measured from the model's base (U177).",
            "Equal Victory Points are a draw (p. 148, U40).",
            DeedsCounted,
        ]);

    // U194: Scenario VI.
    private static ScenarioRules DragonHuntRules(MatchSetup setup) => new(
        DragonHunt.ScenarioId,
        "Dragon Hunt (Scenario VI)",
        DragonHunt.Ref,
        [],
        0,
        setup.TurnLimit,
        [
            "The Dragon arrives at the start of Turn 2. After each activation a D6: on a 6 it acts; it acts at least once a Turn.",
            "It goes for the closest model that attacked it, else the closest; flies up to 10\"; bites and tail-swipes within 1\", or breathes fire within 10\".",
            "Attack it with a Shoot or Fight ACTION. Armour -3, -1 INJURY DICE. Three Out of Action results only mark it (4 VP each); then it counts them as Down until it holds 6 BLOOD MARKERS; then it can be slain (6 VP).",
            "Climb onto it by ending a move with the whole base on it (Difficult ground). Up there every Success Roll is Risky, attacks on it get +1 DICE and lose the -1 INJURY DICE, and it cannot attack you. When it moves you go with it, then roll to hold on.",
            "1 VP per enemy model you take Out of Action, at most 4 a Turn.",
            DeedsLine(setup),
        ],
        [
            "After Turn 4 a D6: on a 3+ a fifth Turn. More Victory Points wins; equal points are a draw.",
            "A warband with no model on the battlefield, or that flees, loses at once.",
        ],
        [
            "The Dragon flies over terrain; blasts do not catch it (U194). Its back is 3\" up (U196).",
            DeedsCounted,
        ]);

    // U193: Scenario V.
    private static ScenarioRules ArmouredTrainRules(MatchSetup setup) => new(
        ArmouredTrain.ScenarioId,
        "Armoured Train (Scenario V)",
        ArmouredTrain.Ref,
        [],
        0,
        setup.TurnLimit,
        [
            "Unlock Wagon: at a locked wagon's door (its ladders), a Success Roll; the wagon then shows D3 Supply Crates there.",
            $"Draw Supplies: within 1\" of a crate, a Success Roll; 1 BLESSING MARKER, the crate is emptied, {ArmouredTrain.DrawPoints} VP.",
            $"Carry a crate to a table edge in a Deployment Zone and escape with it: {ArmouredTrain.EscapePoints} VP. A carrier may only Move or Retreat; attacked in melee, Down or Out of Action it leaves the crate.",
            "Gun Battery on the middle wagon: 48\", +2 INJURY DICE, HEAVY, IGNORE ARMOUR, pushes; not for a model that has moved. INFILTRATORS deploy normally.",
            DeedsLine(setup),
        ],
        [
            $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model on the battlefield, or that flees, loses at once.",
        ],
        [
            "The train stands on 5\" embankments with Open sides. Models cross the bridge by its ends or pass under it (U197).",
            "The wagons are 3\" tall; an escaped model is no casualty for Morale; crates cannot be destroyed (U193).",
            DeedsCounted,
        ]);

    // U192: Scenario VIII.
    private static ScenarioRules FromBelowRules(MatchSetup setup) => new(
        FromBelow.ScenarioId,
        "From Below (Scenario VIII)",
        FromBelow.Ref,
        [],
        0,
        setup.TurnLimit,
        [
            $"Three Ichor Pits, Difficult terrain, each holding {FromBelow.SamplesPerPit} samples.",
            "While a pit holds samples: a model touching it that takes an ACTION takes 1 BLOOD MARKER after it; one that ends its activation touching it, or is forced into it, takes an Injury Roll.",
            "Sample ACTIONS, no roll: take from a pit or the ground, trade with a friend touching, steal from a Down enemy touching, secure at a Deployment Zone's table edge (1 VP each).",
            "A model taken Out of Action drops its samples where it was. INFILTRATORS setting up by their own rule keep 6\" from the pits.",
            DeedsLine(setup),
        ],
        [
            $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model on the battlefield, or that flees, loses at once.",
        ],
        [
            "The table is a fixed layout with the pits on the centre line; the terrain roll-off is not played (U192).",
            "Touching a pit means the base overlaps or meets it (U192).",
            DeedsCounted,
        ]);

    // U179: Scenario X.
    private static ScenarioRules DontBreatheRules(MatchSetup setup) => new(
        DontBreathe.ScenarioId,
        "Don't Breathe (Scenario X)",
        DontBreathe.Ref,
        [],
        0,
        setup.TurnLimit,
        [
            "The warband with more models attacks; with equal numbers a roll-off decides. The defender holds the zone with the six trench sections and four Bunkers.",
            $"The defender lays 12 Gas Mine Markers: at least {DontBreathe.MinesInArea} in the Mine Placement Area, up to {DontBreathe.MinesInZone} in its own zone, and secretly picks {DontBreathe.Duds} duds.",
            "A model that moves within 3\" of a Gas Mine Marker halts while it is revealed. A live one explodes like a mine and leaves a Gas Cloud.",
            "A Gas Cloud places 1 BLOOD MARKER on every model within 6\" of its centre when it appears, and on a model within 6\" when that model activates.",
            $"The defender deploys at most {DontBreathe.DefenderCap} models and the attacker at most {DontBreathe.AttackerBaseCap}+D3; the rest come on as reinforcements at the start of each Turn.",
            "Attacking INFILTRATORS set up by their own rule cannot be within 8\" of a Bunker.",
            "At the end of each Turn: 1 VP to the defender for each trench section it holds, as in Trench Warfare.",
            $"At the end of the game: {DontBreathe.BunkerPoints} VP for each Bunker you control (more of your models within 1\" of it than enemy models).",
            DeedsLine(setup),
        ],
        [
            $"After Turn {setup.TurnLimit}, or the Turn the game-length roll ends it: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model on the battlefield, or one that flees, loses at once.",
        ],
        [
            "The table, trench sections and Bunkers are a fixed layout; the terrain roll-off is not played and the defender does not place them (U179).",
            "Bunkers are ruined buildings models can stand in; a Bunker is measured from the whole terrain piece (U179).",
            "Equal Victory Points are a draw (p. 148, U40).",
        ]);

    // U178: Scenario II.
    private static ScenarioRules HuntForHeroesRules(MatchSetup setup, Scenario scenario) => new(
        HuntForHeroes.ScenarioId,
        "Hunt for Heroes (Scenario II)",
        HuntForHeroes.Ref,
        [.. scenario.ObjectiveIds],
        0,
        setup.TurnLimit,
        [
            "Four Objectives, each a whole ruined building. A warband controls one with more of its models on, in or within 1\" of it than enemy models.",
            "INFILTRATORS set up by their own rule cannot be within 8\" of an Objective.",
            $"After deployment each player secretly names up to {HuntForHeroes.MaxMarks} enemy ELITE models as Marks and one friendly ELITE model as its Asset.",
            "At the start of each Turn after the first, a D6: on a 5 or 6 a D3 picks an Unforeseen Event. 1 Rising Fog: Ranged Weapons have their Range halved this Turn and the next. 2 Rain, Mud and Guts: -2 DICE to Melee Attacks this Turn and the next. 3 Deep Craters: players place pits.",
            "At the end of each Turn: 1 VP for each Objective with one of your models within 1\" of it, and 1 VP for each Objective you control.",
            $"At the end of the game the picks are revealed: {HuntForHeroes.MarkPoints} VP for each enemy Mark taken Out of Action, {HuntForHeroes.AssetPoints} VP if your Asset was not.",
            DeedsLine(setup),
        ],
        [
            $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model on the battlefield, or one that flees, loses at once.",
        ],
        [
            "The table and terrain are a fixed No Man's Land layout; the terrain roll-off is not played (U178).",
            "Sharp Shooter's \"in cover\" is read as: a shot from the target back at the model would have the Cover modifier (U178).",
            "Equal Victory Points are a draw (p. 148, U40).",
            DeedsCounted,
        ]);

    // U174: Scenario XI.
    private static ScenarioRules HighGroundRules(MatchSetup setup, Scenario scenario) => new(
        HighGround.ScenarioId,
        "The High Ground (Scenario XI)",
        "1.0.2 pp. 192-194",
        [.. scenario.ObjectiveIds],
        Rules.Core.Scoring.PointsPerObjective,
        setup.TurnLimit,
        [
            $"At the end of each Turn, each Objective a warband controls scores {Rules.Core.Scoring.PointsPerObjective} Victory Points. Each Objective is a whole tower.",
            "A warband controls an Objective when more of its models than enemy models are on it or within 1\" of it; a warband with models on the tower beats one with none on it. Down models count; Out of Action models do not.",
            "Each time a model takes an enemy model Out of Action with a Melee Attack that has the Diving Charge modifier, its warband scores 1 VP.",
            $"After deployment each player secretly picks a Top Priority Objective. At the end of the game each warband scores {HighGround.PriorityBonus} VP if it controls its opponent's pick and {HighGround.PriorityBonus} VP if it controls its own.",
            DeedsLine(setup),
        ],
        [
            $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model left on the battlefield loses at once.",
            "A warband that flees (a failed Morale test while Shaken, or choosing to Sound the Retreat) loses at once (p. 50).",
        ],
        [
            "The table, zones and towers are a fixed layout; the terrain roll-off is not played (U174).",
            "INFILTRATORS set up outside their zone by their own rule may not be within 3\" of an Objective.",
            "When both players pick the same Top Priority, the warband that controls it scores both bonuses (U174).",
            "A model taken Down within 1\" of a tower's edge rolls first; on a failure it falls to the ground beside it (U175).",
            "Not built: Victory or Death (campaigns only).",
            "Equal Victory Points are a draw (p. 148, U40).",
            DeedsCounted,
        ]);

    // U171: Scenario XII.
    private static ScenarioRules GreatWarRules(MatchSetup setup) => new(
        GreatWar.ScenarioId,
        "Great War (Scenario XII)",
        "1.0.2 p. 195",
        [],
        0,
        setup.TurnLimit,
        [
            "There are no Objectives and no Glorious Deeds.",
            "Each enemy model taken Out of Action scores its Cost, with its Battlekit and upgrades: ducats divided by 10 plus Glory divided by 3, each rounded up.",
            "To the death: neither side takes Morale Checks, so no warband can flee.",
        ],
        [
            $"After Turn {setup.TurnLimit}: the warband with more Victory Points wins; equal points are a draw.",
            "A warband with no model left on the battlefield loses at once.",
        ],
        [
            "The table and terrain are a fixed layout; the terrain roll-off is not played.",
            "The practice warbands have no prices, so their models score nothing: those matches are won by elimination or drawn.",
            "A model's Victory Points are counted when it is taken Out of Action, not at the end of the game; the final total is the same.",
            "Equal Victory Points are a draw (p. 148, U40).",
        ]);

    // Trench-maps stage S6: Scenario IV.
    private static ScenarioRules TrenchWarfareRules(MatchSetup setup, Scenario scenario)
    {
        var sections = TrenchWarfare.ScoringSections(scenario.Battlefield);
        return new ScenarioRules(
            TrenchWarfare.ScenarioId,
            "Trench Warfare (Scenario IV)",
            "1.0.2 pp. 161-163",
            [],
            0,
            setup.TurnLimit,
            [
                $"At the end of each Turn, each trench section at least {TrenchWarfare.ScoringLength} long ({string.Join(", ", sections.Select(t => t.Id))}) scores:",
                $"the defender {TrenchWarfare.DefenderHeld} VP if a defending model is in it, {TrenchWarfare.DefenderAlone} VP if no attacking model is;",
                $"the attacker {TrenchWarfare.AttackerHeld} VP if an attacking model is in it, {TrenchWarfare.AttackerAlone} VP if no defending model is.",
                DeedsLine(setup),
                "A model is in a trench when more than half its base is in the trench network (U81). Down models count; Out of Action models do not.",
            ],
            [
                $"At the end of Turn {TrenchWarfare.LengthRollTurn} the attacker rolls a D6: on 1-{TrenchWarfare.EndsOnOrBelow} the game ends, otherwise it ends after Turn {TrenchWarfare.TurnLimit}. The warband with more Victory Points wins; equal points are a draw.",
                "A warband with no model left on the battlefield loses at once.",
                "A warband that flees (a failed Morale test while Shaken, or choosing to Sound the Retreat) loses at once (p. 50).",
            ],
            [
                "A roll-off decides the roles: its winner chooses who attacks (a one-off game, p. 161). The attacker deploys first, then the players alternate (p. 162).",
                "The defender takes the deployment zone with the map's trench lines and the attacker the other: the zone roll-off is not played (U88).",
                "A trench section's length is the longer side of the rectangle around it (U88).",
                $"Before deployment the defender sets up {Mines.Count} Mine Markers (1\" discs) in the {Mines.PlacementDepth} strip of its zone facing the attacker, {Mines.Duds} of them secret duds known only to the defender and the server (p. 162, U93).",
                $"A model whose base comes within {Mines.TriggerRange} of a marker halts there and the marker is revealed: a live mine makes an Injury Roll (no Blood Markers) and adds 1 SHRAPNEL marker; a dud does nothing. Then the move goes on unless the model is taken Down.",
                "Not built yet: the defender's halved ducats and the card's own Infiltrator rule (Infiltrators set up up to 6\" outside their zone).",
                "Equal Victory Points are a draw (p. 148, U40).",
                DeedsCounted,
                "Victory or Death is a campaign deed and is left out of this one-off game.",
            ]);
    }
}
