using Client.Core;
using Match.Client;
using Match.Server;
using Roster;
using Rules.Core;
using Rules.Core.Dice;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Campaign play on the page (docs/campaign.md): the screen's view and actions, and real matches played and counted.
public sealed class CampaignPageTests
{
    private static string RosterText(string name, params (string Entry, string[] Kit)[] models)
    {
        var page = new RosterPage();
        page.Act("name", text: name);
        foreach (var (entry, kit) in models)
        {
            page.Act("add", id: entry);
            foreach (var k in kit)
            {
                page.Act("kit", id: k);
            }
        }
        return page.Text();
    }

    private static readonly string One = RosterText("Iron Line", ("lieutenant", ["pistol", "sword-axe"]), ("yeoman", ["bolt-action-rifle"]), ("yeoman", ["trench-club"]), ("shock-trooper", ["pistol", "trench-club"]));
    private static readonly string Two = RosterText("Mud Saints", ("lieutenant", ["bolt-action-rifle", "standard-armour"]), ("yeoman", ["bolt-action-rifle"]), ("yeoman", ["sword-axe"]));

    private static CampaignPage New(int length = 3, uint seed = 5)
    {
        var page = new CampaignPage();
        Assert.Null(page.New("c1", "", One, Two, length, seed));
        return page;
    }

    // Plays the match the campaign starts, by the simulator's bot, on the scenario's own map; the end state.
    private static MatchState Play((string Scenario, string Map, string One, string Two, string Ticket) begun, int seed)
    {
        var builder = RosterBuilder.Shipped();
        var forces = new[] { begun.One, begun.Two }.Select((text, i) =>
        {
            var roster = WarbandRoster.Parse(text).Value!;
            var ready = MatchReadiness.Check(roster, builder.Lists.First(f => f.Id == roster.Faction), builder.Catalogue);
            Assert.True(ready.RosterProblems.Count == 0 && ready.Refused.Count == 0, string.Join("; ", ready.RosterProblems.Concat(ready.Refused)));
            Assert.True(System.Text.Encoding.UTF8.GetByteCount(text) < RosterMatch.MaxRosterBytes);
            return ($"roster-{i + 1}", roster.Name, ready);
        }).ToList();
        var map = ScenarioSetups.MapById(ScenarioCatalog.Maps, MapChoices.RosterMap(begun.Scenario, null) ?? ScenarioSetups.PlainMap)!;
        var result = Runner.Run(seed, Content.Parse(MatchReady.ContentJson(forces)), setupOf: models => ScenarioSetups.DefinitionFor(map)!.Setup(map.ToScenario(), map.ArchetypeKind, models));
        Assert.True(result.Terminal, result.Describe());
        return result.Log.Aggregate(MatchState.None, Reducer.Apply);
    }

    private static void Rest(CampaignPage page)
    {
        for (var side = 0; side < 2; side++)
        {
            for (var step = page.View()!.Sides[side]; step.Step != "camp"; step = page.View()!.Sides[side])
            {
                page.Act(step.Step switch { "promote" => "promoted", "explore" => "explore", "reroll" => "keep", _ => "leave" }, side, step.Step == "explore" ? step.Explore[0].Id : null);
                Assert.Null(page.View()!.Message);
            }
        }
    }

    [Fact]
    public void EveryCampaignScenarioIsOneTheGamePlays()
    {
        var ids = Enumerable.Range(1, 12).SelectMany(n => CampaignTables.Scenarios(n, 12)).Distinct().ToList();
        Assert.Equal(12, ids.Count);
        foreach (var id in ids)
        {
            var create = CampaignPage.CreateName(id);
            Assert.Contains(create, ContentNames.Choices);
            Assert.DoesNotContain("2v2", create, StringComparison.Ordinal);
            Assert.NotNull(ScenarioSetups.MapById(ScenarioCatalog.Maps, MapChoices.RosterMap(create, null) ?? ScenarioSetups.PlainMap));
        }
        Assert.Equal("The High Ground", CampaignPage.ScenarioName("high-ground"));
        Assert.Equal("Hunt for Heroes", CampaignPage.ScenarioName("hunt-for-heroes"));
    }

