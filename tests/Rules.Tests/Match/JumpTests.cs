using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U198: jumping across a gap, and hills with sheer sides (towers without ladders).
public class JumpTests
{
    private static TerrainBlock Hill(string id, string x1, string y1, string x2, string y2, string height) => Platform(id, x1, y1, x2, y2) with { Climb = new Climb(L(height), []) };

    // Two 4" hills with a 2" gap, one 6" hill 2" beyond, on a 36" table.
    private static readonly TerrainBlock[] Hills = [Hill("hill-1", "10", "10", "16", "16", "4"), Hill("hill-2", "18", "10", "24", "16", "4"), Hill("hill-3", "10", "18", "16", "24", "5"), Hill("hill-4", "10", "4", "16", "8", "2")];

    private static BoardPlay Play(ModelProfile? profile = null) =>
        new BoardPlay(2, _ => profile ?? MeleePlay.Brawler, DragonHunt.TurnLimit, new Scenario(Field("36", Hills, new BoardPlay().Setup.Scenario!.Battlefield.Zones.ToArray()), []), GreatWar.ScenarioId)
            .ToActivation().Put(A(1), "15.5", "13").Put(A(2), "2", "30").Put(B(1), "34", "30").Put(B(2), "34", "4");

    private static MoveResult Check(string x, string y, string allowance, params (string, string)[] path) =>
        Movement.CheckPath(Field("36", Hills), Body("a", x, y), Path(path), L(allowance), [], sideClimb: true);

    [Fact]
    [Trait("Rule", "U198: a gap no wider than half the Movement; the way to it and the gap count, putting the base down does not")]
    public void TheGapAndItsCost()
    {
        var jump = Check("15.5", "13", "6", ("18.5", "13"));
        Assert.True(jump.IsLegal, jump.Text);
        Assert.Equal(L("2"), jump.Cost);
        Assert.Equal(new JumpFall("hill-1", P("16.5", "13"), L("4")), jump.Jump);
        Assert.Equal(L("5"), Check("12.5", "13", "6", ("18.5", "13")).Cost);
        Assert.Equal(Jumps.TooFarText, Check("15.5", "13", "3.9", ("18.5", "13")).Text);
        // The higher side adds its height to the gap: 2" and 1".
        var up = Check("13", "15.5", "6", ("13", "18.5"));
        Assert.Equal(L("3"), up.Cost);
        Assert.Equal("hill-3", up.Jump!.From);
        Assert.Equal(L("5"), up.Jump.Drop);
        Assert.False(Check("13", "15.5", "5", ("13", "18.5")).IsLegal);
        // Never in a move made by another rule or a charge.
        Assert.False(Movement.CheckPath(Field("36", Hills), Body("a", "15.5", "13"), Path(("18.5", "13")), L("6"), []).IsLegal);
        Assert.False(Check("15.5", "13", "20", ("18.5", "13"), ("15.5", "13")).IsLegal);
        // Something in the gap, or nowhere to fall.
        Assert.False(Movement.CheckPath(Field("36", Hills), Body("a", "15.5", "13"), Path(("18.5", "13")), L("6"), [Enemy(Body("b", "17", "13"))], sideClimb: true).IsLegal);
    }

