using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Reinforcements, as Supply Raid (pp. 179-180, U176) and Relic Hunt (pp. 158-159, U177) give them: during Deployment
// each player sets up at most a cap of models (Relic Hunt counts a model on a base of 40 mm or larger as 2); the rest
// are reinforcements. At the start of every Turn the roll-off winner rolls a D3: each player may bring that many,
// alternately, the winner first, touching the table edge, wholly within their zone and more than 8" from every enemy
// model; a player who has run out lets the other go on to the limit; placing is not optional while a legal place exists.
public static class Reinforcements
{
    public static readonly Length EnemyGap = Length.FromInches(8);

    public static bool Uses(MatchSetup? setup) => SupplyRaid.Is(setup) || RelicHunt.Is(setup) || DontBreathe.Is(setup);

    // How many models the seat may set up during Deployment; null when there is no cap (yet).
    public static int? DeployCap(MatchState state, Seat seat) =>
        SupplyRaid.Is(state.Setup) ? SupplyRaid.DeployCap(state, seat)
        : RelicHunt.Is(state.Setup) ? RelicHunt.DeployCap
        : DontBreathe.Is(state.Setup) ? DontBreathe.DeployCap(state, seat)
        : null;

    // How much of the cap the model takes up: 2 for a base of 40 mm or larger in Relic Hunt, else 1.
    public static int Weight(MatchState state, ModelId model) =>
        RelicHunt.Is(state.Setup) && Reducer.LargeBase(state, model) ? 2 : 1;

    // The cap the seat has used so far.
    public static int Used(MatchState state, Seat seat) =>
        TurnRules.ModelsOf(state, seat).Where(m => m.Deployed).Sum(m => Weight(state, m.Id));

    // The model may still be set up during Deployment (within its seat's cap).
    public static bool MayDeploy(MatchState state, ModelState model) =>
        !GearRules.Waiting(state, model) && (DeployCap(state, model.Seat) is not { } cap || Used(state, model.Seat) + Weight(state, model.Id) <= cap);

    public static IEnumerable<ModelState> Reserves(MatchState state, Seat seat) =>
        state.Models.Where(m => m.Seat == seat && !m.Deployed && m.Status != ModelStatus.OutOfAction && !GearRules.Waiting(state, m));

    // Why a reinforcement may not be set up at that point; null when it may.
    public static string? Refusal(MatchState state, Seat seat, ModelState model, Point2 at)
    {
        if (Board.ScenarioOf(state) is not { } scenario || state.SeatFor(seat).ZoneId is not { } zoneId || scenario.Battlefield.Zone(zoneId) is not { } zone)
        {
            return "There is no deployment zone to bring reinforcements into.";
        }
        if (GearRules.Waiting(state, model))
        {
            return "That model comes by its Secret Paths.";
        }
        var profile = state.Setup!.ProfileOf(model.Id)!;
        var radius = profile.BaseRadius;
        var field = scenario.Battlefield;
        var body = Board.BodyFor(state, model, at);
        if (body.IsOval ? !AtEdge(field, body) : at.X != radius && at.Y != radius && at.X != field.Width - radius && at.Y != field.Height - radius)
        {
            return "A reinforcement must be set up touching the edge of the battlefield.";
        }
        var placed = Placement.Check(field, body, Board.AllBodies(state, model.Id), zoneId);
        if (!placed.IsLegal)
        {
            return placed.Text;
        }
        if (!zone.Area.Inside(body))
        {
            return "A reinforcement must be set up wholly within its deployment zone.";
        }
        return Board.OnTable(state).Any(o => o.Seat != seat && Measure.IsWithin(body, Board.BodyOf(state, o)!, EnemyGap))
            ? "A reinforcement must be set up more than 8\" from every enemy model."
            : null;
    }

    internal static bool AtEdge(Battlefield field, ModelBody body) =>
        body.Box is var box && (box.MinX == Length.Zero || box.MinY == Length.Zero || box.MaxX == field.Width || box.MaxY == field.Height);

    // Oval bases (U235): the way a base that comes in touching the table's edge there points: straight in from it with its
    // back end on the edge, or along it with its side on it. Null where neither touches (and for a round base).
    internal static Point2? InwardFrom(Battlefield field, ModelBody body)
    {
        if (!body.IsOval)
        {
            return null;
        }
        var (at, zero, half) = (body.Centre, Length.Zero, body.HalfSpine);
        foreach (var (reach, end) in new[] { (body.Longest, true), (body.Cap, false) })
        {
            if (at.X == reach || at.X == field.Width - reach)
            {
                return !end ? new Point2(zero, half) : new Point2(at.X == reach ? half : zero - half, zero);
            }
            if (at.Y == reach || at.Y == field.Height - reach)
            {
                return !end ? new Point2(half, zero) : new Point2(zero, at.Y == reach ? half : zero - half);
            }
        }
        return null;
    }

    // Legal reinforcement points for the model along the table edge in its zone, every 1/4".
    public static IEnumerable<Point2> Points(MatchState state, Seat seat, ModelState model)
    {
        if (Board.ScenarioOf(state) is not { } scenario || state.SeatFor(seat).ZoneId is not { } zoneId || scenario.Battlefield.Zone(zoneId) is not { } zone)
        {
            yield break;
        }
        var radius = state.Setup!.ProfileOf(model.Id)!.FarRadius;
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
            if (Refusal(state, seat, model, at) is null)
            {
                yield return at;
            }
        }
    }

    public static bool CanReinforce(MatchState state, Seat seat) =>
        Reserves(state, seat).GroupBy(m => state.Setup!.ProfileOf(m.Id)! is var p ? (p.BaseRadius, p.FarRadius) : default).Any(g => Points(state, seat, g.First()).Any());

    // Who sets up the next reinforcement of this Turn's wave; null when the wave is over.
    public static Seat? NextReinforcer(MatchState state)
    {
        if (state.Reinforcing.Wave is not { } wave)
        {
            return null;
        }
        bool May(Seat s) => wave.Placed(s) < wave.Limit && CanReinforce(state, s);
        var turn = wave.Last is { } last ? last.Opponent() : wave.First;
        return May(turn) ? turn : May(turn.Opponent()) ? turn.Opponent() : null;
    }

    // This Turn's reinforcements are still to come (before Initiative).
    public static bool Owed(MatchState state) =>
        Uses(state.Setup) && state.InitiativeHolder is null && state.Reinforcing.ReinforcedTurn < state.Turn;
}
