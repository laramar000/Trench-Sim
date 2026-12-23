using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// The players set up the terrain themselves (U199): before anything else the players roll off, and from the winner on
// they place the map's loose pieces (Scenario.Kit) one at a time, alternately, anywhere on the battlefield but on
// another piece, each perhaps turned a quarter. A player may stop; the other may then go on. The Objectives, the
// trenches, the raised ground and the zones are fixed. A piece that would shut a zone in, or an Objective off, is
// refused (p. 146, MapLayout).
public static class PlayerTerrain
{
    public const string Ref = "1.0.2 p. 146";

    // The same map with its loose pieces off the table, for the players to place.
    public static Scenario Loose(Scenario map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var kit = map.Battlefield.Terrain.Where(t => !t.IsTrench && !map.ObjectiveIds.Contains(t.Id)
            && !map.Battlefield.Raised.Any(r => r.Footprint.OverlapsInside(t.Footprint))).ToImmutableArray();
        return new Scenario(WithTerrain(map.Battlefield, map.Battlefield.Terrain.Except(kit)), map.ObjectiveIds) { Kit = kit };
    }

    private static Battlefield WithTerrain(Battlefield field, IEnumerable<TerrainBlock> terrain) =>
        new(field.Width, field.Height, terrain, field.Zones) { SlowGround = field.SlowGround, Pits = field.Pits, Mounts = field.Mounts, Raised = field.Raised };

    // The piece with the low corner of its bounding box at that point; turned, its width and its height change places.
    public static TerrainBlock Set(TerrainBlock piece, Point2 at, bool turned)
    {
        ArgumentNullException.ThrowIfNull(piece);
        var from = piece.Footprint.Bounds.Min;
        Point2 Move(Point2 p) => turned
            ? new(at.X + (p.Y - from.Y), at.Y + (p.X - from.X))
            : new(at.X + (p.X - from.X), at.Y + (p.Y - from.Y));
        var footprint = Footprint.Join(piece.Footprint.Parts.Select(r => new Rect(Move(r.Min), Move(r.Max))));
        return new TerrainBlock(piece.Id, footprint, piece.Profile, piece.Kind, piece.Surface, piece.IsWalkable)
        {
            Climb = piece.Climb is { } climb ? new Climb(climb.Height, climb.Ladders.Select(l => new Ladder(l.Id, Move(l.At)))) : null,
            Smoke = piece.Smoke,
        };
    }

    // The table with that piece on it and out of the kit.
    public static Scenario Placed(Scenario scenario, string piece, Point2 at, bool turned)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var block = scenario.Kit.First(t => t.Id == piece);
        return new Scenario(WithTerrain(scenario.Battlefield, scenario.Battlefield.Terrain.Add(Set(block, at, turned))), scenario.ObjectiveIds)
        {
            Kit = scenario.Kit.Remove(block),
        };
    }

    // Why the piece cannot go there, or null. Without reach, the ways it might shut are not looked at (they take a moment).
    public static string? Refusal(MatchSetup setup, string piece, Point2 at, bool turned, bool reach = true)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (setup.Scenario is not { } scenario || scenario.Kit.FirstOrDefault(t => t.Id == piece) is not { } block)
        {
            return "That piece is not waiting to be placed.";
        }
        var size = block.Footprint.Bounds;
        var (width, height) = (size.Max.X - size.Min.X, size.Max.Y - size.Min.Y);
        var field = scenario.Battlefield;
        if (at.X < Length.Zero || at.Y < Length.Zero || at.X + (turned ? height : width) > field.Width || at.Y + (turned ? width : height) > field.Height)
        {
            return "Off the battlefield.";
        }
        var set = Set(block, at, turned);
        if (field.Terrain.FirstOrDefault(t => t.Footprint.OverlapsInside(set.Footprint)) is { } under)
        {
            return $"On {under.Id}.";
        }
        if (field.Raised.FirstOrDefault(r => r.Footprint.OverlapsInside(set.Footprint)) is { } hill)
        {
            return $"On {hill.Id}.";
        }
        Scenario table;
        try
        {
            table = Placed(scenario, piece, at, turned);
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
        if (!reach || (set.IsWalkable && !set.IsTower))
        {
            return null;
        }
        var radius = Length.FromThousandths(Math.Max(setup.Models.Max(m => m.Profile!.BaseRadius.Thousandths), MapLayout.GridStep.Thousandths));
        var problems = MapLayout.Check(table.Battlefield, table.ObjectiveIds, radius);
        if (problems.IsEmpty)
        {
            return null;
        }
        // What was already wrong without the piece is not its fault.
        var before = MapLayout.Check(field, scenario.ObjectiveIds, radius).Select(p => p.Text).ToHashSet(StringComparer.Ordinal);
        return problems.FirstOrDefault(p => !before.Contains(p.Text))?.Text;
    }

    private static readonly ConditionalWeakTable<Scenario, object> Offered = new();

    // For each piece still to place, one legal spot: where the map has it, or else the first free one on a 2" grid.
    public static ImmutableArray<(string Piece, Point2 At)> Spots(MatchSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return setup.Scenario is { } scenario ? (ImmutableArray<(string, Point2)>)Offered.GetValue(scenario, _ => Find(setup)) : [];
    }

    private static ImmutableArray<(string Piece, Point2 At)> Find(MatchSetup setup)
    {
        var field = setup.Scenario!.Battlefield;
        var found = ImmutableArray.CreateBuilder<(string, Point2)>();
        foreach (var piece in setup.Scenario.Kit)
        {
            IEnumerable<Point2> spots = [piece.Footprint.Bounds.Min];
            var step = Length.FromInches(2).Thousandths;
            for (var x = 0L; x < field.Width.Thousandths; x += step)
            {
                for (var y = 0L; y < field.Height.Thousandths; y += step)
                {
                    spots = spots.Append(new Point2(Length.FromThousandths(x), Length.FromThousandths(y)));
                }
            }
            foreach (var at in spots)
            {
                if (Refusal(setup, piece.Id, at, false) is null)
                {
                    found.Add((piece.Id, at));
                    break;
                }
            }
        }
        return found.ToImmutable();
    }
}
