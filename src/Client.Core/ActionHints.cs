using Match.Protocol;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.State;

namespace Client.Core;

// One action the player may try. A hint, never a promise: the server accepts or refuses every command (D3).
public sealed record ActionHint(string Label, Command Command);

// What the player's seat can try now, from the read-only rules query TurnSequence.LegalCommands over the server's
// state (D3). These hints are the choices that need no position on the table; placing, moving, shooting, charging
// and fighting are previewed and sent on the battlefield (M7.4).
public static class ActionHints
{
    public static IReadOnlyList<ActionHint> For(MatchState state, Seat? seat, ContentNames names)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(names);
        if (seat is not { } mine || state.Phase is Phase.None or Phase.Ended)
        {
            return [];
        }
        // The Mine Markers are set up on the battlefield (MineLaying), not from the rules' one suggested layout.
        return TurnSequence.LegalCommands(state)
            .Where(c => CommandSeats.Of(c) == mine && c is not (LayMines or PlaceTerrain or FinishTerrain))
            .Select(c => new ActionHint(Label(c, state, names), c))
            .ToList();
    }

    // When it is this seat's turn to do something that is done on the battlefield rather than with a hint, says how.
    public static string? NotYetOffered(MatchState state, Seat? seat)
    {
        if (seat is { } layer && state.Pending is { Kind: DecisionKind.LayMines } lay && lay.Seat == layer)
        {
            return "Set up your 12 Mine Markers on the battlefield: click in the shaded strip in front of your zone to place one, click a marker to make it a dud (4 of them; only you see which), then Lay the mines on the card. Or let the card fill them in at random.";
        }
        if (seat is not { } mine || state.Pending is not null || state.Outcome is not null)
        {
            return null;
        }
        if (state.Phase == Phase.Deployment && state.Setup?.Scenario is not null && MatchView.NextDeployer(state) == mine)
        {
            return "Place your models on the battlefield: click a spot in your zone; the bar shows which model is next, and a click on another chip (or N and P) chooses it. (Keys: L, arrows, Space.)";
        }
        if (state.Phase == Phase.Activation && state.ActiveModel is { } active && state.FindModel(active)?.Seat == mine)
        {
            return "Your activating model's actions are on its bar on the battlefield: click one, then click where to go (it moves at once), or click a target and then Confirm beside it. (Keys: M, D, R, S, C, X, then Space.) End the activation on the bar; when nothing is left it ends by itself.";
        }
        if (state.Phase == Phase.Activation && state.ActiveModel is null && state.Setup?.Scenario is not null && TurnSequence.NextActivator(state) == mine)
        {
            return "Click one of your units on the battlefield to choose it and see its actions. Nothing is sent until its first action, so you can click another unit to switch. (An Activate choice here starts an activation at once.)";
        }
        return null;
    }

    // Battlefield UI 2, stage N3: the choices that belong to no model on the battlefield (the deployment zone, who
    // activates or takes the Morale Check first, a failed Morale Check, a deployment without a battlefield, starting the
    // match). They are shown on a card over the battlefield; the others are on the battlefield's bars, next to a model.
    public static bool IsDecision(Command command) =>
        command is StartMatch or ChooseDeploymentZone or ChooseAttacker or ChooseFirstActivation or ChooseMoraleOrder or ResolveFailedMorale or DeployModel;

    // The card's heading for those choices.
    public static string DecisionTitle(IEnumerable<Command> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        return commands.FirstOrDefault(IsDecision) switch
        {
            ChooseDeploymentZone => "YOUR CHOICE: which deployment zone you take",
            ChooseAttacker => "YOUR CHOICE: who attacks",
            ChooseFirstActivation => "YOUR CHOICE: who activates first",
            ChooseMoraleOrder => "YOUR CHOICE: who takes the Morale Check first",
            ResolveFailedMorale => "YOUR CHOICE: your warband failed its Morale Check",
            DeployModel => "YOUR CHOICE: deploy a model",
            StartMatch => "YOUR CHOICE: start the match",
            _ => "YOUR CHOICE",
        };
    }

    public static string Label(Command command, MatchState state, ContentNames names) => command switch
    {
        ChooseDeploymentZone z => $"Take the {z.ZoneId} deployment zone",
        ChooseAttacker a when Rules.Core.Scenarios.SupplyRaid.Is(state.Setup) => a.Attacker == a.Seat ? "Attack: raid the opponent's Supply Caches" : "Defend the Supply Caches: the opponent attacks",
        ChooseAttacker a => a.Attacker == a.Seat ? "Attack: the opponent defends the trenches" : "Defend the trenches: the opponent attacks",
        DeployModel d => $"Deploy {names.Of(d.Model)}",
        ChooseFirstActivation f => f.First == f.Seat ? "Activate first yourself" : "Let the opponent activate first",
        ChooseMoraleOrder m => m.First == m.Seat ? "Take your Morale Check first" : "Let the opponent take its Morale Check first",
        ResolveFailedMorale r => Words.MoraleChoice(r.Choice),
        ActivateModel a => $"Activate {names.Of(a.Model)}",
        EndActivation => state.ActiveModel is { } active ? $"End {names.Of(active)}'s activation" : "End the activation",
        SpendMarkers { Bloodbath: true } b => $"Spend {b.Count} Blood Markers for a Bloodbath Roll",
        SpendMarkers s => s.Count == 0 ? "Spend no Blood Markers" : $"Spend {s.Count} Blood Marker{(s.Count == 1 ? "" : "s")}",
        FreeFight f => $"Free attack with {names.Of(f.Attacker)}",
        DeclineFreeFights => "Decline the remaining free attacks",
        ChooseFriendlyTarget t => $"The shot hits your own {names.Of(t.Victim)}",
        UseTalisman => "Use a Talisman: the failed Risky roll does not end the activation",
        DeclineTalisman => "Keep the Talisman: the activation ends",
        CarryOnCharge => "Carry on the charge round the target, to within 1\" of another enemy",
        StopCharge => "Stop the charge where it made contact",
        GuardHit g => $"{names.Of(g.Guard)} takes the hit as a Bodyguard",
        DeclineGuard => "The hit stays where it is",
        SlipAway s => $"Slip through time to {TablePoint.Of(s.At)}",
        StayPut => "Stay where it is",
        ClawStep c => $"Move on with the Abyssal Claws to {TablePoint.Of(c.At)}",
        HoldClaws => "Stay where it is",
        BurstGut => "Detonate now",
        HoldGut => "Hold it",
        ChoosePriority p => $"Make {p.Objective} your secret Top Priority Objective",
        ChooseMark m => $"Secretly name {m.Model} as one of your Marks",
        ChooseAsset a => a.Model is { } asset ? $"Secretly name {asset} as your Asset" : "You have no ELITE model to name as your Asset",
        PlaceCache c => $"Place a Supply Cache at {TablePoint.Of(c.At)}",
        Reinforce r => $"Set up {names.Of(r.Model)} as a reinforcement at {TablePoint.Of(r.At)}",
        AttackCache c => $"{names.Of(c.Model)} attacks Supply Cache {c.Cache}",
        PlaceDemo c => $"{names.Of(c.Model)} places a Demo Charge",
        DetonateDemo c => $"{names.Of(c.Model)} detonates its Demo Charge",
        ShootCloud c => $"{names.Of(c.Model)} shoots Gas Cloud {c.Cloud}",
        DiveCharge => "Make it a Diving Charge",
        JumpCharge => "Just jump down",
        VanishTo v => $"Reappear at {TablePoint.Of(v.At)}",
        VanishModel v => $"Vanish by the Left-Hand Path ({(v.Dash ? "Dash" : "Move")})",
        CloakInjury => "Cast Oracle Beast Cloak: the Injury Roll is No Effect",
        KeepInjury => "Keep the Injury Roll",
        PlaceShrine => "Set up the Field Shrine",
        UseGear g when TurnSequence.GearAsked(state) is { } gear => g.Use ? $"{GearWords.Button(gear.What)}{(g.Target is { } on ? $" {names.Of(on)}" : g.At is { } to ? $" at {TablePoint.Of(to)}" : g.Terrain is { } piece ? $" {piece}" : "")}" : GearWords.Decline(gear.What),
        PlaceCrater => "Place a Crater Marker",
        PlaceTerrain t => $"Place {t.Piece}",
        FinishTerrain => "Place no more terrain",
        UseRite => "Use it now",
        AttackShrine => "Attack the enemy Field Shrine",
        GivePleasures => "Pick the model for Forbidden Pleasures",
        StandProud => "Cast Too Proud to Fall: stay standing",
        FallDown => "Be taken Down",
        PullStrings p => $"Move the Puppet Master's model to {TablePoint.Of(p.At)}",
        SplitThroughTime s => $"{names.Of(s.Model)} reappears by {names.Of(s.Target)} at {TablePoint.Of(s.At)}",
        NameSplitTarget s => $"Split through time: {names.Of(s.Target)} is the second target",
        DeclineSplit => "Do not split through time",
        SpendBlessings b => b.Count == 0 ? "Spend no Blessing Markers" : $"Spend {b.Count} Blessing Marker{(b.Count == 1 ? "" : "s")}",
        PervertLaw p => p.Count == 0 ? "Place the Blood Markers" : $"Take {p.Count} Sin Marker{(p.Count == 1 ? "" : "s")} off instead",
        CastSpell => "Cast the spell",
        DeclineSpell => "Do not cast the spell",
        InvokeSerpentMoon { Cost: 0 } => "Do not cast the Serpent Moon",
        InvokeSerpentMoon m => $"Cast the Serpent Moon for {m.Cost} Sin Markers",
        CommandFiend => "Command the Chain Fiend",
        OrderFiend o => o.Order == FiendOrder.Sacrifice ? "Sacrifice the Chain Fiend" : $"Order the Chain Fiend to {o.Order}",
        RainBlood r => $"Raining Blood on {string.Join(", ", r.Targets)}",
        CastHex h => Words.HexTip(h, h.Target.Value),
        ScatterAttack s => $"The missed attack lands {ScatterWords.Where(state, s.At)}: {ScatterWords.Hits(state, s.At, names.Of)}",
        _ => command.GetType().Name,
    };
}
