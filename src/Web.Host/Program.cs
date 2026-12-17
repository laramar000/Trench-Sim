using System.Runtime.InteropServices.JavaScript;
using Sim;

// P0 spike host (docs/web.md): the rules engine inside WebAssembly. Only the facade the spike needs so far.
Console.WriteLine("Web.Host ready");

public static partial class Host
{
    // Runs seeds from..to on the warband file's text; one "seed hash commands" line per seed.
    [JSExport]
    public static string RunSeeds(string warbandJson, int from, int to)
    {
        var warbands = Content.Parse(warbandJson);
        var lines = new List<string>();
        for (var seed = from; seed <= to; seed++)
        {
            var result = Runner.Run(seed, warbands);
            lines.Add($"{seed} {result.FinalHash}");
        }
        return string.Join('\n', lines);
    }
}
