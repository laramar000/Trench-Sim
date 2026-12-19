using Client.Core;
using Match.Client;
using Match.Server;
using Rules.Core.State;

namespace Client.Tests;

// The match screen's logic (web pivot, P3): a whole hot-seat match played only through PlayScreen's actions and view, as
// a person at the browser would: bar buttons, clicks on the table, keys. Nothing here builds a command itself.
public sealed class PlayScreenTests
{
    private static MatchController Controller(InPageServer server) => new(new MatchControllerOptions
    {
        Endpoint = new Uri("inpage://local"),
        Connect = (_, mirror, _) => Task.FromResult(ClientSession.Attach(server.Connect(), mirror)),
        LogLines = 100_000,
    });

    private sealed class Player(PlayScreen screen, HotSeat hot, InPageServer server, string code, CancellationToken token)
    {
        public int Placed, Moves, Dashes, Attacks, Decisions, Ends, Stalls;
        public readonly HashSet<string> Seen = [];

        public async Task SettleAsync()
        {
            var count = server.Lobby.LogOf(code)!.Count;
            foreach (var session in new[] { hot.One.Session!, hot.Two.Session! })
            {
                await session.WaitForAsync(c => c.Mirror.Events == count || c.IsClosed, token).WaitAsync(TimeSpan.FromSeconds(10), token);
            }
            screen.Sync();
        }

        private async Task<bool> PressAsync(Func<BarItemView, bool> pick)
        {
            var item = screen.View().Bar.Items.FirstOrDefault(i => i.Enabled && pick(i));
            if (item is null)
            {
                return false;
            }
            Seen.Add(item.Kind + ":" + item.Label);
            await screen.PressBarAsync(item.Index);
            await SettleAsync();
            return true;
        }

