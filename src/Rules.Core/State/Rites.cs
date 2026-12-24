namespace Rules.Core.State;

// Rules 1.1 (U204, U205): the ACTIONs of their own that a model's abilities and battlekit give it, one flag each, from the
// roster (MatchReadiness). Left off the wire and out of the state hash when None. RiteRules says when each may be taken.
[Flags]
public enum Rites
{
    None = 0,

    // Rolled (TakeSelfAction, each with a Target).
    SpeakBlessing = 1 << 0,
    GodIsWithUs = 1 << 1,
    Arise = 1 << 2,
    AwaySerpents = 1 << 3,
    GoeticGaze = 1 << 4,

    // Not rolled (UseRite): two ACTIONs, then two free uses of battlekit.
    BlessedPsalm = 1 << 5,
    BreakVessel = 1 << 6,
    DieselEngine = 1 << 7,
    WindAmulet = 1 << 8,

    // An attack that is an ACTION of its own (ModelProfile.WordWeapon); a model has at most one.
    DivineJudgement = 1 << 9,
    PriceOfGreed = 1 << 10,
    DayOfHisWrath = 1 << 11,
    VengefulScripture = 1 << 12,

    // Not rolled (UseRite, U207): Hold Your Fire! (an ACTION, with a Target), then two free ones: a weapon fired harder, and a
    // Viscera Cannon's markers after its hit.
    HoldFire = 1 << 13,
    Overdrive = 1 << 14,
    SelfSacrifice = 1 << 15,

    // Rolled too: a Torture Instrument (U210), a Sarcophagus Mine (U211).
    Torture = 1 << 16,
    TriggerMine = 1 << 17,

    // Rolled: a Winged Barricade set up in the match (U216). Not rolled: a Golden Calf Altar set down (U217), Explosive Charges
    // set off (U218), a Wall-Shard Kalkan's push (U219, with a Target).
    SetBarricade = 1 << 18,
    PlaceAltar = 1 << 19,
    Detonate = 1 << 20,
    Shove = 1 << 21,

    // Rolled: Ammunition Sacrament (U223), Medicine (U224), Voice of God (U225), Goetic Portal (U226). Not rolled: Faithful Followers
    // (U227): a friend within 1" activates straight after it, or it straight after the friend.
    Sacrament = 1 << 22,
    Medicine = 1 << 23,
    VoiceOfGod = 1 << 24,
    GoeticPortal = 1 << 25,
    Together = 1 << 26,

    // Mercy Dog: a Down friend within 1" comes along with its Move, at half Movement.
    Drag = 1 << 27,
}

// Rules 1.1 (U204): what the active model's Movement has gained or lost for this activation, and an engine it has fired.
[Flags]
public enum Boosts
{
    None = 0,
    Swift = 1,   // Wind Amulet: +3"
    Slowed = 2,  // an enemy Banner of Desert Wind: -1"
    Driven = 8,  // the next Shoot ACTION fires its weapon harder (RiteRules.Drive)
    Fired = 4,   // Holy Diesel Engine: +2 DICE on its next Dash roll, 1 BLOOD MARKER when it Dashes
}

public sealed record Boost(ModelId Model, Boosts What);

// Rules 1.1 (U207): the model the active one last hit with a weapon that does something more to it this activation (How: Snaps,
// Feeds or Covers), and how often a Viscera Cannon has fed it.
public sealed record Struck(ModelId Target, WeaponKeywords How, int Fed = 0);

// Rules 1.1 (U204): battlekit used once per game (ModelState.KitSpent), or once per Turn (the cloak's).
[Flags]
public enum KitUses
{
    None = 0,
    WindAmulet = 1,
    SinVessel = 2,
    BeastCloak = 4, // cleared as each Turn starts
}
