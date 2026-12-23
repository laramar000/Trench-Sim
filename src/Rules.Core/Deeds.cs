using System.Collections.Immutable;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Rules.Core;

// Glorious Deeds (pp. 149-150; Scenario I p. 153, Scenario IV p. 163; U96). The reducer keeps what the deeds need to
// know (DeedState) as each event is applied, and marks a deed owed the moment an event completes it; the turn sequence
// then announces it with GloriousDeedCompleted, which adds its Victory Point. Each deed is completed once per game, by
// whoever completes it first. Every deed here is completed by one model's attack, roll or Morale Check, so two seats
// can never complete one at the same moment and the book's roll-off for that case never arises.
// Not built: Victory or Death is for campaigns only. Rules 1.1 removed Sniper and Cast Them Down from Scenario I (U134).
public static class Deeds
{
    private static readonly ImmutableArray<GloriousDeed> ClaimDeeds =
        [GloriousDeed.Bloodletting, GloriousDeed.HoldYourGround, GloriousDeed.LordOfWar, GloriousDeed.ResistAndBite, GloriousDeed.SuicidalBravery];

    private static readonly ImmutableArray<GloriousDeed> TrenchDeeds =
        [GloriousDeed.GoodHunting, GloriousDeed.Headshot, GloriousDeed.HoldYourGround, GloriousDeed.IntoTheTrenches, GloriousDeed.SurviveToTellTheTale];

    // U169: Scenario IX, Fields of Glory (pp. 185-186); Death From Above since the Diving Charge (U173).
    private static readonly ImmutableArray<GloriousDeed> FieldsDeeds =
        [GloriousDeed.DeathFromAbove, GloriousDeed.EliteHunter, GloriousDeed.NoEscape, GloriousDeed.PersonalRevenge, GloriousDeed.Reaper, GloriousDeed.RiskItAll, GloriousDeed.TheRealKiller, GloriousDeed.TrenchRaider];

    // U174: Scenario XI, The High Ground (p. 194); Back to the Mud by the ledge Fall (U175).
    private static readonly ImmutableArray<GloriousDeed> HighGroundDeeds =
        [GloriousDeed.BackToTheMud, GloriousDeed.DeathFromAbove, GloriousDeed.DownWithYou, GloriousDeed.KingOfTheHill];

    // U176: Scenario VII, Supply Raid (p. 180).
    private static readonly ImmutableArray<GloriousDeed> RaidDeeds =
        [GloriousDeed.DaringRaid, GloriousDeed.HoldYourGround, GloriousDeed.Rampage, GloriousDeed.SaveTheSupplies, GloriousDeed.StopThem];

    // U177: Scenario III, Relic Hunt (p. 159).
    private static readonly ImmutableArray<GloriousDeed> RelicDeeds =
        [GloriousDeed.BloodSacrifice, GloriousDeed.CastThemDown, GloriousDeed.ProtectTheRelic, GloriousDeed.RelicHunter, GloriousDeed.ResistAndBite, GloriousDeed.Sniper];

    // U178: Scenario II, Hunt for Heroes (p. 156); Dangerous Fall since U191.
    private static readonly ImmutableArray<GloriousDeed> HuntDeeds =
        [GloriousDeed.DeathFromAbove, GloriousDeed.HighRiskHighReward, GloriousDeed.KillTheirLeaders, GloriousDeed.LongShot, GloriousDeed.DangerousFall];

    // U194: Scenario VI, Dragon Hunt (rules 1.1); Dragon Slayer and Off My Back need climbing onto it.
    private static readonly ImmutableArray<GloriousDeed> DragonDeeds = [GloriousDeed.FireWithFire, GloriousDeed.SkewedPriorities, GloriousDeed.TheOtherDragon, GloriousDeed.DragonSlayer, GloriousDeed.OffMyBack];

    // U193: Scenario V, Armoured Train (rules 1.1).
    private static readonly ImmutableArray<GloriousDeed> TrainDeeds =
        [GloriousDeed.MeatGrinder, GloriousDeed.NoStoneUnturned, GloriousDeed.OverTheEnemyLine, GloriousDeed.SupplyRun, GloriousDeed.TrainKing];

    // U192: Scenario VIII, From Below (rules 1.1).
    private static readonly ImmutableArray<GloriousDeed> BelowDeeds =
        [GloriousDeed.ForScience, GloriousDeed.IchorFrenzy, GloriousDeed.SadisticWretch, GloriousDeed.SplashBack, GloriousDeed.VialThief];

    // U179: Scenario X, Don't Breathe (p. 189). Deep Breaths is not built: moving into a Gas Cloud's 6" only places a
    // BLOOD MARKER as a model activates, which never takes a model Out of Action by itself.
    private static readonly ImmutableArray<GloriousDeed> BreatheDeeds =
        [GloriousDeed.BurningSight, GloriousDeed.Combustive, GloriousDeed.IronLungs, GloriousDeed.PoisonousRage];

    public const int VictoryPoints = 1;

    // The Victory Points a deed gives: 1, and 1 more for Elite Hunter, Personal Revenge and Risk It All and 2 more for Trench Raider
    // (Fields of Glory, p. 186), 1 more for Dragon Slayer (Dragon Hunt, U196).
    public static int PointsFor(GloriousDeed deed) => deed switch
    {
        GloriousDeed.EliteHunter or GloriousDeed.PersonalRevenge or GloriousDeed.RiskItAll or GloriousDeed.DragonSlayer => VictoryPoints + 1,
        GloriousDeed.TrenchRaider => VictoryPoints + 2,
        _ => VictoryPoints,
    };

    // U169: a trench section a warband can capture for Trench Raider: at least this long, wholly within this distance of
    // the enemy deployment zone; captured with a friendly model in it and no enemy model within 1" of it.
    public static readonly Length RaidLength = Length.FromInches(6);
    public static readonly Length RaidReach = Length.FromInches(8);

