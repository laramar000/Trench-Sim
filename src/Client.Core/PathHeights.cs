using Rules.Core.Geometry;
using Rules.Core.State;

namespace Client.Core;

// Animation suite, phase 2: how high a model stands at each point of a path it has travelled (a tower's top, a trench's floor,
// a bank, the ground), as BoardScene stands it, so the battlefield can show it stepping down, climbing or jumping there rather
// than already at the end's height. Along: inches from the start. Display only.
public readonly record struct PathHeight(double Along, double Height);

public static class PathHeights
{
    public const double Step = 0.1;

    // Only the points where the ground starts or stops rising or falling; empty when it is level all the way (or not known).
    public static IReadOnlyList<PathHeight> Of(MatchState state, ModelId model, TablePoint from, IReadOnlyList<TablePoint> path)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(path);
        if (state.Setup?.Scenario is null || state.FindModel(model) is not { } found || state.Setup.ProfileOf(model) is not { } profile)
        {
            return [];
        }
        var field = Rules.Core.TurnSequence.FieldLeft(state)!;
        var now = Rules.Core.TurnSequence.TableNow(state)!;
        double At(double x, double y)
        {
            var at = Previews.PointAt(x, y);
            return BoardScene.StandingAt(field, now, ModelBody.Standing(null, model.Value, profile, at, found.Under, found.Facing), at, found.Under);
        }
        var all = new List<PathHeight> { new(0, At(from.X, from.Y)) };
        var gone = 0.0;
        var last = from;
        foreach (var p in path)
        {
            var length = Math.Sqrt((p.X - last.X) * (p.X - last.X) + (p.Y - last.Y) * (p.Y - last.Y));
            var steps = (int)Math.Ceiling(length / Step);
            for (var i = 1; i <= steps; i++)
            {
                var share = (double)i / steps;
                all.Add(new(gone + length * share, At(last.X + (p.X - last.X) * share, last.Y + (p.Y - last.Y) * share)));
            }
            gone += length;
            last = p;
        }
        if (all.All(h => Math.Abs(h.Height - all[0].Height) < 0.01))
        {
            return [];
        }
        static double Slope(PathHeight a, PathHeight b) => (b.Height - a.Height) / Math.Max(b.Along - a.Along, 1e-6);
        return [.. all.Where((h, i) => i == 0 || i == all.Count - 1 || Math.Abs(Slope(all[i - 1], h) - Slope(h, all[i + 1])) > 0.02)];
    }
}
