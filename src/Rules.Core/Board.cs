using System.Collections.Immutable;
using Rules.Core.Dice;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// What a ranged attack looks like from the current positions: either why it cannot be made, or the facts that
// set its modifiers. Computed the same way when a command is decided and when its event is checked.
internal sealed record AttackAssessment(
    ReasonCode? Refusal,
    string Text,
    string RuleRef,
    bool LongRange = false,
    bool InCover = false,
    string? CoverTerrainId = null,
    ModelLevel AttackerLevel = ModelLevel.Ground,
    ModelLevel TargetLevel = ModelLevel.Ground,
    bool IntoMelee = false,
    bool Elevated = false)
{
    public bool IsLegal => Refusal is null;
}

// Questions about positions in a state. Pure functions that delegate every geometric decision to the M3 geometry
// (Movement, Placement, Measure, Cover, LineOfSight, Elevation). Nothing here measures anything itself.
internal static class Board
{
    // Roster stage R5f (U110): the cover piece an event names when the target's COVER keyword gives it the Cover or
    // Defended Obstacle modifier (p. 54) and no piece of terrain does.
    public const string CoverKeyword = "COVER";

    // Roster stage R5f (U110): the model has the COVER keyword: always (a shield with COVER), or dug in with a Shovel
    // while it stands where it started the game.
    // Roster stage R6b (U118): or fortified by a Fortify ACTION where it stands; DugInAt holds that spot too.
    public static bool HasCover(MatchState state, ModelState model) =>
        state.Setup?.ProfileOf(model.Id) is { } profile && model.Position is { } at
        && (profile.HasCover || model.DugInAt == at);

    // Roster stage R5f (U110): a model starts the game on Open terrain when its centre is on no Difficult or Dangerous
    // piece.
    public static bool OnOpenTerrain(MatchState state, Point2 at) =>
        ScenarioOf(state)?.Battlefield is not { } field
        || !field.Terrain.Any(t => (t.Kind & (TerrainKind.Difficult | TerrainKind.Dangerous)) != 0 && t.Footprint.Parts.Any(r => r.Contains(at)));

    public const string RefAttack = "1.0.2 pp. 42-44";
    public const string RefMove = "1.0.2 pp. 34-35";
    public const string RefCharge = "1.0.2 pp. 34, 36-37";
    public const string RefRetreat = "1.0.2 pp. 35, 37";
    public const string RefMelee = "1.0.2 pp. 45-46, 49";
    public const string RefIntoMelee = "1.0.2 p. 42";
    public const string RefScatter = "1.0.2 p. 57";
    public const string RefBlast = "1.0.2 p. 53";
    public const string RefObjectives = "1.0.2 pp. 152-153";
    public static readonly Length EngagementRange = Length.Inch;

    // The table as played: the scenario's, with any Field Shrine set up on it (rules 1.1, U189) as Impassable terrain.
    // Hunt for Heroes Deep Craters (U191): and with its pits.
    public static Scenario? ScenarioOf(MatchState state) =>
        state.Shrines.IsDefaultOrEmpty && state.Craters.IsDefaultOrEmpty && state.SetPieces.IsEmpty && state.Razed.IsEmpty && state.Dragon is not { Slain: false } || state.Setup?.Scenario is not { } scenario
            ? state.Setup?.Scenario : WithShrines(scenario, state.Shrines, state.Craters, state.Dragon is { Slain: false } dragon ? dragon.At : null, state.SetPieces, state.Razed);

    private sealed class ShrineCache
    {
        // Replaced whole, never changed in place: a reader on another thread sees the old map or the new one.
        public ImmutableDictionary<string, Scenario> Tables = ImmutableDictionary<string, Scenario>.Empty;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Scenario, ShrineCache> ShrineTables = new();

    private static Scenario WithShrines(Scenario scenario, ImmutableArray<FieldShrine> shrines, ImmutableArray<Pit> pits, Point2? dragon, ImmutableArray<SetPiece> pieces, ImmutableArray<string> razed)
    {
        shrines = shrines.IsDefault ? [] : shrines;
        pits = pits.IsDefault ? [] : pits;
        var key = string.Join(";", shrines.Select(s => $"{s.Id}@{s.At.X.Thousandths},{s.At.Y.Thousandths}")) + "|"
            + string.Join(";", pits.Select(p => $"{p.Id}@{p.Centre.X.Thousandths},{p.Centre.Y.Thousandths}:{p.Depth.Thousandths}"))
            + (dragon is { } d ? $"|{d.X.Thousandths},{d.Y.Thousandths}" : "")
            + (pieces.IsEmpty ? "" : "|+" + string.Join(";", pieces.Select(p => $"{p.Id}@{p.At.X.Thousandths},{p.At.Y.Thousandths}"))) + (razed.IsEmpty ? "" : "|-" + string.Join(";", razed));
        var cache = ShrineTables.GetOrCreateValue(scenario);
        if (cache.Tables.TryGetValue(key, out var built))
        {
            return built;
        }
        var field = scenario.Battlefield;
        // Rules 1.1 (U216-U218): what battlekit has set up, and without what charges have brought down.
        var terrain = field.Terrain.Where(t => !razed.Contains(t.Id)).Concat(pieces.Select(p => new TerrainBlock(p.Id, Disc(p.At, p.Radius), TerrainProfile.Cover, TerrainKind.Impassable))).Concat(shrines.Select(s => new TerrainBlock(s.Id, ShrineFootprint(s.At), TerrainProfile.Cover, TerrainKind.Impassable)));
        if (dragon is { } at)
        {
            terrain = terrain.Concat(CircleBands(at, Scenarios.DragonHunt.Radius.Thousandths)
                .Select((f, i) => new TerrainBlock($"{Scenarios.DragonHunt.DragonId}-{i + 1}", f, TerrainProfile.Cover, TerrainKind.Difficult)));
        }
        var table = new Scenario(new Battlefield(field.Width, field.Height, terrain, field.Zones)
        {
            SlowGround = field.SlowGround, Pits = [.. field.Pits, .. pits],
            Raised = field.Raised,
            Mounts = dragon is { } on ? [new Mount(Scenarios.DragonHunt.DragonId, on, Scenarios.DragonHunt.Radius, Scenarios.DragonHunt.Back)] : [],
        }, scenario.ObjectiveIds);
        cache.Tables = (cache.Tables.Count > 64 ? ImmutableDictionary<string, Scenario>.Empty : cache.Tables).SetItem(key, table);
        return table;
    }

    // Rules 1.1 (U189): a Field Shrine stands on a 40 mm base: drawn as 1/4" bands inside that circle.
    public static readonly Length ShrineRadius = Length.FromMillimetres(20);

    public const string RefShrine = "1.0.2 p. 82, Field Shrine";

    public static Footprint ShrineFootprint(Point2 at) => Disc(at, ShrineRadius);

    internal static Footprint Disc(Point2 at, Length radius) => CircleBands(at, radius.Thousandths).Single();

    public static string ShrineId(ModelId owner) => $"shrine-{owner.Value}";

    // Why the shrine of that model cannot go there, or null: wholly within its deployment zone, on no terrain and on no
    // model's base, not off the table.
    public static string? ShrineRefusal(MatchState state, ModelState owner, Point2 at)
    {
        if (ScenarioOf(state) is not { } scenario || state.SeatFor(owner.Seat).ZoneId is not { } zoneId || scenario.Battlefield.Zone(zoneId) is not { } zone)
        {
            return "A Field Shrine is set up in its model's deployment zone.";
        }
        var footprint = ShrineFootprint(at);
        if (!footprint.IsWithin(zone.Area))
        {
            return "A Field Shrine is set up wholly within its model's deployment zone.";
        }
        if (scenario.Battlefield.Terrain.Any(t => t.Footprint.OverlapsInside(footprint) || t.Footprint.CircleOverlaps(at, ShrineRadius)))
        {
            return "A Field Shrine is set up clear of terrain.";
        }
        return AllBodies(state).Any(b => b.Elevation == Length.Zero && Measure.PlanNear(b, at, ShrineRadius, strict: true))
            ? "A Field Shrine cannot be set up on a model's base." : null;
    }

    // Legal places for it, on a 1" grid in the zone nearest its model first, for LegalCommands and the bot.
    public static IEnumerable<Point2> ShrinePoints(MatchState state, ModelState owner)
    {
        if (ScenarioOf(state) is not { } scenario || state.SeatFor(owner.Seat).ZoneId is not { } zoneId || scenario.Battlefield.Zone(zoneId) is not { } zone || owner.Position is not { } from)
        {
            return [];
        }
        var bounds = zone.Area.Bounds;
        var points = new List<Point2>();
        for (var x = bounds.Min.X.Thousandths + 1000; x < bounds.Max.X.Thousandths; x += 1000)
        {
            for (var y = bounds.Min.Y.Thousandths + 1000; y < bounds.Max.Y.Thousandths; y += 1000)
            {
                points.Add(new Point2(Length.FromThousandths(x), Length.FromThousandths(y)));
            }
        }
        return points.OrderBy(p => ExactMath.DistanceSquared(p, from)).ThenBy(p => p.X.Thousandths).ThenBy(p => p.Y.Thousandths).Where(p => ShrineRefusal(state, owner, p) is null);
    }

    // Why the model may not attack that shrine so, or null (Tear It Down!, as if an enemy model: a Melee Attack within 1"
    // of its base, or a Ranged Attack in sight and range, not while within 1" of an enemy). ACTION limits are the caller's.
    public static string? ShrineAttackRefusal(MatchState state, ModelState attacker, string shrineId, AttackKind kind, int weapon)
    {
        if (state.Shrines.FirstOrDefault(s => s.Id == shrineId) is not { } shrine || shrine.Seat == attacker.Seat)
        {
            return "That is not an enemy Field Shrine on the battlefield.";
        }
        if (BodyOf(state, attacker) is not { } from || attacker.Status != ModelStatus.Standing)
        {
            return "Only a standing model on the battlefield can attack a Field Shrine.";
        }
        var owned = state.Setup!.ProfileOf(attacker.Id)!;
        if (!owned.Has(kind, weapon) || weapon >= ModelProfile.GrenadeWeapon)
        {
            return kind == AttackKind.Ranged ? NoSuchGun(weapon) : "The model has no such Melee Weapon.";
        }
        if (kind == AttackKind.Melee)
        {
            return Measure.PlanNear(from, shrine.At, ShrineRadius + EngagementRange, strict: false) ? null : "A Melee Attack needs the Field Shrine within 1\".";
        }
        if (owned.Flames(weapon))
        {
            return "The Flame Cannon is aimed at a point, not at a Field Shrine.";
        }
        if (IsEngaged(state, attacker))
        {
            return "A model within 1\" of an enemy cannot make a Ranged Attack.";
        }
        // Sight is to the shrine's centre on the table without the shrine itself (it would hide its own centre).
        if (!HeightSight.SeesPoint(state.Setup!.Scenario!.Battlefield, from, shrine.At))
        {
            return "The Field Shrine is not in the attacker's Line of Sight.";
        }
        var profile = owned.Using(kind, weapon);
        return Measure.PlanNear(from, shrine.At, ShrineRadius + RangeOf(state, profile), strict: false) ? null : "The Field Shrine is beyond the weapon's range.";
    }

    // The net DICE of that attack's Success Roll: the model's and weapon's own DICE, -1 at Long Range for a shot.
    public static int ShrineAttackDice(MatchState state, ModelState attacker, string shrineId, AttackKind kind, int weapon)
    {
        var profile = state.Setup!.ProfileOf(attacker.Id)!.Using(kind, weapon);
        var own = Dice.AttackDice.OwnDice(profile, kind);
        if (kind == AttackKind.Melee)
        {
            return own;
        }
        var shrine = state.Shrines.First(s => s.Id == shrineId);
        var from = BodyOf(state, attacker)!;
        var half = Length.FromThousandths(RangeOf(state, profile).Thousandths / 2);
        return own - (Measure.PlanNear(from, shrine.At, ShrineRadius + half, strict: false) ? 0 : 1);
    }

    // Rules 1.1 (U189): the shrines a BLAST attack centred there catches: any whose base is within the blast's radius.
    internal static ImmutableArray<string> ShrinesCaught(MatchState state, ModelId attacker, Point2 at, int weapon)
    {
        if (state.Shrines.IsDefaultOrEmpty || state.FindModel(attacker) is not { } model || state.Setup!.ProfileOf(attacker)!.Flames(weapon))
        {
            return [];
        }
        var radius = BlastRadius(state, model, weapon);
        return radius <= 0 ? [] : [.. state.Shrines.Where(s => ExactMath.Near(s.At, at, ShrineRadius + Length.FromInches(radius), strict: false)).Select(s => s.Id)];
    }

    // The model's base where it stands, at its elevation (a tower's height on its platform, else the ground).
    public static ModelBody? BodyOf(MatchState state, ModelState model) =>
        model.Position is { } at ? BodyAt(state, model, at) : null;

    // The model's base if it stood at this point, at the elevation the battlefield gives that point.
    public static ModelBody? BodyAt(MatchState state, ModelState model, Point2 at)
    {
        if (state.Setup!.ProfileOf(model.Id) is not { } profile)
        {
            return null;
        }
        var body = ModelBody.Standing(ScenarioOf(state)?.Battlefield, model.Id.Value, profile, at, UnderAt(state, model, at), model.Facing);
        return at == model.Position ? body : SetDown(state, model, body);
    }

    // The same on the ground, for setting a model up (Placement.Check).
    internal static ModelBody BodyFor(MatchState state, ModelState model, Point2 at) =>
        SetDown(state, model, ModelBody.Standing(null, model.Id.Value, state.Setup!.ProfileOf(model.Id)!, at, facing: model.Facing));

