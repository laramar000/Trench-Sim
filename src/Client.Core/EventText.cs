using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;

namespace Client.Core;

// One readable line per event, and the dice behind it. Describe is a copy of the simulator's narrator (Sim.Narrator),
// kept here because the client must not reference Sim, which holds a dice source (M7.3, S2); a test checks the two
// agree on every event. Line also covers the events the narrator leaves out, so every event has text.
public static class EventText
{
    public static string? Describe(GameEvent e) => e switch
    {
        MatchCreated c => $"Match created: scenario {c.Setup.ScenarioId}, {c.Setup.Models.Length} models, {c.Setup.TurnLimit} turns.",
        RollOffResolved r => $"Roll-off for {r.Purpose}: {string.Join(", ", r.Rounds.Select(x => $"{x.SeatOne}-{x.SeatTwo}"))}; {Words.Seat(r.Winner)} wins.",
        DeploymentZoneChosen z => $"{Words.Seat(z.Seat)} takes the {z.ZoneId} zone.",
        DeploymentOrderSet o => $"{Words.Seat(o.First)} deploys first.",
        ModelDeployed d => $"{Words.Seat(d.Seat)} sets up {d.Model} at {d.Position}.",
        TurnStarted t => $"--- Turn {t.Turn} ---",
        InitiativeDetermined i => $"Initiative: {i.CountSeatOne} against {i.CountSeatTwo} models, {Words.Seat(i.Holder)} holds it.",
        FirstActivationChosen f => $"{f.FirstActivator} activates first.",
        ActivationStarted a => $"{Words.Seat(a.Seat)} activates {a.Model}.",
        ModelStoodUp s => $"  {s.Model} stands up{(s.Quick ? " (Movement not halved: Frightening Speed)" : " (Movement halved)")}.",
        ModelMoved m => $"  {m.Model} {(m.Kind == MoveKind.Dash ? "dashes" : "moves")} to {m.Path[^1]} (cost {m.Cost}).",
        TreatRolled t => $"  {t.Model} Treat roll {t.Check.Dice.Total}: {t.Check.Outcome}{(t.Treated ? t.Choice == TreatChoice.StandUp ? $"; {t.Target} stands up." : $"; 1 Blood Marker removed from {t.Target}." : t.Check.Outcome == SuccessOutcome.Failure ? "." : $"; {t.Target} has no Blood Marker left to remove.")}",
        SelfActionRolled s => $"  {s.Model} {Words.SelfAction(s.Action)} roll {s.Check.Dice.Total}: {s.Check.Outcome}{(s.Succeeded ? $"; {Words.SelfActionResult(s)}." : ".")}",
        DashRolled d => $"  {d.Model} Dash roll {d.Check.Dice.Total}: {d.Check.Outcome}.",
        JumpMissed j => $"  {j.Model} misses the jump and falls {j.Drop}.",
        SideClimbRolled c => $"  {c.Model} {(c.Jump ? "jump" : "climb")} roll {c.Check.Dice.Total}: {c.Check.Outcome}.",
        RangedAttackDeclared r => $"  {r.Attacker} shoots {r.Target}{(r.Elevated ? " from an elevated position" : "")}{(r.LongRange ? " at long range" : "")}{(r.InCover ? $" (cover: {r.CoverTerrainId})" : "")}.",
        ChargeDeclared { RedirectedFrom: { } first } c => $"  {c.Model} declares a charge on {first}; {c.Target} is in the way, so the charge is on {c.Target}.",
        ChargeDeclared c => $"  {c.Model} declares a charge on {c.Target}.",
        ChargeCompelled c => $"  {c.Model} is Hateful: it must charge {c.Target}, the closest enemy it can, before anything else.",
        ChargeRolled c => $"  {c.Model} Charge Bonus {c.Die}{(c.Dropped == 0 ? "" : $" (Shock Charge, {c.Dropped} dropped)")}.",
        ChargeMoved c => c.Path.IsEmpty ? $"  {c.Model} cannot move; the charge fails." : $"  {c.Model} charges to {c.Path[^1]} (cost {c.Cost}): {(c.Reached ? "reaches" : "falls short of")} {c.Target}.",
        ChargeCarriedOn c => $"  {c.Model} carries on round {c.Target} to {c.Path[^1]} (cost {c.Cost}), within 1\" of another enemy.",
        ChargeStopped c => $"  {c.Model} stops where it made contact.",
        HitTakenByGuard g => $"  {g.Guard} takes the hit meant for {g.Target} (Bodyguard).",
        GuardDeclined g => $"  The hit stays on {g.Target}.",
        TimeSlipped t => $"  {t.Model} slips through time from {t.From} to {t.At}.",
        TimeSlipDeclined t => $"  {t.Model} stays where it is.",
        ClawMoved c => $"  {c.Model} moves {c.From} to {c.At} with its Abyssal Claws (no free strikes){(c.FightsAgain ? " and may fight again" : "")}.",
        ClawsHeld c => $"  {c.Model} stays where it is (no Abyssal Claws move).",
        GutHeld g => $"  {g.Model} keeps its Bursting Gut.",
        DiveDeclared d => $"  {d.Model} makes it a Diving Charge.",
        DiveDeclined d => $"  {d.Model} just jumps down.",
        DiveRolled d => $"  {d.Model} Diving Charge roll {d.Check.Dice.Total}: {d.Check.Outcome}{(d.Check.Outcome == SuccessOutcome.Failure ? " (Down, then it Falls)" : " (no Fall, +1 DICE on its next Melee Attack)")}.",
        ShrinePlaced p => p.At is { } at ? $"{p.Owner} sets up its Field Shrine at {at}." : $"{p.Owner} keeps its Field Shrine back.",
        RiteUsed r => $"  {r.Model} {Words.Rite(r)}.",
        ShrineAttacked a => $"  {a.Model} attacks Field Shrine {a.Shrine}: roll {a.Check.Dice.Total}: {a.Check.Outcome}{(a.Destroyed ? ", it is torn down" : "")}.",
        CannonPushed c => c.To is { } to ? $"  {c.Model} is driven {c.Die}\" back, to {to}." : $"  {c.Model} cannot be driven back.",
        TerrainBegun t => $"{Words.Seat(t.First)} places the first piece of terrain.",
        TerrainPlaced t => $"{Words.Seat(t.Seat)} places {t.Piece}.",
        TerrainFinished t => $"{Words.Seat(t.Seat)} places no more terrain.",
        CratersBegun c => $"Deep Craters: {Words.Seat(c.First)} places the first Crater Marker.",
        CraterPlaced c => c.At is { } at ? $"{Words.Seat(c.Seat)} places {c.Crater} at {at}: a pit {c.Depth}\" deep." : $"{Words.Seat(c.Seat)} has nowhere left to place a Crater Marker.",
        ShrineToppled t => $"  Field Shrine {t.Shrine} is caught in the blast and torn down.",
        PleasuresGiven p => p.Target is { } t ? $"Forbidden Pleasures: {p.Giver} puts 3 BLOOD MARKERS on {t}." : $"Forbidden Pleasures: {p.Giver} picks no one.",
        CharmUsed c => $"  Charm of Acedia: {c.Model}'s roll is an automatic Success (no dice rolled).",
        GearTested g => $"  {Rules.Core.GearWords.Text(g)}.",
        GearUsed g => $"  {g.Model} {Rules.Core.GearWords.Did(g)}.",
        HatredRolled h => $"  {h.Model} Charge of Hatred roll {h.Check.Dice.Total}: {h.Check.Outcome}{(h.Check.Outcome == SuccessOutcome.Failure ? " (it does not move)" : "")}.",
        LedgeRolled l => $"  {l.Model} tries to hold on: roll {l.Check.Dice.Total}: {l.Check.Outcome}{(l.Check.Outcome != SuccessOutcome.Failure ? " (it stays)" : l.Landing is null ? " (nowhere to fall: it stays)" : " (it Falls)")}.",
        VanishDeclared v => $"  {v.Model} vanishes by the Left-Hand Path (its {(v.Dash ? "Dash" : "Move")} ACTION).",
        ModelVanished v => $"  {v.Model} reappears at {v.At} (from {v.From}).",
        RollForeseen f => $"  {f.Model} rolls {f.Check.Dice.Total}: a Failure (Eye of God may roll it again).",
        InjuryForeseen f => $"  Injury Roll for {f.Target} rolled first: {f.Injury.Total}, {f.Injury.Outcome} (Oracle Beast Cloak may make it No Effect).",
        PuppetRolled p => $"  Puppet Master: {p.Priest} may move {p.Model} up to {p.Die}\" in a straight line.",
        PuppetMoved p => p.At == p.From ? $"  {p.Model} is left where it is." : $"  {p.Model} is moved from {p.From} to {p.At} by the Puppet Master.",
        LureMoved l => l.At == l.From ? $"  {l.Model} answers Call of the Flesh but cannot move towards {l.Caster}." : $"  {l.Model} answers Call of the Flesh: it moves to {l.At}, towards {l.Caster}.",
        RallyMoved r => r.Towards is not { } towards ? $"  {r.Model} sees no enemy and stays where it is." : $"  {r.Model} answers the Loudspeakers: it moves to {r.At}, towards {towards}{(r.Charged ? ", and counts as having charged" : "")}.",
        TimeSplit t => $"  {t.Model} splits through time to {t.At}, by {t.Target}.",
        SplitDeclared s => $"  {s.Model} will split through time: {s.First} first, then {s.Second}.",
        SplitDeclined s => $"  {s.Model} does not split through time.",
        SplitLapsed s => $"  {s.Model} cannot be redeployed by its second target: the split ends.",
        BlessingsSpent b => $"  {b.Model} spends {b.Count} Blessing Marker{(b.Count == 1 ? "" : "s")}.",
        LawPerverted { Count: 0 } l => $"  The BLOOD MARKERS stay on {l.Model}.",
        LawPerverted l => $"  Perversion of God's Law: {l.Count} SIN MARKER{(l.Count == 1 ? "" : "s")} come{(l.Count == 1 ? "s" : "")} off {l.Model} instead of as many BLOOD MARKERS.",
        SpellCast s => $"  {s.Caster} casts {Rules.Core.Spells.Name(s.Spell)} for {s.Cost} SIN MARKER{(s.Cost == 1 ? "" : "s")} ({string.Join(", ", s.Paid.Select(p => $"{p.Count} from {p.Model}"))}).",
        SpellDeclined s => $"  {s.Caster} does not cast {Rules.Core.Spells.Name(s.Spell)}.",
        HexTaken h => h.Spell switch
        {
            SpellKind.WhatIsYours => $"  What is Yours is Mine: {h.Caster} takes a {(h.Blessing ? "BLESSING" : "BLOOD")} MARKER from {h.Target}.",
            SpellKind.ExquisitePain => $"  Exquisite Pain: BLOOD MARKERS on {h.Target}.",
            SpellKind.CharmOfAcedia => $"  Charm of Acedia: the first Success Roll of {h.Caster}'s next ACTION is an automatic Success.",
            SpellKind.CallOfTheFlesh => $"  Call of the Flesh: the next enemy model to activate must first Move, Charge or Retreat towards {h.Caster}.",
            SpellKind.UncaringGluttony => $"  Uncaring Gluttony: {h.Target} plays on without its {h.Piece?.Replace('-', ' ')}.",
            _ => $"  Coveted Position: {h.Caster} and {h.Target} swap places.",
        },
        BloodRained r => $"  Raining Blood: 1 BLOOD MARKER on {string.Join(", ", r.Targets)}{(r.Warded.IsDefaultOrEmpty ? "" : $" (the Sacrificial Lamb keeps it off {string.Join(", ", r.Warded)})")}.",
        FiendChosen f => $"  Slavemaster: {f.Caster} commands {f.Fiend}.",
        FiendOrdered { Order: Rules.Core.State.FiendOrder.Sacrifice } f => $"  {f.Fiend} is sacrificed: it is taken Out of Action.",
        FiendOrdered f => $"  {f.Fiend} is ordered to {f.Order}.",
        CommandEnded c => $"  {c.Fiend}'s command ends.",
        GutSpent g => $"  {g.Model} is taken Out of Action by its own blast.",
        RetreatDeclared r => $"  {r.Model} retreats.",
        FreeFightsDeclined f => $"  {Words.Seat(f.Seat)} declines the remaining free attacks.",
        RetreatResolved { Fell: true } r => $"  {r.Model} is taken Down by the free strike and falls at {r.Path[^1]} (cost {r.Cost}).",
        RetreatResolved r => r.Moved ? $"  {r.Model} retreats to {r.Path[^1]} (cost {r.Cost})." : $"  {r.Model} is taken Down or Out of Action and stays where it is.",
        MeleeAttackDeclared m => $"  {m.Attacker} {(m.FreeFight ? "attacks the retreating" : m.Weapon == ModelProfile.GrindWeapon ? "grinds to dust" : m.Weapon == ModelProfile.TrampleWeapon ? "tramples" : "fights")} {m.Target}{(m.DefendedObstacleId is { } o ? $" (defended obstacle: {o})" : "")}.",
        MeleeSuccessRolled r => $"  Melee Success Roll {r.Check.Dice.Total} ({r.Check.NetDice:+0;-0;0} dice): {r.Check.Outcome}.",
        ShootingTargetRolled t => $"  Shot into melee: D6 {t.Die}, {(t.HitsFriend ? "a friendly model must be targeted" : "the enemy model may be targeted")}.",
        FriendlyTargetChosen f => $"  {f.Attacker} must shoot its own {f.Victim}.",
        BlastHit b => $"  The blast hits {string.Join(", ", b.Hit)}.",
        PointAttackDeclared p => $"  {p.Attacker} {(p.Weapon == ModelProfile.GrenadeWeapon ? "throws a grenade at" : "shoots at")} the point {p.At}{(p.LongRange ? " at long range" : "")}.",
        PointSuccessRolled r => $"  Success Roll {r.Check.Dice.Total} ({r.Check.NetDice:+0;-0;0} dice): {r.Check.Outcome}.",
        PointBlastHit b => b.Hit.IsEmpty ? "  The blast hits nobody." : $"  The blast hits {string.Join(", ", b.Hit)}.",
        AttackScattered s => $"  The attack scatters {s.Inches}\" to {s.At}: {(s.Hit.IsEmpty ? "the blast hits nobody" : $"the blast hits {string.Join(", ", s.Hit)}")}.",
        ScatterMissed s => $"  The attack would scatter {s.Inches}\" but has nowhere to land: it misses.",
        MarkersSpent m => m.Count == 0 ? $"  {m.Spender} spends no Blood Markers." : $"  {m.Spender} spends {m.Count} Blood Marker(s) from {m.Model}{(m.Purpose == MarkerSpendPurpose.Bloodbath ? " for a Bloodbath Roll" : "")}.",
        RangedSuccessRolled { Fumbled: true } r => $"  Success Roll {r.Check.Dice.Total} ({r.Check.NetDice:+0;-0;0} dice): FUMBLE, the attack hits {r.Attacker} instead.",
        RangedSuccessRolled r => $"  Success Roll {r.Check.Dice.Total} ({r.Check.NetDice:+0;-0;0} dice): {r.Check.Outcome}.",
        InjuryRolled i => $"  Injury Roll on {i.Target}: {i.Injury.Total} ({(i.Bloodbath ? $"Bloodbath Roll, {i.Injury.Dice.Kept.Count} dice kept, {i.Injury.NetDice:+0;-0;0} injury dice" : i.Injury.AllFour ? "4D6 added together" : $"{i.Injury.NetDice:+0;-0;0} injury dice")}): {i.Injury.Outcome}.{(i.Tough ? " TOUGH: Down instead." : "")}{(i.Spared ? " Memento Mori: No Effect instead." : "")}{(i.Cloaked ? " Oracle Beast Cloak: No Effect instead." : "")}{(i.Proud ? " Too Proud to Fall: it stays standing." : "")}{(i.Warded ? Warded : "")}{(i.Suffering ? $" Mortal Suffering: {i.PlacedMarkers} SIN MARKER{(i.PlacedMarkers == 1 ? "" : "s")} on {i.Attacker} instead of BLOOD MARKERS." : "")}",
        ActivationEnded a => $"  {a.Model} ends its activation ({a.Reason}).",
        MoraleCheckRolled m => $"{Words.Seat(m.Seat)} Morale Check ({m.ModelsDownOrOut} of {m.WarbandSize} down or out{(m.Check.NetDice > 0 ? ", +1 DICE from its LEADER" : "")}): {m.Check.Outcome}.",
        WarbandShaken w => $"{Words.Seat(w.Seat)} is Shaken.",
        WarbandRecovered w => $"{Words.Seat(w.Seat)} recovers.",
        WarbandFled w => $"{Words.Seat(w.Seat)} flees ({w.Reason}).",
        ObjectivesScored o => $"Turn {o.Turn} scoring: {string.Join(", ", o.Results.Where(r => r.Controller is not null).Select(r => $"{r.ObjectiveId} to {r.Controller}"))}{(o.Results.All(r => r.Controller is null) ? "nobody controls an Objective" : "")}.",
        AttackerChosen a => $"{Words.Seat(a.Attacker)} attacks; {Words.Seat(a.Attacker.Opponent())} defends.",
        TrenchesScored t => $"Turn {t.Turn} trench scoring: {string.Join(", ", t.Results.Select(r => $"{r.TrenchId} defender +{r.DefenderPoints}, attacker +{r.AttackerPoints}"))}.",
        TalismanUsed t => $"  {t.Model} uses a Talisman: the failed Risky roll does not end its activation.",
        MartyrdomTriggered m => $"  {m.Model} detonates (Martyrdom Device or Bursting Gut): Injury Rolls for {string.Join(", ", m.Hit)}{(m.Close.IsEmpty ? "" : $" (+1 INJURY DICE within 1\": {string.Join(", ", m.Close)})")}.",
        BloodMarkersPlaced b => $"  Flames from {b.Source} put 1 Blood Marker on each enemy within 1\": {string.Join(", ", b.Targets)}.{(b.Warded.IsEmpty ? "" : $" The Sacrificial Lamb's blood keeps it off {string.Join(", ", b.Warded)}.")}",
        GloriousDeedCompleted d => $"{Words.Seat(d.Seat)} completes the Glorious Deed {Rules.Core.Deeds.Name(d.Deed)}{(d.Model is { } m ? $" ({m})" : "")}: +{Rules.Core.Deeds.PointsFor(d.Deed)} VP.",
        GameLengthRolled g => $"{Words.Seat(g.Seat)} rolls {g.Die} for the game's length: {(g.LastTurn == Rules.Core.Scenarios.TrenchWarfare.LengthRollTurn ? "the game ends now" : $"the game ends after Turn {g.LastTurn}")}.",
        RaidRolesSet r => $"{Words.Seat(r.Attacker)} is the attacker in the Supply Raid; {Words.Seat(r.Attacker.Opponent())} defends.",
        CachePlaced c => $"{Words.Seat(c.Seat)} places a Supply Cache at {c.At}.",
        RaidCapRolled r => $"The attacker may deploy up to {Rules.Core.Scenarios.SupplyRaid.AttackerBaseCap + r.Extra} models (6 + D3 = {r.Extra}); the rest arrive as reinforcements.",
        ReinforcementsRolled r => $"Turn {r.Turn} reinforcements: up to {r.Limit} models each, {Words.Seat(r.First)} sets up first.",
        ReinforcementPlaced r => $"  {r.Model} arrives as a reinforcement at {r.At}.",
        ReinforcementsDone r => $"Turn {r.Turn} reinforcements are done.",
        CloudShot c => $"  {c.Model} shoots Gas Cloud {c.Cloud} with FIRE: roll {c.Check.Dice.Total}: {c.Check.Outcome}{(c.Ignited ? ", the cloud is set off" : "")}.",
        CacheAttacked c => $"  {c.Model} attacks Supply Cache {c.Cache} ({(c.Kind == AttackKind.Melee ? "melee" : "a HEAVY shot")}): roll {c.Check.Dice.Total}: {c.Check.Outcome}{(c.Destroyed ? ", the cache is destroyed" : ", it holds")}.",
        CachesScored c => $"Supply Caches scored: the attacker scores {c.AttackerPoints} VP, the defender {c.DefenderPoints} VP.",
        RelicsScored r => $"Reliquaries scored in Turn {r.Turn}: One scores {r.One} VP, Two {r.Two} VP.",
        SamplesHandled h => $"{h.Model} {Words.Sampled(h.Kind, h.Target, h.Count)}{(h.Pit is null ? "" : $" from {h.Pit}")}.",
        PitReacted p => $"  {p.Model} takes 1 BLOOD MARKER from the Ichor Pit.",
        PitInjured x => $"  {x.Model} in the Ichor Pit: Injury Roll {x.Injury.Total}: {x.Result}.",
        CratesFound c => $"{c.Wagon} holds {c.Die} Supply Crate{(c.Die == 1 ? "" : "s")}.",
        CrateHandled c => $"{c.Model} {(c.Kind == CrateKind.Carry ? "picks up" : c.Kind == CrateKind.Drop ? "drops" : "escapes with")} {c.Crate}.",
        DragonArrived => "The Dragon arrives!",
        DragonRouseRolled r => r.Die == 6 ? "The Dragon's D6: 6. It stirs." : $"The Dragon's D6: {r.Die}.",
        DragonStirred d => $"{(d.StoodUp ? "The Dragon rises" : "The Dragon acts")}{(d.Prey is { } p ? $" and hunts {p}" : "")}.",
        DragonMoved m => m.Crushed.IsEmpty ? "  The Dragon flies." : $"  The Dragon flies, crushing {string.Join(", ", m.Crushed)}.",
        DragonAimed a => a.Blows.IsEmpty ? "  The Dragon reaches no one." : $"  The Dragon attacks {string.Join(", ", a.Blows.Select(b => b.Target.Value).Distinct())}.",
        DragonStruck s => s.Injury is null ? $"  The Dragon's {s.Hit} misses {s.Model}." : $"  The Dragon's {s.Hit} hits {s.Model}: Injury Roll {s.Injury.Total}: {s.Result}.",
        DragonRested => "  The Dragon settles.",
        DragonAttacked a => a.Injury is null ? $"{a.Model} attacks the Dragon: roll {a.Check.Dice.Total}, miss." : $"{a.Model} hits the Dragon: Injury Roll {a.Injury.Total}: {a.Injury.Outcome}.",
        HuntLengthRolled g => $"Game length D6: {g.Die}. The last Turn is {g.LastTurn}.",
        MarkChosen m => m.Model is null ? $"{Words.Seat(m.Seat)} secretly names a Mark." : $"{Words.Seat(m.Seat)} secretly names {m.Model} as a Mark.",
        AssetChosen a => a.Model is null ? $"{Words.Seat(a.Seat)} has named its Marks and its Asset in secret." : $"{Words.Seat(a.Seat)} secretly names {a.Model} as its Asset.",
        UnforeseenRolled u => u.Event is { } happening ? $"Unforeseen Events, Turn {u.Turn}: rolled {u.Roll}, then {u.Table}: {Rules.Core.Scenarios.HuntForHeroes.Name(happening)}{UnforeseenEffect(happening)}" : $"Unforeseen Events, Turn {u.Turn}: rolled {u.Roll}, nothing happens.",
        GasCloudRose g => $"{g.Mine} leaves a Gas Cloud: {(g.Breathers.IsEmpty ? "nobody is within 6\"" : $"1 BLOOD MARKER on {string.Join(", ", g.Breathers.Select(b => b.Value))}")}.",
        GasBreathed g => $"{g.Model} breathes the gas: 1 BLOOD MARKER.",
        GasExploded g => $"{g.Cloud} explodes{(g.Causer is { } by ? $" in {by}'s blast" : "")}: {(g.Hit.IsEmpty ? "nobody is within 3\"" : $"Injury Rolls for {string.Join(", ", g.Hit.Select(h => h.Value))}")}.",
        SamaelBurned x => $"  Light of Samael burns {x.Target}: Injury Roll {x.Injury.Total}: {x.Injury.Outcome}{(x.Tough ? " (TOUGH: Down instead)" : "")}{(x.Spared ? " (Memento Mori: No Effect instead)" : "")}{(x.Suffering ? $" (Mortal Suffering: {x.PlacedMarkers} SIN MARKERS on {x.Caster})" : "")}{(x.Driven > 0 ? x.DrivenTo is null ? $", driven back {x.Driven}\" but held in place" : $", driven back {x.Driven}\"" : "")}.",
        ExplosionInjury x => $"  {x.Model} is caught by {x.Source}{(x.Gas ? "'s explosion" : "'s Demo Charge")}: Injury Roll {x.Injury.Total}: {x.Injury.Outcome}{(x.Tough ? " (TOUGH: Down instead)" : "")}{(x.Spared ? " (Memento Mori: No Effect instead)" : "")}{(x.Gas && !x.Negated ? ", +1 FIRE" : "")}{(x.Blown > 0 ? x.BlownTo is null ? $", blown {x.Blown}\" but held in place" : $", blown {x.Blown}\" away" : "")}.",
        DemoPlaced d => $"{d.Model} places a Demo Charge on {d.Bunker}.",
        DemoDetonated d => $"{d.Model} detonates its Demo Charge: {d.Bunker} is destroyed{(d.Hit.IsEmpty ? "" : $"; Injury Rolls for {string.Join(", ", d.Hit.Select(h => h.Value))}")}.",
        DemolitionsScored d => $"Bunkers blown up in Turn {d.Turn}: {Words.Seat(d.Seat)} scores {d.Points} VP.",
        BunkersScored b => $"Bunkers scored at the end of the game: One scores {b.One} VP, Two {b.Two} VP.",
        HeroesScored h => $"Objectives scored in Turn {h.Turn}: One scores {h.One} VP, Two {h.Two} VP.",
        MarksScored m => $"Marks and Assets revealed: One marked {Names(m.OneMarks)} with Asset {m.OneAsset?.Value ?? "none"}, Two marked {Names(m.TwoMarks)} with Asset {m.TwoAsset?.Value ?? "none"}. One scores {m.OnePoints} VP, Two {m.TwoPoints} VP.",
        PriorityChosen p => p.Objective is null ? $"{Words.Seat(p.Seat)} secretly picks a Top Priority Objective." : $"{Words.Seat(p.Seat)} secretly picks {p.Objective} as its Top Priority Objective.",
        PrioritiesScored p => $"Top Priorities revealed: One picked {p.OnePick}, Two picked {p.TwoPick}. One scores {p.OnePoints} VP, Two scores {p.TwoPoints} VP.",
        MinesLaid l => $"{Words.Seat(l.Seat)} sets up {l.Markers.Length} Mine Markers; {(l.Duds.IsEmpty ? "some" : l.Duds.Length.ToString(System.Globalization.CultureInfo.InvariantCulture))} of them are secret duds.",
        MineRevealed r => $"  {r.Model} halts by {r.Marker}: {(r.Live ? "a live mine" : "a dud")}.",
        ModelFell x => $"  {x.Model} falls {x.Drop} from {x.Tower}: Injury Roll {x.Injury.Total}: {x.Injury.Outcome}{(x.Tough ? " (TOUGH: Down instead)" : "")}{(x.Spared ? " (Memento Mori: No Effect instead)" : "")}{(x.Warded ? Warded : "")}",
        MineExploded x => $"  {(x.Terrain ? $"The MINED {x.Marker}" : x.Marker)} explodes under {x.Model}: Injury Roll {x.Injury.Total}: {x.Injury.Outcome}{(x.Tough ? " (TOUGH: Down instead)" : "")}{(x.Spared ? " (Memento Mori: No Effect instead)" : "")}{(x.Negated ? ", and its NEGATE SHRAPNEL stops the extra Blood Marker." : ", and SHRAPNEL adds a Blood Marker.")}{(x.Warded ? Warded : "")}",
        MoveResumed m => m.Path.IsEmpty ? $"  {m.Model} carries on." : $"  {m.Model} carries on to {m.Path[^1]}.",
        MatchEnded m => $"MATCH ENDED: {(m.Winner is { } w ? $"{Words.Seat(w)} wins" : "draw")} ({m.Reason}).",
        _ => null,
    };

    // Every event as a line: the narrator's text, or for the events it leaves out, a short line of their own.
    // Roster stage R5e (U109).
    private const string Warded = " The Sacrificial Lamb's blood keeps off the first Blood Marker.";

    public static string Line(GameEvent e) => Describe(e) ?? e switch
    {
        DecisionRequested d => $"  {Words.Seat(d.Seat)} must decide: {Words.Decision(d.Kind)}.",
        PhaseEntered p => $"Phase: {Words.Phase(p.Phase)}.",
        MoraleOrderSet m => $"{Words.Seat(m.First)} takes its Morale Check first{(m.Chosen ? " (chosen)" : "")}.",
        TurnEnded t => $"End of turn {t.Turn}.",
        DashDeclared d => $"  {d.Model} declares a Dash.",
        TreatDeclared t => $"  {t.Model} declares a Treat ACTION on {t.Target} ({(t.Choice == TreatChoice.StandUp ? "stand it up" : "remove 1 Blood Marker")}).",
        SelfActionDeclared s => $"  {s.Model} declares {Words.SelfActionWithArticle(s.Action)} ACTION{(s.Target is { } t ? $" on {t}" : "")}.",
        SideClimbDeclared c => $"  {c.Model} {(c.Jump ? "jumps a gap" : "climbs a tower's side")} ({(c.Kind == MoveKind.Dash ? "Dash" : "Move")}): a Risky roll first.",
        _ => e.GetType().Name + ".",
    };

    // Proposal G, step G4: the combat log's compact row, "A4 FIGHTS B3": the actor's short id, a verb in capitals (drawn
    // bold and coloured) and what follows. Every part comes from the event itself; the narrator's full line stays on the
    // row's tooltip. Events without an actor (turns, phases, scoring, morale) keep the narrator's line, with no verb.
    public static CompactRow Compact(GameEvent e) => e switch
    {
        ModelDeployed d => new(Id(d.Model), "DEPLOYS", d.Position is { } at ? $"→ {At(at)}" : ""),
        ActivationStarted a => new(Id(a.Model), "ACTIVATES", ""),
        ActivationEnded a => new(Id(a.Model), "ENDS", $"activation ({a.Reason})"),
        ModelStoodUp s => new(Id(s.Model), "STANDS UP", "(Movement halved)"),
        ModelMoved m => new(Id(m.Model), m.Kind == MoveKind.Dash ? "DASHES" : "MOVES", $"→ {At(m.Path[^1])} (cost {Cost(m.Cost)})"),
        DashDeclared d => new(Id(d.Model), "DECLARES", "a Dash"),
        TreatDeclared t => new(Id(t.Model), "TREATS", $"{Id(t.Target)}: {(t.Choice == TreatChoice.StandUp ? "stand up" : "remove 1 Blood Marker")}"),
        TreatRolled t => new(Id(t.Model), "ROLLS", $"Treat {t.Check.Dice.Total}: {t.Check.Outcome}"),
        SelfActionDeclared s => new(Id(s.Model), Words.SelfActionVerb(s.Action), s.Target is { } t ? Id(t) : "Risky roll"),
        RiteUsed r => new(Id(r.Model), "USES", Words.Rite(r)),
        SelfActionRolled s => new(Id(s.Model), "ROLLS", $"{Words.SelfAction(s.Action)} {s.Check.Dice.Total}: {s.Check.Outcome}"),
        SamplesHandled h => new(Id(h.Model), "SAMPLES", Words.Sampled(h.Kind, h.Target, h.Count)),
        PitReacted p => new(Id(p.Model), "PIT", "1 BLOOD MARKER"),
        PitInjured x => new(Id(x.Model), "PIT", $"Injury Roll {x.Injury.Total}: {x.Result}"),
        CratesFound c => new("", "CRATES", $"{c.Die} in {c.Wagon}"),
        CrateHandled c => new(Id(c.Model), c.Kind == CrateKind.Carry ? "TAKES" : c.Kind == CrateKind.Drop ? "DROPS" : "ESCAPES", c.Crate),
        DragonArrived => new("", "DRAGON", "arrives"),
        DragonRouseRolled r => new("", "DRAGON", $"D6 {r.Die}"),
        DragonStirred d => new("", "DRAGON", d.Prey is { } p ? $"hunts {p}" : "waits"),
        DragonMoved m => new("", "DRAGON", m.Crushed.IsEmpty ? "flies" : $"crushes {string.Join(", ", m.Crushed)}"),
        DragonAimed a => new("", "DRAGON", a.Blows.IsEmpty ? "no target" : "attacks"),
        DragonStruck s => new(Id(s.Model), "DRAGON", s.Injury is null ? "misses" : $"{s.Hit}: {s.Result}"),
        DragonRested => new("", "DRAGON", "settles"),
        DragonAttacked a => new(Id(a.Model), "ATTACKS", a.Injury is null ? "Dragon: miss" : $"Dragon: {a.Injury.Outcome}"),
        HuntLengthRolled g => new("", "LENGTH", $"last Turn {g.LastTurn}"),
        DashRolled d => new(Id(d.Model), "ROLLS", $"Dash {d.Check.Dice.Total}: {d.Check.Outcome}"),
        JumpMissed j => new(Id(j.Model), "MISSES", $"the jump, falls {j.Drop}"),
        SideClimbDeclared c => c.Jump ? new(Id(c.Model), "JUMPS", "a gap (Risky roll)") : new(Id(c.Model), "CLIMBS", "a tower's side (Risky roll)"),
        SideClimbRolled c => new(Id(c.Model), "ROLLS", $"{(c.Jump ? "jump" : "climb")} {c.Check.Dice.Total}: {c.Check.Outcome}"),
        RangedAttackDeclared r => new(Id(r.Attacker), "SHOOTS", Id(r.Target) + (r.LongRange ? " (long range)" : "") + (r.InCover ? $" (cover: {r.CoverTerrainId})" : "")),
        RangedSuccessRolled { Fumbled: true } r => new(Id(r.Attacker), "FUMBLES", $"{r.Check.Dice.Total} to hit {Id(r.Target)}: hits itself"),
        RangedSuccessRolled r => new(Id(r.Attacker), "ROLLS", $"{r.Check.Dice.Total} to hit {Id(r.Target)}: {r.Check.Outcome}"),
        ChargeDeclared { RedirectedFrom: { } first } c => new(Id(c.Model), "CHARGES", $"→ {Id(c.Target)} (in the way of {Id(first)})"),
        ChargeDeclared c => new(Id(c.Model), "CHARGES", $"→ {Id(c.Target)}"),
        ChargeCompelled c => new(Id(c.Model), "HATEFUL", $"must charge {Id(c.Target)}"),
        ChargeRolled c => new(Id(c.Model), "ROLLS", $"Charge Bonus {c.Die}"),
        ChargeMoved c => c.Path.IsEmpty ? new(Id(c.Model), "CANNOT MOVE", "(the charge fails)")
            : c.Reached ? new(Id(c.Model), "REACHES", $"{Id(c.Target)} at {At(c.Path[^1])}") : new(Id(c.Model), "FALLS SHORT", $"of {Id(c.Target)} at {At(c.Path[^1])}"),
        ChargeCarriedOn c => new(Id(c.Model), "CARRIES ON", $"round {Id(c.Target)} to {At(c.Path[^1])}"),
        ChargeStopped c => new(Id(c.Model), "STOPS", "in contact"),
        HitTakenByGuard g => new(Id(g.Guard), "TAKES THE HIT", $"for {Id(g.Target)}"),
        GuardDeclined g => new(Id(g.Target), "NO BODYGUARD", "the hit stays"),
        TimeSlipped t => new(Id(t.Model), "SLIPS THROUGH TIME", $"to {At(t.At)}"),
        TimeSlipDeclined t => new(Id(t.Model), "STAYS", "no Time Slip"),
        ClawMoved c => new(Id(c.Model), "CLAWS ON", c.FightsAgain ? $"to {At(c.At)}, may fight again" : $"to {At(c.At)}"),
        ClawsHeld c => new(Id(c.Model), "STAYS", "no Abyssal Claws move"),
        GutHeld g => new(Id(g.Model), "HOLDS", "Bursting Gut kept"),
        DiveDeclared d => new(Id(d.Model), "DIVES", "Diving Charge"),
        DiveDeclined d => new(Id(d.Model), "JUMPS", "no Diving Charge"),
        DiveRolled d => new(Id(d.Model), "ROLLS", $"dive {d.Check.Dice.Total}: {d.Check.Outcome}"),
        GearUsed g => new(Id(g.Model), g.Use ? "USES" : "KEEPS", Rules.Core.GearWords.Name(g.What) + (g.Target is { } on ? $" on {Id(on)}" : "")),
        GearTested g => new(Id(g.Model), "ROLLS", $"{Rules.Core.GearWords.Name(g.What)} {g.Check.Dice.Total}: {g.Check.Outcome}"),
        HatredRolled h => new(Id(h.Model), "ROLLS", $"hatred {h.Check.Dice.Total}: {h.Check.Outcome}"),
        LedgeRolled l => new(Id(l.Model), "HOLDS ON?", $"{l.Check.Dice.Total}: {l.Check.Outcome}"),
        CloudShot c => new(Id(c.Model), "SHOOTS", $"gas cloud {c.Cloud} {c.Check.Dice.Total}: {(c.Ignited ? "ignited" : "missed")}"),
        CacheAttacked c => new(Id(c.Model), "ATTACKS", $"cache {c.Cache} {c.Check.Dice.Total}: {(c.Destroyed ? "destroyed" : "holds")}"),
        ReinforcementPlaced r => new(Id(r.Model), "ARRIVES", $"at {At(r.At)}"),
        VanishDeclared v => new(Id(v.Model), "VANISHES", v.Dash ? "its Dash" : "its Move"),
        ModelVanished v => new(Id(v.Model), "REAPPEARS", $"at {At(v.At)}"),
        RollForeseen f => new(Id(f.Model), "ROLLS", $"Failure on {f.Check.Dice.Total}"),
        InjuryForeseen f => new(Id(f.Target), "FORESEES", $"{f.Injury.Outcome} on {f.Injury.Total}"),
        PuppetRolled p => new(Id(p.Priest), "PULLS STRINGS", $"{Id(p.Model)} up to {p.Die}\""),
        PuppetMoved p => new(Id(p.Model), p.At == p.From ? "LEFT" : "PUSHED", p.At == p.From ? "where it is" : $"→ {At(p.At)}"),
        LureMoved l => new(Id(l.Model), "LURED", $"→ {At(l.At)} towards {Id(l.Caster)}"),
        RallyMoved r => new(Id(r.Model), r.Charged ? "RUSHES IN" : "ADVANCES", r.Towards is { } towards ? $"→ {At(r.At)} towards {Id(towards)}" : "no enemy in sight"),
        TimeSplit t => new(Id(t.Model), "SPLITS THROUGH TIME", $"to {Id(t.Target)}"),
        SplitDeclared s => new(Id(s.Model), "WILL SPLIT", $"{Id(s.First)}, then {Id(s.Second)}"),
        SplitDeclined s => new(Id(s.Model), "NO SPLIT", "charges as normal"),
        SplitLapsed s => new(Id(s.Model), "SPLIT ENDS", "no place by its second target"),
        BlessingsSpent b => new(Id(b.Model), "SPENDS BLESSINGS", $"{b.Count}"),
        LawPerverted l => new(Id(l.Model), l.Count == 0 ? "KEEPS ITS SIN" : "LOSES SIN", l.Count == 0 ? "the BLOOD MARKERS stay" : $"{l.Count} instead of BLOOD MARKERS"),
        SpellCast s => new(Id(s.Caster), "CASTS", $"{Rules.Core.Spells.Name(s.Spell)} ({s.Cost} SIN)"),
        SpellDeclined s => new(Id(s.Caster), "HOLDS", $"no {Rules.Core.Spells.Name(s.Spell)}"),
        HexTaken h => new(Id(h.Caster), h.Spell == SpellKind.CovetedPosition ? "SWAPS" : "HEXES", Id(h.Target)),
        BloodRained r => new(Id(r.Caster), "RAINS BLOOD", string.Join(", ", r.Targets.Select(Id))),
        FiendChosen f => new(Id(f.Caster), "COMMANDS", Id(f.Fiend)),
        FiendOrdered { Order: FiendOrder.Sacrifice } f => new(Id(f.Fiend), "SACRIFICED", "Out of Action"),
        FiendOrdered f => new(Id(f.Fiend), "ORDERED", f.Order.ToString().ToUpperInvariant()),
        CommandEnded c => new(Id(c.Fiend), "COMMAND ENDS", ""),
        GutSpent g => new(Id(g.Model), "BLOWN UP", "Out of Action"),
        RetreatDeclared r => new(Id(r.Model), "RETREATS", ""),
        RetreatResolved { Fell: true } r => new(Id(r.Model), "FALLS", $"→ {At(r.Path[^1])} (taken Down retreating)"),
        RetreatResolved r => r.Moved ? new(Id(r.Model), "RETREATS", $"→ {At(r.Path[^1])} (cost {Cost(r.Cost)})") : new(Id(r.Model), "STAYS", "(Down or Out of Action)"),
        MeleeAttackDeclared m => new(Id(m.Attacker), m.FreeFight ? "ATTACKS" : m.Weapon == ModelProfile.GrindWeapon ? "GRINDS" : m.Weapon == ModelProfile.TrampleWeapon ? "TRAMPLES" : "FIGHTS", Id(m.Target) + (m.FreeFight ? " (retreating)" : "") + (m.DefendedObstacleId is { } o ? $" (defended obstacle: {o})" : "")),
        MeleeSuccessRolled r => new(Id(r.Attacker), "ROLLS", $"{r.Check.Dice.Total} to hit {Id(r.Target)}: {r.Check.Outcome}"),
        FriendlyTargetChosen f => new(Id(f.Attacker), "MUST SHOOT", $"its own {Id(f.Victim)}"),
        BlastHit b => new(Id(b.Attacker), "BLAST HITS", string.Join(", ", b.Hit.Select(Id))),
        PointAttackDeclared p => new(Id(p.Attacker), p.Weapon == ModelProfile.GrenadeWeapon ? "THROWS AT" : "SHOOTS AT", At(p.At) + (p.LongRange ? " (long range)" : "")),
        PointSuccessRolled r => new(Id(r.Attacker), "ROLLS", $"{r.Check.Dice.Total} to hit {At(r.At)}: {r.Check.Outcome}"),
        MartyrdomTriggered m => new(Id(m.Model), "DETONATES", string.Join(", ", m.Hit.Select(Id))),
        TalismanUsed t => new(Id(t.Model), "USES A TALISMAN", "the activation goes on"),
        BloodMarkersPlaced b => new(Id(b.Source), "BURNS", string.Join(", ", b.Targets.Select(Id)) + " (+1 Blood Marker)"),
        PointBlastHit b => new(Id(b.Attacker), "BLAST HITS", b.Hit.IsEmpty ? "nobody" : string.Join(", ", b.Hit.Select(Id))),
        AttackScattered s => new(Id(s.Attacker), "SCATTERS", $"{s.Inches}\" to {At(s.At)}: {(s.Hit.IsEmpty ? "hits nobody" : "hits " + string.Join(", ", s.Hit.Select(Id)))}"),
        ScatterMissed s => new(Id(s.Attacker), "MISSES", $"nowhere to scatter {s.Inches}\""),
        MineRevealed r => new(Id(r.Model), "HALTS", $"by {r.Marker}: {(r.Live ? "LIVE MINE" : "a dud")}"),
        MineExploded x => x.Result switch
        {
            InjuryOutcome.OutOfAction => new(Id(x.Model), "BLOWN UP", $"by {x.Marker} (Out of Action)"),
            InjuryOutcome.Down => new(Id(x.Model), "BLOWN DOWN", $"by {x.Marker}{(x.Tough ? " (TOUGH)" : "")}"),
            InjuryOutcome.MinorHit => new(Id(x.Model), "HIT", $"by {x.Marker} (Minor Hit{(x.Negated ? "" : ", +1 SHRAPNEL")})"),
            _ => new(Id(x.Model), "HIT", $"by {x.Marker} (No Effect{(x.Spared ? ", Memento Mori" : "")}{(x.Negated ? ", NEGATE SHRAPNEL" : ", +1 SHRAPNEL")})"),
        },
        SamaelBurned x => new(Id(x.Caster), x.Result == InjuryOutcome.OutOfAction ? "BURNS OUT" : x.Result == InjuryOutcome.Down ? "BURNS DOWN" : "BURNS", $"{Id(x.Target)}{(x.Driven > 0 ? $", driven {x.Driven}\"" : "")}"),
        ExplosionInjury x => new(Id(x.Model), x.Injury.Outcome == InjuryOutcome.OutOfAction && !x.Tough && !x.Spared ? "BLOWN UP" : x.Result == InjuryOutcome.Down ? "BLOWN DOWN" : "HIT",
            $"by {x.Source}{(x.Blown > 0 ? $", blown {x.Blown}\"" : "")}"),
        ModelFell x => new(Id(x.Model), "FALLS", $"{x.Drop} from {x.Tower}: {x.Injury.Outcome}{(x.Tough ? " (TOUGH)" : "")}"),
        MoveResumed m => new(Id(m.Model), "CARRIES ON", m.Path.IsEmpty ? "" : $"→ {At(m.Path[^1])}"),
        InjuryRolled i => i.Result switch
        {
            InjuryOutcome.OutOfAction => new(Id(i.Attacker), "KILLS", $"{Id(i.Target)} (Out of Action)"),
            InjuryOutcome.Down => new(Id(i.Attacker), "DOWNS", $"{Id(i.Target)}{(i.Tough ? " (TOUGH)" : "")}"),
            InjuryOutcome.MinorHit => new(Id(i.Attacker), "HITS", $"{Id(i.Target)} (Minor Hit)"),
            _ => new(Id(i.Attacker), "HITS", $"{Id(i.Target)} (No Effect{(i.Spared ? ", Memento Mori" : "")})"),
        },
        _ => new(null, null, Line(e).Trim()),
    };

    // Battlefield UI 3, stage U5 (decision D2): whether a log row is a success or a failure, read from the event's own
    // result only. A roll with a pass or fail (Dash, side climb, to-hit, Morale) by its outcome; an Injury Roll that
    // downs or kills is a success and one with no effect a failure (a Minor Hit is neither); a charge that reaches is a
    // success and one that falls short or cannot move a failure. Every other row is neutral.
    public static RowOutcome Outcome(GameEvent e) => e switch
    {
        DashRolled d => Of(d.Check),
        TreatRolled t => Of(t.Check),
        SelfActionRolled s => Of(s.Check),
        SideClimbRolled c => Of(c.Check),
        DiveRolled d => Of(d.Check),
        GearTested g => Of(g.Check),
        HatredRolled h => Of(h.Check),
        LedgeRolled l => Of(l.Check),
        CacheAttacked c => Of(c.Check),
        CloudShot c => Of(c.Check),
        RangedSuccessRolled r => Of(r.Check),
        PointSuccessRolled r => Of(r.Check),
        MeleeSuccessRolled m => Of(m.Check),
        MoraleCheckRolled m => Of(m.Check),
        InjuryRolled i => i.Result switch
        {
            InjuryOutcome.OutOfAction or InjuryOutcome.Down => RowOutcome.Success,
            InjuryOutcome.MinorHit => RowOutcome.None,
            _ => RowOutcome.Failure,
        },
        ChargeMoved c => c.Reached && !c.Path.IsEmpty ? RowOutcome.Success : RowOutcome.Failure,
        // From the moving model's side: a dud is a relief, a live mine is not.
        MineRevealed r => r.Live ? RowOutcome.Failure : RowOutcome.Success,
        ScatterMissed => RowOutcome.Failure,
        _ => RowOutcome.None,
    };

    private static RowOutcome Of(SuccessRollResult check) => check.Outcome == SuccessOutcome.Failure ? RowOutcome.Failure : RowOutcome.Success;

    // The mark drawn after the row's number: "✓" for a success, "✕" for a failure, none otherwise.
    public static string Mark(RowOutcome outcome) => outcome switch
    {
        RowOutcome.Success => "✓",
        RowOutcome.Failure => "✕",
        _ => "",
    };

    private static string Id(ModelId id) => id.Value.ToUpperInvariant();

    // Points and lengths as the panel writes them: inches to one decimal.
    private static string At(Rules.Core.Geometry.Point2 p) => TablePoint.Of(p).ToString();

    private static string Cost(Rules.Core.Geometry.Length length) => BoardScene.Inch(TableRect.Inches(length));

    // What kind of event it is, for the event list's tag and colour (QoL stage D). Display only.
    public static EventKind Kind(GameEvent e) => e switch
    {
        MatchCreated or RollOffResolved or DeploymentZoneChosen or DeploymentOrderSet or ModelDeployed or AttackerChosen or MinesLaid or PriorityChosen or MarkChosen or AssetChosen or RaidRolesSet or CachePlaced or RaidCapRolled => EventKind.Setup,
        TurnStarted or TurnEnded or PhaseEntered or UnforeseenRolled or InitiativeDetermined or FirstActivationChosen or MoraleOrderSet => EventKind.Turn,
        ActivationStarted or ActivationEnded or TalismanUsed => EventKind.Activation,
        ModelMoved or DashDeclared or DashRolled or SideClimbDeclared or SideClimbRolled or JumpMissed or RetreatDeclared or RetreatResolved or MineRevealed or MoveResumed or TimeSlipped or TimeSlipDeclined or ClawMoved or ClawsHeld or VanishDeclared or ModelVanished
            or GearTested or GearUsed or PuppetRolled or PuppetMoved or RallyMoved or LureMoved or TimeSplit or SplitLapsed or LedgeRolled or ReinforcementsRolled or ReinforcementPlaced or ReinforcementsDone => EventKind.Movement,
        RangedAttackDeclared or ShootingTargetRolled or FriendlyTargetChosen or RangedSuccessRolled or BlastHit or AttackScattered or ScatterMissed
            or PointAttackDeclared or PointSuccessRolled or PointBlastHit or CloudShot => EventKind.Shooting,
        ChargeDeclared or ChargeCompelled or ChargeRolled or ChargeMoved or ChargeCarriedOn or ChargeStopped or DiveDeclared or DiveDeclined or DiveRolled or HatredRolled or SplitDeclared or SplitDeclined => EventKind.Charge,
        MeleeAttackDeclared or MeleeSuccessRolled or FreeFightsDeclined or CacheAttacked or DemoPlaced => EventKind.Fight,
        InjuryRolled or MarkersSpent or MineExploded or GasCloudRose or GasBreathed or GasExploded or ExplosionInjury or SamaelBurned or PitReacted or PitInjured or DemoDetonated or ModelFell or BloodMarkersPlaced or MartyrdomTriggered or HitTakenByGuard or GuardDeclined or BlessingsSpent
            or RollForeseen or LawPerverted or SpellCast or CharmUsed or PleasuresGiven or ShrinePlaced or ShrineAttacked or RiteUsed or ShrineToppled or CannonPushed or TerrainBegun or TerrainPlaced or TerrainFinished or CratersBegun or CraterPlaced or SpellDeclined or InjuryForeseen or BloodRained or HexTaken or FiendChosen or FiendOrdered or CommandEnded or GutSpent or GutHeld => EventKind.Injury,
        TreatDeclared or TreatRolled or SelfActionDeclared or SelfActionRolled or ModelStoodUp or SamplesHandled or CratesFound or CrateHandled or DragonArrived or DragonRouseRolled or DragonStirred or DragonMoved or DragonAimed or DragonStruck or DragonRested or DragonAttacked or HuntLengthRolled or MoraleCheckRolled or WarbandShaken or WarbandRecovered or WarbandFled => EventKind.Status,
        DecisionRequested => EventKind.Decision,
        ObjectivesScored or TrenchesScored or GloriousDeedCompleted or PrioritiesScored or CachesScored or RelicsScored or HeroesScored or MarksScored or BunkersScored or DemolitionsScored => EventKind.Scoring,
        GameLengthRolled => EventKind.Turn,
        MatchEnded => EventKind.MatchEnd,
        _ => EventKind.Other,
    };

    // The tag shown before each event line: the kind in one word.
    public static string Tag(EventKind kind) => kind switch
    {
        EventKind.Setup => "SETUP",
        EventKind.Turn => "TURN",
        EventKind.Activation => "ACTIVATE",
        EventKind.Movement => "MOVE",
        EventKind.Shooting => "SHOOT",
        EventKind.Charge => "CHARGE",
        EventKind.Fight => "FIGHT",
        EventKind.Injury => "INJURY",
        EventKind.Status => "STATUS",
        EventKind.Decision => "DECIDE",
        EventKind.Scoring => "SCORE",
        EventKind.MatchEnd => "END",
        _ => "EVENT",
    };

    // The dice behind a roll event, every die as rolled and which were kept; null for an event without dice.
    public static string? Dice(GameEvent e) => e switch
    {
        RollOffResolved r => "Dice: " + string.Join("; ", r.Rounds.Select(x => $"Seat A {x.SeatOne}, Seat B {x.SeatTwo}{(x.IsTie ? " (tie, rolled again)" : "")}")),
        DashRolled d => Faces(d.Check.Dice, d.Check.NetDice),
        TreatRolled t => Faces(t.Check.Dice, t.Check.NetDice),
        SelfActionRolled s => Faces(s.Check.Dice, s.Check.NetDice),
        PitInjured x => Faces(x.Injury.Dice, x.Injury.NetDice),
        SideClimbRolled c => Faces(c.Check.Dice, c.Check.NetDice),
        DiveRolled d => Faces(d.Check.Dice, d.Check.NetDice),
        GearTested g => Faces(g.Check.Dice, g.Check.NetDice),
        HatredRolled h => Faces(h.Check.Dice, h.Check.NetDice),
        LedgeRolled l => Faces(l.Check.Dice, l.Check.NetDice),
        CacheAttacked c => Faces(c.Check.Dice, c.Check.NetDice),
        CloudShot c => Faces(c.Check.Dice, c.Check.NetDice),
        RangedSuccessRolled r => Faces(r.Check.Dice, r.Check.NetDice),
        MeleeSuccessRolled m => Faces(m.Check.Dice, m.Check.NetDice),
        MoraleCheckRolled m => Faces(m.Check.Dice, m.Check.NetDice),
        RollForeseen f => Faces(f.Check.Dice, f.Check.NetDice),
        InjuryForeseen f => Faces(f.Injury.Dice, f.Injury.NetDice),
        InjuryRolled i => Faces(i.Injury.Dice, i.Injury.NetDice) + (i.Injury.Modifier == 0 ? "" : $", modifier {i.Injury.Modifier:+0;-0}"),
        SamaelBurned x => Faces(x.Injury.Dice, x.Injury.NetDice) + (x.Injury.Modifier == 0 ? "" : $", modifier {x.Injury.Modifier:+0;-0}"),
        ExplosionInjury x => Faces(x.Injury.Dice, x.Injury.NetDice) + (x.Injury.Modifier == 0 ? "" : $", modifier {x.Injury.Modifier:+0;-0}"),
        ModelFell x => Faces(x.Injury.Dice, x.Injury.NetDice) + (x.Injury.Modifier == 0 ? "" : $", modifier {x.Injury.Modifier:+0;-0}"),
        MineExploded x => Faces(x.Injury.Dice, x.Injury.NetDice) + (x.Injury.Modifier == 0 ? "" : $", modifier {x.Injury.Modifier:+0;-0}"),
        ChargeRolled c => c.Dropped == 0 ? $"Dice: D6 {c.Die}" : $"Dice: 2D6 {c.Die}, {c.Dropped} (highest kept)",
        ShootingTargetRolled t => $"Dice: D6 {t.Die}",
        GameLengthRolled g => $"Dice: D6 {g.Die}",
        _ => null,
    };

    private static string Faces(RollRecord dice, int netDice)
    {
        var which = netDice > 0 ? "highest" : netDice < 0 ? "lowest" : "both";
        return $"Dice: rolled {string.Join(", ", dice.Rolled)}; kept {string.Join(", ", dice.Kept)} ({which}), total {dice.Total}";
    }

    // U178: what an Unforeseen Event does in this build.
    private static string UnforeseenEffect(Rules.Core.Scenarios.UnforeseenEvent e) => e switch
    {
        Rules.Core.Scenarios.UnforeseenEvent.RisingFog => ": Ranged Weapons have their Range halved this Turn and the next.",
        Rules.Core.Scenarios.UnforeseenEvent.RainMudAndGuts => ": -2 DICE to Melee Attacks this Turn and the next.",
        _ => ": the players place pits.",
    };

    private static string Names(System.Collections.Immutable.ImmutableArray<ModelId> ids) => ids.IsDefaultOrEmpty ? "no models" : string.Join(", ", ids.Select(i => i.Value));
}

// One combat log row in short: the actor's short id, a verb in capitals (null for events without an actor) and the rest.
public sealed record CompactRow(string? Actor, string? Verb, string Rest)
{
    public string Text => string.Join(" ", new[] { Actor, Verb, Rest }.Where(p => !string.IsNullOrEmpty(p)));
}

public enum RowOutcome
{
    None,
    Success,
    Failure,

}

public enum EventKind
{
    Other,
    Setup,
    Turn,
    Activation,
    Movement,
    Shooting,
    Charge,
    Fight,
    Injury,
    Status,
    Decision,
    Scoring,
    MatchEnd,
}
