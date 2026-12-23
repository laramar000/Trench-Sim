using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Client.Core;

// The players place the terrain (U199): which piece this player holds, how it is turned and where the pointer is. On
// this screen only: a click sends PlaceTerrain, and the server decides.
public sealed class TerrainPlacing
{
    private MatchState _state;

    public TerrainPlacing(MatchState state, Seat seat)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        Seat = seat;
        Held = Kinds[0].Id;
    }

    public Seat Seat { get; }
    public string Held { get; private set; }
    public bool Turned { get; private set; }
    public string Note { get; private set; } = "";

    // The piece under the pointer, and why it cannot go there (the quick checks; whether it shuts a way in is asked on the click).
    public (TableRect Area, string? Refusal)? Ghost { get; private set; }

    // The pieces left, alike ones together.
    public IReadOnlyList<(string Id, string Name, int Count)> Kinds =>
        [.. _state.Setup!.Scenario!.Kit.GroupBy(Name).Select(g => (g.First().Id, g.Key, g.Count()))];

    public void Update(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (ReferenceEquals(state.Setup, _state.Setup))
        {
            return;
        }
        var name = NameOf(Held);
        _state = state;
        Held = Kinds.FirstOrDefault(k => k.Name == name).Id ?? Kinds[0].Id;
        (Note, Ghost) = ("", null);
    }

    public void Hold(string id)
    {
        if (_state.Setup!.Scenario!.Kit.Any(t => t.Id == id))
        {
            (Held, Note, Ghost) = (id, "", null);
        }
    }

    public void Turn() => (Turned, Note, Ghost) = (!Turned, "", null);

    public void Hover(double x, double y)
    {
        var at = Corner(x, y);
        var set = PlayerTerrain.Set(Piece, at, Turned).Footprint.Bounds;
        Ghost = (TableRect.Of(set), PlayerTerrain.Refusal(_state.Setup!, Held, at, Turned, reach: false));
    }

    public PlaceTerrain? Click(double x, double y)
    {
        Hover(x, y);
        var command = new PlaceTerrain(Seat, Held, Corner(x, y), Turned);
        Note = TurnSequence.Check(_state, command)?.Text ?? "";
        return Note.Length == 0 ? command : null;
    }

    private TerrainBlock Piece => _state.Setup!.Scenario!.Kit.First(t => t.Id == Held);

    private string NameOf(string id) => Name(_state.Setup!.Scenario!.Kit.First(t => t.Id == id));

    // Its middle at the pointer, to the half inch, and kept on the table.
    private Point2 Corner(double x, double y)
    {
        var field = _state.Setup!.Scenario!.Battlefield;
        var size = Piece.Footprint.Bounds;
        var (w, h) = ((size.Max.X - size.Min.X).Thousandths, (size.Max.Y - size.Min.Y).Thousandths);
        if (Turned)
        {
            (w, h) = (h, w);
        }
        static Length Snap(double centre, long side, Length table) =>
            Length.FromThousandths(Math.Clamp((long)Math.Round(centre * 2 - side / 1000.0) * 500, 0, Math.Max(0, table.Thousandths - side)));
        return new(Snap(x, w, field.Width), Snap(y, h, field.Height));
    }

    private static string Name(TerrainBlock t)
    {
        var size = t.Footprint.Bounds;
        var kind = t.IsTower ? t.Climb!.Ladders.IsEmpty ? "Sheer hill" : "Tower" : t.Smoke ? "Smoke" : t.Profile switch
        {
            TerrainProfile.Wall => t.IsWalkable ? "Platform" : "Wall",
            TerrainProfile.Cover => "Sandbags",
            _ => t.IsDifficult ? "Rough ground" : (t.Kind & TerrainKind.Dangerous) != 0 ? "Dangerous ground" : "Open ground",
        };
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{kind} {TableRect.Inches(size.Max.X - size.Min.X):0.##} × {TableRect.Inches(size.Max.Y - size.Min.Y):0.##}");
    }
}