    // Oval bases (U235): how the base lies where it is set down without walking there. It keeps the way it points if it fits
    // so, else takes the nearest way that does; a model set up from off the table points at the enemy's deployment zone, or
    // the nearest way to that which keeps it in its own (a reinforcement: in from, or along, the table edge it touches). A
    // round base is returned as it is. Others are the bases in its way (every other one unless given).
    internal static ModelBody SetDown(MatchState state, ModelState model, ModelBody body, IReadOnlyCollection<ModelBody>? others = null)
    {
        if (!body.IsOval || ScenarioOf(state)?.Battlefield is not { } field)
        {
            return body;
        }
        others ??= AllBodies(state, model.Id);
        if (model.Position is not null || model.Deployed)
        {
            return Headings.Settle(field, body, null, others);
        }
        var own = state.SeatFor(model.Seat).ZoneId is { } mine ? field.Zone(mine)?.Area : null;
        var enemy = state.SeatFor(model.Seat.Opponent()).ZoneId is { } theirs ? field.Zone(theirs)?.Area.Bounds : null;
        var wanted = Scenarios.Reinforcements.InwardFrom(field, body) is { } inward && (state.Phase != Phase.Deployment || GearRules.Has(state, model.Id, Gear.Flanks)) ? inward
            : Headings.Along(body.Centre, enemy is { } z ? new Point2(Within(body.Centre.X, z.Min.X, z.Max.X), Within(body.Centre.Y, z.Min.Y, z.Max.Y)) : new Point2(Half(field.Width), Half(field.Height)), body.HalfSpine, body.Spine!.Value);
        var inZone = own is null ? null : Headings.Settle(field, body, wanted, others, own.Inside);
        return inZone is not null && own!.Inside(inZone) ? inZone : Headings.Settle(field, body, wanted, others);

        static Length Within(Length v, Length lo, Length hi) => v < lo ? lo : v > hi ? hi : v;
        static Length Half(Length v) => Length.FromThousandths(v.Thousandths / 2);
    }

    // After any event (Reducer.Apply): an oval base that is somewhere new lies in a way it can lie. Moves have already turned
    // it along the way they went (Placed); this covers everything that sets a model down.
    internal static MatchState Turned(MatchState before, MatchState after)
    {
        if (after.Setup is not { } setup || ReferenceEquals(before.Models.IsDefault ? null : before, after))
        {
            return after;
        }
        foreach (var now in after.Models)
        {
            if (setup.ProfileOf(now.Id) is not { } profile || profile.HalfSpine <= Length.Zero)
            {
                continue;
            }
            var then = before.FindModel(now.Id);
            if (now.Position == then?.Position)
            {
                continue;
            }
            if (now.Position is not { } at)
            {
                after = TurnRules.WithModel(after, now with { Facing = null });
                continue;
            }
            var field = ScenarioOf(after)?.Battlefield;
            var body = ModelBody.Standing(field, now.Id.Value, profile, at, now.Under, now.Facing);
            var lies = then?.Position is null
                ? SetDown(before, then ?? now with { Position = null, Deployed = false }, body)
                : Headings.Settle(field, then.Facing is { } old ? body with { Spine = old } : body, now.Facing, AllBodies(after, now.Id));
            after = TurnRules.WithModel(after, now with { Facing = lies.Spine });
        }
        return after;
    }

    // U197: whether the model is under a bridge where it stands, or would be after a straight move to the point.
    internal static bool UnderAt(MatchState state, ModelState model, Point2 at) =>
        at == model.Position ? model.Under : UnderAfter(state, model, [at], at);

    // The model moved there in a straight line or along the path (or to a point on it), under a bridge or on it.
    public static ModelState Placed(MatchState state, ModelState model, Point2 at) => Placed(state, model, [at], at);

    public static ModelState Placed(MatchState state, ModelState model, ImmutableArray<Point2> path) => Placed(state, model, path, path[^1]);

    internal static ModelState Placed(MatchState state, ModelState model, ImmutableArray<Point2> path, Point2 at)
    {
        var moved = model with { Position = at, Under = UnderAfter(state, model, path, at) };
        return model.Facing is null || BodyOf(state, model) is not { } body || ScenarioOf(state) is not { } scenario ? moved
            : moved with { Facing = Movement.FacingAfter(Footing(state, model, scenario.Battlefield), body, Walked(body.Centre, path, at), ObstaclesFor(state, model)) };
    }

    private static bool UnderAfter(MatchState state, ModelState model, ImmutableArray<Point2> path, Point2 at) =>
        state.Setup?.Scenario?.Battlefield is { } field && Bridges.Any(field)
            && Bridges.EndsUnder(field, model.Under, model.Position is { } from ? [from, .. path] : path, at);

    // From where it stands along the path up to a point on it (its end, or a point within a thousandth or two of a leg).
    private static List<Point2> Walked(Point2 from, ImmutableArray<Point2> path, Point2 at)
    {
        var walked = new List<Point2> { from };
        for (var i = 0; i < path.Length; i++)
        {
            if (at != path[^1] && Shapes.PointNearSegment(at, walked[^1], path[i], Length.FromThousandths(2), strict: false))
            {
                break;
            }
            walked.Add(path[i]);
        }
        // A point off the path altogether was not walked to along it.
        if (walked[^1] != at)
        {
            if (walked.Count == path.Length + 1)
            {
                walked.RemoveRange(1, path.Length);
            }
            walked.Add(at);
        }
        return walked;
    }

    // Every model that is on the table, Down ones included (a Down model still has a base, p. 36).
    public static IEnumerable<ModelState> OnTable(MatchState state) => state.Models.Where(m => m.Position is not null);

    public static List<ModelBody> AllBodies(MatchState state, ModelId? except = null) =>
        OnTable(state).Where(m => m.Id != except).Select(m => BodyOf(state, m)!).ToList();

    // Movement for this activation: the profile's Movement, halved after standing up (Core p. 20, U30).
    public static Length Allowance(MatchState state, ModelState model)
    {
        var movement = RiteRules.MovementOf(state, model.Id);
        return state.MovementHalved ? Length.FromThousandths(movement.Thousandths / 2) : movement;
    }

    public static MoveResult CheckMove(MatchState state, ModelState mover, IReadOnlyList<Point2> path)
    {
        var others = OnTable(state)
            .Where(m => m.Id != mover.Id)
            .Select(m => new Obstacle(BodyOf(state, m)!, m.Seat == mover.Seat ? Relation.Friendly : Relation.Enemy));
        return Movement.CheckPath(MoveField(state, mover), BodyOf(state, mover)!, path, Allowance(state, mover), others, retreat: PerkRules.Unheld(state, mover), sideClimb: true);
    }

    // Rules 1.1 Daemonium Meridianum (U186): the table as a moving model sees it: Open (and Dangerous) ground within 6"
    // of an enemy with the ability counts as Difficult. The circle is drawn as bands 1/4" deep that stay inside it, so
    // ground right at the 6" edge may count as Open (the error is under 1/4"); Difficult terrain inside stays Difficult
    // (it is not doubled again). Moves made by another model's rule (Puppet Master, a straight move) are not slowed.
    public static Battlefield MoveField(MatchState state, ModelState mover)
    {
        var field = Footing(state, mover, ScenarioOf(state)!.Battlefield);
        if (field.Airborne || field.SureFooted || state.Setup is not { } setup || !setup.Models.Any(m => m.Seat != mover.Seat && m.Profile is { } p && (p.Daemonium || p.Perks.HasFlag(Perks.AltarBearer))))
        {
            return field;
        }
        var slow = new List<Footprint>();
        foreach (var demon in OnTable(state).Where(m => m.Seat != mover.Seat && m.Status != ModelStatus.OutOfAction && (setup.ProfileOf(m.Id)!.Daemonium || PerkRules.Has(state, m.Id, Perks.AltarBearer) && !m.GearOn.HasFlag(Gear.Altar))))
        {
            var body = BodyOf(state, demon)!;
            foreach (var end in body.IsOval ? new[] { body.Back, body.Front } : [body.Centre])
            {
                slow.AddRange(CircleBands(end, (setup.ProfileOf(demon.Id)!.Daemonium ? DaemoniumReach : AltarReach).Thousandths + body.Cap.Thousandths));
            }
        }
        slow.AddRange(GearRules.Altars(state, mover.Seat).SelectMany(a => CircleBands(a.At, (AltarReach + a.Radius).Thousandths)));
        return slow.Count == 0 ? field : field with { SlowGround = [.. slow] };
    }

    // Rules 1.1 (U202): FLYING and NEGATE DIFFICULT TERRAIN. Kept per table, since the charge planner remembers tables.
    private static Battlefield Footing(MatchState state, ModelState mover, Battlefield field) =>
        PerkRules.Has(state, mover.Id, Perks.Flying) ? InTheAir.GetValue(field, f => f with { Airborne = true })
        : PerkRules.Has(state, mover.Id, Perks.SureFooted) ? OnSureFeet.GetValue(field, f => f with { SureFooted = true })
        : field;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Battlefield, Battlefield> InTheAir = [];
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Battlefield, Battlefield> OnSureFeet = [];

    private static readonly Length DaemoniumReach = Length.FromInches(6);
    private static readonly Length AltarReach = Length.FromInches(3);

    private static IEnumerable<Footprint> CircleBands(Point2 centre, long radius)
    {
        const long band = 250;
        var parts = new List<Rect>();
        for (var y0 = -radius; y0 < radius; y0 += band)
        {
            var y1 = Math.Min(y0 + band, radius);
            var far = Math.Max(Math.Abs(y0), Math.Abs(y1));
            var half = (long)Math.Floor(Math.Sqrt((double)radius * radius - (double)far * far));
            if (half <= 0)
            {
                continue;
            }
            parts.Add(new Rect(new Point2(Length.FromThousandths(centre.X.Thousandths - half), Length.FromThousandths(centre.Y.Thousandths + y0)),
                new Point2(Length.FromThousandths(centre.X.Thousandths + half), Length.FromThousandths(centre.Y.Thousandths + y1))));
        }
        // A footprint holds at most 16 rectangles.
        return parts.Chunk(16).Select(Footprint.Join);
    }

    // Trench Warfare: the Mine Placement Area, the 12" of No Man's Land next to the defender's zone (p. 161, U93). Null
    // before the roles are chosen or when the zones do not face each other.
    public static Rect? MinePlacementArea(MatchState state)
    {
        if (ScenarioOf(state) is not { } scenario || state.Attacker is not { } attacker
            || state.SeatFor(attacker.Opponent()).ZoneId is not { } defending || state.SeatFor(attacker).ZoneId is not { } attacking)
        {
            return null;
        }
        return Mines.PlacementArea(scenario.Battlefield, defending, attacking, Scenarios.DontBreathe.Is(state.Setup) ? Scenarios.DontBreathe.PlacementDepth : null);
    }

    // Where a move along this path from the model's place would halt for Mine Markers still on the table (p. 162).
    // Rules 1.1 (U146): and where it first touches a MINED terrain piece, unless it has NEGATE MINED.
    // U172: and where a jump down of 3" or more lands (a Fall).
    public static System.Collections.Immutable.ImmutableArray<MineStopPoint> MineStops(MatchState state, ModelState mover, IReadOnlyList<Point2> path, bool falls = true) =>
        falls && PerkRules.Has(state, mover.Id, Perks.Levitates) ? MineStops(state, mover, path, falls: false)
            : ScenarioOf(state) is not { } scenario || (state.Mines.IsEmpty && state.Mined.IsEmpty && !(falls && HasFallHeights(scenario.Battlefield))) || BodyOf(state, mover) is not { } body
            ? []
            : PerkRules.Has(state, mover.Id, Perks.Flying) ? [.. Mines.Stops(scenario.Battlefield, body, path, state.Mines, AllBodies(state, mover.Id), MinedPieces(state, scenario, mover), falls: false).Where(s => s.At == path[^1])]
            : Mines.Stops(Bridges.TableFor(scenario.Battlefield, body, path), body, path, state.Mines, AllBodies(state, mover.Id), MinedPieces(state, scenario, mover), falls && HasFallHeights(scenario.Battlefield));

    // U172: a tower 3" or taller, so a jump down can be a Fall.
    public static bool HasFallHeights(Battlefield battlefield) => !battlefield.Pits.IsDefaultOrEmpty || battlefield.Terrain.Any(t => t.Climb is { } c && c.Height >= Towers.FallHeight);

    private static IEnumerable<TerrainBlock> MinedPieces(MatchState state, Scenario scenario, ModelState mover) =>
        state.Mined.IsEmpty || state.Setup?.ProfileOf(mover.Id)?.Traits.HasFlag(ModelTraits.NegateMined) == true
            ? []
            : scenario.Battlefield.Terrain.Where(t => state.Mined.Contains(t.Id));

    public static PlacementResult CheckPlacement(MatchState state, Seat seat, ModelState model, Point2 at)
    {
        var scenario = ScenarioOf(state)!;
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var body = BodyFor(state, model, at);
        var placed = Placement.CheckDeployment(scenario.Battlefield, body, AllBodies(state, model.Id), state.SeatFor(seat).ZoneId, profile, DeployClearOf(state, seat),
            forwardAllowed: !Scenarios.RelicHunt.Is(state.Setup) && !Scenarios.ArmouredTrain.Is(state.Setup), clearGap: DeployClearGap(state), bunkers: Scenarios.DontBreathe.Is(state.Setup),
            enemies: OnTable(state).Where(m => m.Seat != seat).Select(m => BodyOf(state, m)!));
        if (placed.Reason == PlacementRefusal.OutsideZone && GearRules.Outflanks(state, model, at))
        {
            placed = PlacementResult.Legal;
        }
        return placed.Reason is null && !Placement.Disguised(profile) && PerkRules.Watched(state, seat, scenario.Battlefield, body) is { } watched ? watched : placed;
    }

    // Rules 1.1 (U143): Time Slip redeploys the model within 6" of where it stands (centre to centre), set up as any model
    // is (Placement.Check, on the ground) and more than 1" from every enemy. Null when it may slip to at.
    public static readonly Length SlipReach = Length.FromInches(6);

    public static string? SlipRefusal(MatchState state, ModelState model, Point2 at)
    {
        if (model.Position is not { } from || ScenarioOf(state) is not { } scenario)
        {
            return "Only a model on the battlefield can slip through time.";
        }
        if (!ExactMath.Near(from, at, SlipReach, strict: false))
        {
            return "Time Slip redeploys the model within 6\" of where it stands.";
        }
        var body = BodyFor(state, model, at);
        var placed = Placement.Check(scenario.Battlefield, body, AllBodies(state, model.Id));
        if (!placed.IsLegal)
        {
            return placed.Text;
        }
        return OnTable(state).Any(o => o.Seat != model.Seat && Measure.IsWithin(body, BodyOf(state, o)!, EngagementRange))
            ? "Time Slip must end more than 1\" from every enemy model."
            : null;
    }

    // U175 (core rules p. 42, Down Results): a model on a tower's platform with its base within 1" of the platform's edge
    // stands by a ledge. Its Fall lands it on the ground just outside the nearest side, square to it (the first flat
    // surface beneath where it fell from); a nearer side that is blocked gives way to the next one, and with every side
    // blocked there is nowhere to fall to (Landing null). Null when the model is not by a ledge.
    public static readonly Length LedgeReach = Length.Inch;

