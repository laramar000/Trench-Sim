namespace Roster;

// The shared ducat and Glory limit of a one-off match (U243). Both warbands are held to the same numbers.
// A missing limit is the first-game size: 700 ducats and no Glory.
public sealed record MatchLimit(int Ducats, int Glory)
{
    public static readonly MatchLimit Default = new(700, 0);

    // Raised sizes the builder and the host may pick. 500 is only the Pontifical Task Force list start, not a match size.
    public static readonly int[] DucatSizes = [700, 800, 900, 1000];

    // Glory when the toggle is on. 800/6 is the rulebook's experienced one-off; 900/8 is the former standard still used
    // at events; 700/6 follows the companion's "6 Glory for experienced one-offs"; 1000/10 is a community larger game.
    public static int GloryWhenOn(int ducats) => ducats switch
    {
        700 => 6,
        800 => 6,
        900 => 8,
        1000 => 10,
        _ => 0,
    };

    public static MatchLimit Of(int ducats, bool gloryOn) => new(ducats, gloryOn ? GloryWhenOn(ducats) : 0);

    public static MatchLimit FromWire(int? ducats, int? glory)
    {
        if (ducats is null && glory is null)
        {
            return Default;
        }
        return new(ducats ?? Default.Ducats, glory ?? 0);
    }

    public string? WireProblem()
    {
        if (!DucatSizes.Contains(Ducats))
        {
            return $"A match is played at {string.Join(", ", DucatSizes)} ducats.";
        }
        if (Glory != 0 && Glory != GloryWhenOn(Ducats))
        {
            return $"Glory for a {Ducats}-ducat match is 0 or {GloryWhenOn(Ducats)}.";
        }
        return null;
    }

    public string? Over(int ducats, int glory)
    {
        if (ducats > Ducats)
        {
            return $"the warband costs {ducats} ducats, {ducats - Ducats} more than this match's {Ducats}";
        }
        if (glory > Glory)
        {
            return $"the warband costs {glory} Glory Points, {glory - Glory} more than this match's {Glory}";
        }
        return null;
    }

    public string Words => Glory > 0 ? $"{Ducats} ducats and {Glory} Glory" : $"{Ducats} ducats, no Glory";
}
