using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// A stable fingerprint of a match state. The state is written out as plain text in a fixed field order
// (models sorted by id, enums by name, integers in invariant form), and the hash is SHA-256 of that
// text. Two machines with the same state always get the same text and the same hash, so a client can
// compare hashes after every event. Any change to the layout must bump Version.
public static class StateHash
{
    public const int Version = 5;

    public static string Canonical(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var sb = new StringBuilder();
        Line(sb, "trench-state", Version);

        if (state.Setup is { } setup)
        {
            Line(sb, "rules", setup.RulesVersion);
            Line(sb, "scenario", setup.ScenarioId);
            Line(sb, "turnLimit", setup.TurnLimit);
            Line(sb, "initiativeCount", setup.Profile.InitiativeCount);
            Line(sb, "moraleOrder", setup.Profile.MoraleOrder);
            Line(sb, "zones", string.Join(",", setup.ZoneIds));
            if (setup.Scenario is { } scenario)
            {
                WriteScenario(sb, scenario);
                foreach (var m in setup.Models)
                {
                    var prof = m.Profile!;
                    Line(sb, "profile", $"{m.Id.Value},move={prof.Movement.Thousandths},radius={prof.BaseRadius.Thousandths},range={prof.RangedRange.Thousandths},weapon={prof.RangedInjuryModifier},armour={prof.Armour},melee={Bool(prof.HasMeleeWeapon)},meleeMod={prof.MeleeInjuryModifier}{(prof.RangedAlsoMelee ? ",rangedAlsoMelee=yes" : "")}{ProfileDice(prof)}");
                }
            }
        }

        Line(sb, "phase", state.Phase);
        Line(sb, "turn", state.Turn);
        Line(sb, "turnEnded", state.TurnEnded);
        Line(sb, "deploymentFirst", state.DeploymentFirst);
        Line(sb, "lastDeployer", state.LastDeployer);
        Line(sb, "initiativeHolder", state.InitiativeHolder);
        Line(sb, "firstActivator", state.FirstActivator);
        Line(sb, "lastActivator", state.LastActivator);
        Line(sb, "activeModel", state.ActiveModel?.Value);
        Line(sb, "moraleFirst", state.MoraleFirst);
        Line(sb, "pending", state.Pending is { } p ? $"{p.Kind}:{p.Seat}" : null);
        Line(sb, "actions", (long)state.Actions);
        Line(sb, "movementHalved", state.MovementHalved);
        Line(sb, "scoredTurn", state.ScoredTurn);
        Line(sb, "inProgress", state.InProgress is { } r
            ? $"{r.Stage}:{r.Actor.Value}:{r.Target?.Value ?? "-"}:{r.BonusDice}:{r.PenaltyDice}:{Bool(r.Critical)}:{Bool(r.MarkersAsked)}:{r.Kind}:{Bool(r.FreeFight)}:{Bool(r.FriendlyFire)}:{r.ChargeDie}:{(r.DashPath.IsDefaultOrEmpty ? "-" : Path(r.DashPath))}{(r.ClimbAction == ActionsTaken.None ? "" : $":climb={(int)r.ClimbAction}")}{(r.InjuryDiceLater == 0 ? "" : $":injuryLater={r.InjuryDiceLater}")}{(r.Weapon == 0 ? "" : $":weapon={r.Weapon}")}{(r.OffHand ? ":offHand" : "")}{(r.Aimed is { } aimed ? $":aimed={aimed.Value}" : "")}{(r.BlastQueue.IsDefaultOrEmpty ? "" : $":blast={string.Join(";", r.BlastQueue.Select(q => q.Value))}")}{(r.ScatterInches == 0 ? "" : $":scatter={r.ScatterInches}")}{(r.BlastAt is { } landed ? $":at={landed.X.Thousandths},{landed.Y.Thousandths}" : "")}{(r.RiskyEnds ? ":riskyEnds" : "")}{(r.TreatStandUp ? ":standUp" : "")}{(r.Martyrdom ? $":martyr={string.Join(";", r.MartyrClose.Select(c => c.Value))}" : "")}{(r.Stage == RollStage.SelfRoll ? $":self={r.SelfAction}" : "")}{(r.Bloodbath ? ":bloodbath" : "")}{(r.GuardAsked ? ":guardAsked" : "")}{(r.BlessingsAsked ? ":blessingsAsked" : "")}{(r.SpellAsked ? ":spellAsked" : "")}{(r.BloodMagic ? ":bloodMagic" : "")}{(r.MoonAsked ? ":moonAsked" : "")}{(r.Moon == 0 ? "" : $":moon={r.Moon}")}{(r.Gut ? ":gut" : "")}{(r.DiveAsked ? ":diveAsked" : "")}{(r.Diving ? ":diving" : "")}{(r.DiveFailed ? ":diveFailed" : "")}{(r.DiveAttack ? ":diveAttack" : "")}{(r.SplitAsked ? ":splitAsked" : "")}"
            : null);
        Line(sb, "retreat", state.Retreat is { } t
            ? $"{t.Model.Value}:{Path(t.Path)}:{string.Join(";", t.Fought.Select(f => f.Value))}:{Bool(t.Closed)}"
                // Rules 1.1 (U155): Shadow-walker asked and cast, only when set.
                + (t.SpellAsked ? ":spellAsked" : "") + (t.Unseen ? ":unseen" : "")
            : null);
        Line(sb, "outcome", state.Outcome is { } o ? $"{(o.Winner?.ToString() ?? "-")}:{o.Reason}" : null);
        Line(sb, "rollOff", state.RollOff is { } ro ? $"{ro.Purpose}:{ro.Winner}" : null);
        Line(sb, "mustEndActivation", state.MustEndActivation);
        if (state.ReloadEnds)
        {
            Line(sb, "reloadEnds", true);
        }
        // Roster stage R3: only when set, so every match without second weapons, CLEAVE or BLOCK hashes as before.
        if (state.ShotWeapon != 0)
        {
            Line(sb, "shotWeapon", state.ShotWeapon);
        }
        if (state.Struck is { } struck)
        {
            Line(sb, "struck", $"{struck.Target.Value}:{struck.How}:{struck.Fed}");
        }
        if (state.Called is { } called)
        {
            Line(sb, "called", called.Value);
        }
        if (state.EyeRoll is { } eye)
        {
            Line(sb, "eyeRoll", $"{eye.Model.Value}:{string.Join(",", eye.Check.Dice.Rolled)}:{eye.Check.NetDice}:{Bool(eye.Check.Risky)}:{Bool(eye.Again)}");
        }
        if (state.CalledNow)
        {
            Line(sb, "calledNow", "1");
        }
        if (state.Dragging is { } dragged)
        {
            Line(sb, "dragging", dragged.Value);
        }
        if (state.Together is { } together)
        {
            Line(sb, "together", together.Value);
        }
        if (state.Boost is { } boost)
        {
            Line(sb, "boost", $"{boost.Model.Value}:{boost.What}");
        }
        if (state.SmokeQuarters != 0)
        {
            Line(sb, "smoke", state.SmokeQuarters);
        }
        if (state.Volley is { } volley)
        {
            Line(sb, "volley", $"{volley.Weapon}:{volley.Left}:{string.Join(";", volley.Targets.Select(t => t.Value))}{(volley.Reload ? ":reload" : "")}");
        }
        if (state.AttacksLeft is { } left)
        {
            Line(sb, "attacksLeft", $"{left.Attacker.Value}:{Bool(left.Free)}:{string.Join(";", left.Next.Select(n => $"{n.Weapon}{(n.OffHand ? "o" : "")}"))}{(left.Swung.IsEmpty ? "" : $":{string.Join(";", left.Swung.Select(m => m.Value))}")}");
        }
        if (!state.ChargedThisTurn.IsDefaultOrEmpty)
        {
            Line(sb, "chargedThisTurn", string.Join(";", state.ChargedThisTurn.Select(m => m.Value)));
        }
        // Roster stage R6b: only when set.
        if (state.Aiming)
        {
            Line(sb, "aiming", true);
        }
        if (state.CounterCharging)
        {
            Line(sb, "counterCharging", true);
        }
        // Hateful (U125): only when set.
        if (state.MustCharge is { } mustCharge)
        {
            Line(sb, "mustCharge", mustCharge.Value);
        }
        // Rules 1.1 (U139): set only for a model with Living Battering Ram.
        if (state.ActionsAtCharge != ActionsTaken.None)
        {
            Line(sb, "actionsAtCharge", (long)state.ActionsAtCharge);
        }
        // Rules 1.1 (U143): only while a Time Slip is offered.
        if (state.SlipOwed is { } slip)
        {
            Line(sb, "slipOwed", slip.Value);
        }
        // Rules 1.1 (U158): only while set.
        if (state.ClawsOwed is { } claws)
        {
            Line(sb, "clawsOwed", $"{claws.Model.Value}:{claws.Target.Value}");
        }
        if (!state.GutsOwed.IsDefaultOrEmpty)
        {
            Line(sb, "gutsOwed", string.Join(";", state.GutsOwed.Select(m => m.Value)));
        }
        if (!state.LedgesOwed.IsDefaultOrEmpty)
        {
            Line(sb, "ledgesOwed", string.Join(";", state.LedgesOwed.Select(o => $"{o.Model.Value}>{o.Cause?.Value}{(o.Thrown ? "!" : "")}")));
        }
        // Rules 1.1 (U208).
        if (!state.GearChecks.IsEmpty)
        {
            Line(sb, "gearChecks", string.Join(";", state.GearChecks.Select(c => $"{c.Model.Value}:{c.What}:{c.By.Value}")));
        }
        if (state.HeldShot is { } held)
        {
            Line(sb, "heldShot", $"{held.Stage}:{held.Actor.Value}:{held.Target?.Value}:{held.Weapon}:{held.BonusDice}:{held.PenaltyDice}:{held.InjuryDiceLater}");
        }
        if (!state.GearChoices.IsEmpty)
        {
            Line(sb, "gearChoices", string.Join(";", state.GearChoices.Select(c => $"{c.Model.Value}:{c.What}:{c.Subject?.Value ?? "-"}:{c.Reach}")));
        }
        if (!state.GearAsked.IsEmpty)
        {
            Line(sb, "gearAsked", string.Join(";", state.GearAsked.Select(c => $"{c.Model.Value}:{c.What}")));
        }
        if (!state.SetPieces.IsEmpty)
        {
            Line(sb, "setPieces", string.Join(";", state.SetPieces.Select(p => $"{p.Id}:{p.Seat}:{Point(p.At)}")));
        }
        // Where the charges are is one player's secret until they go off: only whose they are is hashed.
        if (!state.Planted.IsEmpty)
        {
            Line(sb, "planted", string.Join(";", state.Planted.Select(p => p.Owner.Value)));
        }
        if (!state.Razed.IsEmpty)
        {
            Line(sb, "razed", string.Join(";", state.Razed));
        }
        if (state.InProgress is { Gear: not Gear.None and var testing })
        {
            Line(sb, "gearRoll", testing);
        }
        if (state.LedgeFall is { } ledgeFall)
        {
            Line(sb, "ledgeFall", $"{ledgeFall.Model.Value};{ledgeFall.Tower};{ledgeFall.Drop.Thousandths};{ledgeFall.Cause?.Value};{ledgeFall.OnObjective}");
        }
        if (!state.DiveBonus.IsDefaultOrEmpty)
        {
            Line(sb, "diveBonus", string.Join(";", state.DiveBonus.Select(m => m.Value)));
        }
        if (!state.ClawsUsed.IsDefaultOrEmpty)
        {
            Line(sb, "clawsUsed", string.Join(";", state.ClawsUsed.Select(m => m.Value)));
        }
        // Rules 1.1 (U159): only while set.
        if (state.Charm is { } charm)
        {
            Line(sb, "charm", $"{charm.Model.Value}:{(long)charm.At}");
        }
        if (state.PushOwed is { } push)
        {
            Line(sb, "pushOwed", $"{push.Model.Value}:{Point(push.From)}{(push.Far ? "" : ":D3")}");
        }
        if (!state.Craters.IsDefaultOrEmpty)
        {
            Line(sb, "craters", string.Join(";", state.Craters.Select(p => $"{p.Id}:{Point(p.Centre)}:{p.Depth.Thousandths}")));
        }
        if (state.TerrainRound is { } terrain)
        {
            Line(sb, "terrain.round", $"{terrain.Next}{(terrain.Stopped ? ",alone" : "")}");
        }
        if (state.CratersOwed)
        {
            Line(sb, "cratersOwed", "yes");
        }
        if (state.CraterRound is { } craterRound)
        {
            Line(sb, "craterRound", $"{craterRound.Left}:{craterRound.Next}");
        }
        if (state.PitFall is { } pitFall)
        {
            Line(sb, "pitFall", $"{pitFall.Model.Value}:{pitFall.Pit}:{pitFall.Drop.Thousandths}:{pitFall.Cause?.Value ?? "-"}");
        }
        if (state.JumpFall is { } jumpFall)
        {
            Line(sb, "jumpFall", $"{jumpFall.Model.Value}:{jumpFall.Fall.From}:{jumpFall.Fall.At.X.Thousandths},{jumpFall.Fall.At.Y.Thousandths}:{jumpFall.Fall.Drop.Thousandths}");
        }
        if (!state.WorksUsed.IsDefaultOrEmpty)
        {
            Line(sb, "worksUsed", string.Join(";", state.WorksUsed));
        }
        if (!state.Shrines.IsDefaultOrEmpty)
        {
            Line(sb, "shrines", string.Join(";", state.Shrines.Select(s => $"{s.Id}:{s.Seat}:{s.Owner.Value}:{Point(s.At)}")));
        }
        if (!state.ShrinesAsked.IsDefaultOrEmpty)
        {
            Line(sb, "shrinesAsked", string.Join(";", state.ShrinesAsked.Select(m => m.Value)));
        }
        if (!state.ShrinesCaught.IsDefaultOrEmpty)
        {
            Line(sb, "shrinesCaught", string.Join(";", state.ShrinesCaught));
        }
        if (!state.PleasuresGiven.IsDefaultOrEmpty)
        {
            Line(sb, "pleasuresGiven", string.Join(";", state.PleasuresGiven.Select(m => m.Value)));
        }
        if (state.Lure is { } lure)
        {
            Line(sb, "lure", lure.Value);
        }
        if (state.Lured is { } lured)
        {
            Line(sb, "lured", lured.Value);
        }
        if (!state.Spurned.IsDefaultOrEmpty)
        {
            Line(sb, "spurned", string.Join(";", state.Spurned.Select(p => $"{p.Model.Value}>{p.Caster.Value}")));
        }
        if (state.CharmUsed)
        {
            Line(sb, "charmUsed", "yes");
        }
        if (state.Foreseen is { } seen)
        {
            Line(sb, "foreseen", $"{seen.Target.Value}:{string.Join(",", seen.Injury.Dice.Rolled)}/{string.Join(",", seen.Injury.Dice.Kept)}:{seen.Injury.NetDice}:{seen.Injury.Modifier}:{seen.Injury.TargetAlreadyDown}:{seen.Asked}:{seen.Cloaked}" + (seen.ProudAsked ? $":proud={seen.Proud}" : ""));
        }
        if (state.Vanishing is { } vanishing)
        {
            Line(sb, "vanishing", vanishing.Value);
        }
        if (!state.CloaksUsed.IsDefaultOrEmpty)
        {
            Line(sb, "cloaksUsed", string.Join(";", state.CloaksUsed.Select(m => m.Value)));
        }
        // Rules 1.1 (U147-U149): only while they last.
        if (state.Puppet is { } pull)
        {
            Line(sb, "puppet", $"{pull.Priest.Value}>{pull.Model.Value}:{pull.Die}");
        }
        if (!state.Rallying.IsDefaultOrEmpty)
        {
            Line(sb, "rallying", string.Join(";", state.Rallying.Select(m => m.Value)));
        }
        if (state.Split is { } split)
        {
            Line(sb, "split", $"{split.Model.Value}:{split.First.Value}:{split.Second.Value}:{split.Weapon}:{Bool(split.Fought)}");
        }
        // Rules 1.1 (U150, U151): only while they last.
        if (state.PervertOwed is { } pervert)
        {
            Line(sb, "pervertOwed", $"{pervert.Model.Value}:{pervert.Most}");
        }
        if (!state.SpellsCast.IsDefaultOrEmpty)
        {
            Line(sb, "spellsCast", string.Join(";", state.SpellsCast));
        }
        if (state.Casting is { } casting)
        {
            Line(sb, "casting", $"{casting.Spell}:{casting.Caster.Value}:{casting.Cost}");
        }
        if (state.Commanded is { } command)
        {
            Line(sb, "commanded", $"{command.Caster.Value}>{command.Fiend.Value}:{command.Order?.ToString() ?? "-"}:{(long)command.Actions}:{command.Aiming}:{command.CounterCharging}:{command.MovementHalved}:{(long)command.ActionsAtCharge}:{command.MustCharge?.Value ?? "-"}:{command.ShotWeapon}:{(command.Split is { } cs ? $"{cs.Model.Value}:{cs.First.Value}:{cs.Second.Value}:{cs.Weapon}:{Bool(cs.Fought)}" : "-")}{(command.Claws ? ":claws" : "")}");
        }
        if (!state.MarkersOwed.IsDefaultOrEmpty)
        {
            Line(sb, "markersOwed", string.Join(";", state.MarkersOwed.Select(o => $"{o.Source.Value}>{string.Join(",", o.Targets.Select(t => t.Value))}")));
        }
        // Trench Warfare only (trench-maps stage S6), so every other match hashes exactly as before.
        if (state.Attacker is { } attacker)
        {
            Line(sb, "attacker", attacker);
        }
        if (state.LastTurn is { } last)
        {
            Line(sb, "lastTurn", last);
        }
        // Mine Markers (Trench Warfare, p. 162), once set up. The duds are secret and never written, so the attacker's view
        // of the match, which does not know them, hashes the same as the server's.
        if (state.MinesLaid)
        {
            Line(sb, "mines", string.Join(";", state.Mines.Select(m => $"{m.Id}@{Point(m.At)}")));
        }
        // Rules 1.1 (U146): MINED terrain pieces, once there are any.
        if (!state.Mined.IsEmpty)
        {
            Line(sb, "mined", string.Join(";", state.Mined));
        }
        if (state.MineStop is { } stop)
        {
            Line(sb, "mineStop", $"{stop.Model.Value}:{Path(stop.Path)}:{string.Join(";", stop.Stops.Select(p => $"{p.Marker}@{Point(p.At)}#{p.Next}{(p.Terrain ? "!" : "")}"))}:{stop.Index}:{Bool(stop.Revealed)}:{Bool(stop.Live)}:{Bool(stop.EndsActivation)}");
        }

        // Glorious Deeds (U96, hash version 5): written only once there is something to say.
        var d = state.Deeds;
        static string Deed(CompletedDeed c) => $"{c.Deed}:{c.Seat}:{c.Model?.Value ?? "-"}";
        static string Ids(IEnumerable<ModelId> ids) => string.Join(";", ids.Select(i => i.Value));
        void Optional(string key, bool present, object value)
        {
            if (present)
            {
                Line(sb, key, value);
            }
        }
        Optional("deeds.completed", !d.Completed.IsEmpty, string.Join(",", d.Completed.Select(Deed)));
        Optional("deeds.owed", !d.Owed.IsEmpty, string.Join(",", d.Owed.Select(Deed)));
        Optional("deeds.longRange", d.ShotAtLongRange, true);
        Optional("deeds.meleeTakedowns", !d.MeleeTakedowns.IsEmpty, Ids(d.MeleeTakedowns));
        Optional("deeds.beganDown", d.ActiveBeganDown, true);
        Optional("deeds.retreatingFrom", !d.RetreatingFrom.IsEmpty, Ids(d.RetreatingFrom));
        Optional("deeds.retreatedFrom", !d.RetreatedFrom.IsEmpty, Ids(d.RetreatedFrom));
        Optional("deeds.chargedInTrench", d.ChargedInTrench is not null, d.ChargedInTrench?.Value ?? "-");
        Optional("deeds.mineSurvivals", !d.MineSurvivals.IsEmpty, Ids(d.MineSurvivals));
        Optional("deeds.takedowns", !d.Takedowns.IsEmpty, string.Join(";", d.Takedowns.Select(t => $"{t.By.Value}>{t.Of.Value}")));
        Optional("deeds.unseen", !d.UnseenAtStart.IsEmpty, Ids(d.UnseenAtStart));
        Optional("deeds.riskyPassed", d.RiskyPassed > 0, d.RiskyPassed);
        Optional("deeds.summits", !d.Summits.IsEmpty, string.Join(",", d.Summits));
        Optional("deeds.lungs", !d.Lungs.IsEmpty, string.Join(",", d.Lungs));
        Optional("deeds.inCover", d.ShotInCover, true);
        Optional("deeds.shooterCover", d.ShooterInCover, true);
        Optional("deeds.relics", !d.RelicsClaimed.IsEmpty, string.Join(",", d.RelicsClaimed));
        // U174: a Top Priority pick is secret, so only whether it was made is written (every view hashes the same).
        Optional("priority.one", state.One.PriorityChosen, true);
        Optional("priority.two", state.Two.PriorityChosen, true);
        Optional("priorities.revealed", state.PrioritiesRevealed, true);
        // U176: Supply Raid.
        if (state.Raid is { } raid)
        {
            Line(sb, "raid", $"{raid.Attacker};{raid.AttackerExtra};{raid.Scored}");
            Optional("raid.caches", !raid.Caches.IsEmpty, string.Join(";", raid.Caches.Select(c => $"{c.Id}@{Point(c.At)}:{c.Destroyed}")));
        }
        // U176, U177: reinforcements; U177: Relic Hunt's claims.
        if (Scenarios.Reinforcements.Uses(state.Setup))
        {
            var rf = state.Reinforcing;
            Line(sb, "reinforcing", $"{rf.ReinforcedTurn};" + (rf.Wave is { } w ? $"{w.Limit}:{w.First}:{w.One}:{w.Two}:{w.Last?.ToString() ?? "-"}" : "-"));
        }
        if (state.Below is { } below)
        {
            Line(sb, "samples", $"{string.Join(",", below.Taken)};{string.Join(",", below.Loose.Select(l => $"{l.At}:{l.Count}"))};"
                + $"{string.Join(",", below.Carried.Select(c => $"{c.Model.Value}:{c.Count}:{c.Stolen}"))};{string.Join(",", below.Extractors.Select(x => x.Value))};"
                + $"{below.Reacting?.Value ?? "-"};{string.Join(",", below.Injuries.Select(i => $"{i.Model.Value}:{i.Causer?.Value ?? "-"}"))};{below.StartedInPit?.Value ?? "-"}");
        }
        if (state.Train is { } train)
        {
            Line(sb, "train", $"{string.Join(",", train.Unlocked)};{string.Join(",", train.Loose.Select(c => $"{c.Id}:{c.At}"))};"
                + $"{string.Join(",", train.Carried.Select(c => $"{c.Id}:{c.Model.Value}"))};{train.Crates};{train.Revealing?.Wagon ?? "-"};{string.Join(",", train.Escaped.Select(m => m.Value))};"
                + $"{string.Join(",", train.Unlocks.Select(u => $"{u.Model.Value}:{u.Wagon}"))};{string.Join(",", train.Holds.Select(h => $"{h.Model.Value}:{h.Count}"))}");
        }
        if (state.Dragon is { } drg)
        {
            Line(sb, "dragon", $"{drg.At};{drg.Slain};{drg.Down};{drg.Markers};{drg.Undying};{drg.Defiant};{drg.ActedTurn};{drg.RouseOwed};{drg.ActOwed};{drg.Acting};{drg.MoveFirst};{drg.Moved};{drg.Struck};{drg.Prey?.Value ?? "-"};"
                + $"{string.Join(",", drg.Blows.Select(b => $"{b.Target.Value}:{b.Hit}"))};{string.Join(",", drg.Attackers.Select(a => $"{a.Model.Value}:{a.Turn}"))};{drg.KillTurn};{drg.KillsOne};{drg.KillsTwo}");
        }
        Optional("relics", !state.RelicClaims.IsEmpty, string.Join(";", state.RelicClaims.Select(c => $"{c.Relic}:{c.Seat}:{c.Model.Value}")));
        Optional("relics.scored", state.RelicsScoredTurn > 0, state.RelicsScoredTurn);
        // U178: Hunt for Heroes. The Marks and Assets are secret until revealed, so only how many were named is written.
        if (Scenarios.HuntForHeroes.Is(state.Setup))
        {
            Line(sb, "hunt", $"{state.One.HuntPicked}:{state.One.MarkCount};{state.Two.HuntPicked}:{state.Two.MarkCount};{state.UnforeseenTurn};{state.FogUntil};{state.MudUntil};{state.MarksRevealed}");
            if (state.MarksRevealed)
            {
                Line(sb, "hunt.picks", $"{Ids(Scenarios.HuntForHeroes.MarksOf(state.One))}>{state.One.Asset?.Value ?? "-"};{Ids(Scenarios.HuntForHeroes.MarksOf(state.Two))}>{state.Two.Asset?.Value ?? "-"}");
            }
        }
        // U179: Don't Breathe.
        if (Scenarios.DontBreathe.Is(state.Setup))
        {
            Line(sb, "gas", $"{state.GasExtra};{state.BunkersScored};{string.Join(",", state.BunkersDown)};{state.GasOwed?.Id ?? "-"};"
                + string.Join(",", state.GasClouds.Select(c => $"{c.Id}@{Point(c.At)}"))
                + $";{state.DemolitionsScoredTurn};{string.Join(",", state.BlownThisTurn)};{string.Join(",", state.DemosUsed.Select(m => m.Value))};"
                + string.Join(",", state.Demos.Select(d => $"{d.Model.Value}>{d.Bunker}")) + ";"
                + string.Join(",", state.Explosions.Select(x => $"{x.Source}@{Point(x.At)}/{x.Causer?.Value ?? "-"}/{x.Gas}/{x.Started}/{x.Killed}/{x.Far}/{string.Join("+", x.Left.Select(m => m.Value))}")));
        }

        foreach (var seat in new[] { state.One, state.Two })
        {
            Line(sb, $"seat.{seat.Seat}", string.Join(
                ",",
                $"zone={seat.ZoneId ?? "-"}",
                $"shaken={Bool(seat.Shaken)}",
                $"fled={Bool(seat.Fled)}",
                $"checked={Bool(seat.MoraleChecked)}",
                $"outcome={seat.MoraleOutcome?.ToString() ?? "-"}",
                $"vp={seat.VictoryPoints}",
                $"mustFlee={Bool(seat.MustFlee)}") + (seat.MoraleDice == 0 ? "" : $",moraleDice={seat.MoraleDice}"));
        }

        foreach (var m in state.Models.OrderBy(m => m.Id.Value, StringComparer.Ordinal))
        {
            Line(sb, "model", string.Join(
                ",",
                m.Id.Value,
                m.Seat,
                m.Status,
                $"deployed={Bool(m.Deployed)}",
                $"activated={Bool(m.ActivatedThisTurn)}",
                $"at={(m.Position is { } at ? Point(at) : "-")}",
                $"markers={m.BloodMarkers}") + (m.ToughSpent ? ",tough=spent" : "") + (m.WardSpent ? ",ward=spent" : "") + (m.DugInAt is { } dug ? $",dugIn={Point(dug)}" : "") + (m.MartyrdomSpent ? ",martyrdom=spent" : "") + (m.TalismansUsed == 0 ? "" : $",talismansUsed={m.TalismansUsed}") + (m.Hidden ? ",hidden=yes" : "") + (m.InfectionMarkers == 0 ? "" : $",infection={m.InfectionMarkers}") + (m.BlessingMarkers == 0 ? "" : $",blessing={m.BlessingMarkers}") + (m.SinMarkers == 0 ? "" : $",sin={m.SinMarkers}") + (m.Element == WeaponKeywords.None ? "" : $",element={m.Element}") + (m.Under ? ",under=yes" : "") + (m.Facing is { } facing ? $",facing={Point(facing)}" : "") + (m.WeaponsSpent == 0 ? "" : $",weaponsSpent={m.WeaponsSpent}") + (m.KitSpent == KitUses.None ? "" : $",kitSpent={m.KitSpent}") + (m.LuckSpent == 0 ? "" : $",luckSpent={m.LuckSpent}") + (m.GearOn == Gear.None ? "" : $",gearOn={m.GearOn}"));
        }
        return sb.ToString();
    }

    public static string Compute(MatchState state) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(state))));

    private static string Point(Point2 p) => $"{p.X.Thousandths}/{p.Y.Thousandths}";

    private static string Path(IEnumerable<Point2> path) => string.Join(";", path.Select(Point));

    // One rectangle as before; joined parts (trench-maps stage S2) in their fixed order, joined by "+".
    private static string Rectangle(Footprint f) => string.Join("+", f.Parts.Select(p => $"{Point(p.Min)}-{Point(p.Max)}"));

    // Terrain and zones are written in id order (the Battlefield already sorts them).
    private static void WriteScenario(StringBuilder sb, Scenario scenario)
    {
        var field = scenario.Battlefield;
        Line(sb, "table", $"{field.Width.Thousandths}x{field.Height.Thousandths}");
        foreach (var z in field.Zones)
        {
            Line(sb, "zone", $"{z.ZoneId},{Rectangle(z.Area)}");
        }
        foreach (var t in field.Terrain)
        {
            WriteTerrain(sb, "terrain", t);
        }
        // Pieces the players have still to place (U199), likewise.
        foreach (var t in scenario.Kit)
        {
            WriteTerrain(sb, "kit", t);
        }
        // Raised ground only (U197), likewise.
        foreach (var r in field.Raised)
        {
            Line(sb, "raised", $"{r.Id},{Rectangle(r.Footprint)},height={r.Height.Thousandths}{(r.Bridge ? ",bridge" : "")}");
        }
        Line(sb, "objectives", string.Join(",", scenario.ObjectiveIds));
    }

    private static void WriteTerrain(StringBuilder sb, string name, TerrainBlock t)
    {
        Line(sb, name, $"{t.Id},{Rectangle(t.Footprint)},{t.Profile},{(int)t.Kind},{t.Surface},walkable={Bool(t.IsWalkable)}");
        // Towers only (towers proposal, T1), so every battlefield without one hashes exactly as before.
        if (t.Climb is { } climb)
        {
            Line(sb, "climb", $"{t.Id},height={climb.Height.Thousandths},{string.Join(";", climb.Ladders.Select(l => $"{l.Id}@{Point(l.At)}"))}");
        }
        // Trenches only (trench-maps stage S3), likewise.
        if (t.Depth is { } depth)
        {
            Line(sb, "trench", $"{t.Id},depth={depth.Thousandths}");
        }
        // Smoke only (rules 1.1, U133), likewise.
        if (t.Smoke)
        {
            Line(sb, "smoke", t.Id);
        }
    }

    private static string Bool(bool value) => value ? "1" : "0";

    // Roster stage R1: a profile's dice, written only when not zero so every existing setup hashes as before.
    private static string ProfileDice(ModelProfile p)
    {
        var parts = new[]
        {
            ("rangedDice", p.RangedDice), ("meleeDice", p.MeleeDice), ("rangedWeaponDice", p.RangedWeaponDice),
            ("rangedWeaponInjuryDice", p.RangedWeaponInjuryDice), ("meleeWeaponDice", p.MeleeWeaponDice),
            ("meleeWeaponInjuryDice", p.MeleeWeaponInjuryDice),
        };
        return string.Concat(parts.Where(x => x.Item2 != 0).Select(x => $",{x.Item1}={x.Item2}"))
            + (p.RangedWeaponKeywords == WeaponKeywords.None ? "" : $",rangedWeaponKeywords={p.RangedWeaponKeywords}")
            + (p.MeleeWeaponKeywords == WeaponKeywords.None ? "" : $",meleeWeaponKeywords={p.MeleeWeaponKeywords}")
            // U195: the short side of an oval base, only when present.
            + (p.NarrowRadius is { } narrow ? $",narrow={narrow.Thousandths}" : "")
            // U235: and its long side.
            + (p.LongRadius is { } length ? $",long={length.Thousandths}" : "")
            // Roster stage R3: second weapons, CLEAVE, BLOCK and IMPERVIOUS, only when present.
            + (p.MeleeWeaponCleave == 0 ? "" : $",meleeWeaponCleave={p.MeleeWeaponCleave}")
            + (p.Block ? ",block=yes" : "")
            + (p.ImperviousArmour == 0 ? "" : $",imperviousArmour={p.ImperviousArmour}")
            + (p.SecondRangedWeapon is { } r ? $",secondRanged={WeaponText(r)}" : "")
            + (p.SecondMeleeWeapon is { } m ? $",secondMelee={WeaponText(m)}" : "")
            // Roster stage R4a: grenades and NEGATE, only when present.
            + (p.Grenade is { } g ? $",grenade={WeaponText(g)}" : "")
            + (p.Negates == WeaponKeywords.None ? "" : $",negates={p.Negates}")
            + (p.Element == WeaponKeywords.None ? "" : $",element={p.Element},elementSlots={p.ElementSlots}")
            + (p.FlameWeapon == 0 ? "" : $",flameWeapon={p.FlameWeapon}")
            // Roster stage R4b: BLAST, only when present.
            + (p.RangedWeaponBlast == 0 ? "" : $",blast={p.RangedWeaponBlast}")
            // Roster stage R5b: FEAR, NEGATE FEAR, TOUGH, NEGATE HEAVY and LEADER, only when present.
            + (p.Traits == ModelTraits.None ? "" : $",traits={p.Traits}")
            // Rules 1.1 (U200), only when present.
            + (p.Perks == Perks.None ? "" : $",perks={p.Perks}")
            + (p.Rites == Rites.None ? "" : $",rites={p.Rites}")
            + (p.Gear == Gear.None ? "" : $",gear={p.Gear}")
            + (p.Kit is null ? "" : $",kit={string.Join("+", p.KitPieces().Select(k => k.Id))}")
            // Roster stage R5c: battlekit that changes Injury Rolls, only when present.
            + (p.InjuryDiceTaken == 0 ? "" : $",injuryDiceTaken={p.InjuryDiceTaken}")
            + (p.MeleeInjuryBonus == 0 ? "" : $",meleeInjuryBonus={p.MeleeInjuryBonus}")
            // Roster stage R5d: battlekit for Risky rolls and Cover, only when present.
            + (p.KeepsGoingAfterRisky ? ",keepsGoing=yes" : "")
            + (p.ClimbDice == 0 ? "" : $",climbDice={p.ClimbDice}")
            + (p.Fanfare ? ",fanfare=yes" : "")
            + (p.BlendsIn ? ",blendsIn=yes" : "")
            // Roster stage R5e: the Urn's aura and the Lamb's ward, only when present.
            + (p.SinisterWhispers ? ",whispers=yes" : "")
            + (p.WardedByBlood ? ",warded=yes" : "")
            // Roster stage R5f: the COVER keyword, only when present.
            + (p.HasCover ? ",cover=yes" : "")
            + (p.DigsIn ? ",digsIn=yes" : "")
            // Roster stage R5g: BLOOD MARKERS on nearby enemies, only when present.
            + (p.BurnsAtActivationEnd ? ",burnsAtEnd=yes" : "")
            + (p.BurnsWhenTakenOut ? ",burnsWhenOut=yes" : "")
            // Roster stage R5h: the Treat ACTION, only when present.
            + (p.Treats ? ",treats=yes" : "")
            + (p.HealingWaters ? ",healingWaters=yes" : "")
            // Roster stage R5i: the Grind to Dust ACTION, only when present.
            + (p.GrindsToDust ? ",grinds=yes" : "")
            // Roster stage R5j: the Martyrdom Device, only when present.
            + (p.Martyrdom ? ",martyrdom=yes" : "")
            // Roster stage R5k: Talismans, only when present.
            + (p.Talismans == 0 ? "" : $",talismans={p.Talismans}")
            + (p.Blessed == 0 ? "" : $",blessed={p.Blessed}")
            // U171: the model's cost, only when present.
            + (p.CostDucats == 0 ? "" : $",costDucats={p.CostDucats}")
            + (p.CostGlory == 0 ? "" : $",costGlory={p.CostGlory}")
            // Roster stage R6a: New Antioch abilities, only when present.
            + (p.ShotsIgnoreMarkers ? ",shotsIgnoreMarkers=yes" : "")
            + (p.ExpertMedic ? ",expertMedic=yes" : "")
            + (p.FinishesTheFallen ? ",finishesTheFallen=yes" : "")
            + (p.ExtraChargeDie ? ",extraChargeDie=yes" : "")
            + (p.InspiresFaithful ? ",inspires=yes" : "")
            // Roster stage R6b: Aim and Fortify ACTIONS, only when present.
            + (p.Aims ? ",aims=yes" : "")
            + (p.Fortifies ? ",fortifies=yes" : "")
            // Roster stage R6c: number-changing abilities, only when present.
            + (p.Agile ? ",agile=yes" : "")
            + (p.SwiftDash ? ",swiftDash=yes" : "")
            + (p.QuickToRise ? ",quickToRise=yes" : "")
            + (p.UndeadFortitude ? ",undeadFortitude=yes" : "")
            + (p.AbioticLife ? ",abioticLife=yes" : "")
            + (p.Stealthy ? ",stealthy=yes" : "")
            + (p.HuntsTheTough ? ",huntsTheTough=yes" : "")
            + (p.CounterCharge ? ",counterCharge=yes" : "")
            + (p.MementoMori ? ",mementoMori=yes" : "")
            // Roster stage R6d: Trample and Overwhelming Horde, only when present.
            + (p.Tramples ? ",tramples=yes" : "")
            + (p.Hateful ? ",hateful=yes" : "")
            + (p.Hides ? ",hides=yes" : "")
            + (p.Mehteran ? ",mehteran=yes" : "")
            + (p.CovetedPosition ? ",covetedposition=yes" : "")
            + (p.TooProud ? ",tooproud=yes" : "")
            + (p.FieldShrine ? ",fieldshrine=yes" : "")
            + (p.LightOfSamael ? ",lightofsamael=yes" : "")
            + (p.ChargeOfHatred ? ",chargeofhatred=yes" : "")
            + (p.CharmOfAcedia ? ",charmofacedia=yes" : "")
            + (p.ForbiddenPleasures ? ",forbiddenpleasures=yes" : "")
            + (p.Daemonium ? ",daemonium=yes" : "")
            + (p.CallOfTheFlesh ? ",calloftheflesh=yes" : "")
            + (p.ExquisitePain ? ",exquisitepain=yes" : "")
            + (p.StealsMarkers ? ",stealsmarkers=yes" : "")
            + (p.EaterOfTheFlesh ? ",eateroftheflesh=yes" : "")
            + (p.BellyOfTheBeast ? ",bellyofthebeast=yes" : "")
            + (p.MorpheanMind ? ",morpheanmind=yes" : "")
            + (p.ProudDefiance ? ",prouddefiance=yes" : "")
            + (p.Mends ? ",mends=yes" : "")
            + (p.Minehelm ? ",minehelm=yes" : "")
            + (p.LeftHandPath ? ",lefthandpath=yes" : "")
            + (p.OracleCloak ? ",oraclecloak=yes" : "")
            + (p.AbyssalClaws ? ",abyssalclaws=yes" : "")
            + (p.ElementalChange ? ",elementalchange=yes" : "")
            + (p.BurstingGut ? ",burstinggut=yes" : "")
            + (p.ShadowWalker ? ",shadowwalker=yes" : "")
            + (p.AlchemicalFire ? ",alchemicalfire=yes" : "")
            + (p.ChainFiend ? ",chainfiend=yes" : "")
            + (p.Slavemaster ? ",slavemaster=yes" : "")
            + (p.SerpentMoon ? ",serpentmoon=yes" : "")
            + (p.BurningInferno ? ",burninginferno=yes" : "")
            + (p.RainingBlood ? ",rainingblood=yes" : "")
            + (p.BloodMagic ? ",bloodmagic=yes" : "")
            + (p.BlackHeart ? ",blackheart=yes" : "")
            + (p.GloryLost ? ",glorylost=yes" : "")
            + (p.Totemic ? ",totemic=yes" : "")
            + (p.BeaconOfCorruption ? ",beaconofcorruption=yes" : "")
            + (p.MortalSuffering ? ",mortalsuffering=yes" : "")
            + (p.TemporalAssassin ? ",temporalassassin=yes" : "")
            + (p.Loudspeakers ? ",loudspeakers=yes" : "")
            + (p.PuppetMaster ? ",puppetmaster=yes" : "")
            + (p.Defuses ? ",defuses=yes" : "")
            + (p.SetsMines ? ",setsmines=yes" : "")
            + (p.GreedyHearts ? ",greedyhearts=yes" : "")
            + (p.Valuable ? ",valuable=yes" : "")
            + (p.Proboscis ? ",proboscis=yes" : "")
            + (p.ParasiteHost ? ",parasitehost=yes" : "")
            + (p.FlyLord ? ",flylord=yes" : "")
            + (p.TimeSlip ? ",timeslip=yes" : "")
            + (p.Guards ? ",guards=yes" : "")
            + (p.Absorbs ? ",absorbs=yes" : "")
            + (p.BatteringRam ? ",batteringram=yes" : "")
            + (p.PathOfRighteousness ? ",pathofrighteousness=yes" : "")
            + (p.ForwardPositions ? ",forwardpositions=yes" : "")
            + (p.Horde ? ",horde=yes" : "")
            // Roster stage R6e: Enforced Orthodoxy and Laying on of Hands, only when present.
            + (p.EnforcesOrthodoxy ? ",orthodoxy=yes" : "")
            + (p.LaysOnHands ? ",laysOnHands=yes" : "");
    }

    private static string WeaponText(Weapon w) =>
        $"{w.Range.Thousandths}/{w.InjuryModifier}/{w.Dice}/{w.InjuryDice}/{w.Keywords}/{Bool(w.AlsoMelee)}/{w.Cleave}{(w.Blast == 0 ? "" : $"/blast={w.Blast}")}";

    private static void Line(StringBuilder sb, string key, object? value)
    {
        sb.Append(key).Append('=');
        sb.Append(value switch
        {
            null => "-",
            bool b => Bool(b),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        });
        sb.Append('\n');
    }
}