    // The deed's title as the book prints it.
    public static string Name(GloriousDeed deed) => deed switch
    {
        GloriousDeed.Bloodletting => "Bloodletting",
        GloriousDeed.HoldYourGround => "Hold Your Ground",
        GloriousDeed.LordOfWar => "Lord of War",
        GloriousDeed.ResistAndBite => "Resist and Bite",
        GloriousDeed.GoodHunting => "Good Hunting",
        GloriousDeed.Headshot => "Headshot",
        GloriousDeed.IntoTheTrenches => "Into the Trenches!",
        GloriousDeed.SurviveToTellTheTale => "Survive to Tell the Tale",
        GloriousDeed.SuicidalBravery => "Suicidal Bravery",
        GloriousDeed.EliteHunter => "Elite Hunter",
        GloriousDeed.NoEscape => "No Escape",
        GloriousDeed.PersonalRevenge => "Personal Revenge",
        GloriousDeed.Reaper => "Reaper",
        GloriousDeed.TheRealKiller => "The Real Killer",
        GloriousDeed.TrenchRaider => "Trench Raider",
        GloriousDeed.RiskItAll => "Risk It All",
        GloriousDeed.DeathFromAbove => "Death From Above",
        GloriousDeed.DownWithYou => "Down with You",
        GloriousDeed.KingOfTheHill => "King of the Hill",
        GloriousDeed.BackToTheMud => "Back to the Mud",
        GloriousDeed.DaringRaid => "Daring Raid",
        GloriousDeed.Rampage => "Rampage",
        GloriousDeed.SaveTheSupplies => "Save the Supplies!",
        GloriousDeed.StopThem => "Stop Them!",
        GloriousDeed.BloodSacrifice => "Blood Sacrifice",
        GloriousDeed.CastThemDown => "Cast Them Down",
        GloriousDeed.ProtectTheRelic => "Protect the Relic",
        GloriousDeed.RelicHunter => "Relic Hunter",
        GloriousDeed.ForScience => "For Science",
        GloriousDeed.IchorFrenzy => "Ichor Frenzy",
        GloriousDeed.SadisticWretch => "Sadistic Wretch",
        GloriousDeed.VialThief => "Vial Thief",
        GloriousDeed.SplashBack => "Splash Back",
        GloriousDeed.NoStoneUnturned => "No Stone Left Unturned",
        GloriousDeed.SupplyRun => "Supply Run",
        GloriousDeed.TrainKing => "King of the Hill",
        GloriousDeed.OverTheEnemyLine => "Over the Enemy Line",
        GloriousDeed.MeatGrinder => "Meat Grinder",
        GloriousDeed.FireWithFire => "Fire With Fire",
        GloriousDeed.SkewedPriorities => "Skewed Priorities",
        GloriousDeed.TheOtherDragon => "The Other Dragon",
        GloriousDeed.DragonSlayer => "Dragon Slayer",
        GloriousDeed.OffMyBack => "Off My Back",
        GloriousDeed.Sniper => "Sniper",
        GloriousDeed.LongShot => "Sharp Shooter",
        GloriousDeed.HighRiskHighReward => "High Risk, High Reward",
        GloriousDeed.DangerousFall => "Dangerous Fall",
        GloriousDeed.KillTheirLeaders => "Kill their Leaders",
        GloriousDeed.BurningSight => "Burning Sight",
        GloriousDeed.Combustive => "Combustive",
        GloriousDeed.IronLungs => "Iron Lungs",
        GloriousDeed.PoisonousRage => "Poisonous Rage",
        _ => throw new ArgumentOutOfRangeException(nameof(deed)),
    };

