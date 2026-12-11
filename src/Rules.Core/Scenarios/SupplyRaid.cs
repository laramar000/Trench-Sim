using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario VII, "Supply Raid" (Digital Rulebook 1.0.2, pp. 179-180; U176).
//
// Built: the attacker is the warband with more models; with equal warbands the roles roll-off winner chooses (made
// after the zone roll-off, which changes nothing: the roles never depend on the zones). Six Supply Cache Markers placed
// alternately, the defender first, each more than 6" from the table edge and from every other cache, more than 1" from
// Impassable terrain, at most one in the defender's zone and none within 12" of the attacker's zone (CacheRefusal).
// Deployment as usual, but the defender sets up at most 6 models and the attacker at most 6 + D3 (RaidCapRolled); the
// others are reinforcements. At the start of every Turn the roll-off winner rolls a D3: each player may bring that many
// reinforcements, alternately, the winner first, touching the table edge, wholly within their zone and more than 8" from
// every enemy model; a player who has run out lets the other go on to the limit; placing is not optional while a legal
// place exists. A cache is destroyed by a Success with a HEAVY Ranged Attack or any Melee Attack at it (AttackCache, a
// Shoot or Fight ACTION). Four Turns. Victory Points: 1 per enemy model taken Out of Action; at the end the attacker 1
// per destroyed cache and the defender 2 per intact one (CachesScored); 1 per Glorious Deed. A warband with no model
// on the table after the reinforcements (and none left to come), or one that flees, loses at once.
// Our readings (U176): a cache is a point; its Success Roll uses the attacker's own dice and the weapon's, the Long Range
// penalty for a shot, nothing else (no Blood Marker offer, no Risky); Rampage is the attacker warband's second
// destroyed cache; Stop Them! counts an enemy partly or wholly in the defender's zone.
// Not built: Victory or Death (campaigns only), the terrain roll-off (the map is fixed).
public static class SupplyRaid
{
    public const string ScenarioId = CampaignTables.SupplyRaid;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const int TurnLimit = 4;
    public const int CacheCount = 6;
    public const int DefenderCap = 6;
    public const int AttackerBaseCap = 6;
    public const int AttackerPointsPerCache = 1;
    public const int DefenderPointsPerCache = 2;
    public const int SaveTheSuppliesAtLeast = 4;
    public const string Ref = "1.0.2 pp. 179-180";
    public static readonly Length EdgeGap = Length.FromInches(6);
    public static readonly Length CacheGap = Length.FromInches(6);
    public static readonly Length ImpassableGap = Length.Inch;
    public static readonly Length AttackerZoneGap = Length.FromInches(12);
    public static readonly Length ReinforcementGap = Length.FromInches(8);
    public static readonly Length MeleeReach = Length.Inch;

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 0, Archetype.NoMansLand));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    public static string CacheId(int index) => $"cache-{index + 1}";

    // The attacker by warband size; null when the sizes are equal (a roll-off and a choice decide).
    public static Seat? AttackerBySize(MatchState state)
    {
        var one = TurnRules.WarbandSize(state, Seat.One);
        var two = TurnRules.WarbandSize(state, Seat.Two);
        return one == two ? null : one > two ? Seat.One : Seat.Two;
    }

    // Who places the next cache: the defender first, then alternately; null once all six are down.
    public static Seat? NextCachePlacer(RaidState raid) =>
        raid.Caches.Length >= CacheCount ? null : raid.Caches.Length % 2 == 0 ? raid.Defender : raid.Attacker;

    // Why a cache may not go at that point; null when it may.
    public static string? CacheRefusal(MatchState state, Point2 at)
    {
        if (state.Raid is not { } raid || Board.ScenarioOf(state) is not { } scenario)
        {
            return "There is no Supply Raid in progress.";
        }
        var field = scenario.Battlefield;
        if (at.X <= EdgeGap || at.Y <= EdgeGap || at.X >= field.Width - EdgeGap || at.Y >= field.Height - EdgeGap)
        {
            return "A Supply Cache must be more than 6\" from the edge of the battlefield.";
        }
        if (raid.Caches.Any(c => ExactMath.Near(c.At, at, CacheGap, strict: false)))
        {
            return "A Supply Cache must be more than 6\" from every other one.";
        }
        if (field.Terrain.Any(t => (t.Kind.HasFlag(TerrainKind.Impassable) || !t.IsWalkable) && t.Footprint.CircleTouches(at, ImpassableGap)))
        {
            return "A Supply Cache must be more than 1\" from Impassable terrain.";
        }
        if (state.SeatFor(raid.Attacker).ZoneId is { } attacking && field.Zone(attacking) is { } attackerZone && attackerZone.Area.CircleTouches(at, AttackerZoneGap))
        {
            return "No Supply Cache may be within 12\" of the attacker's deployment zone.";
        }
        if (state.SeatFor(raid.Defender).ZoneId is { } defending && field.Zone(defending) is { } defenderZone && defenderZone.Area.CircleTouches(at, Length.Zero)
            && raid.Caches.Any(c => defenderZone.Area.CircleTouches(c.At, Length.Zero)))
        {
            return "Only one Supply Cache may be in the defender's deployment zone.";
        }
        return null;
    }

    // Every legal cache point on a 1/2" grid, for the bot and LegalCommands.
    public static IEnumerable<Point2> CachePoints(MatchState state)
    {
        if (Board.ScenarioOf(state) is not { } scenario)
        {
            yield break;
        }
        var step = Length.FromThousandths(500).Thousandths;
        for (var y = step; y < scenario.Battlefield.Height.Thousandths; y += step)
        {
            for (var x = step; x < scenario.Battlefield.Width.Thousandths; x += step)
            {
                var at = new Point2(Length.FromThousandths(x), Length.FromThousandths(y));
                if (CacheRefusal(state, at) is null)
                {
                    yield return at;
                }
            }
        }
    }

    // How many models the seat may set up during Deployment (the rest are reinforcements). Null outside Supply Raid,
    // or before the attacker's D3 is rolled.
    public static int? DeployCap(MatchState state, Seat seat) =>
        state.Raid is not { } raid || !Is(state.Setup) ? null
        : seat == raid.Defender ? DefenderCap
        : raid.AttackerExtra is > 0 and var extra ? AttackerBaseCap + extra : null;

    public static IEnumerable<ModelState> Reserves(MatchState state, Seat seat) =>
        state.Models.Where(m => m.Seat == seat && !m.Deployed && m.Status != ModelStatus.OutOfAction);

    // Why a reinforcement may not be set up at that point; null when it may.
    public static string? ReinforcementRefusal(MatchState state, Seat seat, ModelState model, Point2 at)
    {
        if (Board.ScenarioOf(state) is not { } scenario || state.SeatFor(seat).ZoneId is not { } zoneId || scenario.Battlefield.Zone(zoneId) is not { } zone)
        {
            return "There is no deployment zone to bring reinforcements into.";
        }
        var radius = state.Setup!.ProfileOf(model.Id)!.BaseRadius;
        var field = scenario.Battlefield;
        if (at.X != radius && at.Y != radius && at.X != field.Width - radius && at.Y != field.Height - radius)
        {
            return "A reinforcement must be set up touching the edge of the battlefield.";
        }
        var body = new ModelBody(model.Id.Value, at, radius);
        var placed = Placement.Check(field, body, Board.AllBodies(state, model.Id), zoneId);
        if (!placed.IsLegal)
        {
            return placed.Text;
        }
        if (!zone.Area.CircleInside(at, radius))
        {
            return "A reinforcement must be set up wholly within its deployment zone.";
        }
        return Board.OnTable(state).Any(o => o.Seat != seat && Measure.IsWithin(body, Board.BodyOf(state, o)!, ReinforcementGap))
            ? "A reinforcement must be set up more than 8\" from every enemy model."
            : null;
    }

    // Legal reinforcement points for the model along the table edge in its zone, every 1/4".
    public static IEnumerable<Point2> ReinforcementPoints(MatchState state, Seat seat, ModelState model)
    {
        if (Board.ScenarioOf(state) is not { } scenario || state.SeatFor(seat).ZoneId is not { } zoneId || scenario.Battlefield.Zone(zoneId) is not { } zone)
        {
            yield break;
        }
        var radius = state.Setup!.ProfileOf(model.Id)!.BaseRadius;
        var field = scenario.Battlefield;
        var box = zone.Area.Bounds;
        var step = 250L;
        var candidates = new List<Point2>();
        for (var x = box.Min.X.Thousandths + radius.Thousandths; x <= box.Max.X.Thousandths - radius.Thousandths; x += step)
        {
            candidates.Add(new Point2(Length.FromThousandths(x), radius));
            candidates.Add(new Point2(Length.FromThousandths(x), field.Height - radius));
        }
        for (var y = box.Min.Y.Thousandths + radius.Thousandths; y <= box.Max.Y.Thousandths - radius.Thousandths; y += step)
        {
            candidates.Add(new Point2(radius, Length.FromThousandths(y)));
            candidates.Add(new Point2(field.Width - radius, Length.FromThousandths(y)));
        }
        foreach (var at in candidates.Distinct())
        {
            if (ReinforcementRefusal(state, seat, model, at) is null)
            {
                yield return at;
            }
        }
    }

    public static bool CanReinforce(MatchState state, Seat seat) =>
        Reserves(state, seat).GroupBy(m => state.Setup!.ProfileOf(m.Id)!.BaseRadius).Any(g => ReinforcementPoints(state, seat, g.First()).Any());

    // Who sets up the next reinforcement of this Turn's wave; null when the wave is over.
    public static Seat? NextReinforcer(MatchState state)
    {
        if (state.Raid?.Wave is not { } wave)
        {
            return null;
        }
        bool May(Seat s) => wave.Placed(s) < wave.Limit && CanReinforce(state, s);
        var turn = wave.Last is { } last ? last.Opponent() : wave.First;
        return May(turn) ? turn : May(turn.Opponent()) ? turn.Opponent() : null;
    }

    // Why the model may not attack the cache with that weapon; null when it may. The ACTION limits are checked by the
    // caller (a Shoot or Fight ACTION).
    public static string? AttackRefusal(MatchState state, ModelState attacker, string cacheId, AttackKind kind, int weapon)
    {
        if (state.Raid is not { } raid || raid.Caches.FirstOrDefault(c => c.Id == cacheId) is not { } cache)
        {
            return "There is no such Supply Cache.";
        }
        if (cache.Destroyed)
        {
            return "That Supply Cache is already destroyed.";
        }
        var owned = state.Setup!.ProfileOf(attacker.Id)!;
        if (Board.BodyOf(state, attacker) is not { } from || attacker.Status != ModelStatus.Standing)
        {
            return "Only a standing model on the battlefield can attack a Supply Cache.";
        }
        if (!owned.Has(kind, weapon) || weapon >= ModelProfile.GrenadeWeapon)
        {
            return kind == AttackKind.Ranged ? Board.NoSuchGun(weapon) : "The model has no such Melee Weapon.";
        }
        var profile = owned.Using(kind, weapon);
        if (kind == AttackKind.Melee)
        {
            return ExactMath.Near(from.Centre, cache.At, from.Radius + MeleeReach, strict: false) ? null : "A Melee Attack needs the Supply Cache within 1\".";
        }
        if (!profile.AttackKeywords(AttackKind.Ranged).HasFlag(WeaponKeywords.Heavy))
        {
            return "Only a Ranged Attack with the HEAVY keyword can target a Supply Cache.";
        }
        if (Board.IsEngaged(state, attacker))
        {
            return "A model within 1\" of an enemy cannot make a Ranged Attack.";
        }
        var field = Board.ScenarioOf(state)!.Battlefield;
        if (!HeightSight.SeesPoint(field, from, cache.At))
        {
            return "The Supply Cache is not in the attacker's Line of Sight.";
        }
        return ExactMath.Near(from.Centre, cache.At, from.Radius + profile.RangedRange, strict: false) ? null : "The Supply Cache is beyond the weapon's range.";
    }

    // The net DICE of the attack's Success Roll: the model's and weapon's own DICE, -1 at Long Range for a shot.
    public static int AttackDice(MatchState state, ModelState attacker, string cacheId, AttackKind kind, int weapon)
    {
        var profile = state.Setup!.ProfileOf(attacker.Id)!.Using(kind, weapon);
        var own = Dice.AttackDice.OwnDice(profile, kind);
        if (kind == AttackKind.Melee)
        {
            return own;
        }
        var cache = state.Raid!.Caches.First(c => c.Id == cacheId);
        var from = Board.BodyOf(state, attacker)!;
        var longRange = !ExactMath.Near(from.Centre, cache.At, from.Radius + Length.FromThousandths(profile.RangedRange.Thousandths / 2), strict: false);
        return own - (longRange ? 1 : 0);
    }

    // The end-of-game cache points.
    public static (int Attacker, int Defender) EndPoints(RaidState raid) =>
        (raid.Caches.Count(c => c.Destroyed) * AttackerPointsPerCache, raid.Caches.Count(c => !c.Destroyed) * DefenderPointsPerCache);
}
