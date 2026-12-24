using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;

namespace Rules.Core;

// The words for GearTested, GearUsed and the questions behind them, for the console, the log and the client's buttons.
public static class GearWords
{
    public static string Name(Gear what) => what switch
    {
        Gear.BirdHeld => "Homunculus Bird",
        Gear.GreedFells => "Standard of Greed",
        Gear.IronMaiden => "Iron Maiden",
        Gear.Parasites => "Parasite Grenades",
        Gear.MountainBow => "Bow of the Mountain",
        Gear.PlagueShield => "Plague Shield",
        _ => what.ToString(),
    };

    // What a GearTested came to.
    public static string Result(Gear what, bool passed) => what switch
    {
        Gear.BirdHeld => passed ? "it gets away" : "it cannot Retreat",
        Gear.GreedFells => passed ? "it keeps its feet" : "it is taken Down",
        Gear.PlagueShield => passed ? "-2 DICE on the shot, a Critical Success stops it" : "the shot goes on",
        _ => passed ? "passed" : "failed",
    };

    public static (string Pass, string Fail) Verdicts(Gear what) => what switch
    {
        Gear.BirdHeld => ("GETS AWAY", "HELD"),
        Gear.GreedFells => ("STANDS", "DOWN"),
        Gear.PlagueShield => ("SHIELDED", "SHIELD FAILS"),
        _ => ("PASSED", "FAILED"),
    };

    public static string Text(GearTested e) =>
        $"{Name(e.What)}: {e.Model} {(e.Check.Risky ? "Risky" : "Success")} roll {e.Check.Dice.Total}: {e.Check.Outcome} ({Result(e.What, e.Check.Outcome != SuccessOutcome.Failure)})";

    // What happened, after the model's name.
    public static string Did(GearUsed e) => !e.Use ? $"does not use {Name(e.What)}" : e.What switch
    {
        Gear.IronMaiden => $"shuts {e.Target} in its Iron Maiden: IGNORE ARMOUR, and 1 SIN MARKER for each Success with it",
        Gear.Parasites => $"moves {e.Moved} from {e.From} to {e.At} (Parasite Grenades)",
        Gear.MountainBow => $"appears at {e.At} beside its target (Bow of the Mountain)",
        _ => $"uses {Name(e.What)}{(e.Target is { } t ? $" on {t}" : "")}",
    };

    // What the player is asked.
    public static string Question(Gear what) => what switch
    {
        Gear.IronMaiden => "shut a Wretched in the Iron Maiden (it leaves the warband), or keep it",
        Gear.Parasites => "move the model it hit up to 3\" in a straight line, or leave it",
        Gear.MountainBow => "redeploy the archer within 1\" of the model it hit, or stay",
        _ => $"use {Name(what)}, or not",
    };

    // A button's words for an answer: the target's name or tag, or the point, is put after it by the client.
    public static string Button(Gear what) => what switch
    {
        Gear.IronMaiden => "Crush",
        Gear.Parasites => "Move it",
        Gear.MountainBow => "Leap",
        _ => Name(what),
    };

    public static string Decline(Gear what) => what switch
    {
        Gear.Parasites => "Leave it",
        Gear.MountainBow => "Stay",
        _ => $"No {Name(what)}",
    };

    // What an answer does, for the button's tip.
    public static string Tip(Gear what, string target) => what switch
    {
        Gear.IronMaiden => $"{target} is removed from the warband; the flail gains IGNORE ARMOUR and gives 1 SIN MARKER for each Success with it.",
        _ => "",
    };

    // The ACTIONs that battlekit and abilities give: name, verb in the log, the roll's two verdicts and the button's tip.
    public sealed record ActionWords(string Name, string Verb, string Pass, string Fail, string Tip);

    public static ActionWords? Action(SelfActionKind action) => action switch
    {
        SelfActionKind.Torture => new("Torture", "TORTURES", "TAKEN DOWN", "ENDURES", "Success Roll instead of a Fight: it is taken Down and this model gains 1 Sin Marker."),
        SelfActionKind.TriggerMine => new("Trigger Mine", "TRIGGERS ITS MINE", "DETONATES", "MISFIRES", "Risky roll at +1 DICE: a SHRAPNEL hit on every model within 3\" it can see; this model goes Out of Action."),
        _ => null,
    };

    // What a Success did.
    public static string? Done(SelfActionRolled rolled) => rolled.Action switch
    {
        SelfActionKind.Torture => $"{rolled.Target} is taken Down; {rolled.Model} gains 1 Sin Marker",
        SelfActionKind.TriggerMine => "the Sarcophagus Mine detonates",
        _ => null,
    };
}
