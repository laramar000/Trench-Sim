using Client.Core;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Rules.Core.Dice;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Web pivot P4: the roster builder screen and the menu's roster hot-seat, with no files and no server process.
public sealed class RosterPageTests
{
    private static RosterPage Build(string name, params (string Entry, string[] Kit)[] models)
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
        return page;
    }

    [Fact]
    public void AModelsPictureIsToldItsWeaponsAndNothingElse()
    {
        // Its weapons, grenades and shield, not its other gear; none for one that carries none. The same ids the match gives the table.
        var page = Build("Iron Line", ("lieutenant", ["pistol", "gas-mask", "trench-club", "trench-shield"]), ("yeoman", []));
        var models = page.View().Models;
        Assert.Equal(["pistol", "trench-club", "trench-shield"], models[0].Arms);
        Assert.Empty(models[1].Arms);
    }

    [Fact]
    public void MercenariesAreMarkedApartAndPricedInGlory()
    {
        var page = Build("Iron Line", ("lieutenant", []), ("observer", []));
        var view = page.View();
        var observer = view.Entries.Single(e => e.Id == "observer");
        Assert.True(observer.Mercenary);
        Assert.Equal("3 Glory", observer.Cost);
        Assert.False(view.Entries.Single(e => e.Id == "lieutenant").Mercenary);
        Assert.Equal([false, true], view.Models.Select(m => m.Mercenary));
        Assert.EndsWith(" ducats", view.Models[0].Cost);
        Assert.Equal("3 Glory", view.Models[1].Cost);
        Assert.Contains("3 of 0 Glory", view.Total, StringComparison.Ordinal);
    }

    [Fact]
    public void TheViewListsTheFactionsEntriesAndWhatTheChosenModelMayCarry()
    {
        var page = new RosterPage();
        var view = page.View();
        Assert.Equal(6, view.Factions.Count);
        Assert.NotEmpty(view.Entries);
        Assert.Empty(view.Models);
        Assert.Equal(-1, view.Selected);
        Assert.Empty(view.Kit);

        Assert.Null(page.Act("add", id: "lieutenant"));
        view = page.View();
        Assert.Single(view.Models);
        Assert.Equal(0, view.Selected);
        Assert.NotEmpty(view.Kit);
        Assert.Contains(view.Kit, k => k.Id == "pistol");
        page.Act("kit", id: "pistol");
        Assert.Contains(page.View().Carried, c => c.Name.Contains("Pistol", StringComparison.OrdinalIgnoreCase));
        page.Act("unkit", index: page.View().Carried.First(c => c.Position >= 0).Position);
        Assert.DoesNotContain(page.View().Carried, c => c.Position >= 0 && c.Name.Contains("Pistol", StringComparison.OrdinalIgnoreCase));
        page.Act("remove", index: 0);
        Assert.Empty(page.View().Models);
    }

    [Fact]
    public void ChangingTheFactionOrListStartsFresh()
    {
        var page = Build("Mud", ("lieutenant", []));
        var other = page.View().Factions.First(f => f.Id != page.View().FactionId).Id;
        page.Act("faction", id: other);
        Assert.Equal(other, page.View().FactionId);
        Assert.Empty(page.View().Models);
        var withVariants = page.View().Factions.Select(f => f.Id).First(id => { page.Act("faction", id: id); return page.View().Variants.Count > 1; });
        Assert.Equal(withVariants, page.View().FactionId);
        page.Act("variant", id: page.View().Variants[1].Id);
        Assert.Equal(page.View().Variants[1].Id, page.View().VariantId);
    }

    [Fact]
    public void ASavedRosterTextLoadsBackIntoAnotherPage()
    {
        var page = Build("Iron Line", ("lieutenant", ["pistol", "sword-axe"]), ("yeoman", ["bolt-action-rifle"]));
        var text = page.Text();
        var fresh = new RosterPage();
        Assert.StartsWith("Loaded Iron Line", fresh.Act("load", text: text), StringComparison.Ordinal);
        Assert.Equal(page.View().Models.Select(m => m.Title), fresh.View().Models.Select(m => m.Title));
        Assert.Equal("Iron Line", fresh.View().Name);
        Assert.Equal(page.View().Total, fresh.View().Total);
        Assert.Contains("cannot be read", fresh.Act("load", text: "not a roster") ?? "", StringComparison.Ordinal);
    }

    // An Alchemist that has not chosen its element cannot be played.
    private static RosterPage Lookouts()
    {
        var page = Build("Lookouts");
        page.Act("faction", id: "sultanate");
        page.Act("add", id: "yuzbasi");
        page.Act("add", id: "alchemist");
        page.Act("kit", id: "pistol");
        return page;
    }

    [Fact]
    public void TheViewSaysWhetherTheRosterCanBePlayed()
    {
        Assert.True(Build("Plain", ("lieutenant", ["bolt-action-rifle", "standard-armour"])).View().Playable);
        Assert.False(Lookouts().View().Playable);
        Assert.False(new RosterPage().View().Playable);
    }

    [Fact]
    public void AMenuChecksARosterBeforeOfferingIt()
    {
        var good = RosterMatch.PrepareText(Build("Plain", ("lieutenant", ["bolt-action-rifle", "standard-armour"])).Text(), "Plain");
        Assert.Null(good.Problem);
        var bad = RosterMatch.PrepareText(Lookouts().Text(), "Lookouts");
        Assert.Contains("cannot play yet", bad.Problem, StringComparison.Ordinal);
    }

    private static MatchController Controller(InPageServer server) => new(new MatchControllerOptions
    {
        Endpoint = new Uri("inpage://local"),
        Connect = (_, mirror, _) => Task.FromResult(ClientSession.Attach(server.Connect(), mirror)),
        StaleWait = TimeSpan.FromSeconds(5),
        LogLines = 100_000,
    });

    [Fact]
    public async Task TwoSavedRostersArePlayedHotSeatInThePageWithNoServerProcess()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = timeout.Token;
        var one = Build("Iron Line", ("lieutenant", ["pistol", "sword-axe"]), ("yeoman", ["bolt-action-rifle"])).Text();
        var two = Build("Mud Saints", ("lieutenant", ["bolt-action-rifle", "standard-armour"])).Text();
        var maps = ScenarioCatalog.Maps;
        var server = new InPageServer(outbox => new Lobby(ScenarioCatalog.FromContent(), () => new SeededDice(3), outbox,
            maps: maps, rosters: RosterMatches.FromContent(maps)));
        await using var hot = await HotSeat.StartWithRostersAsync(() => Controller(server), one, two, MapChoices.RosterMap("ranged", null), token);

        var started = DateTime.UtcNow;
        // Until Seat Two's roster reaches it, Seat One's copy holds the placeholder setup (its own roster on both sides),
        // so wait until both seats hold the same history, not just until there is a setup.
        bool InStep() => hot.Two.Session?.Mirror is { State.Setup: not null } two && hot.One.Session?.Mirror.Hash == two.Hash;
        while (!InStep() && DateTime.UtcNow - started < TimeSpan.FromSeconds(20))
        {
            await Task.Delay(50, token);
        }
        var setup = hot.One.Session!.Mirror.State.Setup!;
        Assert.True(setup.Models.Length == 3, string.Join("; ", setup.Models.Select(m => $"{m.Id.Value} {m.Profile}")));
        Assert.Equal(-1, setup.Models.Single(m => m.Id.Value == "b1").Profile!.Armour);
        var screen = new PlayScreen(hot);
        screen.Sync();
        Assert.NotNull(screen.View().Scene);
    }

    [Fact]
    public async Task ARosterTheServerRefusesIsSaidInTheSeatsOwnWords()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var server = new InPageServer(outbox => new Lobby(ScenarioCatalog.FromContent(), () => new SeededDice(3), outbox,
            maps: ScenarioCatalog.Maps, rosters: RosterMatches.FromContent(ScenarioCatalog.Maps)));
        var problem = await Assert.ThrowsAsync<LocalServerException>(() =>
            HotSeat.StartWithRostersAsync(() => Controller(server), "{\"nonsense\":true}", "{}", null, timeout.Token));
        Assert.StartsWith("Seat One's roster:", problem.Message, StringComparison.Ordinal);
    }
}
