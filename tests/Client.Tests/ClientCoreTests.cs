using Client.Core;
using Match.Protocol;
using Rules.Core;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// M7.3: Client.Core builds what the screen shows from the server's state alone. These tests run whole simulated
// matches (the simulator rolls the dice, as the server would) and check the view, the event text, the names and the
// hints against the state and against the simulator's own code. Tests may use Reducer and Sim; Client.Core may not.
public class ClientCoreTests
{
    internal static readonly Lazy<List<(string Scenario, List<GameEvent> Log)>> Matches = new(() =>
    {
        var all = new List<(string, List<GameEvent>)>();
        foreach (var (scenario, file) in new[] { ("ranged", "test-warbands.json"), ("melee", "melee-warbands.json") })
        {
            var warbands = Content.Load(Path.Combine(Repository.Root, "content", file));
            for (var seed = 0; seed < 40; seed++)
            {
                var result = Runner.Run(seed, warbands);
                Assert.True(result.Terminal, result.Status);
                all.Add((scenario, result.Log.ToList()));
            }
        }
        return all;
    });

    // Every state of every match, with the event that follows it (null after the last).
    private static IEnumerable<(string Scenario, MatchState State, GameEvent? Next)> States()
    {
        foreach (var (scenario, log) in Matches.Value)
        {
            var state = MatchState.None;
            for (var i = 0; i < log.Count; i++)
            {
                state = Reducer.Apply(state, log[i]);
                yield return (scenario, state, i + 1 < log.Count ? log[i + 1] : null);
            }
        }
    }

    [Fact]
    public void EventTextMatchesTheSimulatorsNarratorOnEveryEvent()
    {
        var count = 0;
        foreach (var e in Matches.Value.SelectMany(m => m.Log))
        {
            Assert.Equal(Narrator.Describe(e), EventText.Describe(e));
            count++;
        }
        Assert.True(count > 10_000, $"{count} events");
    }