        // A legal spot for the preview: scan the table in 1" steps and click the first the preview accepts.
        private async Task<bool> ClickLegalSpotAsync(Func<double, double, bool> prefer)
        {
            var scene = screen.View().Scene!;
            for (var pass = 0; pass < 2; pass++)
            {
                for (var x = 1.0; x < scene.Width; x += 1)
                {
                    for (var y = 1.0; y < scene.Depth; y += 1)
                    {
                        if (pass == 0 && !prefer(x, y))
                        {
                            continue;
                        }
                        screen.Hover(x, y);
                        if (screen.View().Preview is { Legal: true })
                        {
                            await screen.ClickAsync(x, y);
                            await SettleAsync();
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        public async Task<bool> StepAsync()
        {
            await SettleAsync();
            var view = screen.View();
            if (view.Ended)
            {
                return false;
            }
            if (view.Mines is not null)
            {
                screen.MineAction("fill");
                await screen.ConfirmAsync();
                await SettleAsync();
                Decisions++;
                return true;
            }
            if (view.Hints.FirstOrDefault(h => h.Decision) is { } hint)
            {
                Decisions++;
                Seen.Add("Hint:" + hint.Label);
                await screen.PressHintAsync(hint.Index);
                await SettleAsync();
                return true;
            }
            if (view.Bar.Items.Any(i => i.Kind == "Decide" && i.Enabled))
            {
                Decisions++;
                return await PressAsync(i => i.Kind == "Decide");
            }
            if (view.Mode == "Place")
            {
                var right = screen.Interaction.Actor is { } actor && screen.Scene!.Find(actor) is null;
                _ = right;
                if (await ClickLegalSpotAsync((x, y) => true))
                {
                    Placed++;
                    return true;
                }
                screen.Cancel();
                return true;
            }
            if (view.Phase.Contains("Deployment", StringComparison.OrdinalIgnoreCase) && view.YourMove)
            {
                if (await PressAsync(i => i.Kind == "Pick"))
                {
                    return true;
                }
                return await PressAsync(i => i.Kind == "Start" && i.Label.StartsWith("Place", StringComparison.Ordinal));
            }
            if (view.Mode is "Move" or "Dash")
            {
                var towardEnemy = screen.Scene!.Models.Where(m => !m.Yours).Select(m => (m.X, m.Y)).FirstOrDefault();
                var me = screen.Scene.Find(screen.Interaction.Actor);
                if (me is not null && await ClickLegalSpotAsync((x, y) => Math.Abs(x - me.X) + Math.Abs(y - me.Y) < 5 && Math.Abs(x - towardEnemy.X) + Math.Abs(y - towardEnemy.Y) < Math.Abs(me.X - towardEnemy.X) + Math.Abs(me.Y - towardEnemy.Y)))
                {
                    if (view.Mode == "Move") { Moves++; } else { Dashes++; }
                    return true;
                }
                screen.Cancel();
                return true;
            }
            if (view.Mode == "Combat")
            {
                var entry = view.Combat.FirstOrDefault(e => e.Enabled);
                if (entry is null)
                {
                    screen.Cancel();
                    return true;
                }
                screen.PickCombat(entry.Index);
                return true;
            }
            if (view.IsTarget)
            {
                var target = view.Targets.FirstOrDefault(t => t.Refusal is null);
                if (target is null)
                {
                    screen.Cancel();
                    return true;
                }
                var shape = screen.Scene!.Models.First(m => m.Id.Value == target.Model);
                await screen.ClickAsync(shape.X, shape.Y);
                if (screen.View().Preview is { Legal: true })
                {
                    await screen.ConfirmAsync();
                    await SettleAsync();
                    Attacks++;
                }
                else
                {
                    screen.Cancel();
                }
                return true;
            }
            if (view.YourMove && view.Activation is null)
            {
                // Choose a unit and open Combat when it has an enemy to attack, else Move toward them.
                await screen.KeyAsync("j");
                screen.ChooseUnit(screen.Selected);
                await screen.KeyAsync("c");
                if (screen.View().Combat.Any(e => e.Enabled))
                {
                    return true;
                }
                screen.Cancel();
                await screen.KeyAsync(Moves % 3 == 2 ? "d" : "m");
                return true;
            }
            if (view.Activation is not null)
            {
                if (view.Bar.Items.Any(i => i.Kind == "Start" && i.Enabled && i.Label.StartsWith("Combat", StringComparison.Ordinal)) && Ends % 2 == 0)
                {
                    await screen.KeyAsync("c");
                    if (screen.View().Combat.Any(e => e.Enabled))
                    {
                        Ends++;
                        return true;
                    }
                    screen.Cancel();
                }
                if (await PressAsync(i => i.Kind == "EndActivation"))
                {
                    Ends++;
                    return true;
                }
            }
            Stalls++;
            return Stalls < 40;
        }
    }

    [Theory]
    [InlineData("melee")]
    [InlineData("ranged")]
    [InlineData("melee-trench-warfare")]
    [InlineData("ranged-towers")]
    public async Task AWholeMatchIsPlayedByClicksAndKeysThroughThePlayScreen(string scenario)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(240));
        var server = new InPageServer(outbox => new Lobby(ScenarioCatalog.FromContent(), () => new Rules.Core.Dice.RandomDice(), outbox, recorder: new LocalRecorder()));
        await using var hot = await HotSeat.StartAsync(() => Controller(server), scenario, null, timeout.Token);
        while (hot.One.Snapshot().Code is null || hot.Two.Snapshot().Seat is null)
        {
            await Task.Delay(5, timeout.Token);
        }
        var screen = new PlayScreen(hot);
        var player = new Player(screen, hot, server, hot.One.Snapshot().Code!, timeout.Token);
        var steps = 0;
        while (steps++ < 4000 && await player.StepAsync())
        {
        }
        var view = screen.View();
        Assert.True(player.Placed >= 6, $"placed {player.Placed}; view {view.Status} mode {view.Mode} stalls {player.Stalls} bar [{string.Join(", ", view.Bar.Items.Select(i => i.Kind + ':' + i.Label + ':' + i.Enabled))}] lines {string.Join(" / ", view.Lines)} pending {view.Pending} activation {view.Activation} seat {view.Seat} yourmove {view.YourMove} feedback {view.Feedback} phase {view.Phase}; seen {string.Join(", ", player.Seen)}");
        Assert.True(player.Moves + player.Dashes >= 1, $"moves {player.Moves}, dashes {player.Dashes}; {view.Status}; {string.Join(" / ", view.Lines)}; seen {string.Join(", ", player.Seen)}");
        Assert.True(player.Attacks >= 1 || scenario == "ranged-towers", $"no attack was made in {scenario}: placed {player.Placed}, moves {player.Moves}, dashes {player.Dashes}, ends {player.Ends}, decisions {player.Decisions}, steps {steps}; {view.Status}");
        Assert.True(view.Ended, $"stopped early at step {steps}: {view.Status} | {view.Phase} | mode {view.Mode} | {string.Join(" / ", view.Lines)} | bar {string.Join(", ", view.Bar.Items.Select(i => i.Label))} | stalls {player.Stalls}");
    }

    // The match screen's furniture (the Godot client's connection icon, unit tab, key sheet and scenario card), as the page reads it.
    [Fact]
    public async Task TheViewCarriesTheConnectionTheUnitTabTheKeySheetAndTheScenarioCard()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var server = new InPageServer(outbox => new Lobby(ScenarioCatalog.FromContent(), () => new Rules.Core.Dice.RandomDice(), outbox, recorder: new LocalRecorder()));
        await using var hot = await HotSeat.StartAsync(() => Controller(server), "melee", null, timeout.Token);
        while (hot.One.Snapshot().Code is null || hot.Two.Snapshot().Seat is null)
        {
            await Task.Delay(5, timeout.Token);
        }
        var screen = new PlayScreen(hot);
        var view = screen.View();
        Assert.Equal(3, view.Link.Bars);
        Assert.Equal("Connected", view.Link.Word);
        Assert.Contains(view.Link.Details, l => l.StartsWith("Server: inpage://", StringComparison.Ordinal));
        Assert.False(string.IsNullOrEmpty(view.Panel.Tab));
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        using var keys = System.Text.Json.JsonDocument.Parse(PlayScreen.KeySheetJson(options));
        Assert.Equal(KeySheet.Groups.Count, keys.RootElement.GetProperty("groups").GetArrayLength());
        using var card = System.Text.Json.JsonDocument.Parse(screen.ScenarioCardJson(options));
        Assert.Equal(ScenarioCard.Title, card.RootElement.GetProperty("title").GetString());
        Assert.True(card.RootElement.GetProperty("lines").GetArrayLength() > 0);
    }
}
