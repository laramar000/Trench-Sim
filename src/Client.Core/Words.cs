using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.State;

namespace Client.Core;

// Plain words for the rules' enums, so the screen never shows a raw identifier where a player needs to read it.
public static class Words
{
    public static string Seat(Seat seat) => seat == Rules.Core.State.Seat.One ? "Seat One" : "Seat Two";

    // A letter that tells the seats apart without colour (accessibility: never colour alone).
    public static string SeatLetter(Seat seat) => seat == Rules.Core.State.Seat.One ? "A" : "B";

    public static string Phase(Phase phase) => phase switch
    {
        Rules.Core.State.Phase.None => "no match yet",
        Rules.Core.State.Phase.PreGame => "before the game",
        Rules.Core.State.Phase.Deployment => "Deployment",
        Rules.Core.State.Phase.Initiative => "Initiative",
        Rules.Core.State.Phase.Activation => "Activation",
        Rules.Core.State.Phase.Morale => "Morale",
        Rules.Core.State.Phase.Ended => "ended",
        _ => phase.ToString(),
    };

    public static string Status(ModelStatus status) => status switch
    {
        ModelStatus.Standing => "Standing",
        ModelStatus.Down => "Down",
        ModelStatus.OutOfAction => "Out of action",
        _ => status.ToString(),
    };

    public static string Decision(DecisionKind kind) => kind switch
    {
        DecisionKind.ChooseDeploymentZone => "choose a deployment zone",
        DecisionKind.ChooseAttacker => "choose who attacks",
        DecisionKind.ChooseFirstActivation => "choose who activates first",
        DecisionKind.ChooseMoraleOrder => "choose which warband takes its Morale Check first",
        DecisionKind.FailedMorale => "answer your failed Morale Check",
        DecisionKind.SpendMarkersOnSuccessRoll => "spend Blood Markers against the Success Roll, or none",
        DecisionKind.SpendMarkersOnInjuryRoll => "spend Blood Markers for the Injury Roll, or none",
        DecisionKind.FreeFight => "attack the retreating model with each engaged model, or decline",
        DecisionKind.ChooseFriendlyTarget => "choose which of its own models the shot hits",
        DecisionKind.LayMines => $"set up the {Rules.Core.Geometry.Mines.Count} Mine Markers and secretly pick the duds",
        DecisionKind.ChooseScatterPoint => "choose where the missed attack scatters to",
        DecisionKind.UseTalisman => "use a Talisman so the activation goes on, or let it end",
        DecisionKind.CarryOnCharge => "carry the charge on round the target to within 1\" of another enemy, or stop in contact",
        DecisionKind.Bodyguard => "have a Bodyguard within 1\" take the hit, or not",
        DecisionKind.SpendBlessings => "spend Blessing Markers on the roll, or none",
        DecisionKind.Perversion => "take Sin Markers off the demon instead of placing Blood Markers, or place them",
        DecisionKind.CastSpell => "cast the spell before the roll or Retreat, or not",
        DecisionKind.SerpentMoon => "cast Blessing of the Serpent Moon before the Injury Roll, or not",
        DecisionKind.FiendOrder => "order the Chain Fiend to Fight, Move, Shoot or be sacrificed",
        DecisionKind.TimeSlip => "slip the model through time to within 6\", or stay",
        DecisionKind.VanishTo => "choose where the model reappears (within 24\", more than 1\" from enemies)",
        DecisionKind.OracleCloak => "cast Oracle Beast Cloak (3 Sin) so the Injury Roll is No Effect, or keep the roll",
        DecisionKind.PlaceTerrain => "place a piece of terrain",
        DecisionKind.PlaceCrater => "place a Crater Marker (not in a deployment zone, 2\" from terrain and models)",
        DecisionKind.Gear => "answer what the battlekit asks",
        DecisionKind.PlaceShrine => "set up the Field Shrine wholly within your deployment zone, or not at all",
        DecisionKind.ForbiddenPleasures => "pick a friend without DEMONIC to start with 3 Blood Markers (Forbidden Pleasures)",
        DecisionKind.TooProud => "cast Too Proud to Fall (2 Sin) to stay standing, or be taken Down",
        DecisionKind.TopPriority => "secretly pick a Top Priority Objective",
        DecisionKind.HuntPicks => "secretly name your Marks and your Asset",
        DecisionKind.PlaceCache => "place a Supply Cache (click a legal spot on the battlefield)",
        DecisionKind.Reinforce => "set up a reinforcement touching the battlefield edge in your zone",
        DecisionKind.SplitTarget => "split through time: name a second target for the charge, or charge as normal",
        DecisionKind.SplitPlace => "choose where the Temporal Assassin reappears, within 1\" of its second target",
        DecisionKind.DivingCharge => "make the charge a Diving Charge (a Risky roll instead of the Fall), or just jump down",
        DecisionKind.Burst => "detonate now that an enemy ended a move within 3\", or hold",
        DecisionKind.ClawMove => "move the model up to 3\" with its Abyssal Claws (no free strikes), or stay",
        DecisionKind.PuppetMove => "choose where the Puppet Master moves the model, in a straight line",
        _ => kind.ToString(),
    };