    // What completes the deed, in short (pp. 150, 153, 163), for the scenario card.
    public static string Condition(GloriousDeed deed) => deed switch
    {
        GloriousDeed.Bloodletting => "an attack puts a sixth Blood Marker on an enemy model",
        GloriousDeed.HoldYourGround => "the first warband to pass a Morale Check",
        GloriousDeed.LordOfWar => "one model takes two enemy models Out of Action in melee in one Turn",
        GloriousDeed.ResistAndBite => "a model that began its activation Down takes an enemy model Out of Action in that activation",
        GloriousDeed.GoodHunting => "a model takes an enemy model Out of Action with a Long Range ranged attack",
        GloriousDeed.Headshot => "a model that retreated earlier in its activation takes Out of Action an enemy it retreated from",
        GloriousDeed.IntoTheTrenches => "a model charges an enemy model in a trench and takes it Out of Action in melee in that activation",
        GloriousDeed.SurviveToTellTheTale => "a model makes two Injury Rolls from mines and neither takes it Out of Action",
        GloriousDeed.SuicidalBravery => "a model successfully charges two enemy models with the same charge move",
        GloriousDeed.EliteHunter => "one model takes two enemy ELITE models Out of Action",
        GloriousDeed.NoEscape => "a model successfully charges an enemy model it could not see when its activation began",
        GloriousDeed.PersonalRevenge => "a Bloodbath Roll takes Out of Action an enemy model that had taken a friendly model Out of Action",
        GloriousDeed.Reaper => "one model takes three enemy models Out of Action",
        GloriousDeed.TheRealKiller => "a model takes Out of Action an enemy model on Dangerous or Difficult terrain",
        GloriousDeed.RiskItAll => "a model passes two Risky Success Rolls in the same activation",
        GloriousDeed.DeathFromAbove => "a model takes an enemy model Out of Action with a Melee Attack that has the Diving Charge modifier",
        GloriousDeed.DownWithYou => "a model on an Objective takes Out of Action, with a Ranged Attack, an enemy model on a different, higher Objective",
        GloriousDeed.KingOfTheHill => "a model has stood on all five Objectives",
        GloriousDeed.BackToTheMud => "a model takes an enemy model on an Objective Down by its ledge, and the enemy Falls off it Out of Action",
        GloriousDeed.DaringRaid => "(attacker only) a model destroys a Supply Cache",
        GloriousDeed.Rampage => "(attacker only) a model destroys a second Supply Cache",
        GloriousDeed.SaveTheSupplies => "(defender only) four or more Supply Caches are intact at the end of the game",
        GloriousDeed.StopThem => "(defender only) a model takes Out of Action an enemy model partly or wholly within the defender's deployment zone",
        GloriousDeed.BloodSacrifice => "one model takes three enemy models Out of Action",
        GloriousDeed.CastThemDown => "a model takes an enemy model Down by a ledge and it Falls 3\" or more",
        GloriousDeed.ProtectTheRelic => "a model takes Out of Action an enemy model within 1\" of a Reliquary",
        GloriousDeed.RelicHunter => "one model claims two different Reliquaries",
        GloriousDeed.ForScience => "one model takes three Ichor Samples",
        GloriousDeed.IchorFrenzy => "a model takes a sample while wholly within the enemy Deployment Zone",
        GloriousDeed.SadisticWretch => "an enemy forced into an Ichor Pit is taken Out of Action",
        GloriousDeed.VialThief => "a sample stolen from an enemy is secured",
        GloriousDeed.SplashBack => "a model that began its activation in a pit takes an enemy Out of Action with a Melee Attack",
        GloriousDeed.NoStoneUnturned => "one model unlocks two different wagons",
        GloriousDeed.SupplyRun => "a second of your models escapes with a crate",
        GloriousDeed.TrainKing => "one model ends 3 activations running on the railway within 3\" of a wagon",
        GloriousDeed.OverTheEnemyLine => "a model escapes with a crate while wholly within the enemy Deployment Zone",
        GloriousDeed.MeatGrinder => "the Gun Battery takes an enemy model Out of Action",
        GloriousDeed.FireWithFire => "a FIRE, GAS or SHRAPNEL attack puts 2 BLOOD MARKERS on the Dragon",
        GloriousDeed.SkewedPriorities => "within 1\" of the Dragon, your melee takes out an enemy that is within 1\" of it too",
        GloriousDeed.TheOtherDragon => "an enemy ELITE LEADER is taken Out of Action",
        GloriousDeed.DragonSlayer => "your model on the Dragon's back takes it Out of Action in melee (2 VP)",
        GloriousDeed.OffMyBack => "your model takes one on the Dragon's back Down, and it falls off",
        GloriousDeed.Sniper => "a model takes an enemy ELITE model Out of Action with a Ranged Attack that has the Long Range and Cover modifiers",
        GloriousDeed.LongShot => "a model in cover from its target takes an enemy ELITE model Out of Action with a Ranged Attack that has the Long Range modifier",
        GloriousDeed.HighRiskHighReward => "a warband's Asset takes one of its enemy Marks Out of Action (claimed when the picks are revealed at the end)",
        GloriousDeed.DangerousFall => "a friendly model makes an enemy model Fall into a crater",
        GloriousDeed.KillTheirLeaders => "all of a warband's enemy Marks are taken Out of Action (claimed when the picks are revealed at the end)",
        GloriousDeed.BurningSight => "a model sets off a Gas Cloud more than 14\" away and its explosion takes an enemy model Out of Action",
        GloriousDeed.Combustive => "a model sets off a Gas Cloud whose explosion takes two or more enemy models Out of Action",
        GloriousDeed.IronLungs => "a warband controls the same Bunker within 6\" of a Gas Cloud at the end of two Turns running",
        GloriousDeed.PoisonousRage => "a model within 6\" of a Gas Cloud takes an enemy model Out of Action with a Melee Attack",
        GloriousDeed.TrenchRaider => "a warband has a model in a trench section at least 6\" long wholly within 8\" of the enemy deployment zone, with no enemy model within 1\" of it, when an activation ends",
        _ => throw new ArgumentOutOfRangeException(nameof(deed)),
    };

    // The deeds of the scenario being played; none without a battlefield (the M2 setups) or in any other scenario.
    public static ImmutableArray<GloriousDeed> For(MatchSetup? setup) => setup?.Scenario is null ? [] : setup.ScenarioId switch
    {
        ClaimNoMansLand.ScenarioId => ClaimDeeds,
        TrenchWarfare.ScenarioId => TrenchDeeds,
        FieldsOfGlory.ScenarioId => FieldsDeeds,
        HighGround.ScenarioId => HighGroundDeeds,
        SupplyRaid.ScenarioId => RaidDeeds,
        RelicHunt.ScenarioId => RelicDeeds,
        HuntForHeroes.ScenarioId => HuntDeeds,
        DontBreathe.ScenarioId => BreatheDeeds,
        FromBelow.ScenarioId => BelowDeeds,
        ArmouredTrain.ScenarioId => TrainDeeds,
        DragonHunt.ScenarioId => DragonDeeds,
        _ => [],
    };

    // Ichor Frenzy (U192): the whole base inside the enemy's Deployment Zone.
    private static bool WhollyInEnemyZone(MatchState state, ModelState model) =>
        Board.ScenarioOf(state) is { } scenario && state.SeatFor(model.Seat.Opponent()).ZoneId is { } zoneId
        && scenario.Battlefield.Zone(zoneId) is { } zone && Board.BodyOf(state, model) is { } body
        && body.Centre.X - body.Radius >= zone.Area.Bounds.Min.X && body.Centre.X + body.Radius <= zone.Area.Bounds.Max.X
        && body.Centre.Y - body.Radius >= zone.Area.Bounds.Min.Y && body.Centre.Y + body.Radius <= zone.Area.Bounds.Max.Y;