    public static (string Id, Length Height, Point2? Landing)? LedgeOf(MatchState state, ModelState model)
    {
        // U196: on the Dragon's back a model is always by the edge; it falls to the nearest clear ground around it.
        if (Scenarios.DragonHunt.Rides(state, model))
        {
            var mount = ScenarioOf(state)!.Battlefield.Mounts[0];
            return (mount.Id, mount.Height, BesideMount(state, model, mount));
        }
        if (model.Position is not { } at || model.Under || ScenarioOf(state) is not { } scenario || Towers.TowerAt(scenario.Battlefield, at) is not { } tower
            || state.Setup!.ProfileOf(model.Id) is not { } profile)
        {
            return null;
        }
        var r = tower.Footprint.Bounds;
        // An oval base (U235) falls to where it fits whichever way it points.
        var radius = profile.FarRadius;
        var stands = BodyOf(state, model)!;
        var (wide, tall) = stands.Spine is { } s ? (Abs(s.X) + stands.Cap, Abs(s.Y) + stands.Cap) : (stands.Radius, stands.Radius);
        static Length Abs(Length v) => v < Length.Zero ? Length.Zero - v : v;
        var sides = new (Length Gap, Point2 Landing)[]
        {
            (at.X - r.Min.X - wide, new Point2(r.Min.X - radius, at.Y)),
            (r.Max.X - at.X - wide, new Point2(r.Max.X + radius, at.Y)),
            (at.Y - r.Min.Y - tall, new Point2(at.X, r.Min.Y - radius)),
            (r.Max.Y - at.Y - tall, new Point2(at.X, r.Max.Y + radius)),
        };
        if (sides.Min(s => s.Gap) > LedgeReach)
        {
            return null;
        }
        var others = AllBodies(state, model.Id);
        foreach (var side in sides.OrderBy(s => s.Gap.Thousandths))
        {
            var body = BodyFor(state, model, side.Landing);
            if (Placement.Check(scenario.Battlefield, body, others).IsLegal)
            {
                return (tower.Id, tower.Climb!.Height, side.Landing);
            }
        }
        return (tower.Id, tower.Climb!.Height, null);
    }

    private static Point2? BesideMount(MatchState state, ModelState model, Mount mount)
    {
        var field = ScenarioOf(state)!.Battlefield;
        var others = AllBodies(state, model.Id);
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var ring = (mount.Radius + profile.FarRadius).Thousandths + 3;
        return Enumerable.Range(0, Charging.Contacts).Select(j => Charging.RingPoint(mount.Centre, ring, j))
            .OrderBy(p => ExactMath.DistanceSquared(p, model.Position!.Value))
            .Where(p => Placement.Check(field, BodyFor(state, model, p), others).IsLegal)
            .Select(p => (Point2?)p).FirstOrDefault();
    }

    // Rules 1.1 (U161): Left-Hand Path: the model reappears within 24" of where it stands (centre to centre), set up as any
    // model is and more than 1" from every enemy; it need not touch terrain. Null when it may reappear at At.
    public static readonly Length VanishReach = Length.FromInches(24);

    public static string? VanishRefusal(MatchState state, ModelState model, Point2 at)
    {
        if (model.Position is not { } from || ScenarioOf(state) is not { } scenario)
        {
            return "Only a model on the battlefield can vanish.";
        }
        if (!ExactMath.Near(from, at, VanishReach, strict: false))
        {
            return "Left-Hand Path ends within 24\" of where the model stands.";
        }
        var body = BodyFor(state, model, at);
        var placed = Placement.Check(scenario.Battlefield, body, AllBodies(state, model.Id));
        if (!placed.IsLegal)
        {
            return placed.Text;
        }
        return OnTable(state).Any(o => o.Seat != model.Seat && Measure.IsWithin(body, BodyOf(state, o)!, EngagementRange))
            ? "Left-Hand Path must end more than 1\" from every enemy model."
            : null;
    }

    // The places offered: every 45 degrees at 24", 16" and 8", and towards each enemy (stopping 2" short), those allowed.
    public static List<Point2> VanishPoints(MatchState state, ModelState model)
    {
        var found = new List<Point2>();
        if (model.Position is not { } from)
        {
            return found;
        }
        foreach (var inches in new[] { 24, 16, 8 })
        {
            for (var degree = 0; degree < 360; degree += 45)
            {
                var at = Geometry.Blast.ScatterPoint(from, inches, degree);
                if (VanishRefusal(state, model, at) is null)
                {
                    found.Add(at);
                }
            }
        }
        var radius = state.Setup!.ProfileOf(model.Id)!.FarRadius;
        foreach (var enemy in OnTable(state).Where(o => o.Seat != model.Seat).OrderBy(o => o.Id.Value, StringComparer.Ordinal))
        {
            var to = enemy.Position!.Value;
            double dx = to.X.Thousandths - from.X.Thousandths, dy = to.Y.Thousandths - from.Y.Thousandths;
            var length = Math.Sqrt(dx * dx + dy * dy);
            var gap = (state.Setup.ProfileOf(enemy.Id)!.FarRadius + radius).Thousandths + 1500;
            if (length <= gap)
            {
                continue;
            }
            var reach = Math.Min(length - gap, VanishReach.Thousandths);
            var at = new Point2(Length.FromThousandths(from.X.Thousandths + (long)Math.Round(dx / length * reach)), Length.FromThousandths(from.Y.Thousandths + (long)Math.Round(dy / length * reach)));
            if (!found.Contains(at) && VanishRefusal(state, model, at) is null)
            {
                found.Add(at);
            }
        }
        return found;
    }

    // The places the bot and the legal-command list offer: every 45 degrees at 6", 4" and 2", those it may slip to.
    public static List<Point2> SlipPoints(MatchState state, ModelState model)
    {
        var found = new List<Point2>();
        if (model.Position is not { } from)
        {
            return found;
        }
        foreach (var inches in new[] { 6, 4, 2 })
        {
            for (var degree = 0; degree < 360; degree += 45)
            {
                var at = Geometry.Blast.ScatterPoint(from, inches, degree);
                if (SlipRefusal(state, model, at) is null)
                {
                    found.Add(at);
                }
            }
        }
        return found;
    }

    public static bool IsEngaged(MatchState state, ModelState model)
    {
        var body = BodyOf(state, model);
        return body is not null && OnTable(state).Any(o => o.Seat != model.Seat && Measure.IsWithin(body, BodyOf(state, o)!, EngagementRange));
    }

    // Roster stage R3: weapon 1 is the model's second ranged weapon (R4a: 2 its grenades); one it does not have is
    // refused as no weapon.
    public static AttackAssessment Assess(MatchState state, ModelState attacker, ModelState target, int weapon = 0)
    {
        var owned = state.Setup!.ProfileOf(attacker.Id)!;
        var profile = owned.Has(AttackKind.Ranged, weapon) ? owned.Using(AttackKind.Ranged, weapon) : owned;
        var scenario = ScenarioOf(state)!;
        var from = BodyOf(state, attacker);
        if (from is null || attacker.Status == ModelStatus.OutOfAction)
        {
            return Refuse(ReasonCode.ModelNotOnTable, "The attacking model is not on the battlefield.");
        }
        if (attacker.Status != ModelStatus.Standing)
        {
            return Refuse(ReasonCode.ModelNotStanding, "A Down model cannot shoot.");
        }
        if (!owned.Has(AttackKind.Ranged, weapon))
        {
            return Refuse(ReasonCode.NoRangedWeapon, NoSuchGun(weapon));
        }
        if (owned.Flames(weapon))
        {
            return Refuse(ReasonCode.NotACandidate, "The Flame Cannon fires a line: aim it at a point (it hits every model the line touches).", RefFlame);
        }
        if (InfernoUnpaid(state, attacker.Id, weapon) is { } spellWhy)
        {
            return Refuse(ReasonCode.SpellNotReady, spellWhy, Spells.Ref);
        }
        if (WorksRefusal(state, attacker, weapon) is { } worksWhy)
        {
            return Refuse(ReasonCode.NotACandidate, worksWhy, Scenarios.HuntForHeroes.Ref);
        }
        // Hunt for Heroes (U190): a Gun Battery's range and Line of Sight are measured from the battery.
        if (weapon == ModelProfile.BatteryWeapon && WorksUsedBy(state, attacker, weapon) is { } battery)
        {
            from = new ModelBody(attacker.Id.Value, battery.At, HeightSight.PointRadius);
        }
        if (target.Seat == attacker.Seat)
        {
            return Refuse(ReasonCode.TargetNotEnemy, "The target must be an enemy model.");
        }
        var to = BodyOf(state, target);
        if (to is null || target.Status == ModelStatus.OutOfAction)
        {
            return Refuse(ReasonCode.TargetNotOnTable, "The target is not on the battlefield.");
        }
        if (Spurns(state, attacker.Id, target.Id))
        {
            return Refuse(ReasonCode.TargetSpurned, "Call of the Flesh: this model cannot target that caster with an attack this Turn.");
        }
        // Hide ACTION (U126): a hidden model cannot be chosen as the target of a Ranged Attack (a BLAST still catches it).
        if (target.Hidden)
        {
            return Refuse(ReasonCode.TargetHidden, "That model is hidden: it cannot be chosen as the target of a Ranged Attack (a BLAST can still catch it).");
        }
        var spoken = profile.RangedWeaponKeywords.HasFlag(WeaponKeywords.Spoken);
        if (!spoken && IsEngaged(state, attacker))
        {
            return Refuse(ReasonCode.AttackerEngaged, "A model within 1\" of an enemy cannot make a Ranged Attack.");
        }
        var intoMelee = !spoken && FriendsNear(state, attacker, to).Count > 0;

        var cover = Cover.Of(scenario.Battlefield, from, to);
        if (cover.Sight.Visibility == Visibility.None && !profile.RangedWeaponKeywords.HasFlag(WeaponKeywords.Unseen))
        {
            return Refuse(ReasonCode.NoLineOfSight, "The target is not in the attacker's Line of Sight.", "1.0.2 p. 30");
        }
        if (!Measure.IsWithin(from, to, RangeOf(state, profile)))
        {
            return Refuse(ReasonCode.TargetOutOfRange, "The target is beyond the weapon's range.");
        }
        if (PerkRules.VolleyRefusal(state, target, weapon) is { } spread)
        {
            return Refuse(ReasonCode.NotACandidate, spread, PerkRules.Ref);
        }
        if (PerkRules.TooClose(profile, from, to))
        {
            return Refuse(ReasonCode.TargetOutOfRange, PerkRules.TooCloseText);
        }
        var half = Length.FromThousandths(RangeOf(state, profile).Thousandths / 2);
        return new AttackAssessment(
            null,
            "",
            RefAttack,
            LongRange: !Measure.IsWithin(from, to, half),
            InCover: cover.InCover || HasCover(state, target),
            CoverTerrainId: cover.InCover ? cover.TerrainId : HasCover(state, target) ? CoverKeyword : null,
            AttackerLevel: cover.Sight.Attacker.Level,
            TargetLevel: cover.Sight.Target.Level,
            IntoMelee: intoMelee,
            Elevated: SightHeights.IsElevated(scenario.Battlefield, from, to));
    }

    // Roster stage R4b (U102): the models a BLAST attack at this target hits if it hits (p. 53): the target first, then,
    // in the setup's order, every other model on the table (Down ones included, either side, the attacker too) within
    // the blast radius of the target's base centre (Geometry.Blast, including vertically) that has Line of Sight to
    // the target, then the attacker's own models within 1" of an enemy model the blast hit. Empty for a weapon
    // without BLAST.
    public static List<ModelId> BlastHits(MatchState state, ModelState attacker, ModelState target, int weapon)
    {
        var radius = BlastRadius(state, attacker, weapon);
        if (radius == 0 || ScenarioOf(state) is not { } scenario || BodyOf(state, target) is not { } centre)
        {
            return [];
        }
        var battlefield = scenario.Battlefield;
        var height = SightHeights.StandingHeight(battlefield, centre, Elevation.Of(battlefield, centre));
        return Caught(state, attacker, centre.Centre, height, radius, target, body => PerkRules.Pierces(state, attacker, weapon) || Cover.Of(battlefield, body, centre).Sight.Visibility != Visibility.None).Prepend(target.Id).ToList();
    }

    // Roster stage R4c (U103): the models a scattered BLAST attack hits around the point it scattered to (p. 57): every
    // model on the table within the radius of the point (from the ground, platform or trench floor under it) that has
    // Line of Sight to the point, then the attacker's own models within 1" of an enemy model it hit; in the setup's
    // order. It may hit nobody.
    public static List<ModelId> BlastHitsAt(MatchState state, ModelState attacker, Point2 at, int weapon)
    {
        var radius = BlastRadius(state, attacker, weapon);
        if (radius == 0 || ScenarioOf(state) is not { } scenario)
        {
            return [];
        }
        var battlefield = scenario.Battlefield;
        var point = new ModelBody("point", at, HeightSight.PointRadius);
        var height = SightHeights.StandingHeight(battlefield, point, Elevation.Of(battlefield, point));
        return Caught(state, attacker, at, height, radius, null, body => PerkRules.Pierces(state, attacker, weapon) || HeightSight.SeesPoint(battlefield, body, at));
    }

    public const string RefFlame = "Warbands p. 77";

    // What an attack at a point hits: the Flame Cannon's line (U160), or the blast around the point.
    public static List<ModelId> PointHits(MatchState state, ModelState attacker, Point2 at, int weapon) =>
        state.Setup!.ProfileOf(attacker.Id)!.Flames(weapon) ? FlameHits(state, attacker, at, weapon)
        : GearRules.Clouds(state, attacker.Id, weapon) ? GearRules.CloudHits(state, attacker, weapon) : BlastHitsAt(state, attacker, at, weapon);

