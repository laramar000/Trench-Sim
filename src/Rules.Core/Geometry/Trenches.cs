namespace Rules.Core.Geometry;

// Trench-maps stage S3: which trench a model is in (U81). A model is in a trench when more than half of its base is
// inside the trench network, all trench sections taken together (the "in terrain" test of p. 38, which Scenario IV
// scores, p. 163), so a base on the seam where two sections meet is in the trench. Its base then stands on the floor,
// the battlefield's trench depth below the ground. A base too close to call is on the ground, as everywhere else.
public static class Trenches
{
    // The trench piece the model is in: the lowest id whose footprint holds the base centre, else the lowest id the base
    // overlaps. Null when the model is not in a trench (or stands on a tower: towers and trenches never overlap).
    public static TerrainBlock? Of(Battlefield battlefield, ModelBody body)
    {
        ArgumentNullException.ThrowIfNull(battlefield);
        ArgumentNullException.ThrowIfNull(body);
        if (battlefield.TrenchParts.IsEmpty || body.Elevation != Length.Zero)
        {
            return null;
        }
        var parts = battlefield.TrenchParts.Select(p => p.Part).ToList();
        if (!Holds(parts, body) && (body.IsOval ? BaseArea.MoreThanHalfInside(body, parts) : BaseArea.MoreThanHalfInside(body.Centre, body.Radius, parts)) != AreaDecision.MoreThanHalf)
        {
            return null;
        }
        var trenches = battlefield.Terrain.Where(t => t.IsTrench).ToList();
        return trenches.FirstOrDefault(t => t.Footprint.Parts.Any(p => p.Contains(body.Centre)))
            ?? trenches.First(t => t.Footprint.Overlaps(body));
    }

    // The square round the base lies wholly in the trenches (whose parts never overlap): the base is in, without slicing it.
    private static bool Holds(List<Rect> parts, ModelBody body)
    {
        long x1 = Math.Min(body.Front.X.Thousandths, body.Back.X.Thousandths) - body.Cap.Thousandths, x2 = Math.Max(body.Front.X.Thousandths, body.Back.X.Thousandths) + body.Cap.Thousandths;
        long y1 = Math.Min(body.Front.Y.Thousandths, body.Back.Y.Thousandths) - body.Cap.Thousandths, y2 = Math.Max(body.Front.Y.Thousandths, body.Back.Y.Thousandths) + body.Cap.Thousandths;
        var covered = parts.Sum(p => Math.Max(0, Math.Min(x2, p.Max.X.Thousandths) - Math.Max(x1, p.Min.X.Thousandths)) * Math.Max(0, Math.Min(y2, p.Max.Y.Thousandths) - Math.Max(y1, p.Min.Y.Thousandths)));
        return covered == (x2 - x1) * (y2 - y1);
    }

    // The trench section a model holds (U238): the one it is in, or, on a fire step, the section the step opens off (the
    // lowest id joined to it). Scoring and the deeds that name a section ask this.
    public static TerrainBlock? SectionOf(Battlefield battlefield, ModelBody body)
    {
        var trench = Of(battlefield, body);
        return trench is null || !battlefield.IsFireStep(trench) ? trench
            : battlefield.Terrain.First(t => t.IsTrench && !battlefield.IsFireStep(t) && MapLayout.Joined(t.Footprint, trench.Footprint));
    }
}
