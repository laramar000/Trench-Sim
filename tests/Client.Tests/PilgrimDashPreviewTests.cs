using Client.Core;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Rules 1.1 PILGRIM (U138): in bot-played matches where every model is a PILGRIM without ELITE, the Dash preview agrees
// with the server: every Dash the server took is legal in the preview, and a Dash straight back the way it came is
// refused by both with the same words when an enemy is in sight.
public class PilgrimDashPreviewTests
{
    [Fact]
    public void ThePreviewAgreesWithTheServer()
    {
        var (taken, refused) = (0, 0);
        foreach (var (path, seed) in new[] { Content.DefaultPath(), Content.MeleePath() }.SelectMany(p => Enumerable.Range(1, 6).Select(s => (p, s))))
        {
            var warbands = Content.Load(path).Select(w => w with
            {
                Models = w.Models.Select(m => m with { Profile = m.Profile with { Traits = m.Profile.Traits | ModelTraits.Pilgrim } }).ToList(),
            }).ToList();
            var state = MatchState.None;
            foreach (var e in Runner.Run(seed, warbands).Log)
            {
                if (e is DashDeclared d && state.FindModel(d.Model) is { Position: { } from } model)
                {
                    Assert.True(Previews.Path(state, model.Seat, PreviewKind.Dash, d.Model, d.Path).Refusal is null);
                    taken++;
                    var last = d.Path[^1];
                    var back = new Point2(Length.FromThousandths(from.X.Thousandths - (last.X.Thousandths - from.X.Thousandths) / 4),
                        Length.FromThousandths(from.Y.Thousandths - (last.Y.Thousandths - from.Y.Thousandths) / 4));
                    var server = TurnSequence.Check(state, new DashModel(model.Seat, d.Model, [back]));
                    var preview = Previews.Path(state, model.Seat, PreviewKind.Dash, d.Model, [back]).Refusal;
                    Assert.Equal(server?.Text, preview?.Text);
                    refused += server?.Text == TurnSequence.PilgrimDashText ? 1 : 0;
                }
                state = Reducer.Apply(state, e);
            }
        }
        Assert.True(taken > 5 && refused > 0, $"{taken} dashes, {refused} refused going back");
    }
}