    // Rules 1.1 (U160): the Flame Cannon's line, aimed at a point: a straight line from the firer's base centre towards
    // the point, reaching the weapon's range beyond the base edge (12"), stopped where it first meets a terrain piece
    // taller than the firer (its top above the firer's head, 1.1" over where it stands; not the platform it stands on)
    // or the battlefield's edge. Null when the firer is not on the battlefield or the point is its centre.
    public static (Point2 From, Point2 To)? FlameLine(MatchState state, ModelState attacker, Point2 at, int weapon)
    {
        if (ScenarioOf(state) is not { } scenario || BodyOf(state, attacker) is not { } from || at == from.Centre)
        {
            return null;
        }
        var battlefield = scenario.Battlefield;
        var reach = (double)RangeOf(state, state.Setup!.ProfileOf(attacker.Id)!.Using(AttackKind.Ranged, weapon)).Thousandths;
        double x0 = from.Centre.X.Thousandths, y0 = from.Centre.Y.Thousandths;
        double dx = at.X.Thousandths - x0, dy = at.Y.Thousandths - y0;
        var length = Math.Sqrt(dx * dx + dy * dy);
        dx /= length;
        dy /= length;
        reach += Measure.EdgeAlong(from, dx, dy);
        var t = Math.Min(reach, Exit(x0, y0, dx, dy, 0, 0, battlefield.Width.Thousandths, battlefield.Height.Thousandths));
        var head = SightHeights.StandingHeight(battlefield, from, Elevation.Of(battlefield, from)) + SightHeights.Eye;
        var platform = Elevation.Of(battlefield, from).PlatformId;
        foreach (var piece in battlefield.Terrain.Where(p => !p.Smoke && p.Id != platform && SightHeights.TopOn(battlefield, p) > head))
        {
            foreach (var rect in piece.Footprint.Parts)
            {
                if (Entry(x0, y0, dx, dy, rect.Min.X.Thousandths, rect.Min.Y.Thousandths, rect.Max.X.Thousandths, rect.Max.Y.Thousandths) is { } enters && enters < t)
                {
                    t = enters;
                }
            }
        }
        var end = new Point2(Length.FromThousandths((long)Math.Round(x0 + dx * t)), Length.FromThousandths((long)Math.Round(y0 + dy * t)));
        return (from.Centre, end);
    }

    // Where a ray from (x, y) along the unit direction first enters the rectangle (0 when it starts inside), or null.
    private static double? Entry(double x, double y, double dx, double dy, double minX, double minY, double maxX, double maxY)
    {
        var (lo, hi) = (0.0, double.MaxValue);
        foreach (var (p, d, min, max) in new[] { (x, dx, minX, maxX), (y, dy, minY, maxY) })
        {
            if (Math.Abs(d) < 1e-12)
            {
                if (p < min || p > max)
                {
                    return null;
                }
                continue;
            }
            var (a, b) = ((min - p) / d, (max - p) / d);
            lo = Math.Max(lo, Math.Min(a, b));
            hi = Math.Min(hi, Math.Max(a, b));
        }
        return lo <= hi ? lo : null;
    }

    // How far a ray from inside the rectangle goes before leaving it.
    private static double Exit(double x, double y, double dx, double dy, double minX, double minY, double maxX, double maxY)
    {
        var t = double.MaxValue;
        foreach (var (p, d, min, max) in new[] { (x, dx, minX, maxX), (y, dy, minY, maxY) })
        {
            if (Math.Abs(d) >= 1e-12)
            {
                t = Math.Min(t, Math.Max((min - p) / d, (max - p) / d));
            }
        }
        return Math.Max(0, t);
    }

    // Rules 1.1 (U160): the models the Flame Cannon's line hits: every other model on the table whose base the line touches,
    // then the firer's own models within 1" of an enemy it hit (as with BLAST); in the setup's order. It may hit nobody.
    public static List<ModelId> FlameHits(MatchState state, ModelState attacker, Point2 at, int weapon)
    {
        if (FlameLine(state, attacker, at, weapon) is not { } line)
        {
            return [];
        }
        var others = OnTable(state).Where(m => m.Id != attacker.Id).ToList();
        var hit = others.Where(o => BodyOf(state, o) is { } body && Measure.LineMeets(body, line.From, line.To)).ToList();
        var enemies = hit.Where(h => h.Seat != attacker.Seat).Select(h => BodyOf(state, h)!).ToList();
        var near = others.Where(o => o.Seat == attacker.Seat && !hit.Contains(o)
            && enemies.Any(e => Measure.IsWithin(e, BodyOf(state, o)!, EngagementRange))).ToList();
        var order = state.Models.Select(m => m.Id).ToList();
        return hit.Concat(near).OrderBy(m => order.IndexOf(m.Id)).Select(m => m.Id).ToList();
    }

    // Don't Breathe (U179): the Gas Clouds a BLAST attack round the point catches (none for a Flame Cannon's line).
    internal static ImmutableArray<Scenarios.GasCloud> GasCaught(MatchState state, ModelId attacker, Point2 at, int weapon) =>
        state.GasClouds.IsEmpty || state.FindModel(attacker) is not { } model || state.Setup!.ProfileOf(attacker)!.Flames(weapon) ? []
        : Scenarios.DontBreathe.CloudsCaught(state, at, BlastRadius(state, model, weapon));

    private static int BlastRadius(MatchState state, ModelState attacker, int weapon)
    {
        var owned = state.Setup!.ProfileOf(attacker.Id)!;
        return owned.Has(AttackKind.Ranged, weapon) ? RiteRules.Drive(state, attacker.Id, owned.Using(AttackKind.Ranged, weapon)).RangedWeaponBlast : 0;
    }

    // The models a blast centred there catches, besides the target (already hit, and first), in the setup's order.
    private static List<ModelId> Caught(MatchState state, ModelState attacker, Point2 centre, Length height, int radius, ModelState? target, Func<ModelBody, bool> sees)
    {
        var battlefield = ScenarioOf(state)!.Battlefield;
        var reach = Length.FromInches(radius);
        var others = OnTable(state).Where(m => m.Id != target?.Id).ToList();
        var hit = target is null ? new List<ModelState>() : new List<ModelState> { target };
        foreach (var other in others)
        {
            var body = BodyOf(state, other)!;
            var standing = SightHeights.StandingHeight(battlefield, body, Elevation.Of(battlefield, body));
            if (Geometry.Blast.Reaches(centre, height, body, standing, reach) && sees(body))
            {
                hit.Add(other);
            }
        }
        var enemies = hit.Where(h => h.Seat != attacker.Seat).Select(h => BodyOf(state, h)!).ToList();
        var near = others.Where(o => o.Seat == attacker.Seat && !hit.Contains(o)
            && enemies.Any(e => Measure.IsWithin(e, BodyOf(state, o)!, EngagementRange))).ToList();
        var order = state.Models.Select(m => m.Id).ToList();
        return hit.Where(h => h.Id != target?.Id).Concat(near).OrderBy(m => order.IndexOf(m.Id)).Select(m => m.Id).ToList();
    }

    // Roster stage R4c (U103): whether a scattering attack may land at this point: exactly the scatter distance from the
    // target's base centre (Geometry.Blast.IsScatterDistance), on the battlefield, and with Line of Sight between the
    // point and the target (HeightSight.SeesPoint, from the target). R5a (U105): an attack aimed at a point scatters
    // from that point, and the sight is from 1.1" above it, as from a model standing there.
    public static bool CanScatterTo(MatchState state, RollInProgress progress, Point2 at)
    {
        if (ScenarioOf(state) is not { } scenario || ScatterOrigin(state, progress) is not { } origin)
        {
            return false;
        }
        var battlefield = scenario.Battlefield;
        return OnBattlefield(battlefield, at)
            && Geometry.Blast.IsScatterDistance(origin.Centre, at, progress.ScatterInches)
            && HeightSight.SeesPoint(battlefield, origin, at);
    }

    private static ModelBody? ScatterOrigin(MatchState state, RollInProgress progress) =>
        progress.Target is { } aimed ? BodyOf(state, state.FindModel(aimed)!)
        : progress.BlastAt is { } point ? new ModelBody("point", point, HeightSight.PointRadius)
        : null;

    public static Point2? ScatterCentre(MatchState state, RollInProgress progress) => ScatterOrigin(state, progress)?.Centre;

    private static bool OnBattlefield(Battlefield battlefield, Point2 at) =>
        at.X >= Length.Zero && at.Y >= Length.Zero && at.X <= battlefield.Width && at.Y <= battlefield.Height;

    // The points, of the 360 one-degree directions (Geometry.Blast.ScatterPoint), where a scattering attack may land, in
    // direction order. None: the attack is a miss (p. 57).
    public static List<(int Degree, Point2 At)> ScatterPoints(MatchState state, RollInProgress progress) => [.. ScatterSweep(state, progress)];

    // Whether there is any such point: stops at the first, since each one asks for a line of sight.
    public static bool HasScatterPoint(MatchState state, RollInProgress progress) => ScatterSweep(state, progress).Any();

    public static IEnumerable<(int Degree, Point2 At)> ScatterSweep(MatchState state, RollInProgress progress)
    {
        if (ScatterOrigin(state, progress) is not { } origin)
        {
            yield break;
        }
        for (var degree = 0; degree < Geometry.Blast.ScatterDirections; degree++)
        {
            var at = Geometry.Blast.ScatterPoint(origin.Centre, progress.ScatterInches, degree);
            if (CanScatterTo(state, progress, at))
            {
                yield return (degree, at);
            }
        }
    }

    // Roster stage R5a (U105): a Ranged Attack with a BLAST weapon at a point (p. 53): the attacker as for any Ranged
    // Attack (on the table, standing, not within 1" of an enemy, with that weapon), the weapon with BLAST, the point on
    // the battlefield, in the attacker's Line of Sight (HeightSight.SeesPoint) and within the weapon's range of the
    // attacker's base (its centre within range plus the base radius). Long Range is beyond half that range. A point has
    // no cover and no height to shoot down at, so neither modifier applies.
    public static AttackAssessment AssessPoint(MatchState state, ModelState attacker, Point2 at, int weapon)
    {
        var owned = state.Setup!.ProfileOf(attacker.Id)!;
        if (ScenarioOf(state) is not { } scenario || BodyOf(state, attacker) is not { } from || attacker.Status == ModelStatus.OutOfAction)
        {
            return Refuse(ReasonCode.ModelNotOnTable, "The attacking model is not on the battlefield.");
        }
        if (attacker.Status != ModelStatus.Standing)
        {
            return Refuse(ReasonCode.ModelNotStanding, "A Down model cannot shoot.");
        }
        if (!owned.Has(AttackKind.Ranged, weapon) || ModelProfile.IsWorks(weapon) || weapon == ModelProfile.WordWeapon)
        {
            return Refuse(ReasonCode.NoRangedWeapon, ModelProfile.IsWorks(weapon) ? "The defence works' guns are aimed at a model." : NoSuchGun(weapon));
        }
        if (InfernoUnpaid(state, attacker.Id, weapon) is { } spellWhy)
        {
            return Refuse(ReasonCode.SpellNotReady, spellWhy, Spells.Ref);
        }
        var profile = RiteRules.Drive(state, attacker.Id, owned.Using(AttackKind.Ranged, weapon));
        // Rules 1.1 (U160): the Flame Cannon is aimed at a point too: the point gives the line's direction.
        var flame = owned.Flames(weapon);
        // Rules 1.1 (U213): a Cloud of Gas is around its own model.
        var cloud = GearRules.Clouds(state, attacker.Id, weapon);
        if (profile.RangedWeaponBlast == 0 && !flame && !cloud)
        {
            return Refuse(ReasonCode.NotACandidate, "Only a BLAST weapon (or the Flame Cannon) may be aimed at a point.", RefBlast);
        }
        // Rules 1.1 (U105 changed): grenades with BLAST can no longer target a point on the battlefield or on terrain.
        if (weapon == ModelProfile.GrenadeWeapon)
        {
            return Refuse(ReasonCode.NotACandidate, "Grenades cannot be aimed at a point (rules 1.1): throw them at a model.", "rules 1.1");
        }
        if (IsEngaged(state, attacker))
        {
            return Refuse(ReasonCode.AttackerEngaged, "A model within 1\" of an enemy cannot make a Ranged Attack.");
        }
        var battlefield = scenario.Battlefield;
        if (!OnBattlefield(battlefield, at))
        {
            return Refuse(ReasonCode.NotACandidate, "The point must be on the battlefield.", RefBlast);
        }
        if (cloud)
        {
            return at != from.Centre ? Refuse(ReasonCode.NotACandidate, "A Cloud of Gas is around its own model.", RefFlame)
                : new AttackAssessment(null, "", RefFlame, LongRange: false, InCover: false, CoverTerrainId: null,
                    AttackerLevel: Elevation.Of(battlefield, from).Level, TargetLevel: ModelLevel.Ground, IntoMelee: false, Elevated: false);
        }
        if (flame)
        {
            return at == from.Centre
                ? Refuse(ReasonCode.NotACandidate, "Aim the Flame Cannon at a point away from its model: the line runs that way.", RefFlame)
                : new AttackAssessment(null, "", RefFlame, LongRange: false, InCover: false, CoverTerrainId: null,
                    AttackerLevel: Elevation.Of(battlefield, from).Level, TargetLevel: ModelLevel.Ground, IntoMelee: false, Elevated: false);
        }
        if (!HeightSight.SeesPoint(battlefield, from, at))
        {
            return Refuse(ReasonCode.NoLineOfSight, "The point is not in the attacker's Line of Sight.", RefBlast);
        }
        if (!Reaches(from, at, RangeOf(state, profile)))
        {
            return Refuse(ReasonCode.TargetOutOfRange, "The point is beyond the weapon's range.");
        }
        if (PerkRules.TooClose(profile, from, at))
        {
            return Refuse(ReasonCode.TargetOutOfRange, PerkRules.TooCloseText);
        }
        return new AttackAssessment(null, "", RefBlast, LongRange: !Reaches(from, at, Length.FromThousandths(RangeOf(state, profile).Thousandths / 2)),
            InCover: false, CoverTerrainId: null, AttackerLevel: Elevation.Of(battlefield, from).Level, TargetLevel: ModelLevel.Ground, IntoMelee: false, Elevated: false);
    }

    // A ranged weapon's Range: halved while Hunt for Heroes' Rising Fog lasts (U178; Long Range is then half of that).
    public static Length RangeOf(MatchState state, ModelProfile profile) => Scenarios.HuntForHeroes.RangeOf(state, profile);

    // Whether a point is within that distance of a base's edge. Exact.
    private static bool Reaches(ModelBody from, Point2 at, Length distance) => Measure.PlanNear(from, at, distance, strict: false);

    // The attacker's own models (on the table, Down ones included) within 1" of a target: the models a shot at that
    // target might hit instead (p. 42), in id order.
    public static List<ModelState> FriendsNear(MatchState state, ModelState attacker, ModelBody target) =>
        OnTable(state)
            .Where(o => o.Seat == attacker.Seat && o.Id != attacker.Id && Measure.IsWithin(target, BodyOf(state, o)!, EngagementRange))
            .OrderBy(o => o.Id.Value, StringComparer.Ordinal)
            .ToList();