    [Fact]
    public void ACampaignIsPlayedFromTwoRostersToItsWinner()
    {
        var deaths = 0;
        for (uint seed = 1; seed <= 6; seed++)
        {
            var page = New(seed: seed);
            Assert.Equal("Iron Line v Mud Saints", page.View()!.Name);
            for (var match = 1; match <= 3; match++)
            {
                Assert.True(page.View()!.Ready, string.Join(" / ", page.View()!.Sides.Select(s => s.Problem)));
                var begun = page.Begin()!.Value;
                var state = Play(begun, (int)seed * 10 + match);
                Assert.False(page.Finish("other", state));
                Assert.True(page.Finish(begun.Ticket, state));
                Assert.False(page.Finish(begun.Ticket, state));
                // What happened in the match is what the campaign was told.
                Assert.Equal(state.Deeds.Completed.Count(d => d.Seat == Seat.One), page.View()!.Sides[0].News.Count(n => n.Contains(" earned ", StringComparison.Ordinal)) );
                var text = page.Text();
                page = new CampaignPage();
                Assert.Null(page.Load(text));
                if (match < 3)
                {
                    Rest(page);
                    for (var side = 0; side < 2; side++)
                    {
                        // Someone always goes on: a captive or a lost force is made good by a recruit.
                        while (page.View()!.Sides[side].Problem == "no one to fight")
                        {
                            page.Campaign!.State.Sides[side].Ducats += 200;
                            page.Act("hire", side, "yeoman");
                        }
                    }
                }
            }
            var end = page.View()!;
            Assert.True(end.Over);
            Assert.Null(end.Next);
            Assert.NotNull(end.Winner);
            Assert.Equal(3, end.History.Count);
            Assert.All(end.Sides, s => Assert.InRange(s.Points, 21, 45));
            Assert.Equal("The Great War", end.History[^1].Scenario);
            deaths += end.Sides.Sum(s => s.Models.Count);
        }
        Assert.NotEqual(6 * 7, deaths);
    }

    [Fact]
    public void TheCampsActionsShowInTheView()
    {
        var page = New();
        page.Act("hire", 0, "yeoman");
        var side = page.View()!.Sides[0];
        Assert.Equal(5, side.Models.Count);
        var open = side.Models[^1].Open!;
        Assert.Equal("Dismiss", open.Retire);
        Assert.Contains(open.Shop, o => o.Id == "trench-club" && o.Problem is null);
        page.Act("buy", 0, "trench-club", side.Models[^1].Id);
        page.Act("rename", 0, "Old Tom", side.Models[^1].Id);
        var model = page.View()!.Sides[0].Models[^1];
        Assert.Equal(("Old Tom", "Trench Club"), (model.Title, model.Kit));
        page.Act("buy", 0, "nonsense", model.Id);
        Assert.NotNull(page.View()!.Message);
        page.Act("bench", 0, model: model.Id);
        Assert.False(page.View()!.Sides[0].Models[^1].Fights);
        page.Act("open", 0, model: model.Id);
        Assert.All(page.View()!.Sides[0].Models, m => Assert.Null(m.Open));
        Assert.Equal("That is not a campaign file.", new CampaignPage().Load("nonsense") is { } no ? no.Replace("It is", "That is", StringComparison.Ordinal) : null);
    }

    // The real hot-seat path: the server takes both forces, marks and all, and numbers the models in the campaign's order.
    [Fact]
    public async Task TheServerPlaysTheCampaignsForces()
    {
        var page = New();
        var state = page.Campaign!.State;
        state.Sides[0].Models[1].Benched = true;
        state.Sides[0].Models[2].Promoted = true;
        state.Sides[0].Models[2].Skills.Add("melee-proficiency");
        state.Sides[1].Models[0].Injuries.Add("leg-wound");
        var begun = page.Begin()!.Value;
        var maps = ScenarioCatalog.Maps;
        var server = new InPageServer(outbox => new Lobby(ScenarioCatalog.FromContent(), () => new SeededDice(3), outbox, maps: maps, rosters: RosterMatches.FromContent(maps)));
        MatchController Controller() => new(new MatchControllerOptions
        {
            Endpoint = new Uri("inpage://local"),
            Connect = (_, mirror, _) => Task.FromResult(ClientSession.Attach(server.Connect(), mirror)),
        });
        await using var hot = await HotSeat.StartWithRostersAsync(Controller, begun.One, begun.Two, MapChoices.RosterMap(begun.Scenario, null));
        for (var wait = 0; hot.One.Session?.Mirror.State.Setup is null && wait < 500; wait++)
        {
            await Task.Delay(20);
        }
        var models = hot.One.Session!.Mirror.State.Setup!.Models;
        Assert.Equal(6, models.Length);
        var promoted = models.Single(m => m.Id.Value == "a2").Profile!;
        Assert.True(promoted.Traits.HasFlag(ModelTraits.Elite));
        Assert.Equal(1, promoted.MeleeDice);
        var plain = models.Single(m => m.Id.Value == "a1").Profile!.Movement;
        Assert.True(models.Single(m => m.Id.Value == "b1").Profile!.Movement < plain);
    }
}
