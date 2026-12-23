using System.Collections.Immutable;

namespace Rules.Core.State;

// The Glorious Deeds of the scenario being played (pp. 149-150; U96). Each is worth 1 Victory Point to the first warband
// to complete it, once per game.
public enum GloriousDeed
{
    Bloodletting,          // Scenario I: an attack puts the sixth Blood Marker beside an enemy model
    HoldYourGround,        // Scenarios I and IV: the first warband to pass a Morale Check
    LordOfWar,             // Scenario I: one model takes two enemy models Out of Action with Melee Attacks in one Turn
    ResistAndBite,         // Scenario I: a model that began its activation Down takes an enemy Out of Action in it
    GoodHunting,           // Scenario IV: a Ranged Attack with the Long Range modifier takes an enemy Out of Action
    Headshot,              // Scenario IV: a model that retreated earlier in its activation takes Out of Action an enemy it retreated from
    IntoTheTrenches,       // Scenario IV: a model charges an enemy in a trench section, then takes it Out of Action in melee
    SurviveToTellTheTale,  // Scenario IV: a model has two mine Injury Rolls and is taken Out of Action by neither
    SuicidalBravery,       // Scenario I: a model successfully charges two models with the same charge move (U124)
    EliteHunter,           // Scenario IX: one model takes two enemy ELITE models Out of Action (U169)
    NoEscape,              // Scenario IX: a successful charge at an enemy not in sight when the activation began
    PersonalRevenge,       // Scenario IX: a Bloodbath Roll takes Out of Action an enemy that had taken a friend Out of Action
    Reaper,                // Scenario IX: one model takes three enemy models Out of Action
    TheRealKiller,         // Scenario IX: an enemy on Dangerous or Difficult terrain is taken Out of Action
    TrenchRaider,          // Scenario IX: a warband captures a trench section 6" or longer within 8" of the enemy zone
    RiskItAll,             // Scenario IX: a model passes two Risky Success Rolls in one activation (U169)
    DeathFromAbove,        // Scenarios IX and XI: a Melee Attack with the Diving Charge modifier takes an enemy Out of Action (U174)
    DownWithYou,           // Scenario XI: a model on an Objective shoots Out of Action an enemy on a different, higher one (U174)
    KingOfTheHill,         // Scenario XI: a model has stood on all five Objectives (U174)
    BackToTheMud,          // Scenario XI: an enemy on an Objective Falls off its ledge Out of Action (U175)
    DaringRaid,            // Scenario VII: the attacker destroys a Supply Cache (U176)
    Rampage,               // Scenario VII: the attacker destroys a second Supply Cache
    SaveTheSupplies,       // Scenario VII: the defender has four or more caches intact at the end
    StopThem,              // Scenario VII: the defender takes Out of Action an enemy partly or wholly in the defender's zone
    BloodSacrifice,        // Scenario III: one model takes three enemy models Out of Action (U177)
    CastThemDown,          // Scenario III: a model takes an enemy Down by a ledge and it Falls 3" or more
    ProtectTheRelic,       // Scenario III: an enemy within 1" of a Reliquary is taken Out of Action
    RelicHunter,           // Scenario III: one model claims two different Reliquaries
    Sniper,                // Scenario III: an enemy ELITE model taken Out of Action by a shot with Long Range and Cover
    LongShot,              // Scenario II (the book's Sharp Shooter): a model in cover takes an enemy ELITE model Out of Action with a Long Range shot (U178)
    HighRiskHighReward,    // Scenario II: a seat's Asset takes one of its enemy Marks Out of Action (scored when the picks are revealed)
    KillTheirLeaders,      // Scenario II: all of a seat's enemy Marks are taken Out of Action (scored when the picks are revealed)
    BurningSight,          // Scenario X: a Gas Cloud more than 14" from the model that set it off explodes and takes an enemy Out of Action (U179)
    Combustive,            // Scenario X: a Gas Cloud's explosion takes two or more enemy models Out of Action
    IronLungs,             // Scenario X: a warband controls a Bunker within 6" of a Gas Cloud at the end of two Turns running
    PoisonousRage,         // Scenario X: a model within 6" of a Gas Cloud takes an enemy Out of Action with a Melee Attack
    DangerousFall,         // Scenario II: a friendly model makes an enemy model Fall into a crater (U191)
    ForScience,            // Scenario VIII: one model takes three Ichor Samples (U192)
    IchorFrenzy,           // Scenario VIII: a sample taken while wholly within the enemy Deployment Zone
    SadisticWretch,        // Scenario VIII: an enemy forced into an Ichor Pit is taken Out of Action
    VialThief,             // Scenario VIII: a sample stolen from an enemy is secured
    SplashBack,            // Scenario VIII: a model that began its activation in a pit takes an enemy Out of Action in melee
    NoStoneUnturned,       // Scenario V: one model unlocks two different wagons (U193)
    SupplyRun,             // Scenario V: a warband's second model escapes with a crate
    TrainKing,             // Scenario V (the book's King of the Hill): 3 activations running by a wagon on the railway
    OverTheEnemyLine,      // Scenario V: a model escapes with a crate while wholly within the enemy zone
    MeatGrinder,           // Scenario V: the Gun Battery takes an enemy model Out of Action
    FireWithFire,          // Scenario VI: a FIRE, GAS or SHRAPNEL attack puts 2 BLOOD MARKERS on the Dragon (U194)
    SkewedPriorities,      // Scenario VI: beside the Dragon, a melee takes out an enemy that is beside it too
    TheOtherDragon,        // Scenario VI: an enemy ELITE LEADER is taken Out of Action
    DragonSlayer,          // Scenario VI: a model on the Dragon takes it Out of Action in melee, 2 VP (U196)
    OffMyBack,             // Scenario VI: a model on the Dragon is taken Down by an enemy and falls off (U196)
}

