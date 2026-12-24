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
        Gear.Barricade => "Winged Barricade",
        Gear.Altar => "Golden Calf Altar",
        Gear.Charges => "Explosive Charges",
        Gear.EyeOfGod => "Eye of God",
        Gear.SecretPaths => "Secret Paths",
        Gear.Maps => "Cartography",
        Gear.Wheel => "Broken on the Wheel",
        Gear.Drags => "Mercy Dog",
        Gear.Portal or Gear.PortalPull => "Goetic Portal",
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
        Gear.Barricade or Gear.Altar => $"sets up its {Name(e.What)} at {e.At}",
        Gear.Charges => e.Terrain is { } piece ? $"plants its Explosive Charges in {piece}" : "secretly plants its Explosive Charges",
        Gear.EyeOfGod => "rolls again (Eye of God)",
        Gear.SecretPaths => $"enters by its Secret Paths at {e.At}",
        Gear.Maps => $"gives {e.Target} INFILTRATOR (Cartography)",
        Gear.Wheel => $"has {e.Target} Broken on its Wheel",
        Gear.Drags => $"drags {e.Moved} along to {e.At}",
        Gear.Portal => $"steps through its Goetic Portal to {e.At}",
        Gear.PortalPull => $"drags {e.Moved} through the portal to {e.At}",
        Gear.MountainBow => $"appears at {e.At} beside its target (Bow of the Mountain)",
        _ => $"uses {Name(e.What)}{(e.Target is { } t ? $" on {t}" : "")}",
    };

    // What the player is asked.
    public static string Question(Gear what) => what switch
    {
        Gear.IronMaiden => "shut a Wretched in the Iron Maiden (it leaves the warband), or keep it",
        Gear.Parasites => "move the model it hit up to 3\" in a straight line, or leave it",
        Gear.Barricade or Gear.Altar => $"set up the {Name(what)}, or not",
        Gear.Charges => "plant the Explosive Charges in a terrain piece, or not",
        Gear.EyeOfGod => "roll the failed roll again, or keep it",
        Gear.SecretPaths => "enter at any battlefield edge more than 8\" from enemies, or wait",
        Gear.Maps => "give a model INFILTRATOR (Cartography), or not",
        Gear.Wheel => "break a model on the Wheel (it leaves the warband), or keep it",
        Gear.Drags => "set down the friend it drags, or leave it behind",
        Gear.Portal => "reappear within 6\", or stay",
        Gear.PortalPull => "take that enemy with it, or leave it",
        Gear.MountainBow => "redeploy the archer within 1\" of the model it hit, or stay",
        _ => $"use {Name(what)}, or not",
    };

    // A button's words for an answer: the target's name or tag, or the point, is put after it by the client.
    public static string Button(Gear what) => what switch
    {
        Gear.IronMaiden => "Crush",
        Gear.Parasites => "Move it",
        Gear.MountainBow => "Leap",
        Gear.EyeOfGod => "Roll again",
        Gear.SecretPaths => "Enter",
        Gear.Maps => "INFILTRATOR",
        Gear.Wheel => "Break",
        Gear.Drags => "Set down",
        Gear.Portal => "Reappear",
        Gear.PortalPull => "Take it",
        Gear.Barricade => "Barricade",
        Gear.Altar => "Altar",
        Gear.Charges => "Charges in",
        _ => Name(what),
    };

    public static string Decline(Gear what) => what switch
    {
        Gear.Parasites or Gear.PortalPull => "Leave it",
        Gear.MountainBow or Gear.Portal => "Stay",
        Gear.EyeOfGod => "Keep the roll",
        Gear.SecretPaths => "Wait",
        Gear.Maps => "No more",
        Gear.Wheel => "Nobody",
        Gear.Drags => "Leave it",
        _ => $"No {Name(what)}",
    };

    // What an answer does, for the button's tip.
    public static string Tip(Gear what, string target) => what switch
    {
        Gear.EyeOfGod => "A 1 on any die fails and takes it Down.",
        Gear.Wheel => $"{target} is removed from the warband. Until it first goes Out of Action the walker has Armour 0 and no TOUGH, Down is a Minor Hit, and that Out of Action is No Effect.",
        Gear.IronMaiden => $"{target} is removed from the warband; the flail gains IGNORE ARMOUR and gives 1 SIN MARKER for each Success with it.",
        Gear.Charges => "Only you know which. Set off in this model's activation: SHRAPNEL on every model on or touching the piece, which is removed.",
        _ => "",
    };

    // What UseRite did with battlekit, after the model's name; its button and tip.
    public static string? Rite(RiteUsed e) => e.Rite switch
    {
        Rites.PlaceAltar => "sets down its Golden Calf Altar",
        Rites.Detonate => $"sets off its Explosive Charges: {e.Terrain} is brought down",
        Rites.Drag => $"takes hold of {e.Target}",
        Rites.Together => $"goes together with {e.Target}",
        Rites.Shove => $"pushes {e.Target} to {e.Pushed}{(e.Slammed ? ", into the terrain behind it" : "")}",
        _ => null,
    };

    public static (string Label, string Tip)? RiteButton(Rites rite) => rite switch
    {
        Rites.PlaceAltar => ("Place Altar", "It stands on its own within 1\"; the ground within 3\" of it stays Difficult for enemies."),
        Rites.Detonate => ("Set off charges", "SHRAPNEL on every model on or touching the piece, which is removed."),
        Rites.Drag => ("Drag", "It Moves at half Movement and brings that Down friend along."),
        Rites.Together => ("Together", "It activates straight after this activation, before the opponent."),
        Rites.Shove => ("Push", "Its Move: straight into that enemy, which is driven on as far as its Movement goes; an Injury Roll if terrain stops it."),
        _ => null,
    };

    // The ACTIONs that battlekit and abilities give: name, verb in the log, the roll's two verdicts and the button's tip.
    public sealed record ActionWords(string Name, string Verb, string Pass, string Fail, string Tip);

    public static ActionWords? Action(SelfActionKind action) => action switch
    {
        SelfActionKind.Torture => new("Torture", "TORTURES", "TAKEN DOWN", "ENDURES", "Success Roll instead of a Fight: it is taken Down and this model gains 1 Sin Marker."),
        SelfActionKind.TriggerMine => new("Trigger Mine", "TRIGGERS ITS MINE", "DETONATES", "MISFIRES", "Risky roll at +1 DICE: a SHRAPNEL hit on every model within 3\" it can see; this model goes Out of Action."),
        SelfActionKind.SacramentHit => new("Sacrament: +1 DICE", "BLESSES A GUN", "BLESSED", "NO BLESSING", "Risky roll: +1 DICE to its Ranged Attacks until its next activation ends."),
        SelfActionKind.SacramentBurst => new("Sacrament: BLAST", "BLESSES A GUN", "BLESSED", "NO BLESSING", "Risky roll: BLAST 2\" and SHRAPNEL on its Ranged Attacks until its next activation ends."),
        SelfActionKind.SacramentWound => new("Sacrament: +1 INJURY", "BLESSES A GUN", "BLESSED", "NO BLESSING", "Risky roll: +1 INJURY DICE to its Ranged Attacks until its next activation ends."),
        SelfActionKind.Medicine => new("Staunch", "TREATS", "TREATED", "NO HELP", "Success Roll at +1 DICE: 2 Blood Markers come off it."),
        SelfActionKind.Cure => new("Cure", "TREATS", "CURED", "NO HELP", "Success Roll at +1 DICE: 1 Infection Marker comes off it."),
        SelfActionKind.Revive => new("Revive", "TREATS", "STANDS UP", "NO HELP", "Success Roll at +1 DICE: it stands up."),
        SelfActionKind.VoiceOfGod => new("Voice of God", "COMMANDS", "OBEYED", "UNHEARD", "Risky roll: this activation ends and that model activates at once."),
        SelfActionKind.GoeticPortal => new("Goetic Portal", "OPENS A PORTAL", "OPENS", "STAYS SHUT", "Risky roll at +1 DICE: it reappears within 6\" and may take one enemy within 1\" on a small base with it."),
        SelfActionKind.SetBarricade => new("Combat Deployment", "SETS UP ITS BARRICADE", "READY", "FAILS", "Risky roll at +2 DICE: its Winged Barricade is set up within 1\"."),
        _ => null,
    };

    // What a Success did.
    public static string? Done(SelfActionRolled rolled) => rolled.Action switch
    {
        SelfActionKind.Torture => $"{rolled.Target} is taken Down; {rolled.Model} gains 1 Sin Marker",
        SelfActionKind.SetBarricade => "the barricade goes up",
        SelfActionKind.SacramentHit => $"{rolled.Target} has +1 DICE to its Ranged Attacks",
        SelfActionKind.SacramentBurst => $"{rolled.Target}'s Ranged Attacks have BLAST 2\" and SHRAPNEL",
        SelfActionKind.SacramentWound => $"{rolled.Target} has +1 INJURY DICE to its Ranged Attacks",
        SelfActionKind.Medicine => $"2 Blood Markers off {rolled.Target}",
        SelfActionKind.Cure => $"1 Infection Marker off {rolled.Target}",
        SelfActionKind.Revive => $"{rolled.Target} stands up",
        SelfActionKind.VoiceOfGod => $"{rolled.Target} activates at once",
        SelfActionKind.GoeticPortal => "the portal opens",
        SelfActionKind.TriggerMine => "the Sarcophagus Mine detonates",
        _ => null,
    };
}