    // The deeds state after an event (applied to before, giving after), with any deed it completed owed.
    internal static MatchState Track(MatchState before, GameEvent e, MatchState after)
    {
        var deeds = For(after.Setup);
        if (deeds.IsEmpty)
        {
            return after;
        }
        var d = after.Deeds;
        var owed = new List<CompletedDeed>();
        void Complete(GloriousDeed deed, Seat seat, ModelId? model)
        {
            if (deeds.Contains(deed) && !d.Done(deed) && !owed.Any(o => o.Deed == deed))
            {
                owed.Add(new CompletedDeed(deed, seat, model));
            }
        }
        // U176 Supply Raid: the attacker's first and second destroyed caches; the defender's intact ones at the end; an
        // enemy taken Out of Action partly or wholly in the defender's zone by a defender model.
        if (after.Raid is { } raid)
        {
            if (e is CacheAttacked { Destroyed: true } razed)
            {
                var destroyed = raid.Caches.Count(c => c.Destroyed);
                Complete(GloriousDeed.DaringRaid, raid.Attacker, razed.Model);
                if (destroyed >= 2)
                {
                    Complete(GloriousDeed.Rampage, raid.Attacker, razed.Model);
                }
            }
            if (e is CachesScored && raid.Caches.Count(c => !c.Destroyed) >= SupplyRaid.SaveTheSuppliesAtLeast)
            {
                Complete(GloriousDeed.SaveTheSupplies, raid.Defender, null);
            }
            if (deeds.Contains(GloriousDeed.StopThem) && Board.ScenarioOf(before) is { } field
                && before.SeatFor(raid.Defender).ZoneId is { } defending && field.Battlefield.Zone(defending) is { } zone)
            {
                var by = before.InProgress?.Actor ?? before.ActiveModel;
                foreach (var fallen in before.Models.Where(m => m.Seat == raid.Attacker && m.Status != ModelStatus.OutOfAction))
                {
                    if (after.FindModel(fallen.Id) is { Status: ModelStatus.OutOfAction } && Board.BodyOf(before, fallen) is { } body
                        && zone.Area.CircleTouches(body.Centre, body.Radius) && by is { } killer && before.FindModel(killer) is { } k && k.Seat == raid.Defender)
                    {
                        Complete(GloriousDeed.StopThem, raid.Defender, killer);
                    }
                }
            }
        }
        // U178 High Risk, High Reward and Kill their Leaders, worked out when the picks are revealed. Each deed goes to the
        // seat that completed it first, by the order of the takedowns; a Mark taken Out of Action other than by an attack
        // (a mine, a fall) counts as after every takedown, credited to no model.
        if (e is MarksScored)
        {
            (Seat Seat, int When, ModelId Model)? risk = null;
            (Seat Seat, int When, ModelId? Model)? leaders = null;
            foreach (var side in new[] { Seat.One, Seat.Two })
            {
                var seat = after.SeatFor(side);
                var marks = HuntForHeroes.MarksOf(seat);
                if (seat.Asset is { } asset)
                {
                    var at = d.Takedowns.IndexOf(d.Takedowns.FirstOrDefault(t => t.By == asset && marks.Contains(t.Of))!);
                    if (at >= 0 && (risk is null || at < risk.Value.When))
                    {
                        risk = (side, at, asset);
                    }
                }
                if (!marks.IsEmpty && marks.All(m => after.FindModel(m)?.Status == ModelStatus.OutOfAction))
                {
                    var times = marks.Select(m => d.Takedowns.Select((t, i) => (t, i)).Where(p => p.t.Of == m).Select(p => p.i).DefaultIfEmpty(int.MaxValue).Min()).ToList();
                    var last = times.Max();
                    ModelId? by = last == int.MaxValue ? null : d.Takedowns[last].By;
                    if (leaders is null || last < leaders.Value.When)
                    {
                        leaders = (side, last, by);
                    }
                }
            }
            if (risk is { } r)
            {
                Complete(GloriousDeed.HighRiskHighReward, r.Seat, r.Model);
            }
            if (leaders is { } l)
            {
                Complete(GloriousDeed.KillTheirLeaders, l.Seat, l.Model);
            }
        }
        // U169 Risk It All: every Success Roll event says whether it was Risky; one the active model passes counts.
        if (deeds.Contains(GloriousDeed.RiskItAll) && RiskyRoll(e) is { } risky && risky.Model == before.ActiveModel
            && risky.Check.Risky && risky.Check.Outcome != Dice.SuccessOutcome.Failure)
        {
            d = d with { RiskyPassed = d.RiskyPassed + 1 };
            if (d.RiskyPassed >= 2)
            {
                Complete(GloriousDeed.RiskItAll, after.FindModel(risky.Model)!.Seat, risky.Model);
            }
        }
        // U177 Cast Them Down: a ledge Fall (3" or more) that an enemy model caused.
        if (e is ModelFell dropped && before.LedgeFall is { Cause: { } pusher } fall && fall.Model == dropped.Model && after.FindModel(pusher) is { } thrower
            && thrower.Seat != after.FindModel(dropped.Model)!.Seat)
        {
            Complete(GloriousDeed.CastThemDown, thrower.Seat, pusher);
        }
        // U191 Dangerous Fall: a Fall into a crater that an enemy model's rule caused.
        if (e is ModelFell intoPit && before.PitFall is { Cause: { } pitPusher } pitFall && pitFall.Model == intoPit.Model && after.FindModel(pitPusher) is { } pitThrower
            && pitThrower.Seat != after.FindModel(intoPit.Model)!.Seat)
        {
            Complete(GloriousDeed.DangerousFall, pitThrower.Seat, pitPusher);
        }
        // U177 Relic Hunter: a model's second different Reliquary.
        if (e is SelfActionRolled { Action: SelfActionKind.ClaimRelic, Succeeded: true } claim && after.RelicClaims.LastOrDefault() is { } claimed && claimed.Model == claim.Model)
        {
            var key = $"{claim.Model.Value}>{claimed.Relic}";
            if (!d.RelicsClaimed.Contains(key))
            {
                d = d with { RelicsClaimed = d.RelicsClaimed.Add(key) };
                if (d.RelicsClaimed.Count(k => k.StartsWith(claim.Model.Value + ">", StringComparison.Ordinal)) >= 2)
                {
                    Complete(GloriousDeed.RelicHunter, claimed.Seat, claim.Model);
                }
            }
        }
        // U192, From Below.
        if (e is SamplesHandled handled && before.FindModel(handled.Model) is { } handler)
        {
            if (handled.Kind == SampleKind.Take)
            {
                if (after.Below!.Extractors.Count(x => x == handled.Model) >= FromBelow.ForScienceAt)
                {
                    Complete(GloriousDeed.ForScience, handler.Seat, handled.Model);
                }
                if (WhollyInEnemyZone(before, handler))
                {
                    Complete(GloriousDeed.IchorFrenzy, handler.Seat, handled.Model);
                }
            }
            if (handled.Kind == SampleKind.Secure && before.Below!.Carried.Any(c => c.Model == handled.Model && c.Stolen > 0))
            {
                Complete(GloriousDeed.VialThief, handler.Seat, handled.Model);
            }
        }
        if (e is PitInjured && before.Below is { Injuries: [{ Causer: { } forcer } forced, ..] } && after.FindModel(forced.Model) is { Status: ModelStatus.OutOfAction } lost
            && after.FindModel(forcer) is { } wretch && wretch.Seat != lost.Seat)
        {
            Complete(GloriousDeed.SadisticWretch, wretch.Seat, forcer);
        }
        // U194, Dragon Hunt.
        if (e is DragonAttacked { Injury: { Outcome: not Dice.InjuryOutcome.OutOfAction }, ExtraMarkers: > 0 } burnt
            && after.Dragon!.Markers - before.Dragon!.Markers >= 2)
        {
            Complete(GloriousDeed.FireWithFire, after.FindModel(burnt.Model)!.Seat, burnt.Model);
        }
        if (e is DragonAttacked { Kind: AttackKind.Melee } slew && after.Dragon!.Slain && !before.Dragon!.Slain && DragonHunt.Rides(before, before.FindModel(slew.Model)!))
        {
            Complete(GloriousDeed.DragonSlayer, after.FindModel(slew.Model)!.Seat, slew.Model);
        }
        if (e is LedgeRolled { Landing: not null } slid && DragonHunt.Rides(before, before.FindModel(slid.Model)!) && before.LedgesOwed[0].Cause is { } unseater)
        {
            Complete(GloriousDeed.OffMyBack, after.FindModel(unseater)!.Seat, unseater);
        }
        if (DragonHunt.Is(after.Setup) && e is InjuryRolled felled && after.FindModel(felled.Target) is { Status: ModelStatus.OutOfAction } gone2
            && before.FindModel(felled.Target) is { Status: not ModelStatus.OutOfAction } stood2 && after.FindModel(felled.Attacker) is { } slayer && slayer.Seat != gone2.Seat)
        {
            if (after.Setup!.ProfileOf(gone2.Id)!.Traits.HasFlag(ModelTraits.Leader | ModelTraits.Elite))
            {
                Complete(GloriousDeed.TheOtherDragon, slayer.Seat, slayer.Id);
            }
            if (before.InProgress is { } swing && swing.Kind == AttackKind.Melee && DragonHunt.Within(before, slayer, DragonHunt.Reach) && DragonHunt.Within(before, stood2, DragonHunt.Reach))
            {
                Complete(GloriousDeed.SkewedPriorities, slayer.Seat, slayer.Id);
            }
        }
        // U193, Armoured Train.
        if (e is SelfActionRolled { Action: SelfActionKind.UnlockWagon, Succeeded: true } opened
            && after.Train!.Unlocks.Where(u => u.Model == opened.Model).Select(u => u.Wagon).Distinct().Count() >= 2)
        {
            Complete(GloriousDeed.NoStoneUnturned, after.FindModel(opened.Model)!.Seat, opened.Model);
        }
        if (e is CrateHandled { Kind: CrateKind.Escape } gone && before.FindModel(gone.Model) is { } bearer)
        {
            if (after.Train!.Escaped.Count(m => after.FindModel(m)!.Seat == bearer.Seat) == 2)
            {
                Complete(GloriousDeed.SupplyRun, bearer.Seat, gone.Model);
            }
            if (WhollyInEnemyZone(before, bearer))
            {
                Complete(GloriousDeed.OverTheEnemyLine, bearer.Seat, gone.Model);
            }
        }
        if (e is ActivationEnded stood && after.Train?.Holds.Any(h => h.Model == stood.Model && h.Count >= ArmouredTrain.HoldsAt) == true)
        {
            Complete(GloriousDeed.TrainKing, after.FindModel(stood.Model)!.Seat, stood.Model);
        }
        // U175 Back to the Mud: the Fall off an Objective's ledge that an enemy model caused took the model Out of Action.
        if (e is ModelFell fell && before.LedgeFall is { OnObjective: true, Cause: { } cause } ledge && ledge.Model == fell.Model
            && after.FindModel(fell.Model) is { Status: ModelStatus.OutOfAction } && after.FindModel(cause) is { } causer)
        {
            Complete(GloriousDeed.BackToTheMud, causer.Seat, cause);
        }
        switch (e)
        {
            case TurnStarted:
                d = d with { MeleeTakedowns = [] };
                break;
            // U179 Iron Lungs: the Bunkers each seat holds inside a Gas Cloud's 6" as the Turn ends.
            case TurnEnded when deeds.Contains(GloriousDeed.IronLungs) && !d.Done(GloriousDeed.IronLungs):
                foreach (var bunker in DontBreathe.Bunkers(before))
                {
                    if (DontBreathe.Controller(before, bunker) is { } holder && before.GasClouds.Any(c => bunker.Footprint.CircleTouches(c.At, DontBreathe.GasReach)))
                    {
                        if (d.Lungs.Contains($"{holder}>{bunker.Id}>{before.Turn - 1}"))
                        {
                            Complete(GloriousDeed.IronLungs, holder, null);
                        }
                        d = d with { Lungs = d.Lungs.Add($"{holder}>{bunker.Id}>{before.Turn}") };
                    }
                }
                break;
            // U179 Burning Sight and Combustive: enemies of the model that set the Gas Cloud off, taken Out of Action by it.
            case ExplosionInjury { Gas: true } x when before.Explosions is [{ Causer: { } setOff } blast, ..] && before.FindModel(setOff) is { } setter
                && before.FindModel(x.Model) is { } caught && caught.Seat != setter.Seat && after.FindModel(x.Model) is { Status: ModelStatus.OutOfAction }:
                if (blast.Far)
                {
                    Complete(GloriousDeed.BurningSight, setter.Seat, setter.Id);
                }
                if (blast.Killed + 1 >= 2)
                {
                    Complete(GloriousDeed.Combustive, setter.Seat, setter.Id);
                }
                break;
            case ActivationStarted x:
                d = d with { ActiveBeganDown = false, RetreatingFrom = [], RetreatedFrom = [], ChargedInTrench = null, RiskyPassed = 0, UnseenAtStart = deeds.Contains(GloriousDeed.NoEscape) ? UnseenAtStart(before, x.Model) : [] };
                break;
            case ActivationEnded when deeds.Contains(GloriousDeed.TrenchRaider) && !d.Done(GloriousDeed.TrenchRaider):
                if (Raider(after) is { } raider)
                {
                    Complete(GloriousDeed.TrenchRaider, raider, null);
                }
                break;
            case ModelStoodUp:
                d = d with { ActiveBeganDown = true };
                break;
            case RangedAttackDeclared x:
                d = d with { ShotAtLongRange = x.LongRange, ShotInCover = x.InCover && deeds.Contains(GloriousDeed.Sniper), ShooterInCover = deeds.Contains(GloriousDeed.LongShot) && ShooterCovered(before, x.Attacker, x.Target) };
                break;
            case FriendlyTargetChosen x:
                d = d with { ShotAtLongRange = x.LongRange, ShotInCover = false, ShooterInCover = false };
                break;
            case PointAttackDeclared x:
                d = d with { ShotAtLongRange = x.LongRange, ShotInCover = false, ShooterInCover = false };
                break;
            case RetreatDeclared x:
                var engaged = Engagement.Pairs(before).Where(p => p.One == x.Model || p.Two == x.Model).Select(p => p.One == x.Model ? p.Two : p.One);
                d = d with { RetreatingFrom = [.. engaged.Order(ModelOrder)] };
                break;
            case RetreatResolved x:
                d = d with
                {
                    RetreatedFrom = x.Moved && !x.Fell ? [.. d.RetreatedFrom.Union(d.RetreatingFrom).Order(ModelOrder)] : d.RetreatedFrom,
                    RetreatingFrom = [],
                };
                break;
            case ChargeMoved { Reached: true } x:
                var target = after.FindModel(x.Target)!;
                if (d.UnseenAtStart.Contains(x.Target) && after.MineStop is null)
                {
                    Complete(GloriousDeed.NoEscape, after.FindModel(x.Model)!.Seat, x.Model);
                }
                if (Board.ScenarioOf(after) is { } scenario && Board.BodyOf(after, target) is { } body && Trenches.Of(scenario.Battlefield, body) is not null)
                {
                    d = d with { ChargedInTrench = x.Target };
                }
                // U124: a successful charge that ends within 1" of a second enemy model charged two models (Suicidal
                // Bravery); one waiting to carry on there completes it when it does.
                if (after.InProgress is not { Stage: RollStage.ChargeCarryOn } && after.MineStop is null && NearSecondEnemy(after, x.Model, x.Target))
                {
                    Complete(GloriousDeed.SuicidalBravery, after.FindModel(x.Model)!.Seat, x.Model);
                }
                break;
            case ChargeCarriedOn x when after.MineStop is null && NearSecondEnemy(after, x.Model, x.Target):
                Complete(GloriousDeed.SuicidalBravery, after.FindModel(x.Model)!.Seat, x.Model);
                break;
            case InjuryRolled x when before.InProgress is { FriendlyFire: false } attack:
                var attacker = before.FindModel(x.Attacker)!;
                // Rules 1.1 (U144): an INFECTION MARKER counts as a BLOOD MARKER here.
                var wasMarked = before.FindModel(x.Target)!.Markers;
                var hurt = after.FindModel(x.Target)!;
                if (wasMarked < BloodMarkers.Max && hurt.Markers >= BloodMarkers.Max)
                {
                    Complete(GloriousDeed.Bloodletting, attacker.Seat, attacker.Id);
                }
                if (hurt.Status == ModelStatus.OutOfAction)
                {
                    var active = before.ActiveModel == attacker.Id && !attack.FreeFight;
                    if (attack.Kind == AttackKind.Melee)
                    {
                        d = d with { MeleeTakedowns = d.MeleeTakedowns.Add(attacker.Id) };
                        if (d.MeleeTakedowns.Count(m => m == attacker.Id) >= 2)
                        {
                            Complete(GloriousDeed.LordOfWar, attacker.Seat, attacker.Id);
                        }
                    }
                    if (attack.Kind == AttackKind.Melee && deeds.Contains(GloriousDeed.PoisonousRage) && DontBreathe.Breathes(before, attacker))
                    {
                        Complete(GloriousDeed.PoisonousRage, attacker.Seat, attacker.Id);
                    }
                    if (attack.Kind == AttackKind.Melee && active && before.Below?.StartedInPit == attacker.Id && attacker.Seat != hurt.Seat)
                    {
                        Complete(GloriousDeed.SplashBack, attacker.Seat, attacker.Id);
                    }
                    if (attack.Weapon == ModelProfile.BatteryWeapon && attacker.Seat != hurt.Seat)
                    {
                        Complete(GloriousDeed.MeatGrinder, attacker.Seat, attacker.Id);
                    }
                    if (attack.Kind == AttackKind.Melee && attack.DiveAttack)
                    {
                        Complete(GloriousDeed.DeathFromAbove, attacker.Seat, attacker.Id);
                    }
                    if (attack.Kind == AttackKind.Ranged && deeds.Contains(GloriousDeed.DownWithYou)
                        && HighGround.ObjectiveUnder(before, attacker) is { } from && before.FindModel(x.Target) is { } shot
                        && HighGround.ObjectiveUnder(before, shot) is { } to && to.Id != from.Id && to.Climb!.Height > from.Climb!.Height)
                    {
                        Complete(GloriousDeed.DownWithYou, attacker.Seat, attacker.Id);
                    }
                    if (attack.Kind == AttackKind.Ranged && d.ShotAtLongRange)
                    {
                        Complete(GloriousDeed.GoodHunting, attacker.Seat, attacker.Id);
                    }
                    // U177 Sniper: an ELITE target, the shot at Long Range and in Cover.
                    if (attack.Kind == AttackKind.Ranged && d.ShotAtLongRange && d.ShotInCover && after.Setup!.ProfileOf(x.Target)!.Traits.HasFlag(ModelTraits.Elite))
                    {
                        Complete(GloriousDeed.Sniper, attacker.Seat, attacker.Id);
                    }
                    // U178 Sharp Shooter: an ELITE target, the shot at Long Range, the shooter in cover from it.
                    if (attack.Kind == AttackKind.Ranged && d.ShotAtLongRange && d.ShooterInCover && after.Setup!.ProfileOf(x.Target)!.Traits.HasFlag(ModelTraits.Elite))
                    {
                        Complete(GloriousDeed.LongShot, attacker.Seat, attacker.Id);
                    }
                    // U177 Protect the Relic: the enemy was within 1" of a Reliquary.
                    if (deeds.Contains(GloriousDeed.ProtectTheRelic) && before.FindModel(x.Target) is { } guarded && RelicHunt.NearRelic(before, guarded))
                    {
                        Complete(GloriousDeed.ProtectTheRelic, attacker.Seat, attacker.Id);
                    }
                    if (active && d.ActiveBeganDown)
                    {
                        Complete(GloriousDeed.ResistAndBite, attacker.Seat, attacker.Id);
                    }
                    if (active && d.RetreatedFrom.Contains(x.Target))
                    {
                        Complete(GloriousDeed.Headshot, attacker.Seat, attacker.Id);
                    }
                    if (active && attack.Kind == AttackKind.Melee && d.ChargedInTrench == x.Target)
                    {
                        Complete(GloriousDeed.IntoTheTrenches, attacker.Seat, attacker.Id);
                    }
                    if (deeds.Contains(GloriousDeed.Reaper) || deeds.Contains(GloriousDeed.BloodSacrifice) || deeds.Contains(GloriousDeed.KillTheirLeaders))
                    {
                        var avenged = x.Bloodbath && d.Takedowns.Any(t => t.By == x.Target);
                        d = d with { Takedowns = d.Takedowns.Add(new Takedown(attacker.Id, x.Target)) };
                        var mine = d.Takedowns.Where(t => t.By == attacker.Id).ToList();
                        if (mine.Count >= 3)
                        {
                            Complete(GloriousDeed.Reaper, attacker.Seat, attacker.Id);
                            Complete(GloriousDeed.BloodSacrifice, attacker.Seat, attacker.Id);
                        }
                        if (mine.Count(t => after.Setup!.ProfileOf(t.Of)!.Traits.HasFlag(ModelTraits.Elite)) >= 2)
                        {
                            Complete(GloriousDeed.EliteHunter, attacker.Seat, attacker.Id);
                        }
                        if (avenged)
                        {
                            Complete(GloriousDeed.PersonalRevenge, attacker.Seat, attacker.Id);
                        }
                        if (OnRoughGround(before, x.Target))
                        {
                            Complete(GloriousDeed.TheRealKiller, attacker.Seat, attacker.Id);
                        }
                    }
                }
                break;
            // Rules 1.1 (U146): a MINED terrain piece is not one of the scenario's Mine Markers.
            case MineExploded { Terrain: false } x:
                var survivor = after.FindModel(x.Model)!;
                if (survivor.Status != ModelStatus.OutOfAction)
                {
                    d = d with { MineSurvivals = d.MineSurvivals.Add(x.Model) };
                    if (d.MineSurvivals.Count(m => m == x.Model) >= 2)
                    {
                        Complete(GloriousDeed.SurviveToTellTheTale, survivor.Seat, survivor.Id);
                    }
                }
                break;
            case MoraleCheckRolled x when x.Check.Outcome != Dice.SuccessOutcome.Failure:
                Complete(GloriousDeed.HoldYourGround, x.Seat, null);
                break;
        }
        // U174 King of the Hill: every Objective each model has stood on; all five completes it.
        if (deeds.Contains(GloriousDeed.KingOfTheHill) && !d.Done(GloriousDeed.KingOfTheHill) && before.Models != after.Models)
        {
            foreach (var model in Board.OnTable(after))
            {
                if (HighGround.ObjectiveUnder(after, model) is { } top && !d.Summits.Contains($"{model.Id.Value}>{top.Id}"))
                {
                    d = d with { Summits = d.Summits.Add($"{model.Id.Value}>{top.Id}") };
                    var count = Board.ScenarioOf(after)!.ObjectiveIds.Length;
                    if (d.Summits.Count(v => v.StartsWith(model.Id.Value + ">", StringComparison.Ordinal)) >= count)
                    {
                        Complete(GloriousDeed.KingOfTheHill, model.Seat, model.Id);
                    }
                }
            }
        }
        if (owed.Count > 0)
        {
            d = d with { Owed = d.Owed.AddRange(owed) };
        }
        return ReferenceEquals(d, after.Deeds) ? after : after with { Deeds = d };
    }

