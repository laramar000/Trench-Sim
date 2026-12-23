using Rules.Core.Geometry;

namespace Sim;

// How far (inches, roughly) every spot of the table is on foot from a goal, round walls and through Difficult ground: a
// Dijkstra over 1" cells. Only a guide for the computer player's choices; the rules check every real move.
internal sealed class WalkField
{
    private readonly double[] _distance;
    private readonly int _wide;
    private readonly int _high;

    private WalkField(double[] distance, int wide, int high) => (_distance, _wide, _high) = (distance, wide, high);

    public static WalkField To(Battlefield field, Rect goal)
    {
        var wide = (int)((field.Width.Thousandths + 999) / 1000);
        var high = (int)((field.Height.Thousandths + 999) / 1000);
        var cells = new Cell[wide * high];
        for (var y = 0; y < high; y++)
        {
            for (var x = 0; x < wide; x++)
            {
                cells[y * wide + x] = CellAt(field, x * 1000 + 500, y * 1000 + 500);
            }
        }
        var distance = new double[wide * high];
        Array.Fill(distance, double.PositiveInfinity);
        var queue = new PriorityQueue<int, double>();
        for (var y = 0; y < high; y++)
        {
            for (var x = 0; x < wide; x++)
            {
                // The cells the goal touches.
                if (x * 1000 < goal.Max.X.Thousandths + 1 && (x + 1) * 1000 > goal.Min.X.Thousandths - 1
                    && y * 1000 < goal.Max.Y.Thousandths + 1 && (y + 1) * 1000 > goal.Min.Y.Thousandths - 1)
                {
                    distance[y * wide + x] = 0;
                    queue.Enqueue(y * wide + x, 0);
                }
            }
        }
        while (queue.TryDequeue(out var at, out var so))
        {
            if (so > distance[at])
            {
                continue;
            }
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var (x, y) = (at % wide + dx, at / wide + dy);
                    if ((dx == 0 && dy == 0) || x < 0 || y < 0 || x >= wide || y >= high)
                    {
                        continue;
                    }
                    var to = y * wide + x;
                    var climb = Math.Abs(cells[to].Top - cells[at].Top);
                    var step = (dx != 0 && dy != 0 ? 1.41421 : 1) * (cells[to].Cost + cells[at].Cost) / 2 + (climb > 0.01 ? climb + 1 : 0);
                    if (so + step < distance[to])
                    {
                        distance[to] = so + step;
                        queue.Enqueue(to, so + step);
                    }
                }
            }
        }
        return new WalkField(distance, wide, high);
    }

    private readonly record struct Cell(double Cost, double Top);

    private static Cell CellAt(Battlefield field, long x, long y)
    {
        var at = new Point2(Length.FromThousandths(x), Length.FromThousandths(y));
        var cost = 1.0;
        var top = 0.0;
        foreach (var piece in field.Terrain)
        {
            if (!piece.Footprint.Parts.Any(p => p.Contains(at)))
            {
                continue;
            }
            if (piece.IsTower)
            {
                top = piece.Climb!.Height.Thousandths / 1000.0;
            }
            else if (!piece.IsWalkable)
            {
                cost = 25;
            }
            else if (piece.IsDifficult)
            {
                cost = Math.Max(cost, 2);
            }
        }
        return new Cell(cost, top);
    }

    public double From(Point2 at)
    {
        var (px, py) = (at.X.Thousandths / 1000.0 - 0.5, at.Y.Thousandths / 1000.0 - 0.5);
        var (x0, y0) = ((int)Math.Floor(px), (int)Math.Floor(py));
        var best = double.PositiveInfinity;
        for (var y = y0; y <= y0 + 1; y++)
        {
            for (var x = x0; x <= x0 + 1; x++)
            {
                if (x >= 0 && y >= 0 && x < _wide && y < _high)
                {
                    best = Math.Min(best, _distance[y * _wide + x] + Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y)));
                }
            }
        }
        return best;
    }

    // The cells from here towards the goal, each a step nearer, up to `inches` of walking.
    public List<Point2> Route(Point2 from, double inches)
    {
        var route = new List<Point2>();
        var x = Math.Clamp((int)(from.X.Thousandths / 1000), 0, _wide - 1);
        var y = Math.Clamp((int)(from.Y.Thousandths / 1000), 0, _high - 1);
        for (var walked = 0.0; walked < inches && _distance[y * _wide + x] > 0;)
        {
            var (bx, by, best) = (x, y, _distance[y * _wide + x]);
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (x + dx >= 0 && y + dy >= 0 && x + dx < _wide && y + dy < _high && _distance[(y + dy) * _wide + x + dx] < best)
                    {
                        (bx, by, best) = (x + dx, y + dy, _distance[(y + dy) * _wide + x + dx]);
                    }
                }
            }
            if (bx == x && by == y)
            {
                break;
            }
            walked += bx != x && by != y ? 1.41421 : 1;
            (x, y) = (bx, by);
            route.Add(new Point2(Length.FromThousandths(x * 1000 + 500), Length.FromThousandths(y * 1000 + 500)));
        }
        return route;
    }
}
