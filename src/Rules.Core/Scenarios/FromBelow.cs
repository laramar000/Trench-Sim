using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario VIII, "From Below" (U192), as rules 1.1 reworked it: the artillery shells, ticks and Beast are gone.
//
// Built: three Ichor Pits (difficult terrain "pit-N" up to 5" across) holding 6 Sample Markers each. Standard deployment;
// an INFILTRATOR setting up by its own rule keeps 6" from every pit. Five Turns, Morale as usual. Volatile Reaction (a
// pit that still holds samples): a model in contact that takes an ACTION takes 1 BLOOD MARKER once it has resolved; a
// model that ends its activation in contact, or is forced into it, makes an Injury Roll. ACTIONS without a roll: Take
// (1 from a pit, else every loose marker touched), Give or Collect (to or from a friend in contact), Steal (from a Down
// enemy in contact), Secure (in contact with a table edge that lies in a Deployment Zone: 1 VP per sample). A carrier
// taken Out of Action drops its samples where it was.
// Our readings (U192): "in contact" is the base touching or overlapping; the pits stand on the centre line (the book's
// map is not in our sources); Give and Collect are the two halves of Trade Samples.
public static class FromBelow
{
    public const string ScenarioId = CampaignTables.FromBelow;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const int TurnLimit = 5;
    public const int SamplesPerPit = 6;
    public const int ForScienceAt = 3;
    public const string PitPrefix = "pit-";
    public const string Ref = "1.1 From Below";
    public static readonly Length InfiltratorGap = Length.FromInches(6);
    private static readonly Length Contact = Length.FromThousandths(5);

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 0, Archetype.NoMansLand));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    public static IEnumerable<TerrainBlock> Pits(MatchState state) =>
        !Is(state.Setup) || state.Setup!.Scenario is not { } scenario ? []
        : scenario.Battlefield.Terrain.Where(t => t.Id.StartsWith(PitPrefix, StringComparison.Ordinal));

    public static int SamplesIn(MatchState state, string pit) => SamplesPerPit - (state.Below?.Taken.Count(t => t == pit) ?? 0);

    // The first pit the body touches or overlaps, holding samples or not.
    public static string? PitTouched(MatchState state, ModelBody body) =>
        Pits(state).FirstOrDefault(t => t.Footprint.CircleWithin(body.Centre, body.Radius, Contact))?.Id;

    // The model is in contact with a pit that still has its Volatile Reaction.
    public static bool InLivePit(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { } body
        && Pits(state).Any(t => SamplesIn(state, t.Id) > 0 && t.Footprint.CircleWithin(body.Centre, body.Radius, Contact));

    public static int Carried(MatchState state, ModelId model) => state.Below?.Carried.Where(c => c.Model == model).Sum(c => c.Count) ?? 0;

    public static bool Touching(MatchState state, ModelState a, ModelState b) =>
        Board.BodyOf(state, a) is { } x && Board.BodyOf(state, b) is { } y && Measure.IsWithin(x, y, Contact);

    private static bool AtEdge(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { } body && Board.ScenarioOf(state) is { } scenario
        && (body.Centre.X - body.Radius <= Contact || body.Centre.X + body.Radius >= scenario.Battlefield.Width - Contact);

    // The loose markers the body touches, as indexes into BelowState.Loose.
    public static IEnumerable<int> LooseTouched(MatchState state, ModelState model)
    {
        if (state.Below is not { } below || Board.BodyOf(state, model) is not { } body)
        {
            yield break;
        }
        for (var i = 0; i < below.Loose.Length; i++)
        {
            if (ExactMath.Near(body.Centre, below.Loose[i].At, body.Radius + Contact, strict: false))
            {
                yield return i;
            }
        }
    }

    // How many samples that ACTION would move now; 0 when it is not possible.
    public static int Available(MatchState state, ModelState model, SampleKind kind, ModelState? other) => kind switch
    {
        SampleKind.Take when PitWithSamples(state, model) is not null => 1,
        SampleKind.Take => LooseTouched(state, model).Sum(i => state.Below!.Loose[i].Count),
        SampleKind.Give when Friend(state, model, other) => Carried(state, model.Id),
        SampleKind.Collect when Friend(state, model, other) => Carried(state, other!.Id),
        SampleKind.Steal when other is { Status: ModelStatus.Down } && other.Seat != model.Seat && Touching(state, model, other) => Carried(state, other.Id),
        SampleKind.Secure when AtEdge(state, model) => Carried(state, model.Id),
        _ => 0,
    };

    private static bool Friend(MatchState state, ModelState model, ModelState? other) =>
        other is not null && other.Id != model.Id && other.Seat == model.Seat && other.Status != ModelStatus.OutOfAction && Touching(state, model, other);

    public static string? PitWithSamples(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is not { } body ? null
        : Pits(state).FirstOrDefault(t => SamplesIn(state, t.Id) > 0 && t.Footprint.CircleWithin(body.Centre, body.Radius, Contact))?.Id;

    public static bool NeedsTarget(SampleKind kind) => kind is SampleKind.Give or SampleKind.Collect or SampleKind.Steal;

    public static string? Refusal(MatchState state, ModelState model, SampleKind kind, ModelState? other, int count)
    {
        if (!Is(state.Setup))
        {
            return "Samples are only in the From Below scenario.";
        }
        if (model.Status != ModelStatus.Standing)
        {
            return "A Down model cannot handle samples.";
        }
        if (NeedsTarget(kind) != other is not null)
        {
            return "That sample ACTION needs a target only when it passes samples between models.";
        }
        var can = Available(state, model, kind, other);
        return can == 0 ? kind switch
        {
            SampleKind.Take => "There is no sample to take in contact with the model.",
            SampleKind.Give => "Giving needs samples and a friendly model in contact.",
            SampleKind.Collect => "Collecting needs a friendly model in contact that carries samples.",
            SampleKind.Steal => "Stealing needs a Down enemy in contact that carries samples.",
            _ => "Securing needs samples and contact with a table edge in a Deployment Zone.",
        } : count < 1 || count > can ? "That is not a number of samples that can be moved."
        : kind is not (SampleKind.Give or SampleKind.Collect) && count != can ? "Only a trade may move some of the samples."
        : null;
    }
}