// A deed and who completed it. Model is the model that did it; Hold Your Ground is a warband's, with no model.
public sealed record CompletedDeed(GloriousDeed Deed, Seat Seat, ModelId? Model);

// U169: an attack by By took enemy model Of Out of Action.
public sealed record Takedown(ModelId By, ModelId Of);

// What the deeds need to know beyond the rest of the state, kept by the reducer from the events (Deeds.Track).
// Owed: deeds the last event completed, each announced by the next events (GloriousDeedCompleted), in order.
public sealed record DeedState
{
    public ImmutableArray<CompletedDeed> Completed { get; init; } = [];
    public ImmutableArray<CompletedDeed> Owed { get; init; } = [];

    // The Ranged Attack being made has the Long Range modifier (Good Hunting).
    public bool ShotAtLongRange { get; init; }

    // One entry per enemy model taken Out of Action by a Melee Attack this Turn: the attacker (Lord of War).
    public ImmutableArray<ModelId> MeleeTakedowns { get; init; } = [];

    // The active model stood up at the start of its activation, so it began it Down (Resist and Bite).
    public bool ActiveBeganDown { get; init; }

    // The enemy models engaged with the retreating model when its Retreat was declared, and, once it has moved away,
    // every enemy the active model has retreated from in this activation (Headshot).
    public ImmutableArray<ModelId> RetreatingFrom { get; init; } = [];
    public ImmutableArray<ModelId> RetreatedFrom { get; init; } = [];

    // The enemy model the active model reached with a charge while that enemy was in a trench section (Into the Trenches!).
    public ModelId? ChargedInTrench { get; init; }

    // One entry per mine Injury Roll a model came through without being taken Out of Action (Survive to Tell the Tale).
    public ImmutableArray<ModelId> MineSurvivals { get; init; } = [];

    // U169 (Scenario IX): every enemy taken Out of Action by an attack, with who did it (Elite Hunter, Reaper,
    // Personal Revenge), and the enemy models the active model could not see when its activation began (No Escape).
    public ImmutableArray<Takedown> Takedowns { get; init; } = [];
    public ImmutableArray<ModelId> UnseenAtStart { get; init; } = [];

    // U169 Risk It All: the Risky Success Rolls the active model has passed in this activation.
    public int RiskyPassed { get; init; }

    // U177: the Ranged Attack being made has the Cover modifier (Sniper); each Reliquary a model has claimed, as
    // "model>relic" (Relic Hunter).
    // U178 Sharp Shooter: the shooter of the last Ranged Attack was in cover from its target (only kept in Hunt for Heroes).
    public bool ShooterInCover { get; init; }

    public bool ShotInCover { get; init; }
    public ImmutableArray<string> RelicsClaimed { get; init; } = [];

    // U174 King of the Hill: each Objective a model has stood on, as "model>objective".
    public ImmutableArray<string> Summits { get; init; } = [];

    // U179 Iron Lungs: each Bunker a seat controlled within 6" of a Gas Cloud at a Turn's end, as "seat>bunker>turn".
    public ImmutableArray<string> Lungs { get; init; } = [];

    public bool Done(GloriousDeed deed) => Completed.Any(c => c.Deed == deed) || Owed.Any(c => c.Deed == deed);
}