    // Long Range and Cover for a shot at a model the shooter was forced to target (p. 42): the modifiers follow the
    // positions as for any shot, but Line of Sight and range no longer decide whether the shot may be made (U51).
    public static (bool LongRange, bool InCover, string? CoverTerrainId, bool Elevated) ForcedShotFacts(MatchState state, ModelState attacker, ModelState victim, int weapon = 0)
    {
        var from = BodyOf(state, attacker)!;
        var to = BodyOf(state, victim)!;
        var profile = state.Setup!.ProfileOf(attacker.Id)!.Using(AttackKind.Ranged, weapon);
        var cover = Cover.Of(ScenarioOf(state)!.Battlefield, from, to);
        var half = Length.FromThousandths(RangeOf(state, profile).Thousandths / 2);
        var inCover = cover.InCover && cover.Sight.Visibility != Visibility.None;
        var keyword = !inCover && HasCover(state, victim);
        return (!Measure.IsWithin(from, to, half), inCover || keyword, inCover ? cover.TerrainId : keyword ? CoverKeyword : null, SightHeights.IsElevated(ScenarioOf(state)!.Battlefield, from, to));
    }

    // ---- Charge (pp. 34, 36-37) ----

    public static List<Obstacle> ObstaclesFor(MatchState state, ModelState mover) =>
        OnTable(state)
            .Where(m => m.Id != mover.Id)
            .Select(m => new Obstacle(BodyOf(state, m)!, m.Seat == mover.Seat ? Relation.Friendly : Relation.Enemy))
            .ToList();

    // Declaring a charge: everything that can be decided before the Charge Bonus is rolled.
    // Hateful (U125, Warbands p. 169): the enemy a Hateful model must charge when its activation begins (standing; a Down
    // one once it has stood up), or null. It must be more than 1" from every enemy; the target is, of the enemies it can
    // charge now (in sight, within 12", a legal route: AssessCharge) that have neither CULT nor DEMONIC, the closest (nearest
    // bases; on a tie the first in the match's order). An enemy it cannot charge is never forced on it.
    // Rules 1.1 PILGRIM (U138): a PILGRIM model without ELITE must Dash towards a visible enemy model: its Dash must end
    // with its centre nearer to at least one enemy model it could see when the Dash was declared. With no enemy in sight
    // it moves freely; within 6" of a friendly model with Path of Righteousness (the Castigator) the limit is lifted.
    // Returns the refusal's text, or null.
    public static string? PilgrimDashRefusal(MatchState state, ModelState model, IReadOnlyList<Point2> path)
    {
        var profile = state.Setup!.ProfileOf(model.Id)!;
        if (!profile.Traits.HasFlag(ModelTraits.Pilgrim) || profile.Traits.HasFlag(ModelTraits.Elite)
            || ScenarioOf(state) is not { } scenario || BodyOf(state, model) is not { } from || PathOfRighteousness(state, model, from))
        {
            return null;
        }
        var end = path.Count == 0 ? from.Centre : path[^1];
        var anyInSight = false;
        foreach (var enemy in state.Models)
        {
            if (enemy.Seat == model.Seat || enemy.Status == ModelStatus.OutOfAction || BodyOf(state, enemy) is not { } to
                || Cover.Of(scenario.Battlefield, from, to).Sight.Visibility == Visibility.None)
            {
                continue;
            }
            anyInSight = true;
            if (ExactMath.DistanceSquared(end, to.Centre) < ExactMath.DistanceSquared(from.Centre, to.Centre))
            {
                return null;
            }
        }
        return anyInSight ? PilgrimDashText : null;
    }

    public const string PilgrimDashText = "A PILGRIM model without ELITE must Dash towards an enemy model it can see (rules 1.1).";
    public const string RefPilgrim = "1.1, PILGRIM";
    public const string RefMine = "1.1, Set Mine and Defuse Mine";
    public const string RefPuppet = "1.1, Heretic Priest: Puppet Master";
    public const string RefLoudspeakers = "1.1, War Prophet: Loudspeakers";
    public const string RefSplit = "1.1, Sultanate Assassin: Temporal Assassin";

    // Rules 1.1 Path of Righteousness (U138): a friendly model with it within 6" (base to base).
    public static bool PathOfRighteousness(MatchState state, ModelState model, ModelBody from) =>
        state.Models.Any(f => f.Seat == model.Seat && f.Id != model.Id && f.Status != ModelStatus.OutOfAction
            && state.Setup!.ProfileOf(f.Id) is { PathOfRighteousness: true } && BodyOf(state, f) is { } body && Measure.IsWithin(from, body, PathReach));

    public static readonly Length PathReach = Length.FromInches(6);

    public static ModelId? HatefulTarget(MatchState state, ModelState model)
    {
        if (ScenarioOf(state) is null || state.Setup!.ProfileOf(model.Id) is not { Hateful: true } || model.Status != ModelStatus.Standing
            || BodyOf(state, model) is not { } from || IsEngaged(state, model))
        {
            return null;
        }
        ModelId? best = null;
        var bestGap = default(Length);
        foreach (var enemy in state.Models)
        {
            if (enemy.Seat == model.Seat || enemy.Status == ModelStatus.OutOfAction || BodyOf(state, enemy) is not { } to
                || (state.Setup.ProfileOf(enemy.Id)!.Traits & (ModelTraits.Cult | ModelTraits.Demonic)) != 0
                || AssessCharge(state, model, enemy) is not null)
            {
                continue;
            }
            var gap = Measure.Gap(from, to);
            if (best is null || gap < bestGap)
            {
                (best, bestGap) = (enemy.Id, gap);
            }
        }
        return best;
    }

    public const string RefHateful = "Warbands p. 169 (Hateful)";

    public const string RefHide = "Warbands p. 110 (Hide ACTION)";

    public static Rejection? AssessCharge(MatchState state, ModelState charger, ModelState target, bool needsSight = true)
    {
        var from = BodyOf(state, charger);
        if (from is null || charger.Status == ModelStatus.OutOfAction)
        {
            return new(ReasonCode.ModelNotOnTable, "The charging model is not on the battlefield.", RefCharge);
        }
        if (charger.Status != ModelStatus.Standing)
        {
            return new(ReasonCode.ModelNotStanding, "A Down model cannot charge.", RefCharge);
        }
        if (target.Seat == charger.Seat)
        {
            return new(ReasonCode.TargetNotEnemy, "The target of a charge must be an enemy model.", RefCharge);
        }
        var to = BodyOf(state, target);
        if (to is null || target.Status == ModelStatus.OutOfAction)
        {
            return new(ReasonCode.TargetNotOnTable, "The target is not on the battlefield.", RefCharge);
        }
        // Hide ACTION (U126): nor of a Charge.
        if (target.Hidden)
        {
            return new(ReasonCode.TargetHidden, "That model is hidden: it cannot be chosen as the target of a Charge.", RefHide);
        }
        if (IsEngaged(state, charger) && !PerkRules.Unheld(state, charger))
        {
            return new(ReasonCode.AlreadyEngaged, "A model already within 1\" of an enemy cannot take a Charge ACTION.", "1.0.2 p. 34");
        }
        if (needsSight && Cover.Of(ScenarioOf(state)!.Battlefield, from, to).Sight.Visibility == Visibility.None)
        {
            return new(ReasonCode.NoLineOfSight, "The target of a charge must be visible to the charging model.", "1.0.2 pp. 30, 36");
        }
        if (!Measure.IsWithin(from, to, ChargeRange))
        {
            return new(ReasonCode.TargetOutOfRange, "The target of a charge must be within 12\".", "1.0.2 p. 36");
        }
        var air = MoveField(state, charger);
        if (air.Airborne)
        {
            var flight = Flight.Route(air, from, to, ObstaclesFor(state, charger).ToList());
            return flight.IsLegal ? null : new(ReasonCode.ChargeRouteBlocked, flight.Text, flight.RuleRef);
        }
        if (!Measure.SameLevel(from, to) && from.Under == to.Under)
        {
            // U173: from a tower at least 3" above a target on the ground, the charge is a straight jump down into
            // contact (a Diving Charge when its player chooses, p. 41); any other charge between heights is refused.
            return DiveLanding(state, charger, target) is null
                ? new(ReasonCode.ChargeRouteBlocked, Charging.CrossLevelText, Charging.RefCrossLevel)
                : null;
        }
        var route = Charging.CheckRoute(Bridges.ForCharge(MoveField(state, charger), from, to), from, to, ChargeObstaclesFor(state, charger, from, to));
        return route.IsLegal ? null : new(ReasonCode.ChargeRouteBlocked, route.Text, route.RuleRef);
    }

    // Rules 1.1 (U129): a charge at `target` that only an interposing enemy prevents (its route enters that enemy's 1"
    // or crosses its base) is turned on that enemy, even out of sight. Returns the enemy when the turned charge is
    // itself legal (without the sight check); a turned charge that is also blocked is not made, and is not turned again.
    public static ModelId? Interposer(MatchState state, ModelState charger, ModelState target)
    {
        var refusal = AssessCharge(state, charger, target);
        if (refusal is not { Code: ReasonCode.ChargeRouteBlocked } || PerkRules.Has(state, charger.Id, Perks.Flying))
        {
            return null;
        }
        var from = BodyOf(state, charger)!;
        var to = BodyOf(state, target)!;
        var route = Charging.CheckRoute(Bridges.ForCharge(MoveField(state, charger), from, to), from, to, ChargeObstaclesFor(state, charger, from, to));
        if (route.Reason is not (MoveRefusal.EntersEnemyZone or MoveRefusal.CrossesEnemyBase) || route.SubjectId is not { } id)
        {
            return null;
        }
        var other = state.FindModel(new ModelId(id));
        return other is not null && other.Id != target.Id && other.Seat != charger.Seat && AssessCharge(state, charger, other, needsSight: false) is null
            ? other.Id
            : null;
    }

    // The models a charge at this height can meet: those at the charger's elevation (all of them without towers).
    private static List<Obstacle> ChargeObstaclesFor(MatchState state, ModelState charger, ModelBody from, ModelBody to)
    {
        var field = ScenarioOf(state)!.Battlefield;
        return ObstaclesFor(state, charger).Where(o => Bridges.ChargeMeets(field, from, to, o.Body)).ToList();
    }

    public static readonly Length ChargeRange = Length.FromInches(12);

    // Movement for a charge: Movement plus the Charge Bonus, at most 12", all halved after standing up (pp. 36, 49).
    public static Length ChargeReach(MatchState state, ModelState model, int bonus)
    {
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var movement = RiteRules.MovementOf(state, model.Id);
        // Rules 1.1 Charge of Hatred (U183): it charges as if its Movement were 12", with no Charge Bonus.
        var total = profile.ChargeOfHatred ? Charging.MaxMovement
            : Length.FromThousandths(Math.Min(movement.Thousandths + bonus * 1000L, Charging.MaxMovement.Thousandths));
        return state.MovementHalved ? Length.FromThousandths(total.Thousandths / 2) : total;
    }

    public static ChargePlan PlanCharge(MatchState state, ModelState charger, ModelState target, int bonus)
    {
        if (MoveField(state, charger) is { Airborne: true } air)
        {
            return Flight.Plan(air, BodyOf(state, charger)!, BodyOf(state, target)!, ChargeReach(state, charger, bonus), ObstaclesFor(state, charger).ToList());
        }
        if (DiveLanding(state, charger, target) is { } dive)
        {
            // U173: a charge down from a tower jumps straight into contact, or, falling short, does not jump at all.
            return dive.Cost <= ChargeReach(state, charger, bonus) ? new ChargePlan(dive.Path, dive.Cost, true) : new ChargePlan([], Length.Zero, false);
        }
        return ChargePlanSameLevel(state, charger, target, bonus);
    }

    // U173 (core rules pp. 40-41): a charge from a tower's platform at a model on the ground at least 3" below: across the
    // platform to the edge facing the target, straight off that side (a jump down, never a ladder), then straight into
    // base contact; clear of every base and of terrain it cannot cross. Null when there is no such charge.
    public static (ImmutableArray<Point2> Path, Length Cost, Length Drop)? DiveLanding(MatchState state, ModelState charger, ModelState target)
    {
        if (ScenarioOf(state) is not { } scenario || PerkRules.Has(state, charger.Id, Perks.Flying) || BodyOf(state, charger) is not { } from || BodyOf(state, target) is not { } to
            || to.Under || to.Elevation != Length.Zero || from.Elevation - to.Elevation < Towers.FallHeight
            || Towers.TowerAt(scenario.Battlefield, from.Centre) is not { } tower)
        {
            return null;
        }
        var field = scenario.Battlefield;
        var rect = tower.Footprint.Bounds;
        var r = from.Longest;
        long Clamp(long v, long lo, long hi) => Math.Max(lo, Math.Min(hi, v));
        // The side facing the target: the one it is furthest beyond.
        var beyond = new[]
        {
            (Side: 0, By: rect.Min.X.Thousandths - to.Centre.X.Thousandths),
            (Side: 1, By: to.Centre.X.Thousandths - rect.Max.X.Thousandths),
            (Side: 2, By: rect.Min.Y.Thousandths - to.Centre.Y.Thousandths),
            (Side: 3, By: to.Centre.Y.Thousandths - rect.Max.Y.Thousandths),
        }.MaxBy(b => b.By);
        if (beyond.By <= 0)
        {
            return null;
        }
        Point2 top, ground;
        if (beyond.Side < 2)
        {
            var y = Length.FromThousandths(Clamp(to.Centre.Y.Thousandths, (rect.Min.Y + r).Thousandths + 1, (rect.Max.Y - r).Thousandths - 1));
            (top, ground) = beyond.Side == 0
                ? (new Point2(rect.Min.X + r, y), new Point2(rect.Min.X - r, y))
                : (new Point2(rect.Max.X - r, y), new Point2(rect.Max.X + r, y));
        }
        else
        {
            var x = Length.FromThousandths(Clamp(to.Centre.X.Thousandths, (rect.Min.X + r).Thousandths + 1, (rect.Max.X - r).Thousandths - 1));
            (top, ground) = beyond.Side == 2
                ? (new Point2(x, rect.Min.Y + r), new Point2(x, rect.Min.Y - r))
                : (new Point2(x, rect.Max.Y - r), new Point2(x, rect.Max.Y + r));
        }
        var whole = (long)ExactMath.FloorSqrt(ExactMath.DistanceSquared(to.Centre, ground));
        var d = from.IsOval || to.IsOval
            ? Headings.FirstClear(from, to, ground, s => whole == 0 ? ground : Lerp(to.Centre, ground, s, whole)) + 2
            : (to.Radius + r).Thousandths + 2;
        if (whole < d)
        {
            return null;
        }
        var landing = Lerp(to.Centre, ground, d, whole);
        var path = new List<Point2>();
        foreach (var p in new[] { top, ground, landing })
        {
            if (p != (path.Count > 0 ? path[^1] : from.Centre))
            {
                path.Add(p);
            }
        }
        var drop = Towers.JumpDrop(field, r, top, ground);
        var landed = from.IsOval ? BodyOf(state, Placed(state, charger, [.. path]))! : BodyAt(state, charger, landing)!;
        if (drop < Towers.FallHeight || Measure.Overlap(landed, to) || !Measure.IsWithin(landed, to, Length.Inch))
        {
            return null;
        }
        var others = OnTable(state).Where(m => m.Id != charger.Id).Select(m => new Obstacle(BodyOf(state, m)!, Relation.Friendly));
        var check = Movement.CheckPath(field, from, path, Length.FromInches(1000), others);
        return check.IsLegal ? ([.. path], check.Cost, drop) : null;
    }