    // Every event the rules can publish has its own line, including those the narrator leaves out.
    [Fact]
    public void EveryEventTypeHasItsOwnLine()
    {
        var seen = Matches.Value.SelectMany(m => m.Log).GroupBy(e => e.GetType()).ToDictionary(g => g.Key, g => g.First());
        // The bots never decline free attacks, so that event is built here.
        seen.TryAdd(typeof(FreeFightsDeclined), new FreeFightsDeclined(Seat.Two));
        // Nor do they climb a tower's side (stage T6): those two are built here too.
        seen.TryAdd(typeof(SideClimbDeclared), new SideClimbDeclared(new ModelId("a1"), MoveKind.Move, [Previews.PointAt(16, 5.8), Previews.PointAt(17, 5.8)]));
        seen.TryAdd(typeof(SideClimbRolled), new SideClimbRolled(new ModelId("a1"), Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 0, 0, risky: true)));
        // These matches are all Claim No Man's Land; Trench Warfare's events (stage S6) are built here.
        seen.TryAdd(typeof(AttackerChosen), new AttackerChosen(Seat.One, Seat.Two));
        seen.TryAdd(typeof(TrenchesScored), new TrenchesScored(1, [new TrenchResult("trench-m", 1, 0, 2, 0)]));
        seen.TryAdd(typeof(GameLengthRolled), new GameLengthRolled(Seat.Two, 2, 5));
        // And its Mine Markers (p. 162).
        var markers = Enumerable.Range(0, Rules.Core.Geometry.Mines.Count).Select(i => new Rules.Core.Geometry.MineMarker(Rules.Core.Geometry.Mines.IdOf(i), Previews.PointAt(20, 1 + 2 * i))).ToList();
        seen.TryAdd(typeof(MinesLaid), new MinesLaid(Seat.Two, [.. markers], []));
        seen.TryAdd(typeof(MineRevealed), new MineRevealed("mine-3", new ModelId("a1"), live: true));
        seen.TryAdd(typeof(MineExploded), new MineExploded(new ModelId("a1"), "mine-3", Rules.Core.Dice.InjuryRoll.Roll(new SeededDice(2))));
        // Falls and Diving Charges (U172, U173): no bot map has a tower 3" or taller.
        seen.TryAdd(typeof(ModelFell), new ModelFell(new ModelId("a1"), "tower-s", Rules.Core.Geometry.Length.FromInches(6), Rules.Core.Dice.InjuryRoll.Roll(new SeededDice(2), 2)));
        seen.TryAdd(typeof(LedgeRolled), new LedgeRolled(new ModelId("a1"), Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1))));
        seen.TryAdd(typeof(JumpMissed), new JumpMissed(new ModelId("a1"), "hill-1", Previews.PointAt(18, 7), Rules.Core.Geometry.Length.FromInches(3)));
        seen.TryAdd(typeof(DiveDeclared), new DiveDeclared(new ModelId("a1")));
        seen.TryAdd(typeof(DiveDeclined), new DiveDeclined(new ModelId("a1")));
        seen.TryAdd(typeof(DiveRolled), new DiveRolled(new ModelId("a1"), Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 0, 0, risky: true)));
        seen.TryAdd(typeof(ShrinePlaced), new ShrinePlaced(new ModelId("a1"), "shrine-a1", Previews.PointAt(4, 10)));
        seen.TryAdd(typeof(ShrineAttacked), new ShrineAttacked(new ModelId("b1"), "shrine-a1", AttackKind.Melee, 0, Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 0, 0)));
        seen.TryAdd(typeof(CannonPushed), new CannonPushed(new ModelId("b1"), 3, Previews.PointAt(20, 10)));
        seen.TryAdd(typeof(TerrainBegun), new TerrainBegun(Seat.One));
        seen.TryAdd(typeof(TerrainPlaced), new TerrainPlaced(Seat.One, "wall-1", Previews.PointAt(18, 18), true));
        seen.TryAdd(typeof(TerrainFinished), new TerrainFinished(Seat.One));
        seen.TryAdd(typeof(CratersBegun), new CratersBegun(Seat.One));
        seen.TryAdd(typeof(CraterPlaced), new CraterPlaced(Seat.One, "crater-1", Previews.PointAt(18, 18), 5));
        seen.TryAdd(typeof(ShrineToppled), new ShrineToppled("shrine-a1"));
        seen.TryAdd(typeof(PleasuresGiven), new PleasuresGiven(new ModelId("a1"), new ModelId("a2")));
        seen.TryAdd(typeof(CharmUsed), new CharmUsed(new ModelId("a1")));
        seen.TryAdd(typeof(SamplesHandled), new SamplesHandled(new ModelId("a1"), SampleKind.Take, null, 1, "pit-1"));
        seen.TryAdd(typeof(PitReacted), new PitReacted(new ModelId("a1")));
        seen.TryAdd(typeof(CratesFound), new CratesFound("wagon-1", 2));
        var wound = Rules.Core.Dice.InjuryRoll.Roll(new SeededDice(2));
        seen.TryAdd(typeof(DragonArrived), new DragonArrived(Previews.PointAt(24, 2), 1));
        seen.TryAdd(typeof(DragonRouseRolled), new DragonRouseRolled(6));
        seen.TryAdd(typeof(DragonStirred), new DragonStirred(new ModelId("a1"), false, false));
        seen.TryAdd(typeof(DragonMoved), new DragonMoved(Previews.PointAt(24, 10), []));
        seen.TryAdd(typeof(DragonAimed), new DragonAimed([new DragonBlow(new ModelId("a1"), DragonHit.Teeth)]));
        seen.TryAdd(typeof(DragonStruck), new DragonStruck(new ModelId("a1"), DragonHit.Breath, null, wound));
        seen.TryAdd(typeof(DragonRested), new DragonRested());
        seen.TryAdd(typeof(DragonAttacked), new DragonAttacked(new ModelId("a1"), AttackKind.Melee, 0, Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 0, 0), wound));
        seen.TryAdd(typeof(HuntLengthRolled), new HuntLengthRolled(4, 5));
        seen.TryAdd(typeof(CrateHandled), new CrateHandled(new ModelId("a1"), CrateKind.Carry, "crate-1"));
        seen.TryAdd(typeof(PitInjured), new PitInjured(new ModelId("a1"), Rules.Core.Dice.InjuryRoll.Roll(new SeededDice(2))));
        seen.TryAdd(typeof(HatredRolled), new HatredRolled(new ModelId("a1"), Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 0, 0, risky: true)));
        seen.TryAdd(typeof(GearUsed), new GearUsed(new ModelId("a1"), Gear.IronMaiden, true) { Target = new ModelId("a2") });
        seen.TryAdd(typeof(GearTested), new GearTested(new ModelId("a1"), Gear.BirdHeld, Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 0, 0, risky: true)));
        // The High Ground (U174): no bot match plays it here.
        seen.TryAdd(typeof(PriorityChosen), new PriorityChosen(Seat.One, "obj-5"));
        seen.TryAdd(typeof(PrioritiesScored), new PrioritiesScored("obj-5", "obj-1", 6, 0));
        // Supply Raid (U176): no bot match plays it here.
        seen.TryAdd(typeof(RaidRolesSet), new RaidRolesSet(Seat.One));
        seen.TryAdd(typeof(CachePlaced), new CachePlaced(Seat.Two, Previews.PointAt(30, 8)));
        seen.TryAdd(typeof(RaidCapRolled), new RaidCapRolled(2));
        seen.TryAdd(typeof(ReinforcementsRolled), new ReinforcementsRolled(2, Seat.One, 2));
        seen.TryAdd(typeof(ReinforcementPlaced), new ReinforcementPlaced(Seat.One, new ModelId("a1"), Previews.PointAt(0.5, 8)));
        seen.TryAdd(typeof(ReinforcementsDone), new ReinforcementsDone(2));
        seen.TryAdd(typeof(CacheAttacked), new CacheAttacked(new ModelId("a1"), "cache-1", AttackKind.Melee, 0, Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1))));
        seen.TryAdd(typeof(CachesScored), new CachesScored(2, 8));
        seen.TryAdd(typeof(RelicsScored), new RelicsScored(2, 3, 1));
        seen.TryAdd(typeof(MarkChosen), new MarkChosen(Seat.One, new ModelId("b1")));
        seen.TryAdd(typeof(AssetChosen), new AssetChosen(Seat.Two, null));
        seen.TryAdd(typeof(UnforeseenRolled), new UnforeseenRolled(2, 5, 1));
        seen.TryAdd(typeof(HeroesScored), new HeroesScored(1, 2, 1));
        seen.TryAdd(typeof(GasCloudRose), new GasCloudRose("gas-mine-3", "mine-3", Previews.PointAt(20, 12), [new ModelId("a1")]));
        seen.TryAdd(typeof(GasBreathed), new GasBreathed(new ModelId("a1")));
        seen.TryAdd(typeof(BunkersScored), new BunkersScored(4, 0));
        seen.TryAdd(typeof(GasExploded), new GasExploded("gas-mine-1", Previews.PointAt(20, 20), new ModelId("a1"), [new ModelId("b1")]));
        seen.TryAdd(typeof(ExplosionInjury), new ExplosionInjury(new ModelId("b1"), "gas-mine-1",
            Rules.Core.Dice.InjuryRoll.Roll(new SeededDice(2), 2)) { Gas = true, Blown = 2 });
        seen.TryAdd(typeof(SamaelBurned), new SamaelBurned(new ModelId("a1"), new ModelId("b1"),
            Rules.Core.Dice.InjuryRoll.Roll(new SeededDice(2), 0)) { Driven = 3 });
        seen.TryAdd(typeof(DemoPlaced), new DemoPlaced(new ModelId("a1"), "bunker-1"));
        seen.TryAdd(typeof(DemoDetonated), new DemoDetonated(new ModelId("a1"), "bunker-1", [new ModelId("b1")]));
        seen.TryAdd(typeof(DemolitionsScored), new DemolitionsScored(2, Seat.One, 2));
        seen.TryAdd(typeof(MarksScored), new MarksScored([new ModelId("b1")], new ModelId("a1"), [], null, 2, 0));
        // No bot warband has a BLAST or SCATTER weapon (roster stages R4b, R4c).
        seen.TryAdd(typeof(BlastHit), new BlastHit(new ModelId("a1"), new ModelId("b1"), [new ModelId("b1"), new ModelId("b2")]));
        seen.TryAdd(typeof(AttackScattered), new AttackScattered(new ModelId("a1"), new ModelId("b1"), Previews.PointAt(20, 8), 3, [new ModelId("b2")]));
        seen.TryAdd(typeof(ScatterMissed), new ScatterMissed(new ModelId("a1"), new ModelId("b1"), 5));
        // Roster stage R5a: a BLAST attack aimed at a point.
        seen.TryAdd(typeof(PointAttackDeclared), new PointAttackDeclared(new ModelId("a1"), Previews.PointAt(20, 8), true) { Weapon = 1 });
        seen.TryAdd(typeof(PointSuccessRolled), new PointSuccessRolled(new ModelId("a1"), Previews.PointAt(20, 8), Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 0, 0, risky: false)));
        seen.TryAdd(typeof(PointBlastHit), new PointBlastHit(new ModelId("a1"), Previews.PointAt(20, 8), [new ModelId("b2")]));
        seen.TryAdd(typeof(MoveResumed), new MoveResumed(new ModelId("a1"), [Previews.PointAt(20, 8)]));
        // Roster stage R5g: no bot model carries a Crown of Hellfire or a Damned Pact.
        seen.TryAdd(typeof(BloodMarkersPlaced), new BloodMarkersPlaced(new ModelId("a1"), [new ModelId("b1"), new ModelId("b2")], [new ModelId("b2")]));
        // Roster stage R5h: no bot model carries a Medi-kit.
        seen.TryAdd(typeof(TreatDeclared), new TreatDeclared(new ModelId("a1"), new ModelId("a2"), TreatChoice.StandUp));
        seen.TryAdd(typeof(TreatRolled), new TreatRolled(new ModelId("a1"), new ModelId("a2"), TreatChoice.RemoveMarker, Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 1, 0, risky: true), false));
        // Roster stage R5j: no bot model carries a Martyrdom Device.
        seen.TryAdd(typeof(TalismanUsed), new TalismanUsed(new ModelId("a1")));
        // Rules 1.1 (U142, U143): Bodyguard and Time Slip answers.
        seen.TryAdd(typeof(HitTakenByGuard), new HitTakenByGuard(new ModelId("a2"), new ModelId("a1")));
        seen.TryAdd(typeof(GuardDeclined), new GuardDeclined(new ModelId("a1")));
        seen.TryAdd(typeof(TimeSlipped), new TimeSlipped(new ModelId("a1"), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(1), Rules.Core.Geometry.Length.FromInches(1)), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(3), Rules.Core.Geometry.Length.FromInches(1))));
        seen.TryAdd(typeof(TimeSlipDeclined), new TimeSlipDeclined(new ModelId("a1")));
        // Rules 1.1 (U158): Abyssal Claws.
        seen.TryAdd(typeof(ClawMoved), new ClawMoved(new ModelId("a1"), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(1), Rules.Core.Geometry.Length.FromInches(1)), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(3), Rules.Core.Geometry.Length.FromInches(1))) { FightsAgain = true });
        seen.TryAdd(typeof(ClawsHeld), new ClawsHeld(new ModelId("a1")));
        seen.TryAdd(typeof(VanishDeclared), new VanishDeclared(new ModelId("a1"), false));
        seen.TryAdd(typeof(ModelVanished), new ModelVanished(new ModelId("a1"), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(1), Rules.Core.Geometry.Length.FromInches(1)), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(9), Rules.Core.Geometry.Length.FromInches(1))));
        seen.TryAdd(typeof(InjuryForeseen), new InjuryForeseen(new ModelId("a1"), new Rules.Core.Dice.InjuryRollResult(new Rules.Core.Dice.RollRecord([4, 5], [4, 5]), 0, 0, false)));
        seen.TryAdd(typeof(RollForeseen), new RollForeseen(new ModelId("a1"), new Rules.Core.Dice.SuccessRollResult(new Rules.Core.Dice.RollRecord([2, 3], [3, 2]), 0, false)));
        // Rules 1.1 (U147-U149): no bot model has Puppet Master, Loudspeakers or Temporal Assassin.
        seen.TryAdd(typeof(PuppetRolled), new PuppetRolled(new ModelId("a1"), new ModelId("b1"), 3));
        seen.TryAdd(typeof(PuppetMoved), new PuppetMoved(new ModelId("b1"), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(1), Rules.Core.Geometry.Length.FromInches(1)), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(3), Rules.Core.Geometry.Length.FromInches(1))));
        seen.TryAdd(typeof(LureMoved), new LureMoved(new ModelId("b1"), new ModelId("a1"), Previews.PointAt(30, 20), Previews.PointAt(24, 20)));
        seen.TryAdd(typeof(RallyMoved), new RallyMoved(new ModelId("a2"), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(1), Rules.Core.Geometry.Length.FromInches(1)), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(3), Rules.Core.Geometry.Length.FromInches(1))) { Towards = new ModelId("b1") });
        seen.TryAdd(typeof(TimeSplit), new TimeSplit(new ModelId("a1"), new ModelId("b2"), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(1), Rules.Core.Geometry.Length.FromInches(1)), new Rules.Core.Geometry.Point2(Rules.Core.Geometry.Length.FromInches(3), Rules.Core.Geometry.Length.FromInches(1))));
        seen.TryAdd(typeof(CloudShot), new CloudShot(new ModelId("a1"), "gas-mine-1", 0, Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1))));
        seen.TryAdd(typeof(SplitDeclared), new SplitDeclared(new ModelId("a1"), new ModelId("b1"), new ModelId("b2")));
        seen.TryAdd(typeof(SplitDeclined), new SplitDeclined(new ModelId("a1")));
        seen.TryAdd(typeof(SplitLapsed), new SplitLapsed(new ModelId("a1")));
        seen.TryAdd(typeof(BlessingsSpent), new BlessingsSpent(new ModelId("a1"), 1));
        seen.TryAdd(typeof(LawPerverted), new LawPerverted(new ModelId("b1"), 1));
        seen.TryAdd(typeof(SpellCast), new SpellCast(new ModelId("a1"), SpellKind.RainingBlood, 2, [new SinPayment(new ModelId("a1"), 1), new SinPayment(new ModelId("a2"), 1)]));
        seen.TryAdd(typeof(SpellDeclined), new SpellDeclined(new ModelId("a1"), SpellKind.BlackHeart));
        seen.TryAdd(typeof(BloodRained), new BloodRained(new ModelId("a1"), [new ModelId("b1"), new ModelId("b2")], []));
        seen.TryAdd(typeof(FiendChosen), new FiendChosen(new ModelId("a1"), new ModelId("a2")));
        seen.TryAdd(typeof(FiendOrdered), new FiendOrdered(new ModelId("a2"), FiendOrder.Shoot));
        seen.TryAdd(typeof(CommandEnded), new CommandEnded(new ModelId("a2")));
        seen.TryAdd(typeof(GutSpent), new GutSpent(new ModelId("a2")));
        seen.TryAdd(typeof(GutHeld), new GutHeld(new ModelId("a2")));
        seen.TryAdd(typeof(HexTaken), new HexTaken(new ModelId("a1"), SpellKind.WhatIsYours, new ModelId("b1"), true));
        seen.TryAdd(typeof(MartyrdomTriggered), new MartyrdomTriggered(new ModelId("a1"), [new ModelId("b1"), new ModelId("a1")], [new ModelId("b1")]));
        // Roster stage R6b: no bot model has Aim or Fortify.
        seen.TryAdd(typeof(SelfActionDeclared), new SelfActionDeclared(new ModelId("a1"), SelfActionKind.Fortify));
        seen.TryAdd(typeof(SelfActionRolled), new SelfActionRolled(new ModelId("a1"), SelfActionKind.Aim, Rules.Core.Dice.SuccessRoll.Roll(new SeededDice(1), 2, 0, risky: true)));
        // Battlekit used without a roll (U204): no bot model has any.
        seen.TryAdd(typeof(RiteUsed), new RiteUsed(new ModelId("a1"), Rites.WindAmulet));
        // Hateful (U125): no bot model has it.
        seen.TryAdd(typeof(ChargeCompelled), new ChargeCompelled(new ModelId("a1"), new ModelId("b1")));
        var all = typeof(GameEvent).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(GameEvent)) && !t.IsAbstract).ToList();
        Assert.True(all.Count >= 30, $"{all.Count} event types");
        Assert.Empty(all.Where(t => !seen.ContainsKey(t)).Select(t => t.Name));
        foreach (var (type, e) in seen)
        {
            var line = EventText.Line(e);
            Assert.Equal(Narrator.Describe(e), EventText.Describe(e));
            Assert.False(string.IsNullOrWhiteSpace(line));
            Assert.NotEqual(type.Name + ".", line);
        }
    }

    [Fact]
    public void EveryRollShowsItsDiceAndNothingElseClaimsDice()
    {
        var rolls = new HashSet<Type>
        {
            typeof(RollOffResolved), typeof(DashRolled), typeof(SideClimbRolled), typeof(RangedSuccessRolled), typeof(MeleeSuccessRolled),
            typeof(MoraleCheckRolled), typeof(InjuryRolled), typeof(ChargeRolled), typeof(ShootingTargetRolled), typeof(GameLengthRolled),
            typeof(MineExploded), typeof(TreatRolled), typeof(PitInjured), typeof(DragonStruck), typeof(DragonAttacked), typeof(DragonRouseRolled), typeof(HuntLengthRolled),
        };
        foreach (var e in Matches.Value.SelectMany(m => m.Log))
        {
            var dice = EventText.Dice(e);
            Assert.Equal(rolls.Contains(e.GetType()), dice is not null);
            var faces = e switch
            {
                RangedSuccessRolled r => r.Check.Dice.Rolled,
                MeleeSuccessRolled m => m.Check.Dice.Rolled,
                InjuryRolled i => i.Injury.Dice.Rolled,
                MoraleCheckRolled m => m.Check.Dice.Rolled,
                DashRolled d => d.Check.Dice.Rolled,
                _ => null,
            };
            if (faces is not null)
            {
                Assert.Contains($"rolled {string.Join(", ", faces)};", dice);
            }
        }
    }

    [Fact]
    public void ContentIsReadExactlyAsTheSimulatorReadsIt()
    {
        foreach (var file in new[] { "test-warbands.json", "melee-warbands.json" })
        {
            var ours = ContentNames.Parse(ContentNames.Read(file));
            var sims = Content.Load(Path.Combine(Repository.Root, "content", file));
            Assert.Equal(sims.Select(w => (w.Id, w.Name)), ours.Select(w => (w.Id, w.Name)));
            Assert.Equal(sims.SelectMany(w => w.Models).Select(m => (m.Name, m.Profile)), ours.SelectMany(w => w.Models).Select(m => (m.Name, m.Profile)));
            // The embedded copy is the repository's file.
            Assert.Equal(File.ReadAllText(Path.Combine(Repository.Root, "content", file)), ContentNames.Read(file));
        }
    }

    [Fact]
    public void NamesComeFromContentAndFallBackToIdsWhenTheyDoNotMatch()
    {
        var setups = ScenarioSetups.FromFolder(Path.Combine(Repository.Root, "content"));
        foreach (var (scenario, setup) in setups)
        {
            var names = ContentNames.For(scenario, setup);
            Assert.Null(names.Problem);
            var warbands = Content.Load(Path.Combine(Repository.Root, "content", ContentNames.FileFor(scenario)!));
            Assert.Equal($"{warbands[0].Models[0].Name} (a1)", names.Of(new ModelId("a1")));
            // The last model of Seat Two: the warband's last, or for a small test roster the last of its first models.
            var two = setup.Models.Count(m => m.Seat == Seat.Two);
            Assert.Equal($"{warbands[1].Models[two - 1].Name} (b{two})", names.Of(new ModelId($"b{two}")));
            Assert.Equal(warbands[1].Name, names.WarbandOf(Seat.Two));
        }

        // The server's setup does not match this client's content for that scenario: ids, and the reason.
        var wrong = ContentNames.For("ranged", setups["melee"]);
        Assert.NotNull(wrong.Problem);
        Assert.Contains("does not match", wrong.Problem);
        Assert.Equal("a1", wrong.Of(new ModelId("a1")));
        Assert.Equal("Seat One", wrong.WarbandOf(Seat.One));

        var unknown = ContentNames.For("no-such-scenario", setups["ranged"]);
        Assert.Contains("no content", unknown.Problem);
        Assert.Equal("b2", unknown.Of(new ModelId("b2")));
    }

    // Hints are exactly the rules' legal commands for the player's own seat, with a label, and never the other seat's.
    [Fact]
    public void HintsAreExactlyTheLegalCommandsOfTheSeat()
    {
        var any = false;
        foreach (var (scenario, state, _) in States().Where((_, i) => i % 3 == 0))
        {
            var names = ContentNames.For(scenario, state.Setup);
            foreach (var seat in new[] { Seat.One, Seat.Two })
            {
                var hints = ActionHints.For(state, seat, names);
                var legal = TurnSequence.LegalCommands(state).Where(c => CommandSeats.Of(c) == seat).ToList();
                Assert.Equal(legal, hints.Select(h => h.Command));
                Assert.All(hints, h => Assert.False(string.IsNullOrWhiteSpace(h.Label)));
                Assert.All(hints, h => Assert.DoesNotContain(nameof(Rules.Core.Commands.Command), h.Label));
                any |= hints.Count > 0;
            }
        }
        Assert.True(any);
    }

    // The view shows the server's state and nothing else, and always says whose move it is in words.
    [Fact]
    public void TheViewAgreesWithTheStateThroughWholeMatches()
    {
        foreach (var (scenario, state, _) in States())
        {
            var names = ContentNames.For(scenario, state.Setup);
            var view = MatchView.Of(state, Seat.One, names);
            Assert.Equal(state.Models.Length, view.Models.Count);
            foreach (var (model, row) in state.Models.Zip(view.Models))
            {
                Assert.Equal(model.Id, row.Id);
                Assert.Equal(model.Status, row.Status);
                Assert.Equal(model.BloodMarkers, row.BloodMarkers);
                Assert.Equal(state.ActiveModel == model.Id, row.Active);
                // Seat and status are always in the text, never only in a colour.
                Assert.StartsWith($"[{(model.Seat == Seat.One ? "A" : "B")}] ", row.Text);
                Assert.Contains(Words.Status(model.Status), row.Text);
            }
            Assert.Equal(state.One.VictoryPoints, view.Seats[0].VictoryPoints);
            Assert.Equal(state.Two.VictoryPoints, view.Seats[1].VictoryPoints);
            Assert.True(view.Seats[0].IsYou);
            Assert.False(string.IsNullOrWhiteSpace(view.Status));
            if (state.Phase is not (Phase.None or Phase.Ended))
            {
                Assert.False(string.IsNullOrWhiteSpace(view.WhoseMove));
            }
            var hints = ActionHints.For(state, Seat.One, names);
            if (hints.Count > 0)
            {
                Assert.True(view.YourMove, view.WhoseMove);
            }
            if (view.YourMove)
            {
                Assert.True(hints.Count > 0 || ActionHints.NotYetOffered(state, Seat.One) is not null, view.Status);
            }
            Assert.Equal(state.Outcome is not null, view.Outcome is not null);
            Assert.Equal(state.Pending is not null, view.Pending is not null);
            Assert.Equal(state.ActiveModel is not null, view.Activation is not null);
            Assert.Equal(state.InProgress is not null, view.Roll is not null);
        }
    }

    // The display-only copy of the deployment order agrees with who actually deploys next in real matches.
    [Fact]
    public void NextDeployerAgreesWithTheDeploymentOrder()
    {
        var checkedCount = 0;
        foreach (var (_, state, next) in States())
        {
            if (next is ModelDeployed deployed && state.Pending is null)
            {
                Assert.Equal(deployed.Seat, MatchView.NextDeployer(state));
                checkedCount++;
            }
        }
        Assert.True(checkedCount > 100, $"{checkedCount} deployments");
    }

    [Fact]
    public void TheOutcomeIsToldFromThePlayersSide()
    {
        var won = new MatchOutcome(Seat.One, OutcomeReason.VictoryPoints);
        Assert.StartsWith("You won", Words.Outcome(won, Seat.One));
        Assert.StartsWith("You lost", Words.Outcome(won, Seat.Two));
        Assert.StartsWith("Seat One won", Words.Outcome(won, null));
        Assert.StartsWith("Draw", Words.Outcome(new MatchOutcome(null, OutcomeReason.VictoryPoints), Seat.Two));
        Assert.NotEqual(Words.SeatLetter(Seat.One), Words.SeatLetter(Seat.Two));
    }

    [Fact]
    public void TheRulesGapsArePublishedForPlaytesters()
    {
        Assert.True(RulesGaps.All.Count >= 6);
        Assert.Contains(RulesGaps.All, g => g.Gap.Contains("Glorious Deed", StringComparison.Ordinal));
        Assert.DoesNotContain(RulesGaps.All, g => g.Gap.Contains("Openings", StringComparison.Ordinal));   // built (U136)
        Assert.StartsWith(RulesGaps.Title, RulesGaps.Text);
        Assert.All(RulesGaps.All, g => Assert.Contains(g.Gap, RulesGaps.Text));
    }
}