    // The same, saying what battlekit asks (U209).
    public static string Decision(MatchState state, DecisionKind kind) =>
        kind == DecisionKind.Gear && TurnSequence.GearAsked(state) is { } asked ? GearWords.Question(asked.What) : Decision(kind);

    public static string Outcome(MatchOutcome outcome, Seat? mine)
    {
        var result = outcome.Winner is not { } winner ? "Draw"
            : mine is null ? $"{Seat(winner)} won"
            : winner == mine ? "You won" : "You lost";
        return $"{result}: {Reason(outcome.Reason)}.";
    }

    // Why the match ended, in words ("victory points after the final turn").
    public static string Reason(OutcomeReason reason) => reason switch
    {
        OutcomeReason.OpponentFled => "a warband fled",
        OutcomeReason.FinalTurnComplete => "the final turn ended",
        OutcomeReason.AllEnemiesOutOfAction => "every enemy model is out of action",
        OutcomeReason.VictoryPoints => "victory points after the final turn",
        _ => reason.ToString(),
    };

    // What a model is rolling for, after its name: "Runner (b2) shoots → Rifleman (a1), -1 dice".
    public static string Rolling(RollStage stage) => stage switch
    {
        RollStage.DashRoll or RollStage.DashMove => "dashes",
        RollStage.ShotRoll or RollStage.TargetRoll or RollStage.TargetChoice or RollStage.Blast or RollStage.Scatter => "shoots",
        RollStage.InjuryRoll => "rolls the Injury",
        RollStage.ChargeRoll or RollStage.ChargeMove or RollStage.ChargeCarryOn or RollStage.HatredRoll => "charges",
        RollStage.DiveRoll => "dives",
        RollStage.FightRoll => "fights",
        RollStage.ClimbRoll or RollStage.ClimbMove or RollStage.ClimbStop => "climbs",
        RollStage.TreatRoll => "treats",
        _ => "rolls",
    };

    public static string MoraleChoice(MoraleFailureChoice choice) => choice switch
    {
        MoraleFailureChoice.BecomeShaken => "Become Shaken",
        MoraleFailureChoice.SoundRetreat => "Sound Retreat (the warband flees)",
        _ => choice.ToString(),
    };

    public static string Actions(ActionsTaken taken)
    {
        var done = Enum.GetValues<ActionsTaken>().Where(a => a != ActionsTaken.None && taken.HasFlag(a)).Select(a => a switch
        {
            // Roster stage R6e (U121): the two names that are not one word.
            ActionsTaken.Orthodoxy => "Enforced Orthodoxy",
            ActionsTaken.LayingOnHands => "Laying on of Hands",
            ActionsTaken.Mend => "Mend",
            ActionsTaken.SpeakBlessing => "Speak a Blessing",
            ActionsTaken.GodIsWithUs => "God is With Us!",
            ActionsTaken.Arise => "Arise and be Healed!",
            ActionsTaken.AwaySerpents => "Away, Serpents!",
            ActionsTaken.GoeticGaze => "Goetic Gaze",
            ActionsTaken.BlessedPsalm => "Blessed Psalm",
            ActionsTaken.BreakVessel => "Sin Vessel",
            ActionsTaken.Word => "its own attack ACTION",
            ActionsTaken.TriggerMine => "Trigger Mine",
            ActionsTaken.SetBarricade => "Combat Deployment",
            ActionsTaken.PlaceAltar => "Place Altar",
            ActionsTaken.SetOff => "Explosive Charges",
            ActionsTaken.Sacrament => "Ammunition Sacrament",
            ActionsTaken.VoiceOfGod => "Voice of God",
            ActionsTaken.GoeticPortal => "Goetic Portal",
            ActionsTaken.FoughtFirst => "Fight (first weapon)",
            ActionsTaken.FoughtSecond => "Fight (second weapon)",
            _ => a.ToString(),
        }).ToList();
        return done.Count == 0 ? "nothing yet" : string.Join(", ", done);
    }