    private static ChargePlan ChargePlanSameLevel(MatchState state, ModelState charger, ModelState target, int bonus)
    {
        var (from, to) = (BodyOf(state, charger)!, BodyOf(state, target)!);
        return Charging.Plan(Bridges.ForCharge(MoveField(state, charger), from, to), from, to, ChargeReach(state, charger, bonus), ChargeObstaclesFor(state, charger, from, to));
    }

    // ---- Moves made by another model's rule (rules 1.1, U147-U149) ----

    // A model pushed in a straight line by another's rule (Puppet Master, Loudspeakers): one leg, costing at most reach as
    // any move does (difficult ground double); it may come within 1" of any model, as a charge may, but never onto a base
    // or terrain it cannot cross. Its own place is no move at all.
    public static string? StraightRefusal(MatchState state, ModelState model, Point2 at, Length reach)
    {
        if (ScenarioOf(state) is not { } scenario || BodyOf(state, model) is not { } from)
        {
            return "Only a model on the battlefield can be moved.";
        }
        if (at == from.Centre)
        {
            return null;
        }
        var others = OnTable(state).Where(m => m.Id != model.Id).Select(m => new Obstacle(BodyOf(state, m)!, Relation.Friendly));
        var result = Movement.CheckPath(scenario.Battlefield, from, [at], reach, others);
        return result.IsLegal ? null : result.Text;
    }

    // The furthest legal end of a straight move in that direction, at most reach, searched back in StraightStep steps.
    public static Point2? FurthestStraight(MatchState state, ModelState model, int degree, Length reach)
    {
        if (model.Position is not { } from)
        {
            return null;
        }
        for (var d = reach.Thousandths; d >= StraightStep; d -= StraightStep)
        {
            var at = Geometry.Blast.RayPoint(from, Length.FromThousandths(d), degree);
            if (StraightRefusal(state, model, at, reach) is null)
            {
                return at;
            }
        }
        return null;
    }

    private const long StraightStep = 100; // 0.1"

    public static readonly Length PuppetReach = Length.FromInches(12);

    public static readonly Length SamaelReach = Length.FromInches(24);

    // Rules 1.1 (U182): Light of Samael drives back only a model on a base of 32 mm or less.
    public static bool DrivenBySamael(MatchState state, ModelState model) => BodyOf(state, model) is { } body && body.Radius.Thousandths * 2 <= Length.FromMillimetres(32).Thousandths + 1;

    // Rules 1.1 Court variant spells (U166): why the caster cannot aim that hex at the model, or null. Every target is
    // another model on the battlefield in the caster's sight, friend or foe. What is Yours is Mine needs a marker of the
    // kind taken on it; Coveted Position needs it within 12" and more than 1" from every other model, and both models
    // set up legally at each other's centre (Placement.Check, the other models where they stand).
    public static string? HexRefusal(MatchState state, ModelState caster, SpellKind spell, ModelId targetId, bool blessing, string? piece = null)
    {
        var name = Spells.Name(spell);
        if (targetId == caster.Id || state.FindModel(targetId) is not { } target || target.Status == ModelStatus.OutOfAction
            || BodyOf(state, target) is not { } to || BodyOf(state, caster) is not { } from || ScenarioOf(state) is not { } scenario)
        {
            return $"{name} is aimed at another model on the battlefield.";
        }
        if (Cover.Of(scenario.Battlefield, from, to).Sight.Visibility == Visibility.None)
        {
            return $"{name} needs the model in the caster's sight.";
        }
        switch (spell)
        {
            case SpellKind.WhatIsYours:
                return (blessing ? target.BlessingMarkers : target.BloodMarkers) == 0 ? $"{targetId} has no {(blessing ? "BLESSING" : "BLOOD")} MARKER to take."
                    : !blessing && Reducer.MarkersLocked(state, target, caster.Seat) ? "A GOLEM's own player cannot remove its BLOOD MARKERS." : null;
            case SpellKind.ExquisitePain:
                return null;
            // Rules 1.1 (U220): an enemy that has not activated this Turn.
            case SpellKind.UncaringGluttony:
                return target.Seat == caster.Seat || target.ActivatedThisTurn ? "Uncaring Gluttony is aimed at an enemy model that has not activated this Turn."
                    : !state.Setup!.ProfileOf(targetId)!.KitPieces().Any(k => k.Id == piece) ? $"{targetId} has no such piece of Equipment." : null;
            // Rules 1.1 (U182): an enemy model within 24".
            case SpellKind.LightOfSamael:
                return target.Seat == caster.Seat ? "Light of Samael is aimed at an enemy model."
                    : !Measure.IsWithin(from, to, SamaelReach) ? "Light of Samael reaches an enemy model within 24\"." : null;
            case SpellKind.CovetedPosition:
            {
                if (!Measure.IsWithin(from, to, PuppetReach))
                {
                    return "Coveted Position reaches a model within 12\".";
                }
                if (OnTable(state).Any(m => m.Id != target.Id && m.Status != ModelStatus.OutOfAction && Measure.IsWithin(to, BodyOf(state, m)!, EngagementRange)))
                {
                    return "Coveted Position picks a model more than 1\" from every other model.";
                }
                var others = AllBodies(state).Where(b => b.Id != caster.Id.Value && b.Id != target.Id.Value).ToList();
                var casterThere = SetDown(state, caster, BodyAt(state, caster, to.Centre)!, others);
                var targetThere = SetDown(state, target, BodyAt(state, target, from.Centre)!, others);
                var placedCaster = Placement.Check(scenario.Battlefield, casterThere, others.Append(targetThere));
                var placedTarget = Placement.Check(scenario.Battlefield, targetThere, others.Append(casterThere));
                return !placedCaster.IsLegal ? placedCaster.Text : !placedTarget.IsLegal ? placedTarget.Text : null;
            }
            default:
                return $"{name} is not aimed at a model.";
        }
    }

    // Rules 1.1 (U147): why the Puppet Master cannot move that model, or null: another model (friend or foe) on the
    // battlefield and not Out of Action, within 12" of the Priest and in its sight.
    public static string? PuppetRefusal(MatchState state, ModelState priest, ModelId targetId)
    {
        if (targetId == priest.Id || state.FindModel(targetId) is not { } target || target.Status == ModelStatus.OutOfAction
            || BodyOf(state, target) is not { } to || BodyOf(state, priest) is not { } from || ScenarioOf(state) is not { } scenario)
        {
            return "Puppet Master moves another model on the battlefield.";
        }
        if (!Measure.IsWithin(from, to, PuppetReach))
        {
            return "Puppet Master reaches a model within 12\".";
        }
        return Cover.Of(scenario.Battlefield, from, to).Sight.Visibility == Visibility.None ? "Puppet Master needs the model in sight." : null;
    }

    // Rules 1.1 (U147): the ends the Puppet Master's player is offered: the furthest legal straight move every 22.5
    // degrees (whole degrees, rounded down) up to the D6, then the model's own place.
    // Rules 1.1 (U158): Abyssal Claws' move: up to 3" in a straight line (as the other decision moves), no free strikes.
    public static readonly Length ClawReach = Length.FromInches(3);

    // Whether the model stands within 1" of a standing or Down enemy other than the one its claws took Down.
    public static bool ClawFightsAgain(MatchState state, ModelId model, ModelId target) =>
        state.FindModel(model) is { } clawer && BodyOf(state, clawer) is { } body
        && OnTable(state).Any(m => m.Seat != clawer.Seat && m.Id != target && m.Status != ModelStatus.OutOfAction && Measure.IsWithin(body, BodyOf(state, m)!, Length.FromInches(1)));

    // The points offered for Abyssal Claws' move: the furthest in 16 directions and towards each other enemy within 4".
    public static List<Point2> ClawPoints(MatchState state, ClawsDue due)
    {
        var found = new List<Point2>();
        if (state.FindModel(due.Model) is not { Position: { } from } model)
        {
            return found;
        }
        for (var i = 0; i < 16; i++)
        {
            if (FurthestStraight(state, model, i * 45 / 2, ClawReach) is { } at && at != from && !found.Contains(at))
            {
                found.Add(at);
            }
        }
        foreach (var enemy in OnTable(state).Where(m => m.Seat != model.Seat && m.Id != due.Target && m.Status != ModelStatus.OutOfAction))
        {
            var to = enemy.Position!.Value;
            var degrees = ((int)Math.Round(Math.Atan2((to.Y - from.Y).Thousandths, (to.X - from.X).Thousandths) * 180 / Math.PI) % 360 + 360) % 360;
            if (ExactMath.Near(from, to, Length.FromInches(5), strict: false) && FurthestStraight(state, model, degrees, ClawReach) is { } at && at != from && !found.Contains(at))
            {
                found.Add(at);
            }
        }
        return found;
    }

    public static List<Point2> PuppetPoints(MatchState state, PuppetPull pull)
    {
        var found = new List<Point2>();
        if (state.FindModel(pull.Model) is not { Position: { } from } model || pull.Die == 0)
        {
            return found;
        }
        for (var i = 0; i < 16; i++)
        {
            if (FurthestStraight(state, model, i * 45 / 2, Length.FromInches(pull.Die)) is { } at && !found.Contains(at))
            {
                found.Add(at);
            }
        }
        found.Add(from);
        return found;
    }

    public static readonly Length RallyReach = Length.FromInches(8);
    public static readonly Length RallyMove = Length.FromInches(3);

    // Rules 1.1 (U148): the friends a Loudspeakers ACTION may call: standing, on the battlefield, within 8" of the War
    // Prophet (not itself), in the match's order.
    // Rules 1.1 Charge of Hatred (U183): whether the target is the closest enemy model in the charger's sight (nearest
    // bases; a tie counts for each tied model).
    public static bool ClosestSeenEnemy(MatchState state, ModelState charger, ModelId target)
    {
        if (BodyOf(state, charger) is not { } from || ScenarioOf(state) is not { } scenario)
        {
            return false;
        }
        var seen = OnTable(state).Where(m => m.Seat != charger.Seat && m.Status != ModelStatus.OutOfAction)
            .Select(m => (m.Id, Body: BodyOf(state, m)!))
            .Where(x => Cover.Of(scenario.Battlefield, from, x.Body).Sight.Visibility != Visibility.None)
            .Select(x => (x.Id, Gap: Measure.Gap(from, x.Body))).ToList();
        return seen.Count > 0 && seen.Any(x => x.Id == target) && seen.First(x => x.Id == target).Gap <= seen.Min(x => x.Gap);
    }

    // Rules 1.1 Call of the Flesh (U187): the caster the lured model must charge: it is standing, not within 1" of an enemy,
    // within 12" of the caster and can charge it.
    public static ModelId? LureCharge(MatchState state, ModelState model)
    {
        if (state.Lured != model.Id || !state.Spurned.Any(s => s.Model == model.Id) || model.Status != ModelStatus.Standing
            || IsEngaged(state, model) || state.FindModel(state.Spurned.First(s => s.Model == model.Id).Caster) is not { Position: not null } caster || BodyOf(state, model) is not { } from)
        {
            return null;
        }
        return Measure.IsWithin(from, BodyOf(state, caster)!, LureReach) && AssessCharge(state, model, caster) is null ? caster.Id : null;
    }

    public static readonly Length LureReach = Length.FromInches(12);

    // Where the lured model's Move straight at the caster ends: the furthest legal point on that line within its Movement.
    public static Point2 LureEnd(MatchState state, ModelState model, ModelState caster)
    {
        var from = model.Position!.Value;
        var target = caster.Position!.Value;
        var whole = (long)ExactMath.FloorSqrt(ExactMath.DistanceSquared(from, target));
        var reach = Allowance(state, model);
        for (var d = Math.Min(reach.Thousandths, whole); d > 0; d -= StraightStep / 10)
        {
            var at = Lerp(from, target, d, whole);
            if (StraightRefusal(state, model, at, reach) is null && !Measure.Overlap(BodyOf(state, Placed(state, model, at))!, BodyOf(state, caster)!))
            {
                return at;
            }
        }
        return from;
    }

    // Rules 1.1 Call of the Flesh (U187): the model may not target that caster with an attack this Turn.
    public static bool Spurns(MatchState state, ModelId attacker, ModelId target) => state.Spurned.Contains((attacker, target));

    public static List<ModelId> RallyCandidates(MatchState state, ModelState prophet) =>
        BodyOf(state, prophet) is { } from
            ? [.. OnTable(state).Where(m => m.Seat == prophet.Seat && m.Id != prophet.Id && m.Status == ModelStatus.Standing
                && Measure.IsWithin(from, BodyOf(state, m)!, RallyReach)).Select(m => m.Id)]
            : [];

