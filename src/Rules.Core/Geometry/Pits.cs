namespace Rules.Core.Geometry;

// Hunt for Heroes Deep Craters (U191): a pit with sheer sides, the open ground within 2" of its marker, Depth below the
// table. A model is in the pit when its base centre is (with a hundredth of an inch to spare, so a move halted just
// short of the rim, as Mine Marker halts are, lands in it). Moving in is a Jump Down (a Fall, as every pit is 4" or
// deeper); moving out is a Climb (Movement.CheckPath).
public sealed record Pit(string Id, Point2 Centre, Length Depth)
{
    public static readonly Length Radius = Length.FromInches(2);

    internal static readonly Length Spare = Length.FromThousandths(10);

    public bool Holds(Point2 point) => ExactMath.Near(point, Centre, Radius + Spare, strict: false);
}

public static class Pits
{
    public static Pit? At(Battlefield battlefield, Point2 point) => battlefield.Pits.FirstOrDefault(p => p.Holds(point));
}