    // Rules 1.1 (U204): what UseRite did.
    public static string Rite(Rules.Core.Events.RiteUsed used) => used.Rite switch
    {
        Rites.BlessedPsalm => $"gives a Blessing Marker to {used.Target}",
        Rites.BreakVessel => "breaks its Sin Vessel: 2 Sin Markers",
        Rites.WindAmulet => "uses its Wind Amulet: +3\" Movement",
        Rites.HoldFire => $"calls Hold Your Fire!: {used.Target} must activate next",
        Rites.Overdrive => "makes ready to fire its weapon harder",
        Rites.SelfSacrifice => "takes 1 Blood Marker to infect the model it hit",
        _ => Rules.Core.GearWords.Rite(used) ?? "fires up its Holy Diesel Engine",
    };

    // From Below (U192): the sample ACTIONS.
    public static string Sample(SampleKind kind, string? other, int count) => kind switch
    {
        SampleKind.Take => "Take Sample",
        SampleKind.Give => $"Give {count} to {other}",
        SampleKind.Collect => $"Take {count} from {other}",
        SampleKind.Steal => $"Steal {count} from {other}",
        _ => $"Secure {count}",
    };

    public static string SampleTip(SampleKind kind) => kind switch
    {
        SampleKind.Take => "An ACTION, no roll: take a sample from the pit or the ground.",
        SampleKind.Secure => "An ACTION, no roll: 1 VP for each sample.",
        _ => "An ACTION, no roll: samples change hands.",
    };

    public static string Sampled(SampleKind kind, ModelId? target, int count) => kind switch
    {
        SampleKind.Take => count == 1 ? "takes a sample" : $"takes {count} samples",
        SampleKind.Give => $"gives {count} to {target}",
        SampleKind.Collect => $"takes {count} from {target}",
        SampleKind.Steal => $"steals {count} from {target}",
        _ => $"secures {count}",
    };

    // Roster stage R6b/R6e (U118, U121): the ACTIONS of TakeSelfAction, for the log, the dice popup and the notes.
    public static string SelfAction(SelfActionKind action) => action switch
    {
        SelfActionKind.Aim => "Aim",
        SelfActionKind.Fortify => "Fortify",
        SelfActionKind.EnforcedOrthodoxy => "Enforced Orthodoxy",
        SelfActionKind.Hide => "Hide",
        SelfActionKind.Ram => "Living Battering Ram",
        SelfActionKind.SetMine => "Set Mine",
        SelfActionKind.Defuse => "Defuse Mine",
        SelfActionKind.PuppetMaster => "Puppet Master",
        SelfActionKind.Loudspeakers => "Loudspeakers",
        SelfActionKind.ElementFire => "Elemental Change to FIRE",
        SelfActionKind.ElementGas => "Elemental Change to GAS",
        SelfActionKind.ElementShrapnel => "Elemental Change to SHRAPNEL",
        SelfActionKind.Mend => "Mend (Al-inbiq Kit)",
        SelfActionKind.ClaimRelic => "Claim Reliquary",
        SelfActionKind.UnlockWagon => "Unlock Wagon",
        SelfActionKind.DrawSupplies => "Draw Supplies",
        SelfActionKind.SpeakBlessing => "Speak a Blessing",
        SelfActionKind.GodIsWithUs => "God is With Us!",
        SelfActionKind.Arise => "Arise and be Healed!",
        SelfActionKind.AwaySerpents => "Away, Serpents!",
        SelfActionKind.GoeticGaze => "Goetic Gaze",
        _ => GearWords.Action(action)?.Name ?? "Laying on of Hands",
    };

    public static string SelfActionWithArticle(SelfActionKind action) => action switch
    {
        SelfActionKind.Aim => "an Aim",
        SelfActionKind.Arise or SelfActionKind.AwaySerpents => $"an {SelfAction(action)}",
        SelfActionKind.EnforcedOrthodoxy => "an Enforced Orthodoxy",
        SelfActionKind.ElementFire or SelfActionKind.ElementGas or SelfActionKind.ElementShrapnel => $"an {SelfAction(action)}",
        SelfActionKind.UnlockWagon => "an Unlock Wagon",
        _ => $"a {SelfAction(action)}",
    };