    // The model and roll of an event that is a model's Success Roll, or null.
    private static (ModelId Model, Dice.SuccessRollResult Check)? RiskyRoll(GameEvent e) => e switch
    {
        DashRolled x => (x.Model, x.Check),
        SideClimbRolled x => (x.Model, x.Check),
        RangedSuccessRolled x => (x.Attacker, x.Check),
        MeleeSuccessRolled x => (x.Attacker, x.Check),
        PointSuccessRolled x => (x.Attacker, x.Check),
        TreatRolled x => (x.Model, x.Check),
        SelfActionRolled x => (x.Model, x.Check),
        _ => null,
    };

    // U169 No Escape: the enemy models on the table the model cannot see as its activation begins.
    // U178 Sharp Shooter: the shooter is in cover from its target (a shot from the target back at it would have Cover).
    private static bool ShooterCovered(MatchState state, ModelId shooter, ModelId target) =>
        Board.ScenarioOf(state) is { } scenario && state.FindModel(shooter) is { } s && state.FindModel(target) is { } t
        && Board.BodyOf(state, s) is { } from && Board.BodyOf(state, t) is { } to && Cover.Of(scenario.Battlefield, to, from).InCover;

    public static ImmutableArray<ModelId> UnseenAtStart(MatchState state, ModelId model)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (Board.ScenarioOf(state) is not { } scenario || state.FindModel(model) is not { } me || Board.BodyOf(state, me) is not { } from)
        {
            return [];
        }
        return [.. Board.OnTable(state)
            .Where(e => e.Seat != me.Seat && Cover.Of(scenario.Battlefield, from, Board.BodyOf(state, e)!).Sight.Visibility == Visibility.None)
            .Select(e => e.Id)];
    }

    // U169 The Real Killer: the model's base touches Dangerous or Difficult terrain.
    private static bool OnRoughGround(MatchState state, ModelId model)
    {
        if (Board.ScenarioOf(state) is not { } scenario || state.FindModel(model) is not { } m || Board.BodyOf(state, m) is not { } body)
        {
            return false;
        }
        return scenario.Battlefield.Terrain.Any(t => (t.Kind & (TerrainKind.Difficult | TerrainKind.Dangerous)) != 0
            && t.Footprint.Parts.Any(p => Near(body.Centre, p, body.Radius, strict: true)));
    }

    // U169 Trench Raider: the seat that has captured a raidable trench section, or null (Seat One checked first).
    private static Seat? Raider(MatchState state)
    {
        if (Board.ScenarioOf(state) is not { } scenario)
        {
            return null;
        }
        var field = scenario.Battlefield;
        foreach (var seat in new[] { Seat.One, Seat.Two })
        {
            // The enemy's own zone, as the zone roll-off gave it.
            if (state.SeatFor(seat.Opponent()).ZoneId is not { } zoneId || field.Zones.FirstOrDefault(z => z.ZoneId == zoneId) is not { } zone)
            {
                continue;
            }
            var z = zone.Area.Bounds;
            var reach = new Rect(new Point2(z.Min.X - RaidReach, z.Min.Y - RaidReach), new Point2(z.Max.X + RaidReach, z.Max.Y + RaidReach));
            foreach (var trench in field.Terrain.Where(t => t.IsTrench && TrenchWarfare.LengthOf(t) >= RaidLength && t.Footprint.Parts.All(p => TrenchWarfare.Within(p, reach))))
            {
                var held = Board.OnTable(state).Any(m => m.Seat == seat && Trenches.Of(field, Board.BodyOf(state, m)!) is { } t && t.Id == trench.Id);
                var threatened = Board.OnTable(state).Any(m => m.Seat != seat && trench.Footprint.Parts.Any(p => Near(Board.BodyOf(state, m)!.Centre, p, Board.BodyOf(state, m)!.Radius + Length.Inch, strict: false)));
                if (held && !threatened)
                {
                    return seat;
                }
            }
        }
        return null;
    }

    // The point lies within distance of the rectangle (strictly closer when strict).
    internal static bool Near(Point2 c, Rect r, Length distance, bool strict)
    {
        static long Gap(long v, long lo, long hi) => v < lo ? lo - v : v > hi ? v - hi : 0;
        var dx = Gap(c.X.Thousandths, r.Min.X.Thousandths, r.Max.X.Thousandths);
        var dy = Gap(c.Y.Thousandths, r.Min.Y.Thousandths, r.Max.Y.Thousandths);
        var d2 = (Int128)dx * dx + (Int128)dy * dy;
        var r2 = (Int128)distance.Thousandths * distance.Thousandths;
        return strict ? d2 < r2 : d2 <= r2;
    }

    // U124: the charger is within 1" (the engagement range) of an enemy model other than its target.
    private static bool NearSecondEnemy(MatchState state, ModelId charger, ModelId target) =>
        Engagement.Pairs(state).Any(p => (p.One == charger && p.Two != target) || (p.Two == charger && p.One != target));

    private static readonly IComparer<ModelId> ModelOrder = Comparer<ModelId>.Create((a, b) => string.CompareOrdinal(a.Value, b.Value));
}
