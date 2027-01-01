using Rules.Core.State;

namespace Rules.Core.Geometry;

public enum PlacementRefusal
{
    OffBattlefield,
    InBlockingTerrain,
    OverlapsBase,
    UnknownZone,
    OutsideZone,
    NearEnemy,
}

public sealed record PlacementResult(bool IsLegal, PlacementRefusal? Reason, string Text, string RuleRef, string? SubjectId)
{
    internal static PlacementResult Legal { get; } = new(true, null, "The base can be set up there.", "1.0.2 p. 31", null);

    internal static PlacementResult Refuse(PlacementRefusal reason, string text, string rule, string? subject = null) =>
        new(false, reason, text, rule, subject);
}

// Setting a model up (Model Placement p. 31, Deployment Zones p. 146): the base may not overlap Impassable terrain
// or another base, more than half of it must be on the battlefield, and for deployment it must lie wholly within the
// zone. Pure: the same inputs always give the same answer, whatever order the other bodies are listed in.
public static class Placement
{
    public static PlacementResult Check(Battlefield battlefield, ModelBody body, IEnumerable<ModelBody> others, string? deploymentZoneId = null)
    {
        ArgumentNullException.ThrowIfNull(battlefield);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(others);

        var half = battlefield.Area.MoreThanHalfInside(body);
        if (half != AreaDecision.MoreThanHalf)
        {
            return PlacementResult.Refuse(PlacementRefusal.OffBattlefield,
                half == AreaDecision.TooCloseToCall
                    ? "Too close to call whether more than half the base is on the battlefield; treated as not."
                    : "More than half of the base must be on the battlefield.",
                "1.0.2 p. 31");
        }

        var blocker = battlefield.Terrain.FirstOrDefault(t => !t.IsWalkable && t.Footprint.Overlaps(body));
        if (blocker is not null)
        {
            return PlacementResult.Refuse(PlacementRefusal.InBlockingTerrain, "The base overlaps terrain that cannot be stood on.", "1.0.2 pp. 31, 38, 39", blocker.Id);
        }

        // Towers (stage T2): models are placed on the ground, and a tower is reached by a move (U68).
        var tower = battlefield.Terrain.FirstOrDefault(t => t.IsTower && t.Footprint.Overlaps(body));
        if (tower is not null)
        {
            return PlacementResult.Refuse(PlacementRefusal.InBlockingTerrain, "Models are placed on the ground: a tower is reached by moving up a ladder or a side.", "1.0.2 pp. 39-40", tower.Id);
        }

        if (battlefield.Mounts.FirstOrDefault(m => m.Overlaps(body)) is { } mount)
        {
            return PlacementResult.Refuse(PlacementRefusal.InBlockingTerrain, "Models are placed on the ground, clear of the Dragon.", "1.0.2 p. 31", mount.Id);
        }

        // Models are placed on raised ground, a bridge's deck included, not under it (U197).
        body = body with { Rise = RaisedGrounds.HeightAt(battlefield, body.Centre) };
        var clash = others.Where(o => o.Id != body.Id && Measure.Overlap(body, o)).OrderBy(o => o.Id, StringComparer.Ordinal).FirstOrDefault();
        if (clash is not null)
        {
            return PlacementResult.Refuse(PlacementRefusal.OverlapsBase, "The base overlaps another model's base.", "1.0.2 p. 31", clash.Id);
        }

        if (deploymentZoneId is not null)
        {
            var zone = battlefield.Zone(deploymentZoneId);
            if (zone is null)
            {
                return PlacementResult.Refuse(PlacementRefusal.UnknownZone, "That is not a deployment zone on this battlefield.", "1.0.2 p. 146", deploymentZoneId);
            }
            if (!zone.Area.Inside(body))
            {
                return PlacementResult.Refuse(PlacementRefusal.OutsideZone, "A deployed model must be wholly within its deployment zone.", "1.0.2 p. 146", deploymentZoneId);
            }
        }
        return PlacementResult.Legal;
    }