    public static string SelfActionVerb(SelfActionKind action) => action switch
    {
        SelfActionKind.Aim => "AIMS",
        SelfActionKind.Fortify => "FORTIFIES",
        SelfActionKind.EnforcedOrthodoxy => "ENFORCES ORTHODOXY",
        SelfActionKind.Hide => "HIDES",
        SelfActionKind.Ram => "RAMS",
        SelfActionKind.SetMine => "SETS A MINE",
        SelfActionKind.Defuse => "DEFUSES",
        SelfActionKind.PuppetMaster => "PULLS THE STRINGS",
        SelfActionKind.Loudspeakers => "CALLS THE FAITHFUL",
        SelfActionKind.ElementFire or SelfActionKind.ElementGas or SelfActionKind.ElementShrapnel => "CHANGES ITS ELEMENT",
        SelfActionKind.Mend => "MENDS",
        SelfActionKind.ClaimRelic => "CLAIMS",
        SelfActionKind.UnlockWagon => "UNLOCKS",
        SelfActionKind.DrawSupplies => "DRAWS",
        SelfActionKind.SpeakBlessing or SelfActionKind.GodIsWithUs => "BLESSES",
        SelfActionKind.Arise => "HEALS",
        SelfActionKind.AwaySerpents => "REBUKES",
        SelfActionKind.GoeticGaze => "GAZES",
        _ => GearWords.Action(action)?.Verb ?? "LAYS ON HANDS",
    };

    public static (string Pass, string Fail) SelfActionVerdicts(SelfActionKind action) => action switch
    {
        SelfActionKind.Aim => ("AIMED", "AIM FAILED"),
        SelfActionKind.Fortify => ("FORTIFIED", "FORTIFY FAILED"),
        SelfActionKind.EnforcedOrthodoxy => ("ORTHODOXY ENFORCED", "ORTHODOXY FAILED"),
        SelfActionKind.Hide => ("HIDDEN", "HIDE FAILED"),
        SelfActionKind.Ram => ("KNOCKED DOWN", "STANDS FIRM"),
        SelfActionKind.SetMine => ("MINED", "MINE FAILED"),
        SelfActionKind.Defuse => ("DEFUSED", "DEFUSE FAILED"),
        SelfActionKind.PuppetMaster => ("STRINGS PULLED", "STRINGS SNAP"),
        SelfActionKind.Loudspeakers => ("THE FAITHFUL ANSWER", "UNHEARD"),
        SelfActionKind.ElementFire => ("NOW FIRE", "ELEMENT UNCHANGED"),
        SelfActionKind.ElementGas => ("NOW GAS", "ELEMENT UNCHANGED"),
        SelfActionKind.ElementShrapnel => ("NOW SHRAPNEL", "ELEMENT UNCHANGED"),
        SelfActionKind.Mend => ("MENDED", "MEND FAILED"),
        SelfActionKind.ClaimRelic => ("CLAIMED", "CLAIM FAILED"),
        SelfActionKind.UnlockWagon => ("UNLOCKED", "STILL LOCKED"),
        SelfActionKind.DrawSupplies => ("SUPPLIES DRAWN", "DRAW FAILED"),
        SelfActionKind.SpeakBlessing or SelfActionKind.GodIsWithUs => ("BLESSED", "UNHEARD"),
        SelfActionKind.Arise => ("HEALED", "UNHEARD"),
        SelfActionKind.AwaySerpents => ("CAST DOWN", "STANDS FIRM"),
        SelfActionKind.GoeticGaze => ("BLEEDS", "LOOKS AWAY"),
        _ => GearWords.Action(action) is { } words ? (words.Pass, words.Fail) : ("HANDS LAID", "HANDS FAILED"),
    };

    // Hide ACTION (U126): what hiding does.
    public const string HideResult = "enemies cannot shoot at it or charge it until it moves, charges, retreats or shoots, or an enemy comes within 1.5\" (a BLAST still catches it)";

    // Rules 1.1 (U146): what a Set Mine or a Defuse Mine does.
    public const string MineSet = "the terrain piece it touches is MINED";
    public const string MineDefused = "the terrain piece it touches is no longer MINED";