    // Rules 1.1 (U148): where a friend answering the Loudspeakers goes: up to 3" straight at the nearest enemy it can see
    // (nearest bases; on a tie the first in the match's order), as close as it can get (the furthest legal point on that
    // line, base contact at most). Null target: no enemy in sight, and it stays.
    public static (Point2 At, ModelId? Towards) RallyEnd(MatchState state, ModelState model)
    {
        var from = BodyOf(state, model)!;
        var scenario = ScenarioOf(state)!;
        ModelState? nearest = null;
        Length best = default;
        foreach (var enemy in OnTable(state).Where(m => m.Seat != model.Seat && m.Status != ModelStatus.OutOfAction))
        {
            var to = BodyOf(state, enemy)!;
            if (Cover.Of(scenario.Battlefield, from, to).Sight.Visibility == Visibility.None)
            {
                continue;
            }
            var gap = Measure.Gap(from, to);
            if (nearest is null || gap < best)
            {
                (nearest, best) = (enemy, gap);
            }
        }
        if (nearest is null)
        {
            return (from.Centre, null);
        }
        var target = nearest.Position!.Value;
        var reach = best < RallyMove ? best : RallyMove;
        var whole = (long)ExactMath.FloorSqrt(ExactMath.DistanceSquared(from.Centre, target));
        for (var d = reach.Thousandths; d > 0; d -= StraightStep / 10)
        {
            var at = Lerp(from.Centre, target, d, whole);
            if (StraightRefusal(state, model, at, RallyMove) is null && !Measure.Overlap(BodyOf(state, Placed(state, model, at))!, BodyOf(state, nearest)!))
            {
                return (at, nearest.Id);
            }
        }
        return (from.Centre, nearest.Id);
    }

    // The point d thousandths from a towards b (whole = |ab| in thousandths), rounded towards a.
    private static Point2 Lerp(Point2 a, Point2 b, long d, long whole) =>
        whole == 0 ? a : new Point2(
            Length.FromThousandths(a.X.Thousandths + (b.X.Thousandths - a.X.Thousandths) * d / whole),
            Length.FromThousandths(a.Y.Thousandths + (b.Y.Thousandths - a.Y.Thousandths) * d / whole));

    // Rules 1.1 (U149): the other enemy models the Temporal Assassin could name as its second target now (its Charge Bonus
    // rolled, before it moves): any it could have chosen as the target of this Charge, where the first target does not
    // count as an enemy in the way (the book: models picked as targets are not interposing models).
    public static List<ModelId> SplitTargets(MatchState state, ModelState charger, ModelId first) =>
        [.. state.Models.Where(m => m.Id != first && m.Seat != charger.Seat && m.Position is not null && m.Status != ModelStatus.OutOfAction
            && (AssessCharge(state, charger, m) is null || Interposer(state, charger, m) == first)).Select(m => m.Id)];

    // Rules 1.1 (U149): why the Temporal Assassin cannot be redeployed to at, by its second target, now, or null: it named
    // a split with its charge, its Fight with the first target is over (all its attacks done), it has not been redeployed
    // yet and is still standing; target is the second target, still on the battlefield; at is open ground (a legal
    // placement) with its base within 1" of target.
    public static string? SplitRefusal(MatchState state, ModelState model, ModelId targetId, Point2 at)
    {
        if (state.Split is not { Fought: true } split || split.Model != model.Id || state.Actions.HasFlag(ActionsTaken.Split))
        {
            return "Temporal Assassin is redeployed once, after the Fight with its first target, when it split through time with its charge.";
        }
        if (state.InProgress is not null || state.AttacksLeft is not null)
        {
            return "Temporal Assassin waits for its first Fight's attacks to finish.";
        }
        if (model.Status != ModelStatus.Standing)
        {
            return "A Down Temporal Assassin cannot be redeployed.";
        }
        if (targetId != split.Second || state.FindModel(targetId) is not { } target || target.Status == ModelStatus.OutOfAction || BodyOf(state, target) is not { } to)
        {
            return $"Temporal Assassin is redeployed within 1\" of its second target, {split.Second}, which must still be on the battlefield.";
        }
        var body = BodyAt(state, model, at)!;
        var placed = Placement.Check(ScenarioOf(state)!.Battlefield, body, AllBodies(state, model.Id));
        if (!placed.IsLegal)
        {
            return placed.Text;
        }
        return Measure.IsWithin(body, to, EngagementRange) ? null : "Temporal Assassin is redeployed within 1\" of its second target.";
    }

    // Rules 1.1 (U149): the places offered for a split by target: a base's width out from target's edge (1/4" gap) every
    // 22.5 degrees round it, those that are legal.
    public static List<Point2> SplitPoints(MatchState state, ModelState model, ModelId targetId)
    {
        var found = new List<Point2>();
        if (state.FindModel(targetId) is not { Position: { } centre } target || state.Setup?.ProfileOf(model.Id) is not { } profile)
        {
            return found;
        }
        var distance = state.Setup.ProfileOf(target.Id)!.BaseRadius + profile.BaseRadius + SplitGap;
        for (var i = 0; i < 16; i++)
        {
            // An oval base (U235): as far out as it fits nose on.
            var gap = profile.HalfSpine == Length.Zero && state.Setup.ProfileOf(target.Id)!.HalfSpine == Length.Zero ? distance
                : Length.FromThousandths(Headings.FirstClear(BodyOf(state, model)!, BodyOf(state, target)!, centre, d => Geometry.Blast.RayPoint(centre, Length.FromThousandths(d), i * 45 / 2))) + SplitGap;
            var at = Geometry.Blast.RayPoint(centre, gap, i * 45 / 2);
            if (SplitRefusal(state, model, targetId, at) is null)
            {
                found.Add(at);
            }
        }
        return found;
    }

    private static readonly Length SplitGap = Length.FromThousandths(250);

    // ---- Retreat (pp. 35, 37) ----

    public static Rejection? CheckRetreat(MatchState state, ModelState model, IReadOnlyList<Point2> path)
    {
        if (!IsEngaged(state, model))
        {
            return new(ReasonCode.NotEngaged, "Only a model within 1\" of an enemy can Retreat.", RefRetreat);
        }
        if (PerkRules.Embraced(state, model))
        {
            return new(ReasonCode.MoveIllegal, PerkRules.EmbraceText, PerkRules.Ref);
        }
        var result = Movement.CheckPath(MoveField(state, model), BodyOf(state, model)!, path, Allowance(state, model), ObstaclesFor(state, model), retreat: true);
        if (!result.IsLegal)
        {
            return new(ReasonCode.MoveIllegal, result.Text, result.RuleRef);
        }
        var end = BodyAt(state, model, path[^1])! with { Spine = result.Facing };
        return OnTable(state).Any(o => o.Seat != model.Seat && Measure.IsWithin(end, BodyOf(state, o)!, EngagementRange))
            ? new(ReasonCode.RetreatEndsEngaged, "A retreating model must end its move more than 1\" from all enemy models.", "1.0.2 p. 37")
            : null;
    }

    public static Length RetreatCost(MatchState state, ModelState model, IReadOnlyList<Point2> path) =>
        Movement.CheckPath(MoveField(state, model), BodyOf(state, model)!, path, Allowance(state, model), ObstaclesFor(state, model), retreat: true).Cost;

    // The enemy models that may still make a free strike at a retreating model: standing, within 1" of it before it
    // moves, not yet used. Rules 1.1 (U130): a free strike is made as the model gets just outside the striker's 1", so
    // they come in the order the path leaves them (then by id), and none comes once the model is no longer standing (it
    // stopped where it fell, short of the others).
    public static List<ModelState> FreeFighters(MatchState state, RetreatInProgress retreat)
    {
        var retreater = state.FindModel(retreat.Model);
        if (retreater?.Position is null || retreater.Status != ModelStatus.Standing || retreat.Unseen || state.ActiveModel == retreat.Model && state.Struck is { How: WeaponKeywords.Covers })
        {
            return [];
        }
        var body = BodyOf(state, retreater)!;
        return OnTable(state)
            .Where(o => o.Seat != retreater.Seat && o.Status == ModelStatus.Standing && !retreat.Fought.Contains(o.Id)
                && state.Setup!.ProfileOf(o.Id)!.CanMakeMeleeAttack && Measure.IsWithin(body, BodyOf(state, o)!, EngagementRange) && PerkRules.Holds(state, o, retreater))
            .Select(o => (Model: o, Leaves: LeavesReach(state, retreater, retreat.Path, o)))
            .OrderBy(x => x.Leaves?.Leg ?? int.MaxValue)
            .ThenBy(x => x.Leaves?.Along ?? long.MaxValue)
            .ThenBy(x => x.Model.Id.Value, StringComparer.Ordinal)
            .Select(x => x.Model)
            .ToList();
    }

    // Rules 1.1 (U130): where along the path the moving model first gets just outside 1" of `enemy`: the leg, how far
    // along it (in thousandths, along its longer axis) and the point, the first thousandth step that is no longer
    // within 1". Null when the path never leaves the enemy's 1" (a retreat always does: it ends more than 1" away).
    internal static (int Leg, long Along, Point2 At)? LeavesReach(MatchState state, ModelState mover, ImmutableArray<Point2> path, ModelState enemy)
    {
        if (mover.Position is not { } start || BodyOf(state, enemy) is not { } other || path.IsDefaultOrEmpty)
        {
            return null;
        }
        // An oval base (U235) points along each leg, and may leave the enemy's 1" by turning at the start of one.
        var body = BodyOf(state, mover)!;
        var ways = body.IsOval ? Headings.ForLegs(ScenarioOf(state)!.Battlefield, body, path.Prepend(start).ToArray(), [.. OnTable(state).Where(m => m.Seat != mover.Seat).Select(m => BodyOf(state, m)!)]) : [];
        var near = !body.IsOval || Measure.IsWithin(body, other, EngagementRange);
        bool WithinOn(int leg, Point2 p) => Measure.IsWithin(BodyAt(state, mover, p)! with { Spine = body.IsOval ? ways[leg] : null }, other, EngagementRange);
        var previous = start;
        for (var leg = 0; leg < path.Length; leg++)
        {
            var next = path[leg];
            var walking = leg;
            bool Within(Point2 p) => WithinOn(walking, p);
            if (body.IsOval)
            {
                if (near && !Within(previous))
                {
                    return (leg, 0, previous);
                }
                near = Within(next);
            }
            if (Within(previous) && !Within(next))
            {
                var dx = next.X.Thousandths - previous.X.Thousandths;
                var dy = next.Y.Thousandths - previous.Y.Thousandths;
                var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
                var from = previous;
                Point2 At(long t) => t == steps ? next : new(Length.FromThousandths(from.X.Thousandths + dx * t / steps), Length.FromThousandths(from.Y.Thousandths + dy * t / steps));
                long inside = 0, outside = steps;
                while (outside - inside > 1)
                {
                    var middle = (inside + outside) / 2;
                    if (Within(At(middle)))
                    {
                        inside = middle;
                    }
                    else
                    {
                        outside = middle;
                    }
                }
                return (leg, outside, At(outside));
            }
            previous = next;
        }
        return null;
    }