    // Deployment: Check, then (rules 1.1, U137) an INFILTRATOR or a model with Forward Positions that only the zone refused
    // is checked against CheckForward. The server and the client's preview both use this.
    // KeepClearOf (The High Ground, U174; Hunt for Heroes, U178): terrain a model set up outside its zone by its own rule
    // must be more than clearGap (3" unless given) from.
    // enemies: the enemy models on the battlefield, which a Hallucinogen Disguise keeps 8" from (U244).
    public static PlacementResult CheckDeployment(Battlefield battlefield, ModelBody body, IEnumerable<ModelBody> others, string? deploymentZoneId, ModelProfile profile,
        IReadOnlyCollection<string>? keepClearOf = null, bool forwardAllowed = true, Length? clearGap = null, bool bunkers = false, IEnumerable<ModelBody>? enemies = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (Disguised(profile))
        {
            var set = Check(battlefield, body, others);
            return set.IsLegal && (enemies ?? []).Any(e => Measure.PlanNear(e, body, DisguiseGap, strict: true))
                ? PlacementResult.Refuse(PlacementRefusal.NearEnemy, DisguiseText, "1.1") : set;
        }
        var result = Check(battlefield, body, others, deploymentZoneId);
        var infiltrator = profile.Traits.HasFlag(ModelTraits.Infiltrator);
        // Relic Hunt (U177): infiltrators deploy normally (forwardAllowed false).
        if (!forwardAllowed || result.Reason != PlacementRefusal.OutsideZone || deploymentZoneId is null || !(infiltrator || profile.ForwardPositions))
        {
            return result;
        }
        var forward = CheckForward(battlefield, body, deploymentZoneId, needsCover: !infiltrator);
        var gap = clearGap ?? ObjectiveGap;
        if (forward.Reason is null && keepClearOf is { Count: > 0 }
            && battlefield.Terrain.Any(t => keepClearOf.Contains(t.Id) && t.Footprint.Within(body, gap)))
        {
            if (bunkers)
            {
                return PlacementResult.Refuse(PlacementRefusal.OutsideZone, BunkerGapText, "1.0.2 p. 188", deploymentZoneId);
            }
            return gap == ObjectiveGap
                ? PlacementResult.Refuse(PlacementRefusal.OutsideZone, ObjectiveGapText, "1.0.2 p. 193", deploymentZoneId)
                : PlacementResult.Refuse(PlacementRefusal.OutsideZone, HuntGapText, "1.0.2 p. 155", deploymentZoneId);
        }
        return forward;
    }

    // Hallucinogen Disguise (U244): an INFILTRATOR held to this one restriction and none of the others.
    internal static bool Disguised(ModelProfile profile) => profile.Gear.HasFlag(Gear.Disguised) && profile.Traits.HasFlag(ModelTraits.Infiltrator);

    private static readonly Length DisguiseGap = Length.FromInches(8);
    public const string DisguiseText = "With a Hallucinogen Disguise this model must be set up at least 8\" from every enemy model.";

    public static readonly Length ObjectiveGap = Length.FromInches(3);
    public const string ObjectiveGapText = "In The High Ground, a model set up outside its deployment zone by its own rule cannot be within 3\" of an Objective.";
    public const string BunkerGapText = "In Don't Breathe, an attacking model set up outside its deployment zone by its own rule cannot be within 8\" of a Bunker.";
    public const string HuntGapText = "In Hunt for Heroes, a model set up outside its deployment zone by its own rule cannot be within 8\" of an Objective.";

    public static readonly Length ForwardReach = Length.FromInches(6);

    // Rules 1.1 (U137): an INFILTRATOR (and a model with Forward Positions) may set up outside its deployment zone, with
    // its whole base within 6" of the zone; Forward Positions also needs the base touching a terrain piece at least 1/2"
    // high. Called once the other checks of Check have passed and only the zone refused it.
    public static PlacementResult CheckForward(Battlefield battlefield, ModelBody body, string deploymentZoneId, bool needsCover)
    {
        ArgumentNullException.ThrowIfNull(battlefield);
        ArgumentNullException.ThrowIfNull(body);
        var zone = battlefield.Zone(deploymentZoneId);
        if (zone is null)
        {
            return PlacementResult.Refuse(PlacementRefusal.UnknownZone, "That is not a deployment zone on this battlefield.", "1.0.2 p. 146", deploymentZoneId);
        }
        if (body.Cap > ForwardReach
            || !zone.Area.CircleWithin(body.Front, Length.Zero, ForwardReach - body.Cap) || !zone.Area.CircleWithin(body.Back, Length.Zero, ForwardReach - body.Cap))
        {
            return PlacementResult.Refuse(PlacementRefusal.OutsideZone, ForwardText, "1.1", deploymentZoneId);
        }
        if (needsCover && !battlefield.Terrain.Any(t => !t.IsTrench && SightHeights.TopOf(t) >= Cover.MinimumHeight && t.Footprint.Touches(body))
            && !battlefield.Raised.Any(r => r.Height >= Cover.MinimumHeight && r.Footprint.Touches(body)))
        {
            return PlacementResult.Refuse(PlacementRefusal.OutsideZone, ForwardCoverText, "1.1", deploymentZoneId);
        }
        return PlacementResult.Legal;
    }

    public const string ForwardText = "Outside its deployment zone, this model must be set up with its whole base within 6\" of the zone.";
    public const string ForwardCoverText = "Outside its deployment zone, a model with Forward Positions must touch a terrain piece at least 1/2\" high.";
}