    // What a successful roll did.
    public static string SelfActionResult(Rules.Core.Events.SelfActionRolled rolled) => rolled.Action switch
    {
        SelfActionKind.Aim => "its Ranged Attacks get +2 DICE this activation",
        SelfActionKind.Fortify => "it has COVER until it moves",
        SelfActionKind.ElementFire or SelfActionKind.ElementGas or SelfActionKind.ElementShrapnel => $"its weapons are {SelfAction(rolled.Action)["Elemental Change to ".Length..]} instead",
        SelfActionKind.Hide => HideResult,
        SelfActionKind.UnlockWagon => "the wagon is open",
        SelfActionKind.DrawSupplies => "the crate is emptied",
        SelfActionKind.SpeakBlessing or SelfActionKind.GodIsWithUs => $"{rolled.Target} gets 1 Blessing Marker",
        SelfActionKind.Arise => $"{(rolled.StoodUp.IsEmpty ? "" : $"{rolled.Target} stands up, ")}{rolled.Removed} marker{(rolled.Removed == 1 ? "" : "s")} off {rolled.Target}",
        SelfActionKind.AwaySerpents => $"{rolled.Target} is taken Down",
        SelfActionKind.GoeticGaze => $"{(rolled.Check.Outcome == Rules.Core.Dice.SuccessOutcome.CriticalSuccess ? 2 : 1)} Blood Marker{(rolled.Check.Outcome == Rules.Core.Dice.SuccessOutcome.CriticalSuccess ? "s" : "")} on {rolled.Target}",
        SelfActionKind.Ram => $"{rolled.Target} is taken Down",
        SelfActionKind.SetMine => MineSet,
        SelfActionKind.Defuse => MineDefused,
        SelfActionKind.PuppetMaster => $"{rolled.Target} will be moved up to a D6\" in a straight line",
        SelfActionKind.Loudspeakers => "its friends within 8\" move up to 3\" at the nearest enemy each can see",
        SelfActionKind.EnforcedOrthodoxy => rolled.StoodUp.IsEmpty ? "no Down friend within 8\" to stand up" : $"{string.Join(", ", rolled.StoodUp)} stand{(rolled.StoodUp.Length == 1 ? "s" : "")} up",
        _ when GearWords.Done(rolled) is { } done => done,
        _ => rolled.Removed == 0 ? $"{rolled.Target} has no BLOOD MARKER left to remove" : $"{rolled.Removed} BLOOD MARKER{(rolled.Removed == 1 ? "" : "S")} removed from {rolled.Target}",
    };

    // Rules 1.1 Court variant spells (U166): the action bar's button and tip for a hex.
    public static string Hex(CastHex hex, string target, string? piece = null) => hex.Spell switch
    {
        SpellKind.WhatIsYours => $"Take {(hex.Blessing ? "Blessing" : "Blood")} from {target}",
        SpellKind.ExquisitePain => $"Exquisite Pain {target}, {hex.Cost} Sin",
        SpellKind.CovetedPosition => $"Swap with {target}",
        SpellKind.LightOfSamael => $"Light of Samael {target}",
        SpellKind.CharmOfAcedia => "Charm of Acedia",
        SpellKind.CallOfTheFlesh => "Call of the Flesh",
        SpellKind.UncaringGluttony => $"Ruin {target}: {piece}",
        _ => Rules.Core.Spells.Name(hex.Spell),
    };

    public static string HexTip(CastHex hex, string target, string? piece = null) => hex.Spell switch
    {
        SpellKind.WhatIsYours => $"What is Yours is Mine, a spell (1 Sin Marker): move 1 {(hex.Blessing ? "Blessing" : "Blood")} Marker from {target} to the caster.",
        SpellKind.ExquisitePain => $"Exquisite Pain, a spell ({hex.Cost} Sin Marker{(hex.Cost == 1 ? "" : "s")}): {target} gets {hex.Cost} Blood Marker{(hex.Cost == 1 ? "" : "s")}.",
        SpellKind.CovetedPosition => $"Coveted Position, a spell (2 Sin Markers): the caster and {target} swap places.",
        SpellKind.LightOfSamael => $"Light of Samael, a spell (2 Sin Markers): an Injury Roll for {target}; a small model is driven back a D6\".",
        SpellKind.CharmOfAcedia => "Charm of Acedia, a spell (1 Sin Marker): the first Success Roll of this model's next ACTION is an automatic Success.",
        SpellKind.UncaringGluttony => $"Uncaring Gluttony, a spell (2 Sin Markers): {target} plays on without its {piece}.",
        SpellKind.CallOfTheFlesh => "Call of the Flesh, a spell (2 Sin Markers): this activation ends; the next enemy to activate must first Move, Charge or Retreat towards this model.",
        _ => Rules.Core.Spells.Name(hex.Spell),
    };
}