    // Rules 1.1 (U130): the stretch of the retreat a model taken Down by a free strike covers before it falls: the path up
    // to where it got just outside 1" of the enemy whose strike took it Down (the last one to strike). Empty when that
    // enemy is gone from the table.
    public static ImmutableArray<Point2> RetreatFallPath(MatchState state, RetreatInProgress retreat)
    {
        var retreater = state.FindModel(retreat.Model);
        if (retreater is null || retreat.Fought.IsDefaultOrEmpty || state.FindModel(retreat.Fought[^1]) is not { } striker
            || LeavesReach(state, retreater, retreat.Path, striker) is not { } leaves)
        {
            return [];
        }
        // A model cannot lie on another base: where it would leave the striker's 1" over a model it was passing, it falls
        // at the first clear place further along its path (the path's end was clear when the Retreat was declared).
        var others = AllBodies(state, retreater.Id);
        var battlefield = ScenarioOf(state)?.Battlefield;
        bool Clear(Point2 at) => battlefield is null || Placement.Check(battlefield, BodyFor(state, retreater, at), others).IsLegal;
        if (Clear(leaves.At))
        {
            return [.. retreat.Path.Take(leaves.Leg), leaves.At];
        }
        var from = leaves.At;
        for (var leg = leaves.Leg; leg < retreat.Path.Length; leg++)
        {
            var to = retreat.Path[leg];
            long dx = to.X.Thousandths - from.X.Thousandths, dy = to.Y.Thousandths - from.Y.Thousandths;
            var steps = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)) / 50);
            for (var t = 1; t <= steps; t++)
            {
                var at = t == steps ? to : new Point2(Length.FromThousandths(from.X.Thousandths + dx * t / steps), Length.FromThousandths(from.Y.Thousandths + dy * t / steps));
                if (Clear(at))
                {
                    return [.. retreat.Path.Take(leg), at];
                }
            }
            from = to;
        }
        return retreat.Path;
    }

    // ---- Melee Attacks (pp. 45-46) ----

    // Roster stage R3 (U100): BLOCK gives -1 DICE to a Melee Attack against its model when the attacker made a Charge
    // ACTION before the attack this turn (p. 53). Charges are only tracked in matches with a BLOCK model.
    // Rules 1.1 (U131): not against a PISTOL's attack in melee, which is a Ranged Attack.
    public static bool Blocks(MatchState state, ModelId attacker, ModelId target, int weapon = 0) =>
        !PistolInMelee(state, attacker, weapon) && state.Setup?.ProfileOf(target) is { HasBlock: true } && !state.ChargedThisTurn.IsDefaultOrEmpty && state.ChargedThisTurn.Contains(attacker);

    // Roster stage R5b (U106): FEAR on the target and not on the attacker, nor NEGATE FEAR (pp. 54, 56).
    // Roster stage R6a (U117): a PRINCIPALITY attacker within 8" of a friendly Trench Cleric (Onward Christian Soldiers!)
    // has NEGATE FEAR.
    // Rules 1.1 (U131): FEAR is about Melee Attacks, so not a PISTOL's attack in melee.
    public static bool Fears(MatchState state, ModelId attacker, ModelId target, int weapon = 0) =>
        !PistolInMelee(state, attacker, weapon) && state.Setup?.ProfileOf(attacker) is { } a && state.Setup.ProfileOf(target) is { } t && AttackDice.Fears(a, t) && !Inspired(state, attacker);

    // Rules 1.1 (U131): a PISTOL used in a Fight or a free strike makes a single Ranged Attack at the target within 1".
    public static bool PistolInMelee(MatchState state, ModelId attacker, int weapon) =>
        !ModelProfile.IsActionAttack(weapon) && state.Setup?.ProfileOf(attacker) is { } p && weapon >= 0 && p.Weapons(AttackKind.Melee) > weapon
        && p.Using(AttackKind.Melee, weapon).AttackKeywords(AttackKind.Melee).HasFlag(WeaponKeywords.Pistol);

    // A friendly model with Onward Christian Soldiers! on the battlefield within 8" of this PRINCIPALITY model (itself
    // included), Down or not.
    public static bool Inspired(MatchState state, ModelId model) =>
        state.Setup?.ProfileOf(model) is { } p && p.Traits.HasFlag(ModelTraits.Principality) && state.FindModel(model) is { } m && BodyOf(state, m) is { } body
        && state.Models.Any(c => c.Seat == m.Seat && state.Setup.ProfileOf(c.Id)!.InspiresFaithful
            && (c.Id == m.Id || BodyOf(state, c) is { } cleric && Measure.IsWithin(body, cleric, InspireReach)));

    private static readonly Length InspireReach = Length.FromInches(8);

    // Rules 1.1 (U151): why a Burning Inferno at that cost cannot be cast now (already cast, too few SIN MARKERS), unless
    // it has just been paid for.
    public static string? InfernoUnpaid(MatchState state, ModelId caster, int weapon) =>
        ModelProfile.InfernoCost(weapon) is > 0 and var cost && !(state.Casting is { Spell: SpellKind.BurningInferno } casting && casting.Caster == caster && casting.Cost == cost)
            ? Reducer.SpellRefusal(state, caster, SpellKind.BurningInferno, cost) : null;

    // Why a Shoot ACTION with that weapon is refused when the model does not have it.
    public static string NoSuchGun(int weapon) => weapon switch
    {
        1 => "That model has no second ranged weapon.",
        ModelProfile.GrenadeWeapon => "That model has no grenades.",
        >= ModelProfile.InfernoWeapon and <= ModelProfile.InfernoWeapon + 2 => "That model cannot cast Burning Inferno.",
        ModelProfile.BatteryWeapon or ModelProfile.EmplacementWeapon => "That defence works' gun cannot be used here.",
        _ => "That model has no Ranged Weapon.",
    };

    // Hunt for Heroes (U190): the defence works a model uses with that weapon: the nearest marker of its kind within 1"
    // of the model's base.
    public static (string Id, bool Battery, Point2 At)? WorksUsedBy(MatchState state, ModelState attacker, int weapon)
    {
        if (!ModelProfile.IsWorks(weapon) || BodyOf(state, attacker) is not { Under: false } from)
        {
            return null;
        }
        var battery = weapon == ModelProfile.BatteryWeapon;
        var near = Scenarios.HuntForHeroes.Works(state).Concat(Scenarios.ArmouredTrain.Gun(state)).Where(w => w.Battery == battery && Measure.PlanNear(from, w.At, EngagementRange, strict: false))
            .OrderBy(w => ExactMath.DistanceSquared(from.Centre, w.At)).ToList();
        return near.Count == 0 ? null : near[0];
    }

    // Why the model cannot fire that defence works' gun now, or null (null too for any other weapon): within 1" of the
    // marker, the marker not within 1" of an enemy, once per Turn each; a Gun Battery also not after the model moved.
    public static string? WorksRefusal(MatchState state, ModelState attacker, int weapon)
    {
        if (!ModelProfile.IsWorks(weapon))
        {
            return null;
        }
        if (!Scenarios.HuntForHeroes.Is(state.Setup) && !Scenarios.ArmouredTrain.Is(state.Setup))
        {
            return "There is no such gun in this scenario.";
        }
        var name = weapon == ModelProfile.BatteryWeapon ? "Gun Battery" : "Machine Gun Emplacement";
        if (WorksUsedBy(state, attacker, weapon) is not { } works)
        {
            return $"The model needs a {name} within 1\".";
        }
        if (state.WorksUsed.Contains(works.Id) && !Scenarios.ArmouredTrain.Is(state.Setup))
        {
            return $"That {name} has already been used this Turn.";
        }
        if (OnTable(state).Any(m => m.Seat != attacker.Seat && m.Status != ModelStatus.OutOfAction && BodyOf(state, m) is { } enemy
            && Measure.PlanNear(enemy, works.At, EngagementRange, strict: false)))
        {
            return $"A {name} cannot be used while an enemy model is within 1\" of it.";
        }
        return weapon == ModelProfile.BatteryWeapon && (state.Actions & (ActionsTaken.Move | ActionsTaken.Dash | ActionsTaken.Charge | ActionsTaken.Retreat)) != 0
            ? "A Gun Battery cannot be used by a model that has moved this activation." : null;
    }

    public static bool TracksCharges(MatchSetup setup) => setup.Models.Any(m => m.Profile?.HasBlock == true);

    public sealed record MeleeAssessment(Rejection? Refusal, bool InCover = false, string? CoverTerrainId = null);

    public static MeleeAssessment AssessMelee(MatchState state, ModelState attacker, ModelState target, int weapon = 0)
    {
        MeleeAssessment Refuse(ReasonCode code, string text) => new(new Rejection(code, text, RefMelee));
        var from = BodyOf(state, attacker);
        if (from is null || attacker.Status == ModelStatus.OutOfAction)
        {
            return Refuse(ReasonCode.ModelNotOnTable, "The attacking model is not on the battlefield.");
        }
        if (attacker.Status != ModelStatus.Standing)
        {
            return Refuse(ReasonCode.ModelNotStanding, "A Down model cannot fight.");
        }
        if (Spurns(state, attacker.Id, target.Id))
        {
            return Refuse(ReasonCode.TargetSpurned, "Call of the Flesh: this model cannot target that caster with an attack this Turn.");
        }
        var grind = weapon == ModelProfile.GrindWeapon;
        // Roster stage R6d (U120): a Trample ACTION is the same kind of ACTION attack, at any Down enemy.
        var trample = weapon == ModelProfile.TrampleWeapon;
        if (grind && !state.Setup!.ProfileOf(attacker.Id)!.GrindsToDust)
        {
            return new MeleeAssessment(new Rejection(ReasonCode.NoSuchAction, "Only a model with Piston Legs can take a Grind to Dust ACTION.", RefGrind));
        }
        if (trample && !state.Setup!.ProfileOf(attacker.Id)!.Tramples)
        {
            return new MeleeAssessment(new Rejection(ReasonCode.NoSuchAction, "Only a model whose unit has it can take a Trample ACTION.", RefTrample));
        }
        if (!grind && !trample && !state.Setup!.ProfileOf(attacker.Id)!.CanMakeMeleeAttack)
        {
            return Refuse(ReasonCode.NoMeleeWeapon, "That model has no Melee Weapon.");
        }
        if (!grind && !trample && weapon != 0 && (weapon < 0 || state.Setup!.ProfileOf(attacker.Id)!.Weapons(AttackKind.Melee) <= weapon))
        {
            return Refuse(ReasonCode.NoMeleeWeapon, "That model has no second Melee Weapon.");
        }
        // Rules 1.1 (U233): a Whip of God may be turned on a friend.
        if (target.Seat == attacker.Seat && (grind || trample || target.Id == attacker.Id || !GearRules.Has(state, attacker.Id, Gear.Whip) || PerkRules.Shunned(state, target)))
        {
            return Refuse(ReasonCode.TargetNotEnemy, "The target must be an enemy model.");
        }
        if (state.AttacksLeft is { Free: false } swing && swing.Attacker == attacker.Id && !grind && !trample && swing.Swung.Contains(target.Id) && PerkRules.Sweeps(state, attacker.Id, weapon))
        {
            return Refuse(ReasonCode.NotACandidate, "Swinging Blow: one attack at each enemy.");
        }
        var to = BodyOf(state, target);
        if (to is null || target.Status == ModelStatus.OutOfAction)
        {
            return Refuse(ReasonCode.TargetNotOnTable, "The target is not on the battlefield.");
        }
        if (!Measure.IsWithin(from, to, EngagementRange))
        {
            return Refuse(ReasonCode.TargetNotInMelee, "The target of a Melee Attack must be within 1\".");
        }
        // Roster stage R5i (U114): Grind to Dust targets a Down enemy on a base of 32 mm or smaller (Warbands p. 66).
        if (grind && target.Status != ModelStatus.Down)
        {
            return new MeleeAssessment(new Rejection(ReasonCode.TargetNotDown, "A Grind to Dust ACTION must target a Down enemy model.", RefGrind));
        }
        if (trample && target.Status != ModelStatus.Down)
        {
            return new MeleeAssessment(new Rejection(ReasonCode.TargetNotDown, "A Trample ACTION must target a Down enemy model.", RefTrample));
        }
        if (grind && state.Setup!.ProfileOf(target.Id)!.BaseRadius > GrindBaseRadius)
        {
            return new MeleeAssessment(new Rejection(ReasonCode.TargetTooLarge, "A Grind to Dust ACTION must target a model on a base of 32 mm or smaller.", RefGrind));
        }
        var cover = Cover.Of(ScenarioOf(state)!.Battlefield, from, to);
        if (cover.Sight.Visibility == Visibility.None)
        {
            return Refuse(ReasonCode.NoLineOfSight, "The target must be in the attacker's Line of Sight.");
        }
        // Roster stage R5f (U110): a target with the COVER keyword has the Defended Obstacle modifier (p. 54).
        return cover.InCover ? new MeleeAssessment(null, true, cover.TerrainId)
            : HasCover(state, target) ? new MeleeAssessment(null, true, CoverKeyword)
            : new MeleeAssessment(null);
    }

    private static AttackAssessment Refuse(ReasonCode code, string text, string rule = RefAttack) => new(code, text, rule);

    public const string RefGrind = "Warbands 1.0.2 p. 66";

    public const string RefTrample = "Warbands 1.0.2 pp. 88, 140";

    // Roster stage R5j (U115): the models a Martyrdom Device hits (friend or foe on the battlefield within 3", Down ones
    // too, in the setup's order, the bearer last) and the other models within 1" of the bearer (Warbands p. 58).
    public static (ImmutableArray<ModelId> Hit, ImmutableArray<ModelId> Close) MartyrdomHits(MatchState state, ModelState bearer)
    {
        if (BodyOf(state, bearer) is not { } from)
        {
            return (ImmutableArray<ModelId>.Empty, ImmutableArray<ModelId>.Empty);
        }
        var near = state.Models
            .Where(m => m.Id != bearer.Id && m.Status != ModelStatus.OutOfAction && BodyOf(state, m) is { } to && Measure.IsWithin(from, to, MartyrdomReach))
            // Rules 1.1 (U211): a Sarcophagus Mine hits only what it can see.
            .Where(m => !GearRules.Has(state, bearer.Id, Gear.Sarcophagus) || Cover.Of(ScenarioOf(state)!.Battlefield, from, BodyOf(state, m)!).Sight.Visibility != Visibility.None)
            .ToList();
        // Rules 1.1 (U156): a Bursting Gut gives no +1 INJURY DICE within 1".
        var close = state.Setup!.ProfileOf(bearer.Id)!.BurstingGut ? ImmutableArray<ModelId>.Empty
            : near.Where(m => Measure.IsWithin(from, BodyOf(state, m)!, EngagementRange)).Select(m => m.Id).ToImmutableArray();
        return (near.Select(m => m.Id).Append(bearer.Id).ToImmutableArray(), close);
    }

    private static readonly Length MartyrdomReach = Length.FromInches(3);
    public const string RefMartyrdom = "Warbands 1.0.2 p. 58";

    // A 32 mm base's radius, as content reads one (half the diameter in thousandths of an inch, rounded down).
    private static readonly Length GrindBaseRadius = Length.FromThousandths(Length.FromMillimetres(32).Thousandths / 2);

    // ---- Objectives (Scenario I, p. 152) ----

    // Trench Warfare (p. 163): each scoring trench section, with the defending and attacking models in it (U81: more
    // than half the base in the trench network, in the section the trench test names; Down models count, as they do
    // for Objectives) and the points each side scores for it.
    public static IReadOnlyList<Events.TrenchResult> TrenchResults(MatchState state)
    {
        var field = ScenarioOf(state)!.Battlefield;
        var attacker = state.Attacker!.Value;
        var defenders = new Dictionary<string, int>(StringComparer.Ordinal);
        var attackers = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var model in OnTable(state))
        {
            if (Trenches.SectionOf(field, BodyOf(state, model)!) is { } trench)
            {
                var counts = model.Seat == attacker ? attackers : defenders;
                counts[trench.Id] = counts.GetValueOrDefault(trench.Id) + 1;
            }
        }
        return [.. Scenarios.TrenchWarfare.ScoringSections(field).Select(t =>
        {
            var d = defenders.GetValueOrDefault(t.Id);
            var a = attackers.GetValueOrDefault(t.Id);
            var (dp, ap) = Scenarios.TrenchWarfare.Points(d, a);
            return new Events.TrenchResult(t.Id, d, a, dp, ap);
        })];
    }

    // The seat that controls the Objective piece, if any: more of its models on or in the piece than enemy models
    // (rules 1.1, U134: being within 1" no longer counts). "On" is read as more than half the base on the piece (U36);
    // Down models count, Out of Action ones are off the table. Equal numbers, none included, control nothing.
    // U174: the Objectives a model set up by its own rule outside its zone must keep 3" from (The High Ground only).
    // U178: Hunt for Heroes keeps them 8" from its Objectives.
    public static IReadOnlyCollection<string>? DeployClearOf(MatchState state, Seat seat) => Scenarios.ScenarioDeployment.ClearOf(state, seat);

    public static Length? DeployClearGap(MatchState state) => Scenarios.ScenarioDeployment.Gap(state);

    public static Seat? Controller(MatchState state, string objectiveId)
    {
        if (Scenarios.HighGround.Is(state.Setup))
        {
            return Scenarios.HighGround.Controller(state, objectiveId);
        }
        if (Scenarios.HuntForHeroes.Is(state.Setup))
        {
            return Scenarios.HuntForHeroes.Controller(state, objectiveId);
        }
        var piece = ScenarioOf(state)!.Battlefield.Terrain.First(t => t.Id == objectiveId);
        var on = new int[2];
        foreach (var model in OnTable(state))
        {
            var body = BodyOf(state, model)!;
            // A model on a tower is 2" above the ground piece, never on it (U74).
            if (body.Elevation != Length.Zero)
            {
                continue;
            }
            if (piece.Footprint.MoreThanHalfInside(body) == AreaDecision.MoreThanHalf)
            {
                on[(int)model.Seat]++;
            }
        }
        return on[0] == on[1] ? null : on[0] > on[1] ? Seat.One : Seat.Two;
    }
}
