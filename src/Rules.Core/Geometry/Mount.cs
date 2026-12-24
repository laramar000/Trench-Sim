namespace Rules.Core.Geometry;

// Dragon Hunt (U196): something as broad as its round base that models can climb onto: the Dragon, its back Height above
// the ground. As with trenches and pits, moving and measuring stay on the table; only sight, blasts and the Elevated
// position read the height. A base rests wholly on it or wholly off it; a model is on it when its base centre is.
public sealed record Mount(string Id, Point2 Centre, Length Radius, Length Height)
{
    public bool Holds(Point2 centre) => ExactMath.Near(centre, Centre, Radius, strict: true);

    public bool Overlaps(Point2 centre, Length radius) => ExactMath.Near(centre, Centre, Radius + radius, strict: true);

    public bool Overlaps(ModelBody body) => Measure.PlanNear(body, Centre, Radius, strict: true);

    public bool Carries(ModelBody body) => Carries(body.Front, body.Cap) && Carries(body.Back, body.Cap);

    // The whole base is on it.
    public bool Carries(Point2 centre, Length radius) => radius <= Radius && ExactMath.Near(centre, Centre, Radius - radius, strict: false);
}

public static class Mounts
{
    public static Mount? At(Battlefield battlefield, Point2 centre) => battlefield.Mounts.FirstOrDefault(m => m.Holds(centre));

    public static Mount? Straddled(Battlefield battlefield, ModelBody body) =>
        battlefield.Mounts.FirstOrDefault(m => m.Overlaps(body) && !m.Carries(body));

    // One the base would hang over the edge of.
    public static Mount? Straddled(Battlefield battlefield, Point2 centre, Length radius) =>
        battlefield.Mounts.FirstOrDefault(m => m.Overlaps(centre, radius) && !m.Carries(centre, radius));
}