    [Fact]
    [Trait("Rule", "U198: a Risky Success Roll; on a Success the whole move is made")]
    public void AJumpThatSucceeds()
    {
        var play = Play();
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new MoveModel(Seat.One, A(1), Path(("18.5", "13"), ("20", "13"))), 6, 6).Events;
        Assert.True(events.OfType<SideClimbDeclared>().Single().Jump);
        Assert.True(events.OfType<SideClimbRolled>().Single() is { Jump: true, Check.Risky: true });
        Assert.Equal(P("20", "13"), play.M(A(1)).Position);
        Assert.Equal(A(1), play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U207: a levitating model jumps and climbs with no roll, whatever its markers")]
    public void ALevitatingModelJumpsWithNoRoll()
    {
        var play = Play(MeleePlay.Brawler with { Perks = Perks.Levitates });
        play.Mark(A(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new MoveModel(Seat.One, A(1), Path(("18.5", "13"))));
        Assert.Equal(P("18.5", "13"), play.M(A(1)).Position);
        Assert.Equal(A(1), play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U198: on a Failure it falls beside the gap, from 3\" with an Injury Roll, and its activation ends")]
    public void AJumpThatFails()
    {
        var play = Play();
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new MoveModel(Seat.One, A(1), Path(("18.5", "13"))), 1, 1, 1, 1, 2).Events;
        Assert.Equal(new JumpMissed(A(1), "hill-1", P("16.5", "13"), L("4")), events.OfType<JumpMissed>().Single());
        Assert.Equal(1, events.OfType<ModelFell>().Single().Injury.NetDice);
        Assert.Equal(P("16.5", "13"), play.M(A(1)).Position);
        Assert.Null(play.State.ActiveModel);
        Assert.Null(play.State.JumpFall);
    }

    [Fact]
    [Trait("Rule", "U198: the model comes to the gap first; under 3\" it is not hurt")]
    public void AJumpThatFailsFromALowHill()
    {
        // From the 2" hill to the 4" one: the greater drop is the far side's.
        var play = Play().Put(A(1), "13", "5");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new MoveModel(Seat.One, A(1), Path(("13", "7.5"), ("13", "10.5"))), ReasonCode.MoveIllegal);   // 2" and 2" up is over 3"

        play = Play().Put(A(1), "13", "11");
        play.Do(new ActivateModel(Seat.One, A(1)));
        // Down to the lower hill: only the gap counts, and the 2" drop is no Fall.
        var events = play.Do(new MoveModel(Seat.One, A(1), Path(("13", "10.5"), ("13", "7.5"))), 6, 6).Events;
        Assert.Empty(events.OfType<ModelFell>());
        Assert.Equal(P("13", "7.5"), play.M(A(1)).Position);
        Assert.Equal(L("2.5"), events.OfType<ModelMoved>().Single().Cost);
    }

    [Fact]
    [Trait("Rule", "U198: a sheer hill is climbed by a Risky roll and jumped down from, as a tower's side")]
    public void ASheerHillIsClimbed()
    {
        var play = Play().Put(A(1), "9.5", "13");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new MoveModel(Seat.One, A(1), Path(("10.5", "13"))), 6, 6).Events;
        Assert.False(events.OfType<SideClimbDeclared>().Single().Jump);
        Assert.Equal(L("4"), events.OfType<ModelMoved>().Single().Cost);
    }

    [Fact]
    [Trait("Rule", "U198: a pit is jumped from edge to edge")]
    public void APitIsJumped()
    {
        var field = Field("36") with { Pits = [new Pit("crater-1", P("18", "18"), L("4"))] };
        var near = Movement.CheckPath(field, Body("a", "15.9", "16.4"), Path(("20.1", "16.4")), L("6"), [], sideClimb: true);
        Assert.True(near.IsLegal, near.Text);
        Assert.Equal("crater-1", near.Jump!.From);
        Assert.Equal(L("4.2"), near.Cost);
        Assert.Equal(Jumps.TooFarText, Movement.CheckPath(field, Body("a", "15.9", "18"), Path(("20.1", "18")), L("6"), [], sideClimb: true).Text);
        Assert.Empty(Mines.Stops(field, Body("a", "15.9", "16.4"), Path(("20.1", "16.4")), [], [], falls: true));
    }

    [Fact]
    public void BotMatchesOnTheHillsAllEnd()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), "high-hills.json"));
        int climbs = 0, jumps = 0, missed = 0;
        foreach (var path in new[] { Sim.Content.DefaultPath(), Sim.Content.MeleePath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models => ClaimNoMansLand.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
                Assert.True(result.Terminal, result.Describe());
                climbs += result.Log.OfType<SideClimbRolled>().Count(c => !c.Jump);
                jumps += result.Log.OfType<SideClimbRolled>().Count(c => c.Jump);
                missed += result.Log.OfType<JumpMissed>().Count();
            }
        }
        Assert.True(climbs > 0 && jumps > 0 && missed > 0, $"climbs {climbs}, jumps {jumps}, missed {missed}");
    }
}
