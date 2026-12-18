namespace TestCenter;

// Menu option W (web pivot, docs/web.md): the browser build of the match host. Publishes src/Web.Host as WebAssembly and
// runs tools/web/host-smoke.mjs in Node: the server's Lobby in the page, a whole hot-seat match through the client's own
// HotSeat and MatchController, and the unsigned local record replaying. Needs Node and the wasm-tools workload
// (dotnet workload install wasm-tools); without them it says what is missing and runs nothing.
public static class WebCheck
{
    public static async Task<int> Run(Setup setup)
    {
        var report = setup.NewReport("Browser host check", "web");
        setup.StopLeftovers(report);
        if (await setup.DotNet(report) is null)
        {
            report.Missed("Browser host", "not started: see above");
            return report.Finish();
        }

        const string Name = "Browser host (WebAssembly)";
        (int? Exit, List<string> Lines) workloads;
        (int? Exit, List<string> Lines) node;
        try
        {
            workloads = await setup.Processes.Run("workload-list", "dotnet", ["workload", "list"], report.Logs, 120);
            node = await setup.Processes.Run("node-version", "node", ["--version"], report.Logs, 30);
        }
        catch (FriendlyException)
        {
            report.Missed(Name, "needs Node.js (https://nodejs.org) and: dotnet workload install wasm-tools");
            return report.Finish();
        }
        if (!workloads.Lines.Any(l => l.Contains("wasm-tools", StringComparison.Ordinal)))
        {
            report.Missed(Name, "needs the workload: dotnet workload install wasm-tools");
            return report.Finish();
        }
        if (node.Exit != 0)
        {
            report.Missed(Name, "needs Node.js (https://nodejs.org)");
            return report.Finish();
        }

        var published = Path.Combine(report.Logs, "web-publish");
        Console.WriteLine();
        Console.WriteLine("  > Publishing the browser host (a few minutes the first time)…");
        var (publish, _) = await setup.Processes.Run("web-publish", "dotnet",
            ["publish", Path.Combine(setup.Repository, "src", "Web.Host", "Web.Host.csproj"), "-c", "Release", "-o", published,
                "-nodeReuse:false", "-p:UseSharedCompilation=false"], report.Logs, 1800);
        report.Check("Publish the browser host", publish == 0, publish is null ? "did not finish in 30 minutes" : $"exit {publish}");
        if (publish != 0)
        {
            report.Missed("Browser host smoke test", "not run because the publish failed");
            return report.Finish();
        }

        Console.WriteLine("  > Running the host in Node: a hot-seat match played to the end, then its record replayed…");
        var (smoke, lines) = await setup.Processes.Run("web-smoke", "node",
            [Path.Combine(setup.Repository, "tools", "web", "host-smoke.mjs"), published, Path.Combine(setup.Repository, "content")], report.Logs, 600);
        var failed = lines.Count(l => l.StartsWith("FAIL", StringComparison.Ordinal));
        var passed = lines.Count(l => l.StartsWith("PASS", StringComparison.Ordinal));
        report.Check("Browser host smoke test", smoke == 0 && failed == 0 && passed > 0,
            smoke is null ? "did not finish in 10 minutes" : $"{passed} passed, {failed} failed");
        return report.Finish();
    }
}
