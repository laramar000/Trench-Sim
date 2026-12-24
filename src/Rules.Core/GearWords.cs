using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;

namespace Rules.Core;

// The words for GearTested, for the console and the log.
public static class GearWords
{
    public static string Name(Gear what) => what switch
    {
        Gear.BirdHeld => "Homunculus Bird",
        Gear.GreedFells => "Standard of Greed",
        _ => what.ToString(),
    };

    // What a GearTested came to.
    public static string Result(Gear what, bool passed) => what switch
    {
        Gear.BirdHeld => passed ? "it gets away" : "it cannot Retreat",
        Gear.GreedFells => passed ? "it keeps its feet" : "it is taken Down",
        _ => passed ? "passed" : "failed",
    };

    public static (string Pass, string Fail) Verdicts(Gear what) => what switch
    {
        Gear.BirdHeld => ("GETS AWAY", "HELD"),
        Gear.GreedFells => ("STANDS", "DOWN"),
        _ => ("PASSED", "FAILED"),
    };

    public static string Text(GearTested e) =>
        $"{Name(e.What)}: {e.Model} {(e.Check.Risky ? "Risky" : "Success")} roll {e.Check.Dice.Total}: {e.Check.Outcome} ({Result(e.What, e.Check.Outcome != SuccessOutcome.Failure)})";
}
