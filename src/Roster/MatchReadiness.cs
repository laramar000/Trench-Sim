using System.Text.Json;

namespace Roster;

// Roster stage 5a: what a legal roster becomes in a match, as the rules engine can play it today. The engine's model
// profile holds Movement, a round base, one ranged weapon (range, injury modifier, "/Melee"), Armour and one Melee
// Weapon (injury modifier); nothing else (Rules.Core ModelProfile). So:
// - Refused, by name: what the engine cannot hold at all (a third ranged or melee weapon, a second type of
//   grenade, equipment whose own rule the engine does not play, and other special battlekit). The match is not created while
//   anything is refused (Jason 2026-10-30, decision 2: the builder allows it, match creation refuses it by name).
// - Played without, by name: what the engine leaves out of a piece or model it does play (weapon keywords, the model's
//   keywords, abilities and upgrades). Shown to both players before the match.
// Roster stage R1: the model's Ranged and Melee DICE and its weapons' DICE and INJURY DICE are played.
// Roster stage R2: the weapon keywords in PlayedKeywords are played; the others are named.
// Roster stage R3 (U100): two ranged and two melee weapons (a dual-purpose Pistol may be the second Melee Weapon), CLEAVE,
// BLOCK and IMPERVIOUS armour and shields are played; a third weapon of a kind is refused by name.
// Roster stage R4a (U101): one type of grenade (p. 69) is played as the model's grenade; SHRAPNEL, GAS and FIRE are
// played, and so is NEGATE SHRAPNEL, GAS or FIRE (and DEMONIC, which is NEGATE FIRE, p. 54) from the model's keywords and
// its battlekit. Equipment is played when all it has is NEGATE keywords; a piece's own rule is named.
// Roster stage R4b (U102): BLAST (X") travels as the weapon's blast radius; R4c: SCATTER is played.
// Roster stage R5b (U106): the model keywords FEAR, NEGATE FEAR, TOUGH, STRONG (NEGATE HEAVY), NEGATE HEAVY and LEADER are
// played from the model's keywords and its battlekit, and so is the equipment in PlayedEquipment (its own rule as dice or
// a keyword). A CONSUMABLE piece the model may use when first deployed is always used in a match.
// The result is written in the warband content format the server's scenarios load (content/test-warbands.json).
public sealed record ReadyModel(
    string Name,
    int MovementInches,
    int BaseMm,
    int RangeInches,
    int RangedInjuryModifier,
    bool RangedAlsoMelee,
    int Armour,
    bool HasMeleeWeapon,
    int MeleeInjuryModifier)
{
    // U235: the short and long sides of an oval base, in whole millimetres (0: a round base).
    public int BaseShortMm { get; init; }
    public int BaseLongMm { get; init; }

    // The weapons and shields it carries, by their catalogue ids, for the page to draw it with them: guns, melee weapons, grenade,
    // shields, each in the order it is played. Display only: the engine never reads them.
    public IReadOnlyList<string> Arms { get; init; } = [];

    // Rules 1.1 (U220): its Equipment that changes what it does, with the model as it is without it.
    public IReadOnlyList<(string Id, string Name, ReadyModel Without)> Equipment { get; init; } = [];

    // Roster stage R1: the model's Ranged and Melee Characteristics and its weapons' DICE and INJURY DICE.
    public int RangedDice { get; init; }
    public int MeleeDice { get; init; }
    public int RangedWeaponDice { get; init; }
    public int RangedWeaponInjuryDice { get; init; }
    public int MeleeWeaponDice { get; init; }
    public int MeleeWeaponInjuryDice { get; init; }

    // Roster stage R2: the played keywords of the ranged and melee weapon, by the engine's names (Rules.Core
    // WeaponKeywords: Critical, IgnoreArmour, ArmourPiercing, Shotgun, Risky, Pistol, IgnoreCover, IgnoreLongRange,
    // IgnoreElevatedPosition, and stage R2b's Assault, Heavy, Reload).
    public IReadOnlyList<string> RangedWeaponKeywords { get; init; } = [];
    public IReadOnlyList<string> MeleeWeaponKeywords { get; init; } = [];

    // Roster stage R3: the melee weapon's CLEAVE (X), the Armour from IMPERVIOUS battlekit, and the second weapons.
    public int MeleeWeaponCleave { get; init; }
    public int ImperviousArmour { get; init; }
    public ReadyWeapon? SecondRangedWeapon { get; init; }
    public ReadyWeapon? SecondMeleeWeapon { get; init; }

    // Roster stage R4a: the model's grenade, and the weapon effects it NEGATEs (the engine's names: Shrapnel, Gas, Fire).
    public ReadyWeapon? Grenade { get; init; }
    public IReadOnlyList<string> Negates { get; init; } = [];

    // Rules 1.1 Mastery of the Elements (U140, U157): the element (Fire, Gas or Shrapnel; null without it) and the weapons
    // it was added to (1 ranged, 2 melee, 4 second ranged, 8 second melee, 16 grenade): an Elemental Change switches those.
    public string? Element { get; init; }
    public int ElementSlots { get; init; }

    // Rules 1.1 (U160): which ranged weapon is the Flame Cannon (1 or 2; 0 none).
    public int FlameWeapon { get; init; }

    // Roster stage R4b: BLAST (X") of the ranged weapon, in inches (0: none).
    public int RangedWeaponBlast { get; init; }

    // Roster stage R5b: the model keywords the engine plays, by its names (Rules.Core ModelTraits: Fear, NegateFear,
    // Tough, NegateHeavy, Leader).
    public IReadOnlyList<string> Traits { get; init; } = [];

    // Roster stage R5c (U107): INJURY DICE on the Injury Rolls of attacks that hit the model, and the INJURY MODIFIER its
    // Melee Attacks add.
    public int InjuryDiceTaken { get; init; }
    public int MeleeInjuryBonus { get; init; }

    // Roster stage R5d (U108): a failed Risky roll does not end its activation (Pontiff's Crucifix), +DICE on its Risky
    // climb rolls (Mountaineer Kit), +1 DICE on friendly Dash rolls within 4" (Musical Instrument), and Cover gives -2
    // DICE against it (Cloak of the Mountain).
    public bool KeepsGoingAfterRisky { get; init; }
    public int ClimbDice { get; init; }
    public bool Fanfare { get; init; }
    public bool BlendsIn { get; init; }

    // Roster stage R5e (U109): -1 DICE to Ranged Attacks at the model or within 3" of it (Urn of the Bitter Ashes), and
    // the first BLOOD MARKER placed on it is ignored (a Sacrificial Lamb, sacrificed when it is deployed).
    public bool SinisterWhispers { get; init; }
    public bool WardedByBlood { get; init; }

    // Roster stage R5f (U110): the COVER keyword, always (a shield with it) or while dug in with a Shovel.
    public bool HasCover { get; init; }
    public bool DigsIn { get; init; }

    // Roster stage R5g (U112): 1 BLOOD MARKER on each enemy within 1" when the model ends an activation (Crown of
    // Hellfire), or when it is taken Out of Action (Damned Pact).
    public bool BurnsAtActivationEnd { get; init; }
    public bool BurnsWhenTakenOut { get; init; }

    // Roster stage R5h (U113): the Treat ACTION (Medi-kit) and +1 DICE to it (Holy Water of Lalibela).
    public bool Treats { get; init; }
    public bool HealingWaters { get; init; }

    // Roster stage R5i (U114): the Grind to Dust ACTION (Piston Legs).
    public bool GrindsToDust { get; init; }

    // Roster stage R5k (U116): Talismans (Blessed Icon, Unholy Trinket), each used once per game after a failed Risky roll.
    public int Talismans { get; init; }

    // Rules 1.1 (U200): BLESSED (X), and what its abilities, upgrades and battlekit do (Rules.Core Perks).
    public int Blessed { get; init; }
    public IReadOnlyList<string> Perks { get; init; } = [];

    // Rules 1.1 (U204, U205): the ACTIONs of their own they give (Rules.Core Rites).
    public IReadOnlyList<string> Rites { get; init; } = [];
    // U171: the model's Cost in ducats and in Glory (Great War scores it).
    public int CostDucats { get; init; }
    public int CostGlory { get; init; }

    // Roster stage R6a (U117): New Antioch abilities (Absolute Faith, Expert Medic, Finish the Fallen, Shock Charge, Onward
    // Christian Soldiers!).
    public bool ShotsIgnoreMarkers { get; init; }
    public bool ExpertMedic { get; init; }
    public bool FinishesTheFallen { get; init; }
    public bool ExtraChargeDie { get; init; }
    public bool InspiresFaithful { get; init; }

    // Roster stage R6b (U118): the Aim and Fortify ACTIONS.
    public bool Aims { get; init; }
    public bool Fortifies { get; init; }

    // Roster stage R6c (U119): abilities that change a number.
    public bool Agile { get; init; }
    public bool SwiftDash { get; init; }
    public bool QuickToRise { get; init; }
    public bool UndeadFortitude { get; init; }
    public bool AbioticLife { get; init; }
    public bool Stealthy { get; init; }
    public bool HuntsTheTough { get; init; }
    public bool CounterCharge { get; init; }
    public bool MementoMori { get; init; }

    // Roster stage R6d (U120): the Trample ACTION, and Overwhelming Horde's DICE on its attacks without a weapon.
    public bool Tramples { get; init; }
    public bool Horde { get; init; }

    // Roster stage R6e (U121): the Enforced Orthodoxy and Laying on of Hands ACTIONS.
    public bool EnforcesOrthodoxy { get; init; }
    public bool LaysOnHands { get; init; }

    // Hateful (U125): it must charge the closest enemy it can when it activates.
    public bool Hateful { get; init; }
    // Hide ACTION (U126).
    public bool Hides { get; init; }
    // Rules 1.1 Mehteran (U135).
    public bool Mehteran { get; init; }

    // Rules 1.1 Court, Envy (U166): the Coveted Position spell (cost 2).
    public bool CovetedPosition { get; init; }

    // Rules 1.1 Court, Pride (U181): the Too Proud to Fall spell (cost 2).
    public bool TooProud { get; init; }

    // Rules 1.1 Field Shrine (U189).
    public bool FieldShrine { get; init; }

    // Rules 1.1 Court, Pride (U182): the Light of Samael spell (cost 2).
    public bool LightOfSamael { get; init; }

    // Rules 1.1 Court, Wrath (U183): Charge of Hatred (charges as Movement 12", no Charge Bonus roll).
    public bool ChargeOfHatred { get; init; }

    // Rules 1.1 Court, Sloth (U184): the Charm of Acedia spell (cost 1).
    public bool CharmOfAcedia { get; init; }

    // Rules 1.1 Court, Lust (U185): Forbidden Pleasures (3 BLOOD MARKERS on a non-DEMONIC friend before deployment).
    public bool ForbiddenPleasures { get; init; }

    // Rules 1.1 Court, Sloth (U186): Daemonium Meridianum (enemies treat ground within 6" as DIFFICULT TERRAIN).
    public bool Daemonium { get; init; }

    // Rules 1.1 Court, Lust (U187): the Call of the Flesh spell (cost 2).
    public bool CallOfTheFlesh { get; init; }

    // Rules 1.1 Court, Lust (U166): the Exquisite Pain spell (cost 1-2).
    public bool ExquisitePain { get; init; }

    // Rules 1.1 Court, Envy (U166): the What is Yours is Mine spell (cost 1).
    public bool StealsMarkers { get; init; }

    // Rules 1.1 Court, Gluttony (U165): after its Melee Attack it sheds 1 BLOOD MARKER per marker the attack put on a non-CULT, non-DEMONIC target.
    public bool EaterOfTheFlesh { get; init; }

    // Rules 1.1 Court, Gluttony (U165): a Melee Attack that puts markers on it puts 1 BLOOD MARKER on the attacker.
    public bool BellyOfTheBeast { get; init; }

    // Rules 1.1 Court, Sloth (U165): the opponent spends at most 1 BLOOD MARKER against its Success Rolls.
    public bool MorpheanMind { get; init; }

    // Rules 1.1 Court, Pride (U165): its warband takes no Morale Checks while it is on the battlefield.
    public bool ProudDefiance { get; init; }

    // Rules 1.1 (U163): an Al-inbiq Kit: its Mend ACTION (Risky) removes up to D3 BLOOD or INFECTION MARKERS from a friendly ARTIFICIAL model within 1" (or itself).
    public bool Mends { get; init; }

    // Rules 1.1 (U162): a Minehelm on a Martyrdom Device's bearer: +1 more INJURY DICE on its enemies within 1" (+2 in all) and the bearer is taken Out of Action, no roll (readiness also drops Feeble Flailing's -1 DICE).
    public bool Minehelm { get; init; }

    // Rules 1.1 (U161): Left-Hand Path, a spell (cost 2): its Move or Dash ACTION may be a vanishing, reappearing up to 24" away and more than 1" from enemies.
    public bool LeftHandPath { get; init; }

    // Rules 1.1 (U159): Oracle Beast Cloak, a spell (cost 3): once per Turn, after an Injury Roll for this model, its result becomes No Effect.
    public bool OracleCloak { get; init; }

    // Rules 1.1 Abyssal Claws (U158): its Melee Weapon (weapon 0) is the claws: once per Turn, after an attack with them takes a target Down or Out of Action in its own activation, it may move up to 3" with no free strikes, and fight again within 1" of another enemy.
    public bool AbyssalClaws { get; init; }

    // Rules 1.1 Elemental Change ACTION (U157): a Risky Success Roll at +1 DICE; on a Success its Mastery of the Elements keyword becomes one of the other two (ModelState.Element).
    public bool ElementalChange { get; init; }

    // Rules 1.1 (U156): a Plague Thrall's Bursting Gut: a Burst ACTION (the Trigger ACTION): every other model within 3" takes a hit with -1 INJURY DICE, GAS and INFECTION MARKERS, then the Thrall is taken Out of Action.
    public bool BurstingGut { get; init; }

    // Rules 1.1 (U155): the Shadow-walker spell (cost 2): before its Retreat, enemies get no free strikes.
    public bool ShadowWalker { get; init; }

    // Rules 1.1 Alchemical Fire (U154): the bearer's attacks are not affected by NEGATE FIRE.
    public bool AlchemicalFire { get; init; }

    // Rules 1.1 (U153): a Chain Fiend, which a Slavemaster may command.
    public bool ChainFiend { get; init; }

    // Rules 1.1 (U153): the Slavemaster spell, a Cast Spell ACTION commanding a Chain Fiend within 18".
    public bool Slavemaster { get; init; }

    // Rules 1.1 (U152): Blessing of the Serpent Moon, cast before an Injury Roll against the model.
    public bool SerpentMoon { get; init; }

    // Rules 1.1 (U151): the Burning Inferno spell (cost 1-3), a Cast Spell ACTION: a 36" Ranged Attack, its weapons InfernoWeapon + cost - 1.
    public bool BurningInferno { get; init; }

    // Rules 1.1 (U151): the Raining Blood spell (cost 1-3), a Cast Spell ACTION: 1 BLOOD MARKER on each of that many enemies within 18".
    public bool RainingBlood { get; init; }

    // Rules 1.1 (U151): the Blood Magic spell (cost 1): cast before its attack's Injury Rolls, +1 INJURY DICE to each.
    public bool BloodMagic { get; init; }

    // Rules 1.1 (U151): the Black Heart spell (cost 1): cast before its Success Roll, +1 DICE.
    public bool BlackHeart { get; init; }

    // Rules 1.1 (U150): +1 DICE to its Melee Attacks' Success Rolls while friendly models with Glory Lost on the battlefield hold 3 or more SIN MARKERS between them.
    public bool GloryLost { get; init; }

    // Rules 1.1 (U150): a friendly DEMONIC model activating within 1" of this model gains 1 SIN MARKER.
    public bool Totemic { get; init; }

    // Rules 1.1 (U150): the Praetor gains 1 SIN MARKER each time it activates.
    public bool BeaconOfCorruption { get; init; }

    // Rules 1.1 (U150): a Court DEMONIC model: BLOOD MARKERS it would deal an enemy become SIN MARKERS on it (Mortal Suffering), and the opponent may take a SIN MARKER off it instead of placing a BLOOD MARKER by it (Perversion of God's Law).
    public bool MortalSuffering { get; init; }

    // Rules 1.1 (U149): Temporal Assassin: after its charge's Fight it may split through time to a second enemy its charge could reach and fight it with the same weapon.
    public bool TemporalAssassin { get; init; }

    // Rules 1.1 (U148): the Loudspeakers ACTION: a Risky roll at +2 DICE; on a Success the friends within 8" it names move up to 3" at the nearest enemy each can see.
    public bool Loudspeakers { get; init; }

    // Rules 1.1 (U147): the Puppet Master ACTION: a Risky roll; on a Success another model within 12" in sight is moved up to D6" in a straight line.
    public bool PuppetMaster { get; init; }

    // Rules 1.1 (U146): Defuse Mine: once per activation, against a MINED piece it touches, a Risky roll; on a Success the piece loses MINED (a Failure leaves it, rules 1.1).
    public bool Defuses { get; init; }

    // Rules 1.1 (U146): the Set Mine ACTION: against a terrain piece up to 8" by 8" it touches, +2 DICE; on a Success the piece gains MINED.
    public bool SetsMines { get; init; }

    // Rules 1.1 (U145): Greedy Hearts: after deployment, 1 BLESSING MARKER per enemy model worth 150 ducats or more
    public bool GreedyHearts { get; init; }

    // Rules 1.1 (U145): the model costs 150 ducats or more with its upgrades and battlekit (Greedy Hearts counts these)
    public bool Valuable { get; init; }

    // Rules 1.1 (U144): Infected Proboscis: when its attack without a weapon places markers, 1 BLOOD MARKER comes off itself
    public bool Proboscis { get; init; }

    // Rules 1.1 (U144): Parasite Host: when its Melee Attack places markers, 1 INFECTION (else BLOOD) MARKER comes off itself
    public bool ParasiteHost { get; init; }

    // Rules 1.1 (U144): Touch of the Fly Lord: its Melee Attack that places BLOOD or INFECTION MARKERS places 1 more INFECTION MARKER
    public bool FlyLord { get; init; }

    // Rules 1.1 (U143): Time Slip: when an attack at it fails its Success Roll, it may be redeployed within 6" and over 1" from enemies
    public bool TimeSlip { get; init; }

    // Rules 1.1 (U142): Bodyguard: may take a single model's hit meant for a friend within 1" of the same faction keyword (PILGRIM or CULT)
    public bool Guards { get; init; }

    // Rules 1.1 Absorb (U141): each time a model within 1" is taken Out of Action, 1 BLOOD MARKER comes off it, or its TOUGH comes back when that model was on a 40 mm base or larger.
    public bool Absorbs { get; init; }

    // Rules 1.1 Living Battering Ram ACTION (U139): right after a Charge ACTION, a Success Roll against every model within 1"; on a Success it is taken Down.
    public bool BatteringRam { get; init; }

    // Rules 1.1 Path of Righteousness (U138): friendly PILGRIM models starting a Dash within 6" ignore the PILGRIM Dash limit.
    public bool PathOfRighteousness { get; init; }

    // Rules 1.1 Forward Positions (U137): may set up up to 6" outside its deployment zone, touching terrain at least 1/2" high.
    public bool ForwardPositions { get; init; }

    // Roster stage R5j (U115): the Trigger Martyrdom Device ACTION.
    public bool Martyrdom { get; init; }
}

// Roster stage R3: a second weapon, as Rules.Core Weapon holds it (RangeInches 0 for a Melee Weapon).
public sealed record ReadyWeapon(string Name, int RangeInches, int InjuryModifier, int Dice, int InjuryDice, IReadOnlyList<string> Keywords, bool AlsoMelee, int Cleave)
{
    // Roster stage R4b: BLAST (X") in inches (0: none).
    public int Blast { get; init; }
}

public sealed record MatchReady(
    IReadOnlyList<ReadyModel> Models,
    IReadOnlyList<string> Refused,
    IReadOnlyList<string> PlayedWithout,
    IReadOnlyList<string> RosterProblems)
{
    // A match can be created from it: the roster is legal and nothing is refused.
    public bool Ok => RosterProblems.Count == 0 && Refused.Count == 0 && Models.Count > 0;

    // The warband in the content format of content/test-warbands.json (one warband).
    public string ToContentJson(string id, string name) => ContentJson([(id, name, this)]);

    // Several warbands in one content file, in order: the first takes Seat One, the second Seat Two (Sim.ScenarioSetups).
    private static void WriteModel(Utf8JsonWriter w, ReadyModel m, bool arms = false)
    {
        w.WriteStartObject();
        w.WriteString("name", m.Name);
        if (arms)
        {
            w.WriteStartArray("arms");
            foreach (var id in m.Arms)
            {
                w.WriteStringValue(id);
            }
            w.WriteEndArray();
        }
        w.WriteString("movementInches", m.MovementInches.ToString(System.Globalization.CultureInfo.InvariantCulture));
        w.WriteNumber("baseMm", m.BaseMm);
        if (m.BaseShortMm > 0)
        {
            w.WriteNumber("baseShortMm", m.BaseShortMm);
            w.WriteNumber("baseLongMm", m.BaseLongMm);
        }
        w.WriteString("rangeInches", m.RangeInches.ToString(System.Globalization.CultureInfo.InvariantCulture));
        w.WriteNumber("weaponInjuryModifier", m.RangedInjuryModifier);
        w.WriteNumber("armour", m.Armour);
        if (m.HasMeleeWeapon)
        {
            w.WriteNumber("meleeInjuryModifier", m.MeleeInjuryModifier);
        }
        if (m.RangedAlsoMelee)
        {
            w.WriteBoolean("rangedAlsoMelee", true);
        }
        foreach (var (field, words) in new[] { ("rangedWeaponKeywords", m.RangedWeaponKeywords), ("meleeWeaponKeywords", m.MeleeWeaponKeywords), ("negates", m.Negates), ("traits", m.Traits), ("perks", m.Perks), ("rites", m.Rites), ("element", m.Element is { } element ? [element] : []) })
        {
            if (words.Count > 0)
            {
                w.WriteStartArray(field);
                foreach (var word in words)
                {
                    w.WriteStringValue(word);
                }
                w.WriteEndArray();
            }
        }
        foreach (var (field, dice) in new[]
        {
            ("rangedDice", m.RangedDice), ("meleeDice", m.MeleeDice), ("rangedWeaponDice", m.RangedWeaponDice),
            ("rangedWeaponInjuryDice", m.RangedWeaponInjuryDice), ("meleeWeaponDice", m.MeleeWeaponDice),
            ("meleeWeaponInjuryDice", m.MeleeWeaponInjuryDice), ("meleeWeaponCleave", m.MeleeWeaponCleave),
            ("imperviousArmour", m.ImperviousArmour), ("rangedWeaponBlast", m.RangedWeaponBlast),
            ("injuryDiceTaken", m.InjuryDiceTaken), ("meleeInjuryBonus", m.MeleeInjuryBonus),
            ("climbDice", m.ClimbDice), ("talismans", m.Talismans), ("blessed", m.Blessed), ("costDucats", m.CostDucats), ("costGlory", m.CostGlory), ("elementSlots", m.ElementSlots), ("flameWeapon", m.FlameWeapon),
        })
        {
            if (dice != 0)
            {
                w.WriteNumber(field, dice);
            }
        }
        foreach (var (field, on) in new[] { ("keepsGoingAfterRisky", m.KeepsGoingAfterRisky), ("fanfare", m.Fanfare), ("blendsIn", m.BlendsIn), ("sinisterWhispers", m.SinisterWhispers), ("wardedByBlood", m.WardedByBlood), ("hasCover", m.HasCover), ("digsIn", m.DigsIn), ("burnsAtActivationEnd", m.BurnsAtActivationEnd), ("burnsWhenTakenOut", m.BurnsWhenTakenOut), ("treats", m.Treats), ("healingWaters", m.HealingWaters), ("grindsToDust", m.GrindsToDust), ("martyrdom", m.Martyrdom), ("shotsIgnoreMarkers", m.ShotsIgnoreMarkers), ("expertMedic", m.ExpertMedic), ("finishesTheFallen", m.FinishesTheFallen), ("extraChargeDie", m.ExtraChargeDie), ("inspiresFaithful", m.InspiresFaithful), ("aims", m.Aims), ("fortifies", m.Fortifies), ("agile", m.Agile), ("swiftDash", m.SwiftDash), ("quickToRise", m.QuickToRise), ("undeadFortitude", m.UndeadFortitude), ("abioticLife", m.AbioticLife), ("stealthy", m.Stealthy), ("huntsTheTough", m.HuntsTheTough), ("counterCharge", m.CounterCharge), ("mementoMori", m.MementoMori), ("tramples", m.Tramples), ("horde", m.Horde), ("enforcesOrthodoxy", m.EnforcesOrthodoxy), ("laysOnHands", m.LaysOnHands), ("hateful", m.Hateful), ("hides", m.Hides), ("mehteran", m.Mehteran), ("covetedPosition", m.CovetedPosition), ("tooProud", m.TooProud), ("fieldShrine", m.FieldShrine), ("lightOfSamael", m.LightOfSamael), ("chargeOfHatred", m.ChargeOfHatred), ("charmOfAcedia", m.CharmOfAcedia), ("forbiddenPleasures", m.ForbiddenPleasures), ("daemonium", m.Daemonium), ("callOfTheFlesh", m.CallOfTheFlesh), ("exquisitePain", m.ExquisitePain), ("stealsMarkers", m.StealsMarkers), ("eaterOfTheFlesh", m.EaterOfTheFlesh), ("bellyOfTheBeast", m.BellyOfTheBeast), ("morpheanMind", m.MorpheanMind), ("proudDefiance", m.ProudDefiance), ("mends", m.Mends), ("minehelm", m.Minehelm), ("leftHandPath", m.LeftHandPath), ("oracleCloak", m.OracleCloak), ("abyssalClaws", m.AbyssalClaws), ("elementalChange", m.ElementalChange), ("burstingGut", m.BurstingGut), ("shadowWalker", m.ShadowWalker), ("alchemicalFire", m.AlchemicalFire), ("chainFiend", m.ChainFiend), ("slavemaster", m.Slavemaster), ("serpentMoon", m.SerpentMoon), ("burningInferno", m.BurningInferno), ("rainingBlood", m.RainingBlood), ("bloodMagic", m.BloodMagic), ("blackHeart", m.BlackHeart), ("gloryLost", m.GloryLost), ("totemic", m.Totemic), ("beaconOfCorruption", m.BeaconOfCorruption), ("mortalSuffering", m.MortalSuffering), ("temporalAssassin", m.TemporalAssassin), ("loudspeakers", m.Loudspeakers), ("puppetMaster", m.PuppetMaster), ("defuses", m.Defuses), ("setsMines", m.SetsMines), ("greedyHearts", m.GreedyHearts), ("valuable", m.Valuable), ("proboscis", m.Proboscis), ("parasiteHost", m.ParasiteHost), ("flyLord", m.FlyLord), ("timeSlip", m.TimeSlip), ("guards", m.Guards), ("absorbs", m.Absorbs), ("batteringRam", m.BatteringRam), ("pathOfRighteousness", m.PathOfRighteousness), ("forwardPositions", m.ForwardPositions) })
        {
            if (on)
            {
                w.WriteBoolean(field, true);
            }
        }
        foreach (var (field, weapon) in new[] { ("secondRangedWeapon", m.SecondRangedWeapon), ("secondMeleeWeapon", m.SecondMeleeWeapon), ("grenade", m.Grenade) })
        {
            if (weapon is null)
            {
                continue;
            }
            w.WriteStartObject(field);
            if (weapon.RangeInches != 0)
            {
                w.WriteString("rangeInches", weapon.RangeInches.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            foreach (var (part, value) in new[] { ("injuryModifier", weapon.InjuryModifier), ("dice", weapon.Dice), ("injuryDice", weapon.InjuryDice), ("cleave", weapon.Cleave), ("blast", weapon.Blast) })
            {
                if (value != 0)
                {
                    w.WriteNumber(part, value);
                }
            }
            if (weapon.Keywords.Count > 0)
            {
                w.WriteStartArray("keywords");
                foreach (var word in weapon.Keywords)
                {
                    w.WriteStringValue(word);
                }
                w.WriteEndArray();
            }
            if (weapon.AlsoMelee)
            {
                w.WriteBoolean("alsoMelee", true);
            }
            w.WriteEndObject();
        }
        if (m.Equipment.Count > 0)
        {
            w.WriteStartArray("kit");
            foreach (var (id, name, without) in m.Equipment)
            {
                w.WriteStartObject();
                w.WriteString("id", id);
                w.WriteString("name", name);
                w.WritePropertyName("without");
                WriteModel(w, without);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        w.WriteEndObject();
    }

    public static string ContentJson(IReadOnlyList<(string Id, string Name, MatchReady Ready)> warbands)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteString("note", "Made from a roster by the roster builder (stage 5a).");
            w.WriteStartArray("warbands");
            foreach (var (id, name, ready) in warbands)
            {
                w.WriteStartObject();
                w.WriteString("id", id);
                w.WriteString("name", name);
                w.WriteStartArray("models");
                foreach (var m in ready.Models)
                {
                    WriteModel(w, m, arms: true);
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}

public static class MatchReadiness
{
    // The engine's limits (Rules.Core ModelProfile): Movement above 0 and at most 24", a base radius up to 3", range up
    // to 60", modifiers -3 to +3, Armour 0 to -3.
    public const int MaxMovementInches = 24;
    public const int MaxBaseMm = 152;

    // Roster stage R5j (U115): the upgrade that gives the Trigger Martyrdom Device ACTION.
    public const string MartyrdomUpgrade = "martyrdom-device";
    // Rules 1.1 (U156): the Plague Thrall's Bursting Gut upgrade (its Burst ACTION; the reaction to an enemy's move is not played).
    public const string BurstingGutUpgrade = "bursting-gut";

    // Rules 1.1: the Thralls' flying strain, refused in matches.
    public const string SwarmHost = "swarm-host";

    // Roster stage R6f (U122): what an upgrade the engine plays gives, beside its keywords (STRONG, FEAR): Ranged or Melee
    // DICE, a Melee Characteristic set to a number (Kavass: +0 instead of -1), +1 DICE to the Dash roll, Counter-Charge,
    // and a base that changes for one entry (a Trench Pilgrim with Zealot Strength has a 32 mm base).
    private sealed record PlayedUpgrade(int RangedDice = 0, int MeleeDice = 0, int? MeleeTo = null, bool Dash = false, bool CounterCharge = false, string? BaseFor = null, bool Mehteran = false, int Cleave = 0, bool Hunts = false, string? Element = null,
        // Rules 1.1 (U200): Rules.Core Perks, a Movement or base it sets, INFECTION on its Melee Attacks, or a part not played.
        string[]? Perks = null, int? Movement = null, int MoreMovement = 0, int BaseMm = 0, bool Infects = false, string? Unplayed = null, string? Rite = null);

    private static readonly Dictionary<string, PlayedUpgrade> PlayedUpgrades = new(StringComparer.Ordinal)
    {
        ["legionnaire-ranged"] = new(RangedDice: 1),
        [BurstingGutUpgrade] = new(),
        ["legionnaire-melee"] = new(MeleeDice: 1),
        ["zealot-strength"] = new(BaseFor: "trench-pilgrim"),
        // Rules 1.1: the Yuzbasi is always STRONG; the upgrade gives Mehteran (U135). The Lions' CLEAVE 2 is on their attacks.
        ["janissary-veteran"] = new(Mehteran: true),
        // Rules 1.1 (U137): upgrades that give INFILTRATOR (played through the keyword).
        ["forward-position"] = new(),
        ["unseen-advance"] = new(),
        ["trench-mole"] = new(),
        // Rules 1.1 Mastery of the Elements (U140): the Alchemist's element, chosen in the roster; all its weapons gain it.
        ["mastery-fire"] = new(Element: "Fire"),
        ["mastery-gas"] = new(Element: "Gas"),
        ["mastery-shrapnel"] = new(Element: "Shrapnel"),
        ["acolyte"] = new(),
        ["cleave"] = new(Cleave: 2),
        // The Silahdar (a Wall Garrison variant, not changed by rules 1.1) keeps STRONG and Counter-Charge.
        ["silahdar-veteran"] = new(CounterCharge: true),
        // Rules 1.1 Court: a Sorcerer may buy LEADER; a Hell Knight's Infernal Challenge is Mubarizun's +1 INJURY DICE
        // against TOUGH.
        ["leader"] = new(),
        ["infernal-challenge"] = new(Hunts: true),
        ["fear"] = new(),
        ["rapid-assault"] = new(Dash: true),
        // Rules 1.1 (U145): Greedy Hearts travels as a flag (its BLESSING MARKERS are placed after deployment).
        ["greedy-hearts"] = new(),
        // Rules 1.1 (U151): Goetic spells the engine plays, through their flags.
        ["black-heart"] = new(),
        ["raining-blood"] = new(),
        // Rules 1.1 (U152, U153).
        ["blessing-of-the-serpent-moon"] = new(),
        ["slavemaster"] = new(),
        ["blind-rage"] = new(Dash: true),
        // Rules 1.1 Court variant powers (U165, U166): played through their flags; Lesser Mark of Cain through InjuryDiceTaken.
        ["lesser-mark-of-cain"] = new(),
        ["proud-defiance"] = new(),
        ["morphean-mind"] = new(),
        ["belly-of-the-beast"] = new(),
        ["eater-of-the-flesh"] = new(),
        ["what-is-yours-is-mine"] = new(),
        ["exquisite-pain"] = new(),
        ["coveted-position"] = new(),
        // Rules 1.1 Court, Greed (U180): Body of Gold adds GOLEM (its keyword, played as a trait).
        ["body-of-gold"] = new(),
        // Rules 1.1 Court variant powers (U181-U187): played through their flags.
        ["too-proud-to-fall"] = new(),
        ["light-of-samael"] = new(),
        ["charge-of-hatred"] = new(),
        ["charm-of-acedia"] = new(),
        ["forbidden-pleasures"] = new(),
        ["daemonium-meridianum"] = new(),
        ["call-of-the-flesh"] = new(),
        ["uncaring-gluttony"] = new(Perks: ["Gluttonous"]),
        ["kavass"] = new(MeleeTo: 0),
        // Rules 1.1 (U200): the ranks, strains, secrets and Homunculus parts. The ones that only open the armoury or lift a
        // limit do nothing in a match.
        ["envious-eyes"] = new(),
        ["knight-of-the-rotten-cross"] = new(),
        ["seal-of-solomon"] = new(),
        ["human-hands"] = new(),
        ["two-heads"] = new(),
        ["plague-almoner"] = new(Perks: ["Almoner"]),
        [KnightCompanion] = new(),
        [SwarmHost] = new(Perks: ["Flying"], Movement: 6),
        ["leech-grip"] = new(MeleeTo: 0, Perks: ["LeechGrip"]),
        ["tapeworm-throng"] = new(Perks: ["Throng"]),
        ["infested-carcass"] = new(Infects: true),
        ["maddening-buzzing"] = new(Perks: ["Buzzing"]),
        ["bombardment-horde"] = new(RangedDice: 1, MeleeTo: 0, Unplayed: "swapping AUTOMATIC for BLAST and SCATTER"),
        ["berserker"] = new(Perks: ["NeverBleeds"]),
        ["wrath-of-god"] = new(Perks: ["NeverBleeds"], BaseMm: 32),
        ["chewa"] = new(Perks: ["Chewa"]),
        [MachineArmourInstead] = new(BaseMm: 40, Perks: ["Steadfast", "HeavyTread"]),
        ["mirage-of-time"] = new(Perks: ["Blurred"]),
        ["thunderbolt"] = new(MoreMovement: 2, Perks: ["Quickened"]),
        ["philosophy-poetry-and-theology"] = new(Perks: ["Steadies"]),
        ["medicine"] = new(Rite: "Medicine"),
        ["cartography-and-geometry"] = new(Perks: ["Maps"]),
        ["secrets-of-the-homunculus"] = new(Perks: ["Homunculist"]),
        ["secret-paths"] = new(Perks: ["SecretPaths"]),
        ["flanking"] = new(Perks: ["Flanks"]),
        ["elemental-resistance"] = new(Perks: ["FireProofed", "GasProofed"]),
        ["regenerative-tissue"] = new(),
        ["terrifying-appearance"] = new(),
        ["startling-speed"] = new(Perks: ["Quickened"]),
        ["hypnotic-eyes"] = new(Perks: ["Hypnotic"]),
        ["hawk-eyes"] = new(RangedDice: 1),
        ["inhuman-strength"] = new(MeleeDice: 1, BaseMm: 32),
        ["massive-size"] = new(BaseMm: 50),
        ["gargantuan-size"] = new(BaseMm: 60),
        ["wings"] = new(Movement: 8, Perks: ["Flying"]),
        [AdditionalArm] = new(),
    };

    private const int ZealotBaseMm = 32;
    private const string KnightCompanion = "knight-companion";
    private const string MachineArmourInstead = "machine-armour-instead";
    private const string AdditionalArm = "additional-arm";

    // Rules 1.1 (U200): what abilities and battlekit do beside their keywords, by the ability's name or the piece's id, as
    // Rules.Core Perks.
    private static readonly Dictionary<string, string[]> AbilityPerks = new(StringComparer.Ordinal)
    {
        ["Wailing Wire"] = ["WailingWire"],
        ["Unholy Hymns"] = ["UnholyHymns"],
        ["Whirling Dervish"] = ["Whirling"],
        ["Temporal Fugue"] = ["Blurred"],
        ["Blessed Stigmata"] = ["Stigmata"],
        ["Disease Carrier"] = ["DiseaseCarrier"],
        ["Dark Blessing"] = ["DarkBlessing"],
        ["Prize Specimens"] = ["PrizeSpecimens"],
        ["Pin"] = ["Pins"],
        ["Barbed Embrace"] = ["Embrace"],
        ["Goaded Forth"] = ["GoadedForth"],
        ["Law of Hell"] = ["LawOfHell"],
        ["Unstoppable"] = ["Unstoppable"],
        ["Slow"] = ["SlowDash"],
        ["Dignified Conduct"] = ["NoDash"],
        ["Awaited"] = ["Awaited"],
        ["Levitate"] = ["Levitates"],
        ["Annihilator"] = ["Annihilates"],
        ["Eye of God"] = ["EyeOfGod"],
        ["Whip of God"] = ["Whip"],
        ["Broken on the Wheel"] = ["Wheel"],
        ["Aura of Sin"] = ["SinAura"],
    };

    // What other models' battlekit and abilities may do with a unit (U209), by its entry's id.
    // Rules 1.1 (U231): it may be Broken on the Wheel; not with Wrath of God, nor in a warband with Mortal Sin.
    private const string Breakable = "Breakable";

    private static readonly Dictionary<string, string[]> EntryPerks = new(StringComparer.Ordinal)
    {
        ["wretched"] = ["Fodder"],
        ["trench-pilgrim"] = [Breakable],
        ["ecclesiastic-prisoner"] = [Breakable],
        ["homunculus"] = ["Homunculus"],
    };

    // Rules 1.1 (U204, U205): abilities that are an ACTION of their own, by the ability's name, as Rules.Core Rites.
    private static readonly Dictionary<string, string> AbilityRites = new(StringComparer.Ordinal)
    {
        ["God is With Us! ACTION"] = "GodIsWithUs",
        ["Arise and be Healed! ACTION"] = "Arise",
        ["Away Serpents! ACTION"] = "AwaySerpents",
        ["Goetic Gaze ACTION"] = "GoeticGaze",
        ["Blessed Psalm ACTION"] = "BlessedPsalm",
        ["Divine Judgement ACTION"] = "DivineJudgement",
        ["Price of Greed ACTION"] = "PriceOfGreed",
        ["Day of His Wrath ACTION"] = "DayOfHisWrath",
        ["Vengeful Scripture ACTION"] = "VengefulScripture",
        ["Hold Your Fire! ACTION"] = "HoldFire",
        ["Ammunition Sacrament ACTION"] = "Sacrament",
        ["Voice of God ACTION"] = "VoiceOfGod",
        ["Goetic Portal ACTION"] = "GoeticPortal",
        ["Faithful Followers"] = "Together",
    };

    // Abilities that matter only between games, or add only a Glorious Deed or a limit to the roster.
    private static readonly HashSet<string> CampaignAbilities = new(StringComparer.Ordinal)
    {
        "Chattel", "Curse on Creation", "Resurrection", "Re-creation", "Witch Battery",
    };

    private const string RelentlessAbility = "Relentless";
    private const string LightningSpeed = "Lightning Speed";
    private const string PummellingBlows = "Pummelling Blows";

    // The special rules of a warband that every one of its models plays.
    private static readonly Dictionary<string, string> WarbandPerks = new(StringComparer.Ordinal)
    {
        ["Semi-corporeal"] = "SemiCorporeal",
        ["Brave"] = "Steadies",
    };

    private const string GrenadeMasters = "Masters of the Grenade";
    private const int GrenadeMastersInches = 4;
    private const string LightMachineArmour = "Celtic Machine Armour";

    // An ACTION a weapon or a suit of armour gives, as Rules.Core Rites.
    private static readonly Dictionary<string, string> KitRites = new(StringComparer.Ordinal)
    {
        ["torture-instrument"] = "Torture",
        ["sarcophagus-mine"] = "TriggerMine",
        ["wall-shard-kalkan"] = "Shove",
    };

    private static readonly Dictionary<string, string[]> KitPerks = new(StringComparer.Ordinal)
    {
        ["machine-armour"] = ["Steadfast", "HeavyTread"],
        ["tank-palanquin"] = ["Steadfast", "HeavyTread"],
        ["winged-plate"] = ["Steadfast", "Flying"],
        ["carrion-wing-harness"] = ["Flying"],
        ["alchemist-armour"] = ["FireProofed", "GasProofed"],
        ["engineer-body-armour"] = ["ShrapnelProofed"],
        ["fire-shield"] = ["FireProofed"],
        ["iron-penitent-plate"] = ["Penitent", "Weighed"],
        ["damascus-armour"] = [],
        ["blasphemous-staff"] = ["StaffOfRites"],
        ["iron-maiden-flail"] = ["IronMaiden"],
        ["sarcophagus-mine"] = ["Sarcophagus"],
        ["parasite-grenades"] = ["Parasites"],
        ["bow-of-the-mountain"] = ["MountainBow"],
        ["gas-censer"] = ["GasCloud"],
        ["vivisector"] = ["Vivisects"],
        ["plague-shield"] = ["PlagueShield"],
        ["tarnished-armour"] = ["Tarnished"],
        ["wall-shard-kalkan"] = ["Kalkan"],
    };

    // Armour that sets the model's Movement or base.
    private static readonly Dictionary<string, (int? Movement, int BaseMm)> KitFrames = new(StringComparer.Ordinal)
    {
        ["machine-armour"] = (null, 40),
        ["tank-palanquin"] = (null, 50),
        ["winged-plate"] = (10, 0),
        ["carrion-wing-harness"] = (8, 0),
    };

    // A weapon's own rule as the engine plays it (Rules.Core WeaponKeywords from PiercesDown on); none for rules that only
    // say the weapon is part of the model.
    private static readonly Dictionary<string, string[]> OwnRules = new(StringComparer.Ordinal)
    {
        ["automatic-rifle"] = ["SameTarget"],
        ["autocannon"] = ["FullAuto"],
        ["bound-gatling-gun"] = ["Excruciates"],
        ["punt-gun"] = ["Overcharges"],
        ["jaws-of-iron"] = ["Snaps"],
        ["viscera-cannon"] = ["Feeds"],
        ["assassins-dagger"] = ["Covers"],
        ["demonic-aura-grenade"] = ["Doubles"],
        ["tenderiser-maul"] = ["Sweeps"],
        ["iron-maiden-flail"] = ["Geared"],
        ["torture-instrument"] = ["Tortures", "Doubles"],
        ["parasite-grenades"] = ["Geared"],
        ["bow-of-the-mountain"] = ["Geared"],
        ["gas-censer"] = ["Geared"],
        ["vivisector"] = ["Geared"],
        ["tormentor-chain"] = [],
        ["submachine-gun"] = ["Twice"],
        ["misericordia"] = ["PiercesDown"],
        ["incendiary-grenades"] = ["CriticalPierces"],
        ["molotov-cocktail"] = ["CriticalPierces"],
        ["sniper-rifle"] = ["CriticalPierces"],
        ["infested-rifle"] = ["CriticalInfects"],
        ["thunder-bombard"] = ["DirectHit", "Flattens"],
        ["infernal-bomb"] = ["DirectHit", "Pushes"],
        ["gas-bombs"] = ["Pushes"],
        ["silenced-pistol"] = ["Quiet"],
        ["heavy-shotgun"] = ["ShortRange"],
        ["headtaker"] = ["Ambush"],
        ["shotel"] = ["RoundShield"],
        ["grand-cannon"] = ["PushesFar"],
        ["mobile-grand-cannon"] = ["PushesFar"],
        ["anti-tank-hammer"] = ["Recoils"],
        ["coin-hammer"] = ["Pays"],
        ["ophidian-rifle"] = ["Inverts"],
        ["gavel-of-justice"] = ["Condemns"],
        ["tank-splitter-sword"] = ["Splits"],
        ["bow-of-lethe"] = ["FellArrows"],
        ["trench-mortar"] = ["Minimum"],
        ["flail-scourge"] = ["MainHand"],
        ["satchel-charge"] = ["Once"],
        [RocketGrenade] = ["Once", "PushesFar"],
        ["blasphemous-staff"] = [],
        ["bonebreaker-mace"] = [],
        ["catherine-wheel"] = [],
        ["chainsaw-mouth"] = [],
        ["shredding-claws"] = [],
        [FlameCannonKit] = [],
    };

    private const string RocketGrenade = "rocket-propelled-grenade";

    // The weapons, grenades and shields in a model's battlekit (its own and bought), by id: what its picture shows.
    public static IReadOnlyList<string> ArmsIn(Catalogue catalogue, IEnumerable<string> kit) =>
        [.. kit.Select(k => catalogue.Find(KitRef.Split(k).Kit)).OfType<CatalogueEntry>()
            .Where(p => p.Id == RocketGrenade || (p.Id != "natural-weapon" && p.Category is KitCategory.Ranged or KitCategory.Melee or KitCategory.Grenade or KitCategory.Shield))
            .Select(p => p.Id)];
    private const string SniperScope = "sniper-scope";

    // Pieces that matter only between games.
    private static readonly HashSet<string> CampaignKit = new(StringComparer.Ordinal)
    {
        "battlefield-title", "field-hospital", "hallowed-reliquary", "knighthood", "resurrection-engine", "salvage-golem", "the-black-codex",
    };

    // U170, U235: the diameter, in whole millimetres rounded down, of the round base with the oval's area (30 x 60 mm: 42 mm):
    // how big the oval base counts for the rules that go by the size of a base.
    public static int OvalAsRoundMm(int width, int length) => (int)Math.Floor(Math.Sqrt((double)width * length));
    public const int MaxRangeInches = 60;
    public const int MaxModifier = 3;
    public const int MaxDice = 6;
    public const int MaxCleave = 6;
    public const int MaxBlast = 6;

    public static MatchReady Check(WarbandRoster roster, Faction faction, Catalogue catalogue) => Check(roster, faction, catalogue, whole: true);

    // Rules 1.1 (U220): the model without each piece of the Equipment it was given, where that changes it.
    private static IReadOnlyList<(string, string, ReadyModel)> Without(WarbandRoster roster, RosterModel model, ReadyModel ready, Faction faction, Catalogue catalogue)
    {
        var without = new List<(string, string, ReadyModel)>();
        foreach (var kit in model.Kit.Distinct(StringComparer.Ordinal))
        {
            if (catalogue.Find(KitRef.Split(kit).Kit) is not { Category: KitCategory.Equipment } piece || CampaignKit.Contains(piece.Id) || without.Any(w => w.Item1 == piece.Id))
            {
                continue;
            }
            var left = model.Kit.ToList();
            left.Remove(kit);
            var bare = Check(roster with { Models = [model with { Kit = left }] }, faction, catalogue, whole: false).Models;
            if (bare.Count > 0 && bare[0] with { Name = ready.Name, CostDucats = ready.CostDucats, CostGlory = ready.CostGlory, Valuable = ready.Valuable } is var changed
                && changed.BaseMm == ready.BaseMm && Json(changed) != Json(ready))
            {
                without.Add((piece.Id, piece.Name, changed));
            }
        }
        return without;

        static string Json(ReadyModel m) => MatchReady.ContentJson([("w", "w", new MatchReady([m], [], [], []))]);
    }

    private static MatchReady Check(WarbandRoster roster, Faction faction, Catalogue catalogue, bool whole)
    {
        var check = whole ? RosterValidator.Check(roster, faction, catalogue) : null;
        var refused = new List<string>();
        var without = new List<string>();
        var models = new List<ReadyModel>();
        var dogs = new List<ReadyModel>();
        var entries = faction.As(roster.Variant)?.Models ?? [];
        var armouryItems = faction.As(roster.Variant)?.Armoury ?? [];
        var variant = faction.Variants.FirstOrDefault(v => v.Id == roster.Variant);
        var rules = faction.SpecialRules.Concat(variant?.SpecialRules ?? []).Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
        var number = 0;
        foreach (var model in roster.Models)
        {
            number++;
            if (entries.FirstOrDefault(e => e.Id == model.Entry) is not { } entry)
            {
                continue; // the validator names it
            }
            var who = $"{(model.Name is null ? $"model {number}" : $"model {number} ({model.Name})")}, {entry.Name}";
            var name = model.Name ?? entry.Name;
            var problems = refused.Count;

            if (entry.BaseWidthMm > MaxBaseMm || entry.MovementInches > MaxMovementInches)
            {
                refused.Add($"{who}: its base or Movement is beyond what the engine allows");
            }
            var negates = new HashSet<string>(StringComparer.Ordinal);
            var traits = new HashSet<string>(StringComparer.Ordinal);
            var gains = new Gains(negates, traits);
            var unplayed = entry.Keywords.Where(k => !Gain(k, gains)).ToList();
            var rangedBonus = 0;
            var meleeBonus = 0;
            var injuryTaken = 0;
            var meleeInjury = 0;
            var (keepsGoing, climbDice, fanfare, blendsIn) = (false, 0, false, false);
            var (whispers, warded) = (false, false);
            var (hasCover, digsIn) = (false, false);
            var (burnsAtEnd, burnsWhenOut) = (false, false);
            var (treats, healingWaters, grinds, martyrdom) = (false, false, false, false);
            var rites = new HashSet<string>(StringComparer.Ordinal);
            var dog = new HashSet<string>(StringComparer.Ordinal);
            CatalogueEntry? swarm = null;
            var minehelm = false;
            var mends = false;
            var shrine = false;
            var talismans = 0;
            var blessed = 0;
            CatalogueEntry? digger = null;
            string? diggerUse = null;
            var ammunition = new List<CatalogueEntry>();
            if (unplayed.Count > 0)
            {
                without.Add($"{who}: its keywords ({string.Join(", ", unplayed.Select(KeywordText))})");
            }
            // Roster stage R6a (U117): the abilities the engine plays, by name; the rest are named.
            var abilities = entry.Abilities.Select(a => a.Name).Where(a => PlayedAbilities.Contains(a) || AbilityPerks.ContainsKey(a) || AbilityRites.ContainsKey(a) || CampaignAbilities.Contains(a)).ToHashSet(StringComparer.Ordinal);
            if (entry.Abilities.Where(a => !abilities.Contains(a.Name)).Select(a => a.Name).ToList() is { Count: > 0 } skipped)
            {
                without.Add($"{who}: its abilities ({string.Join(", ", skipped)})");
            }
            var perks = new HashSet<string>(StringComparer.Ordinal);
            perks.UnionWith(abilities.SelectMany(a => AbilityPerks.GetValueOrDefault(a) ?? []));
            perks.UnionWith(EntryPerks.GetValueOrDefault(entry.Id) ?? []);
            perks.UnionWith(rules.Where(WarbandPerks.ContainsKey).Select(r => WarbandPerks[r]));
            perks.UnionWith(gains.Perks);
            if (model.Upgrades.Contains("wrath-of-god") || rules.Contains("Mortal Sin"))
            {
                perks.Remove(Breakable);
            }
            rites.UnionWith(abilities.Where(AbilityRites.ContainsKey).Select(a => AbilityRites[a]));
            if (entry.Id.Contains("blind-marksman", StringComparison.Ordinal))
            {
                perks.Add("Sightless");
            }
            var (movement, infects, companion, extraArm) = (entry.MovementInches, false, false, false);
            var baseMm = entry.BaseLengthMm is { } oval ? OvalAsRoundMm(entry.BaseWidthMm, oval) : entry.BaseWidthMm;
            var (upgradeDash, upgradeCounter, upgradeMehteran, upgradeCleave, upgradeHunts) = (false, false, false, 0, false);
            string? element = null;
            foreach (var upgradeId in model.Upgrades)
            {
                // Roster stage R5j (U115): the Martyrdom Device upgrade is played (its Trigger ACTION).
                if (upgradeId == MartyrdomUpgrade && entry.Upgrades.Any(u => u.Id == upgradeId))
                {
                    martyrdom = true;
                }
                // Roster stage R6f (U122): the upgrades the engine plays: their keywords and what PlayedUpgrades says.
                else if (entry.Upgrades.FirstOrDefault(u => u.Id == upgradeId) is { } upgrade && PlayedUpgrades.TryGetValue(upgrade.Id, out var played))
                {
                    if (upgrade.AddsKeywords.Where(k => !Gain(k, gains)).ToList() is { Count: > 0 } lost)
                    {
                        without.Add($"{who}: {upgrade.Name}'s keywords ({string.Join(", ", lost.Select(KeywordText))})");
                    }
                    rangedBonus += played.RangedDice;
                    meleeBonus += played.MeleeTo is { } to && entry.Melee is { } own ? to - own : 0;
                    meleeBonus += played.MeleeDice;
                    upgradeDash |= played.Dash;
                    upgradeCounter |= played.CounterCharge;
                    upgradeMehteran |= played.Mehteran;
                    upgradeHunts |= played.Hunts;
                    upgradeCleave = Math.Max(upgradeCleave, played.Cleave);
                    element = played.Element ?? element;
                    perks.UnionWith(played.Perks ?? []);
                    movement = (played.Movement ?? movement) + played.MoreMovement;
                    infects |= played.Infects;
                    if (played.Rite is { } rite)
                    {
                        rites.Add(rite);
                    }
                    baseMm = Math.Max(baseMm, played.BaseMm);
                    companion |= upgrade.Id == KnightCompanion;
                    extraArm |= upgrade.Id == AdditionalArm;
                    if (played.Unplayed is { } rest)
                    {
                        without.Add($"{who}: {upgrade.Name} {rest}");
                    }
                    if (played.BaseFor == entry.Id)
                    {
                        baseMm = ZealotBaseMm;
                    }
                }
                else if (entry.Upgrades.FirstOrDefault(u => u.Id == upgradeId) is { } unplayedUpgrade)
                {
                    without.Add($"{who}: {unplayedUpgrade.Name}");
                }
            }

            var kit = entry.StartsWith.Concat(model.Kit)
                .Select(k => catalogue.Find(KitRef.Split(k).Kit)).OfType<CatalogueEntry>().ToList();
            // Rules 1.1 (U145): what the model is worth in ducats, as the roster check prices it.
            var worth = Ducats(entry.Cost) + model.Upgrades.Sum(u => Ducats(entry.Upgrades.FirstOrDefault(x => x.Id == u)?.Cost))
                + model.Kit.Sum(k =>
                {
                    var (kitId, from) = KitRef.Split(k);
                    return Ducats((from is null ? entry.Prices.FirstOrDefault(p => p.Kit == kitId)?.Cost : null)
                        ?? armouryItems.FirstOrDefault(a => a.Kit == kitId && a.From == from)?.Cost);
                });
            // U171: the same in Glory.
            var glory = Glory(entry.Cost) + model.Upgrades.Sum(u => Glory(entry.Upgrades.FirstOrDefault(x => x.Id == u)?.Cost))
                + model.Kit.Sum(k =>
                {
                    var (kitId, from) = KitRef.Split(k);
                    return Glory((from is null ? entry.Prices.FirstOrDefault(p => p.Kit == kitId)?.Cost : null)
                        ?? armouryItems.FirstOrDefault(a => a.Kit == kitId && a.From == from)?.Cost);
                });
            var guns = new List<CatalogueEntry>();
            var blades = new List<CatalogueEntry>();
            var armour = model.Upgrades.Contains(MachineArmourInstead) ? -MaxModifier : entry.Armour;
            var impervious = 0;
            CatalogueEntry? grenade = null;
            var scoped = false;
            foreach (var piece in kit)
            {
                perks.UnionWith(KitPerks.GetValueOrDefault(piece.Id) ?? []);
                if (KitRites.TryGetValue(piece.Id, out var kitRite))
                {
                    rites.Add(kitRite);
                }
                if (KitFrames.TryGetValue(piece.Id, out var frame))
                {
                    movement = frame.Movement ?? movement;
                    baseMm = Math.Max(baseMm, frame.BaseMm);
                }
                if (piece.Category == KitCategory.Shield)
                {
                    perks.Add("Shielded");
                }
                switch (piece.Category)
                {
                    case var _ when CampaignKit.Contains(piece.Id):
                        break;
                    case KitCategory.Special when piece.Id == RocketGrenade && guns.Count < 2:
                        guns.Add(piece);
                        break;
                    case KitCategory.Equipment when piece.Id == SniperScope:
                        scoped = true;
                        break;
                    case KitCategory.Ranged when guns.Count < 2 && piece.RangeInches is { } range && range <= MaxRangeInches:
                        guns.Add(piece);
                        // Rules 1.1 (U160): the Flame Cannon's line is played.
                        Without(who, piece, without, ruleToo: !OwnRules.ContainsKey(piece.Id));
                        // Rules 1.1 (U207).
                        if (piece.Id is "autocannon" or "bound-gatling-gun" or "punt-gun")
                        {
                            rites.Add("Overdrive");
                        }
                        else if (piece.Id == "viscera-cannon")
                        {
                            rites.Add("SelfSacrifice");
                        }
                        else if (piece.Id == "tormentor-chain")
                        {
                            perks.Add("Embrace");
                            without.Add($"{who}: Tormentor Chain dragging the model it hits (it makes an Injury Roll instead, p. {piece.Rule?.Page})");
                        }
                        break;
                    case KitCategory.Melee when blades.Count < 2:
                        blades.Add(piece);
                        // Rules 1.1 (U158): Abyssal Claws as its first Melee Weapon play their rule, except after a free strike.
                        var claws = piece.Id == AbyssalClawsKit && blades.Count == 1;
                        Without(who, piece, without, ruleToo: !claws && !OwnRules.ContainsKey(piece.Id));
                        if (claws)
                        {
                            without.Add($"{who}: Abyssal Claws' move after a free strike (p. {piece.Rule?.Page})");
                        }
                        break;
                    case KitCategory.Ranged when piece.RangeInches is > MaxRangeInches:
                        refused.Add($"{who}: {piece.Name} (its range is beyond what the engine allows)");
                        break;
                    case KitCategory.Ranged or KitCategory.Melee:
                        refused.Add($"{who}: {piece.Name} (the engine plays two ranged and two melee weapons per model)");
                        break;
                    case KitCategory.Armour or KitCategory.Shield:
                        armour += piece.InjuryModifier;
                        if (piece.Keywords.Any(k => k.Id == "IMPERVIOUS"))
                        {
                            impervious += piece.InjuryModifier;
                        }
                        // Roster stage R5f (U110): a shield with COVER gives the model the keyword (p. 54).
                        hasCover |= piece.Keywords.Any(k => k.Id == "COVER");
                        Without(who, piece, without, diceToo: true, gains, ruleToo: !KitPerks.ContainsKey(piece.Id));
                        if (piece.Id is "carrion-wing-harness" or "tank-palanquin" && piece.Rule is { } armourRule)
                        {
                            without.Add(piece.Id == "tank-palanquin" ? $"{who}: Tank Palanquin's extra height (p. {armourRule.Page})" : $"{who}: Carrion-Wing Harness's extra Melee Attack (p. {armourRule.Page})");
                        }
                        break;
                    case KitCategory.Grenade when grenade is null && piece.RangeInches is { } throwRange && throwRange <= MaxRangeInches:
                        grenade = piece;
                        Without(who, piece, without, ruleToo: !OwnRules.ContainsKey(piece.Id));
                        break;
                    case KitCategory.Grenade when grenade is not null:
                        refused.Add($"{who}: {piece.Name} (a model carries one type of grenade, p. 69)");
                        break;
                    case KitCategory.Grenade:
                        refused.Add($"{who}: {piece.Name} (its range is beyond what the engine allows)");
                        break;
                    case KitCategory.Equipment when piece.Keywords.Any(k => k.Id == "AMMUNITION"):
                        ammunition.Add(piece);
                        break;
                    case KitCategory.Special when DogTraining.Contains(piece.Id):
                        dog.Add(piece.Id);
                        break;
                    case KitCategory.Special when piece.Id == SwarmMantle:
                        swarm = piece;
                        without.Add($"{who}: Swarm Mantle's kill on a fourth hit (p. {piece.Rule?.Page})");
                        break;
                    case KitCategory.Equipment or KitCategory.Special when PlayedEquipment.TryGetValue(piece.Id, out var played):
                        // A Shovel's keywords are named below, unless it is the model's second Shovel.
                        if (played.AsWeapon is null || digger is not null)
                        {
                            Without(who, piece, without, diceToo: true, gains, ruleToo: false);
                        }
                        if (played.NotFor is { } notFor && entry.Keywords.Any(k => k.Id == notFor))
                        {
                            without.Add($"{who}: {piece.Name} (no effect on an {notFor} model, p. {piece.Rule?.Page})");
                            break;
                        }
                        rangedBonus += played.RangedDice;
                        meleeBonus += played.MeleeDice;
                        injuryTaken += played.InjuryDiceTaken;
                        meleeInjury += played.MeleeInjury;
                        keepsGoing |= played.KeepsGoing;
                        climbDice += played.ClimbDice;
                        fanfare |= played.Fanfare;
                        blendsIn |= played.BlendsIn;
                        whispers |= played.Whispers;
                        warded |= played.Warded;
                        digsIn |= played.DigsIn;
                        burnsAtEnd |= played.BurnsAtEnd;
                        burnsWhenOut |= played.BurnsWhenOut;
                        treats |= played.Treats;
                        healingWaters |= played.HealingWaters;
                        grinds |= played.Grinds;
                        minehelm |= played.Minehelm;
                        mends |= played.Mends;
                        shrine |= played.Shrine;
                        talismans += played.Talisman ? 1 : 0;
                        perks.UnionWith(played.Perks ?? []);
                        if (played.Rite is { } rite)
                        {
                            rites.Add(rite);
                        }
                        blessed += played.Blessed;
                        if (played.AsWeapon is { } use && digger is null)
                        {
                            (digger, diggerUse) = (piece, use);
                        }
                        if (played.Unplayed is { } part)
                        {
                            without.Add($"{who}: {piece.Name} {part}");
                        }
                        if (played.Trait is { } trait)
                        {
                            traits.Add(trait);
                        }
                        break;
                    case KitCategory.Equipment when piece.Rule is null && piece.Keywords.Count > 0 && piece.Keywords.All(k => Gain(k, new Gains([], []))):
                        Without(who, piece, without, diceToo: true, gains);
                        break;
                    case KitCategory.Equipment or KitCategory.Special when piece.Id != RocketGrenade:
                        // Terrain set up in play, and the like: the model plays without it.
                        without.Add($"{who}: {piece.Name}");
                        break;
                    default:
                        refused.Add($"{who}: {piece.Name} (the engine has no {Words(piece.Category)} yet)");
                        break;
                }
            }
            // After roster stage R5f (U111): a Shovel can be used as a 2-handed Melee Weapon instead of the model's other Melee
            // Weapons (p. 85), a Bronze Shovel as a Trench Club (Warbands p. 78). A model with no other Melee Weapon (nor
            // a dual-purpose Pistol) fights with it, and the Bronze Shovel keeps its HEAVY; with another one, which to use
            // would be a choice the engine has no command for, so the model fights with its own and the Shovel's melee use
            // is named.
            if (digger is not null)
            {
                if (blades.Count == 0 && !guns.Any(g => g.AlsoMelee))
                {
                    var club = diggerUse == "trench-club" ? catalogue.Find("trench-club") : null;
                    blades.Add(digger with
                    {
                        Category = KitCategory.Melee,
                        Hands = club?.Hands ?? 2,
                        Dice = club?.Dice ?? 0,
                        InjuryDice = club?.InjuryDice ?? 0,
                        InjuryModifier = club?.InjuryModifier ?? 0,
                        Keywords = [.. (club?.Keywords ?? []), .. digger.Keywords],
                        Rule = null,
                    });
                    Without(who, blades[0], without);
                }
                else
                {
                    Without(who, digger, without, diceToo: true, gains, ruleToo: false);
                    without.Add($"{who}: {digger.Name} used as a {(diggerUse == "trench-club" ? "Trench Club" : "2-handed Melee Weapon")} (it fights with its other Melee Weapon)");
                }
            }
            // Roster stage R6d (U120): an ability that fights without a weapon gives a model with no other Melee Weapon (nor a
            // dual-purpose Pistol) its attack: no weapon DICE, INJURY DICE or modifier (U114), with the keywords the ability
            // names. With a weapon it fights with that, and the ability's attack is named.
            if (swarm is not null)
            {
                // Rules 1.1 (U204): it fights with the swarm, CLEAVE 4, and carries no weapon.
                var form = new CatalogueEntry("natural-weapon", swarm.Name, KitCategory.Melee, 0, null, false, null, [new("CLEAVE", 4, null)], 0, 0, 0, null, [], swarm.Source, DataStatus.Verified, null, Naming.Keep, false);
                if (guns.Count + blades.Count > 0 || grenade is not null)
                {
                    without.Add($"{who}: its other weapons (a Swarm Mantle fights with its swarm)");
                }
                (blades, guns, grenade) = ([form], [], null);
                ammunition.Clear();
            }
            var horde = false;
            if (swarm is null && NaturalWeapon(abilities, entry) is { } found)
            {
                // Rules 1.1 (U162): with a Minehelm its Melee Attacks lose Feeble Flailing's -1 DICE.
                var natural = minehelm && martyrdom && found.Dice < 0 ? found with { Dice = 0 } : found;
                if (blades.Count == 0 && !guns.Any(g => g.AlsoMelee))
                {
                    blades.Add(natural);
                    horde = abilities.Contains(OverwhelmingHorde);
                }
                else
                {
                    without.Add($"{who}: {natural.Name}'s attack without a weapon (it fights with its Melee Weapon)");
                }
            }
            // A model with no Melee Weapon fights with its dual-purpose Pistol: that one is its first ranged weapon. With
            // fewer than two Melee Weapons, another dual-purpose Pistol is its second Melee Weapon (p. 69, U100).
            if (blades.Count == 0 && guns.Count == 2 && !guns[0].AlsoMelee && guns[1].AlsoMelee)
            {
                guns.Reverse();
            }
            // Roster stage R5c (U107): AMMUNITION (X) gives one ranged weapon X (p. 52).
            var (ammoFirst, ammoSecond) = Ammunition(who, ammunition, guns, model.AmmoGuns, refused, without);
            if (scoped)
            {
                // Sniper Scope: IGNORE LONG RANGE on the first gun with "Rifle" in its name.
                var rifle = guns.FindIndex(g => g.Name.Contains("Rifle", StringComparison.Ordinal));
                if (rifle >= 0)
                {
                    guns[rifle] = guns[rifle] with { Keywords = [.. guns[rifle].Keywords, new("IGNORE", null, "LONG RANGE")] };
                }
                else
                {
                    without.Add($"{who}: Sniper Scope (no weapon with \"Rifle\" in its name)");
                }
            }
            if (companion)
            {
                // Knight Companion: +1 DICE where the model fights: Ranged for one with a gun and no Melee Weapon.
                (rangedBonus, meleeBonus) = guns.Count > 0 && blades.Count == 0 ? (rangedBonus + 1, meleeBonus) : (rangedBonus, meleeBonus + 1);
            }
            if (extraArm && blades.Count > 0 && blades[0].Id == "natural-weapon")
            {
                blades[0] = blades[0] with { Keywords = [new("CLEAVE", 2, null)] };
            }
            if (abilities.Contains(LightningSpeed) && blades.FindIndex(b => b.Id == "polearm") is >= 0 and var pole && blades[pole].Keywords.All(k => k.Id != "CLEAVE"))
            {
                blades[pole] = blades[pole] with { Keywords = [.. blades[pole].Keywords, new("CLEAVE", 2, null)] };
            }
            if (rules.Contains(LightMachineArmour))
            {
                perks.Remove("HeavyTread");
            }
            if (rules.Contains(GrenadeMasters) && grenade?.RangeInches is { } thrown)
            {
                grenade = grenade with { RangeInches = Math.Min(MaxRangeInches, thrown + GrenadeMastersInches) };
            }
            perks.UnionWith(gains.Perks);
            var ranged = guns.Count > 0 ? guns[0] : null;
            var melee = blades.Count > 0 ? blades[0] : null;
            var offHand = blades.Count > 1 ? blades[1]
                : guns.Skip(blades.Count == 0 ? 1 : 0).FirstOrDefault(g => g.AlsoMelee);
            if (ranged is not null && entry.Ranged is null)
            {
                refused.Add($"{who}: {ranged.Name} (its Ranged is \"-\": it may not make Ranged Attacks)");
            }
            if (grenade is not null && entry.Ranged is null)
            {
                refused.Add($"{who}: {grenade.Name} (its Ranged is \"-\": it may not throw grenades)");
            }
            if (melee is not null && entry.Melee is null)
            {
                refused.Add($"{who}: {melee.Name} (its Melee is \"-\": it may not make Melee Attacks)");
            }
            if (armour < -MaxModifier)
            {
                without.Add($"{who}: Armour beyond -{MaxModifier} (played as -{MaxModifier})");
                armour = -MaxModifier;
            }
            // IMPERVIOUS (p. 55): the part of the Armour from that battlekit, at most the whole Armour.
            impervious = Math.Clamp(impervious, armour, 0);
            if (refused.Count > problems)
            {
                continue;
            }
            var ready = new ReadyModel(name, Math.Min(movement, MaxMovementInches), Math.Min(baseMm, MaxBaseMm),
                ranged?.RangeInches ?? 0, Clamp(ranged?.InjuryModifier ?? 0), ranged?.AlsoMelee == true,
                armour, melee is not null, Clamp(melee?.InjuryModifier ?? 0))
            {
                Arms = [.. guns.Concat(blades.Where(b => b.Id != "natural-weapon")).Select(p => p.Id), .. grenade is null ? [] : new[] { grenade.Id },
                    .. kit.Where(p => p.Category == KitCategory.Shield).Select(p => p.Id)],
                BaseShortMm = entry.BaseLengthMm is { } longSide ? Math.Min(entry.BaseWidthMm, longSide) : 0,
                BaseLongMm = entry.BaseLengthMm is { } otherSide ? Math.Max(entry.BaseWidthMm, otherSide) : 0,
                RangedDice = Dice(entry.Ranged is { } r ? r + rangedBonus : 0, who, "Ranged", without),
                MeleeDice = Dice(entry.Melee is { } me ? me + meleeBonus : 0, who, "Melee", without),
                RangedWeaponDice = Dice((ranged?.Dice ?? 0) + (ammoFirst?.Dice ?? 0), who, $"{ranged?.Name}'s DICE", without),
                RangedWeaponInjuryDice = Dice(ranged?.InjuryDice ?? 0, who, $"{ranged?.Name}'s INJURY DICE", without),
                MeleeWeaponDice = Dice(melee?.Dice ?? 0, who, $"{melee?.Name}'s DICE", without),
                MeleeWeaponInjuryDice = Dice(melee?.InjuryDice ?? 0, who, $"{melee?.Name}'s INJURY DICE", without),
                RangedWeaponKeywords = ranged is null ? [] : WithAmmunition(Played(ranged), ammoFirst),
                MeleeWeaponKeywords = melee is null ? [] : infects ? [.. Played(melee).Append("Infection").Distinct()] : Played(melee),
                MeleeWeaponCleave = melee is null ? 0 : Math.Max(upgradeCleave, Cleave(melee, who, without)),
                RangedWeaponBlast = ranged is null ? 0 : BlastOf(ranged, who, without),
                ImperviousArmour = impervious,
                FlameWeapon = guns.FindIndex(g => g.Id == FlameCannonKit) + 1,
                SecondRangedWeapon = guns.Count > 1 ? Loaded(Ready(guns[1], ranged: true, who, without), ammoSecond, who, without) : null,
                // A dual-purpose gun used as the second Melee Weapon keeps its AMMUNITION (the weapon gains the keyword).
                SecondMeleeWeapon = offHand is null || entry.Melee is null || (melee is null && ranged?.AlsoMelee != true) ? null
                    : Loaded(Ready(offHand, ranged: false, who, without), guns.IndexOf(offHand) switch { 0 => ammoFirst, 1 => ammoSecond, _ => null }, who, without),
                Grenade = grenade is null ? null : Ready(grenade, ranged: true, who, without),
                Negates = [.. NegateNames.Where(n => negates.Contains(n.Key)).Select(n => n.Value)],
                // Roster stage R6c (U119): a model with Memento Mori can never be TOUGH.
                Traits = [.. TraitNames.Where(t => traits.Contains(t) && !(t == "Tough" && (abilities.Contains(MementoMori) || traits.Contains("Golem"))))],
                InjuryDiceTaken = Dice(injuryTaken + (abilities.Contains(Corpulent) ? -2 : 0) + (abilities.Contains(ArtificialLife) ? -1 : 0) + (model.Upgrades.Contains("lesser-mark-of-cain") ? -1 : 0), who, "INJURY DICE against it", without),
                MeleeInjuryBonus = MeleeInjury(meleeInjury, who, without),
                KeepsGoingAfterRisky = keepsGoing,
                ClimbDice = Dice(climbDice, who, "climb DICE", without),
                Fanfare = fanfare,
                BlendsIn = blendsIn,
                SinisterWhispers = whispers,
                WardedByBlood = warded,
                HasCover = hasCover,
                DigsIn = digsIn,
                BurnsAtActivationEnd = burnsAtEnd,
                BurnsWhenTakenOut = burnsWhenOut,
                Treats = treats,
                HealingWaters = healingWaters,
                GrindsToDust = grinds,
                Martyrdom = martyrdom,
                Talismans = Talismans(talismans, who, without),
                CostDucats = worth,
                CostGlory = glory,
                ShotsIgnoreMarkers = abilities.Contains(AbsoluteFaith),
                ExpertMedic = abilities.Contains(ExpertMedic),
                FinishesTheFallen = abilities.Contains(FinishTheFallen),
                ExtraChargeDie = abilities.Contains(ShockCharge),
                InspiresFaithful = abilities.Contains(OnwardSoldiers),
                Aims = abilities.Contains(AimAction),
                Fortifies = abilities.Contains(FortifyAction),
                Agile = abilities.Contains(Agile),
                SwiftDash = upgradeDash || abilities.Contains(FrighteningSpeed) || abilities.Contains(LopingDash) || abilities.Contains(MadDash),
                QuickToRise = abilities.Contains(FrighteningSpeed) || abilities.Contains(RelentlessAbility),
                Perks = [.. perks.Order(StringComparer.Ordinal)],
                Rites = [.. rites.Order(StringComparer.Ordinal)],
                Blessed = blessed,
                UndeadFortitude = abilities.Contains(UndeadFortitude) && !model.Upgrades.Contains(SwarmHost),
                AbioticLife = abilities.Contains(AbioticLife),
                Stealthy = abilities.Contains(StealthGenerator),
                HuntsTheTough = upgradeHunts || abilities.Contains(Mubarizun),
                CounterCharge = upgradeCounter || abilities.Contains(CounterCharge),
                MementoMori = abilities.Contains(MementoMori),
                Tramples = abilities.Contains(TrampleAction),
                Horde = horde,
                EnforcesOrthodoxy = abilities.Contains(EnforcedOrthodoxy),
                LaysOnHands = abilities.Contains(LayingOnHands),
                Hateful = abilities.Contains(HatefulAbility),
                Hides = abilities.Contains(HideAbility),
                Mehteran = upgradeMehteran || abilities.Contains(Mehteran),
                CovetedPosition = model.Upgrades.Contains("coveted-position"),
                TooProud = model.Upgrades.Contains("too-proud-to-fall"),
                LightOfSamael = model.Upgrades.Contains("light-of-samael"),
                ChargeOfHatred = model.Upgrades.Contains("charge-of-hatred"),
                CharmOfAcedia = model.Upgrades.Contains("charm-of-acedia"),
                ForbiddenPleasures = model.Upgrades.Contains("forbidden-pleasures"),
                Daemonium = model.Upgrades.Contains("daemonium-meridianum"),
                CallOfTheFlesh = model.Upgrades.Contains("call-of-the-flesh"),
                ExquisitePain = model.Upgrades.Contains("exquisite-pain"),
                StealsMarkers = model.Upgrades.Contains("what-is-yours-is-mine"),
                EaterOfTheFlesh = model.Upgrades.Contains("eater-of-the-flesh"),
                BellyOfTheBeast = model.Upgrades.Contains("belly-of-the-beast"),
                MorpheanMind = model.Upgrades.Contains("morphean-mind"),
                ProudDefiance = model.Upgrades.Contains("proud-defiance"),
                Mends = mends,
                FieldShrine = shrine,
                Minehelm = minehelm && martyrdom,
                LeftHandPath = abilities.Contains(LeftHandPathAbility),
                OracleCloak = abilities.Contains(OracleCloakAbility),
                AbyssalClaws = melee?.Id == AbyssalClawsKit,
                ElementalChange = abilities.Contains(ElementalChangeAbility) && element is not null,
                BurstingGut = model.Upgrades.Contains(BurstingGutUpgrade),
                ShadowWalker = abilities.Contains(ShadowWalkerAbility),
                AlchemicalFire = kit.Any(k => k.Id == "alchemical-fire"),
                ChainFiend = entry.Id == "chain-fiend",
                Slavemaster = model.Upgrades.Contains(SlavemasterUpgrade),
                SerpentMoon = model.Upgrades.Contains(SerpentMoonUpgrade),
                BurningInferno = abilities.Contains(BurningInfernoAbility),
                RainingBlood = model.Upgrades.Contains(RainingBloodUpgrade),
                BloodMagic = abilities.Contains(BloodMagicAbility),
                BlackHeart = model.Upgrades.Contains(BlackHeartUpgrade),
                GloryLost = abilities.Contains(GloryLostAbility),
                Totemic = abilities.Contains(TotemicAbility),
                BeaconOfCorruption = abilities.Contains(BeaconAbility),
                MortalSuffering = faction.Id == "court" && traits.Contains("Demonic"),
                TemporalAssassin = abilities.Contains(TemporalAssassinAbility),
                Loudspeakers = abilities.Contains(LoudspeakersAbility),
                PuppetMaster = abilities.Contains(PuppetMasterAbility),
                Defuses = abilities.Contains(DefuseMineAbility),
                SetsMines = abilities.Contains(SetMineAbility),
                GreedyHearts = model.Upgrades.Contains(GreedyHeartsUpgrade),
                Valuable = worth >= ValuableDucats,
                Proboscis = abilities.Contains(InfectedProboscis) && melee?.Id == "natural-weapon",
                ParasiteHost = abilities.Contains(ParasiteHostAbility),
                FlyLord = abilities.Contains(FlyLordAbility),
                TimeSlip = abilities.Contains(TimeSlipAbility),
                Guards = abilities.Contains(BodyguardAbility),
                Absorbs = abilities.Contains(AbsorbAbility),
                BatteringRam = abilities.Contains(BatteringRam),
                PathOfRighteousness = abilities.Contains(PathOfRighteousness),
                ForwardPositions = abilities.Contains(ForwardPositions),
            };
            // Rules 1.1 Mastery of the Elements (U140): every weapon gains the chosen keyword (after its AMMUNITION).
            if (abilities.Contains(MasteryOfTheElements))
            {
                if (element is null)
                {
                    refused.Add($"{who}: choose its element for Mastery of the Elements (FIRE, GAS or SHRAPNEL)");
                    continue;
                }
                ready = WithElement(ready, element);
            }
            // Campaign play (docs/campaign.md): the skills and injuries of earlier matches.
            ready = CampaignMarks.Apply(Unburdened(ready, abilities, grenade), model.Marks, guns);
            models.Add(whole ? ready with { Equipment = Without(roster, model, ready, faction, catalogue) } : ready);
            if (dog.Contains(TrenchDog))
            {
                dogs.Add(Dog(name, ready, dog, faction.Id == "cult" || roster.Variant == "gilded-knights"));
                if (dog.Contains("loyal-hound"))
                {
                    without.Add($"{who}: its dog's FIRETEAM");
                }
            }
            else if (dog.Count > 0)
            {
                without.Add($"{who}: a dog's Special Training (it has no Trench Companion)");
            }
        }
        // Rules 1.1 (U204): the Chalice of Rot is drunk before the match: up to four Plague Thralls, or else one ELITE model.
        if (roster.Models.Any(m => m.Kit.Concat(entries.FirstOrDefault(e => e.Id == m.Entry)?.StartsWith ?? []).Any(k => KitRef.Split(k).Kit == "chalice-of-rot")) && refused.Count == 0 && models.Count == roster.Models.Count)
        {
            var thralls = Enumerable.Range(0, models.Count).Where(i => roster.Models[i].Entry.Contains("thrall", StringComparison.Ordinal)).Take(4).ToList();
            foreach (var i in thralls.Count > 0 ? thralls : [.. Enumerable.Range(0, models.Count).Where(i => models[i].Traits.Contains("Elite")).Take(1)])
            {
                models[i] = models[i] with { Perks = [.. models[i].Perks.Append("Quickened").Distinct().Order(StringComparer.Ordinal)] };
            }
        }
        // The dogs come last, so every other model keeps its number.
        models.AddRange(dogs);
        return new MatchReady(models, refused, without.Distinct().ToList(), check?.Problems ?? []);
    }

    private const string SwarmMantle = "swarm-mantle";
    private const string TrenchDog = "trench-dog";
    private static readonly HashSet<string> DogTraining = new(StringComparer.Ordinal) { TrenchDog, "loyal-hound", "guard-dog", "hellhound", "martyrdom-dog", "mercy-dog" };

    // Rules 1.1 (U204): a Trench Companion, a model of its own on a 25 mm base, with its owner's warband keywords.
    private static ReadyModel Dog(string owner, ReadyModel master, HashSet<string> training, bool gas)
    {
        var hound = training.Contains("hellhound");
        return new ReadyModel($"{owner}'s dog", 8, 25, 0, 0, false, 0, true, 0)
        {
            MeleeWeaponDice = hound ? 1 : 0,
            MeleeWeaponKeywords = hound ? [gas ? "Gas" : "Fire"] : [],
            Negates = hound ? ["Fire"] : [],
            Traits = [.. master.Traits.Where(t => t is "Principality" or "Cult" or "Pilgrim" or "Heretic")],
            Agile = true,
            Martyrdom = training.Contains("martyrdom-dog"),
            Treats = training.Contains("mercy-dog"),
            Rites = training.Contains("mercy-dog") ? ["Drag"] : [],
            Perks = training.Contains("guard-dog") ? ["Companion", "Watchdog"] : ["Companion"],
        };
    }

    private static int Clamp(int modifier) => Math.Clamp(modifier, -MaxModifier, MaxModifier);

    // Roster stage R3: CLEAVE (X) of a Melee Weapon, the X; beyond what the engine holds it is played at the limit.
    private static int Cleave(CatalogueEntry weapon, string who, List<string> without)
    {
        var x = weapon.Keywords.FirstOrDefault(k => k.Id == "CLEAVE")?.Number ?? 0;
        if (x > MaxCleave)
        {
            without.Add($"{who}: {weapon.Name}'s CLEAVE beyond {MaxCleave} (played as {MaxCleave})");
        }
        return Math.Clamp(x, 0, MaxCleave);
    }

    // Roster stage R4b: BLAST (X") of a ranged weapon or grenade, the X; beyond what the engine holds it is played at the
    // limit.
    private static int BlastOf(CatalogueEntry weapon, string who, List<string> without)
    {
        var x = weapon.Keywords.FirstOrDefault(k => k.Id == "BLAST")?.Number ?? 0;
        if (x > MaxBlast)
        {
            without.Add($"{who}: {weapon.Name}'s BLAST beyond {MaxBlast}\" (played as {MaxBlast}\")");
        }
        return Math.Clamp(x, 0, MaxBlast);
    }

    // A second weapon as the engine holds it. A dual-purpose Pistol used as a Melee Weapon keeps its PISTOL keyword
    // (the model may use its Ranged for it, p. 55) and its injury modifier and dice.
    private static ReadyWeapon Ready(CatalogueEntry weapon, bool ranged, string who, List<string> without) => new ReadyWeapon(
        weapon.Name,
        ranged ? weapon.RangeInches ?? 0 : 0,
        Clamp(weapon.InjuryModifier),
        Dice(weapon.Dice, who, $"{weapon.Name}'s DICE", without),
        Dice(weapon.InjuryDice, who, $"{weapon.Name}'s INJURY DICE", without),
        Played(weapon),
        ranged && weapon.AlsoMelee,
        ranged ? 0 : Cleave(weapon, who, without))
    {
        Blast = ranged ? BlastOf(weapon, who, without) : 0,
    };

    // Dice the engine holds (-6 to +6 each, Rules.Core ModelProfile.MaxDice); beyond that, played at the limit and named.
    // Roster stage R6a (U117): the unit abilities a match plays, by their names in the faction lists.
    private const string AbsoluteFaith = "Absolute Faith";
    private const string ExpertMedic = "Expert Medic";
    private const string FinishTheFallen = "Finish the Fallen";
    private const string ShockCharge = "Shock Charge";
    private const string OnwardSoldiers = "Onward Christian Soldiers!";
    private const string AssaultDrill = "Assault Drill";
    // U168: the Mamluk Faris's Greatsword has no HEAVY and its Jezzail has ASSAULT (Warbands p. 176).
    private const string MartialProwess = "Martial Prowess";
    private const string Demolition = "Battlefield Demolition";
    // Roster stage R6b (U118).
    private const string AimAction = "Aim ACTION";
    private const string FortifyAction = "Fortify ACTION";
    // Roster stage R6c (U119).
    private const string Agile = "Agile";
    private const string FrighteningSpeed = "Frightening Speed";
    private const string LopingDash = "Loping Dash";
    private const string MadDash = "Mad Dash";
    private const string UndeadFortitude = "Undead Fortitude";
    private const string AbioticLife = "Abiotic Life";
    private const string StealthGenerator = "Stealth Generator";
    private const string Mubarizun = "Mubarizun";
    private const string CounterCharge = "Counter-Charge";
    private const string MementoMori = "Memento Mori";
    private const string Mehteran = "Mehterân";
    private const string ForwardPositions = "Forward Positions";
    private const string PathOfRighteousness = "Path of Righteousness";
    private const string BatteringRam = "Living Battering Ram ACTION";
    private const string SetMineAbility = "Set Mine ACTION";
    private const string DefuseMineAbility = "Defuse Mine";
    private const string PuppetMasterAbility = "Puppet Master ACTION";

    // Rules 1.1 (U150): the Court's SIN MARKER abilities.
    private const string BeaconAbility = "Beacon of Corruption";
    private const string TotemicAbility = "Totemic";
    private const string GloryLostAbility = "Glory Lost";

    // Rules 1.1 (U151): the Goetic spells the engine plays.
    private const string BloodMagicAbility = "Blood Magic (Spell, cost 1)";
    private const string BurningInfernoAbility = "Burning Inferno (Spell, cost 1-3)";
    public const string BlackHeartUpgrade = "black-heart";
    public const string RainingBloodUpgrade = "raining-blood";
    public const string SerpentMoonUpgrade = "blessing-of-the-serpent-moon";
    public const string SlavemasterUpgrade = "slavemaster";
    // Rules 1.1 (U155): the Shadow Hunter's Shadow-walker spell, played by its ability name.
    private const string ShadowWalkerAbility = "Shadow-walker (Spell, cost 2)";
    private const string OracleCloakAbility = "Oracle Beast Cloak (Spell, cost 3)";
    private const string LeftHandPathAbility = "Left-Hand Path (Spell, cost 2)";
    public const string FlameCannonKit = "flame-cannon";
    private const string LoudspeakersAbility = "Loudspeakers ACTION";
    private const string TemporalAssassinAbility = "Temporal Assassin";
    private const string MasteryOfTheElements = "Mastery of the Elements";
    private const string ElementalChangeAbility = "Elemental Change ACTION";
    private const string AbyssalClawsKit = "abyssal-claws";
    private const string AbsorbAbility = "Absorb";
    private const string BodyguardAbility = "Bodyguard";
    private const string TimeSlipAbility = "Time Slip";
    private const string FlyLordAbility = "Touch of the Fly Lord";
    private const string GreedyHeartsUpgrade = "greedy-hearts";
    private const int ValuableDucats = 150;

    private static int Ducats(Cost? cost) => cost is { Currency: Currency.Ducats } c ? c.Amount : 0;

    private static int Glory(Cost? cost) => cost is { Currency: not Currency.Ducats } c ? c.Amount : 0;
    private const string ParasiteHostAbility = "Parasite Host";
    private const string InfectedProboscis = "Infected Proboscis";
    private const string Corpulent = "Corpulent";
    private const string ArtificialLife = "Artificial Life";
    // Roster stage R6d (U120).
    private const string TeethAndClaws = "Teeth & Claws";
    private const string TeethAndClawsLion = "Teeth and Claws";
    private const string FeebleFlailing = "Feeble Flailing";
    private const string CrushingBlows = "Crushing Blows";
    // Rules 1.1 renamed Poison Stingers (mechanically unchanged).
    private const string PoisonStingers = "Insectile Stingers";
    private const string OverwhelmingHorde = "Overwhelming Horde";
    // Mercenaries (U168): fists and claws that attack without a Melee Weapon.
    private const string IronFists = "Iron Fists";
    private const string IronClawedHands = "Iron-Clawed Hands";
    private const string TrampleAction = "Trample ACTION";
    // Roster stage R6e (U121).
    private const string EnforcedOrthodoxy = "Enforced Orthodoxy ACTION";
    // Hateful (U125).
    private const string HatefulAbility = "Hateful";
    // Hide ACTION (U126).
    private const string HideAbility = "Hide ACTION";
    private const string LayingOnHands = "Laying on of Hands ACTION";

    // The attack an ability makes without a weapon: Poison Stingers CLEAVE 2 and SHRAPNEL, Crushing Blows CLEAVE 2,
    // Feeble Flailing -1 DICE, Teeth & Claws and Overwhelming Horde (its DICE come in the match) plain; null without one.
    private static CatalogueEntry? NaturalWeapon(HashSet<string> abilities, ModelEntry entry)
    {
        var name = new[] { PoisonStingers, CrushingBlows, FeebleFlailing, TeethAndClaws, TeethAndClawsLion, OverwhelmingHorde, InfectedProboscis, IronFists, IronClawedHands, PummellingBlows }.FirstOrDefault(abilities.Contains);
        if (name is null)
        {
            return null;
        }
        IReadOnlyList<KeywordUse> keywords = name switch
        {
            PoisonStingers => [new("CLEAVE", 2, null), new("SHRAPNEL", null, null)],
            CrushingBlows or IronFists => [new("CLEAVE", 2, null)],
            IronClawedHands => [new("CLEAVE", 2, null), new("CRITICAL", null, null)],
            // Rules 1.1 (U144): the Fly Herald's attack places INFECTION MARKERS.
            InfectedProboscis => [new("INFECTION MARKERS", null, null)],
            _ => [],
        };
        var page = entry.Abilities.First(a => a.Name == name).Page;
        return new CatalogueEntry("natural-weapon", name, KitCategory.Melee, 0, null, false, null, keywords, name == FeebleFlailing ? -1 : 0, 0, 0, null, [],
            entry.Source with { Page = page }, DataStatus.Verified, null, Naming.Keep, false);
    }

    private static readonly HashSet<string> PlayedAbilities = new(StringComparer.Ordinal)
    {
        AbsoluteFaith, ExpertMedic, FinishTheFallen, ShockCharge, OnwardSoldiers, AssaultDrill, MartialProwess, Demolition, AimAction, FortifyAction,
        Agile, FrighteningSpeed, LopingDash, MadDash, UndeadFortitude, AbioticLife, StealthGenerator, Mubarizun, CounterCharge, MementoMori, Corpulent, ArtificialLife, Mehteran, ForwardPositions, PathOfRighteousness, BatteringRam, SetMineAbility, DefuseMineAbility, PuppetMasterAbility, LoudspeakersAbility, TemporalAssassinAbility, MasteryOfTheElements, ElementalChangeAbility, AbsorbAbility, ShadowWalkerAbility, OracleCloakAbility, LeftHandPathAbility, BodyguardAbility, TimeSlipAbility, FlyLordAbility, ParasiteHostAbility, InfectedProboscis,
        TeethAndClaws, TeethAndClawsLion, FeebleFlailing, CrushingBlows, PoisonStingers, OverwhelmingHorde, TrampleAction, IronFists, IronClawedHands,
        EnforcedOrthodoxy, LayingOnHands, HatefulAbility, HideAbility,
        BeaconAbility, TotemicAbility, GloryLostAbility, BloodMagicAbility, BurningInfernoAbility,
        RelentlessAbility, LightningSpeed, PummellingBlows, "Battlefield Vivisection",
        // Roster stage R6f (U122): abilities that only describe an upgrade the roster buys; the upgrade itself is played or
        // named.
        "Zealot Strength", "Janissary Veteran", "Heretic Legionnaires", "Light Skirmishers", "Trench Moles", "Plague Knight Ranks",
    };

    // Assault Drill: HEAVY has no effect for 1 Melee Weapon (the first that has it); Battlefield Demolition: for 1
    // Satchel Charge. The builder still allows only 1 HEAVY weapon.
    private static ReadyModel Unburdened(ReadyModel model, HashSet<string> abilities, CatalogueEntry? grenade)
    {
        const string heavy = "Heavy";
        if (abilities.Contains(AssaultDrill))
        {
            if (model.MeleeWeaponKeywords.Contains(heavy))
            {
                model = model with { MeleeWeaponKeywords = [.. model.MeleeWeaponKeywords.Where(k => k != heavy)] };
            }
            else if (model.SecondMeleeWeapon is { } second && second.Keywords.Contains(heavy))
            {
                model = model with { SecondMeleeWeapon = second with { Keywords = [.. second.Keywords.Where(k => k != heavy)] } };
            }
        }
        if (abilities.Contains(MartialProwess))
        {
            model = model with { MeleeWeaponKeywords = [.. model.MeleeWeaponKeywords.Where(k => k != heavy)] };
            if (!model.RangedWeaponKeywords.Contains("Assault"))
            {
                model = model with { RangedWeaponKeywords = [.. model.RangedWeaponKeywords, "Assault"] };
            }
        }
        if (abilities.Contains(Demolition) && grenade?.Id == SatchelCharge && model.Grenade is { } satchel)
        {
            model = model with { Grenade = satchel with { Keywords = [.. satchel.Keywords.Where(k => k != heavy)] } };
        }
        return model;
    }

    private const string SatchelCharge = "satchel-charge";

    // Roster stage R5k (U116): the engine plays up to two Talismans on one model.
    private static int Talismans(int count, string who, List<string> without)
    {
        if (count <= MaxTalismans)
        {
            return count;
        }
        without.Add($"{who}: Talismans beyond {MaxTalismans}");
        return MaxTalismans;
    }

    private const int MaxTalismans = 2;

    private static int Dice(int dice, string who, string what, List<string> without)
    {
        if (Math.Abs(dice) <= MaxDice)
        {
            return dice;
        }
        var played = Math.Clamp(dice, -MaxDice, MaxDice);
        without.Add($"{who}: {what} beyond {MaxDice} (played as {played:+0;-0})");
        return played;
    }

    // Roster stage R2: the weapon keywords the engine plays, by the book's id (and IGNORE's value), with the engine's
    // name. CUMBERSOME (two hands) is checked by the builder and changes nothing else in a match.
    private static readonly Dictionary<string, string> PlayedKeywords = new(StringComparer.Ordinal)
    {
        ["CRITICAL"] = "Critical",
        ["IGNORE ARMOUR"] = "IgnoreArmour",
        ["ARMOUR PIERCING"] = "ArmourPiercing",
        ["SHOTGUN"] = "Shotgun",
        ["RISKY"] = "Risky",
        ["PISTOL"] = "Pistol",
        ["IGNORE COVER"] = "IgnoreCover",
        ["IGNORE LONG RANGE"] = "IgnoreLongRange",
        ["IGNORE ELEVATED POSITION"] = "IgnoreElevatedPosition",
        ["ASSAULT"] = "Assault",
        ["HEAVY"] = "Heavy",
        ["RELOAD"] = "Reload",
        ["CUMBERSOME"] = "",
        // Roster stage R3 (U100): BLOCK is a flag; CLEAVE travels as the weapon's number of attacks.
        ["BLOCK"] = "Block",
        ["CLEAVE"] = "",
        // Roster stage R4a (U101): +1 BLOOD MARKER after the Injury Roll, even on No Effect.
        ["SHRAPNEL"] = "Shrapnel",
        ["GAS"] = "Gas",
        ["FIRE"] = "Fire",
        // Roster stage R4b (U102): BLAST travels as the weapon's blast radius; R4c: SCATTER is a flag.
        ["BLAST"] = "",
        ["SCATTER"] = "Scatter",
        // Roster stage R5 (U104): DEADLY Injury Rolls are 3D6.
        ["DEADLY"] = "Deadly",
        // Rules 1.1 (U132): a Success Roll of exactly 2 hits the attacker. INNATE matters only in a campaign.
        ["FUMBLE"] = "Fumble",
        // Rules 1.1 (U144): the attack places INFECTION MARKERS instead of BLOOD MARKERS.
        ["INFECTION MARKERS"] = "Infection",
        ["INNATE"] = "",
        // What only the builder looks at (hands, limits, what a campaign uses up); a Grand Cannon on a Bull is not set down.
        ["HELD"] = "",
        ["CONSUMABLE"] = "",
        ["DEPLOYABLE"] = "",
        // Rules 1.1 (U200, U203).
        ["FLAMETHROWER"] = "Flamethrower",
        ["AUTOMATIC 2"] = "Automatic2",
        ["AUTOMATIC 3"] = "Automatic3",
    };

    // Roster stage R4a: the NEGATE values the engine plays, by the book's word, with the engine's name, in its order.
    private static readonly IReadOnlyList<KeyValuePair<string, string>> NegateNames =
        [new("SHRAPNEL", "Shrapnel"), new("GAS", "Gas"), new("FIRE", "Fire")];

    // A model keyword or a piece's keyword that is a played NEGATE (or DEMONIC, which is NEGATE FIRE, p. 54): adds it and
    // says so.
    private static bool AddNegate(KeywordUse k, HashSet<string> negates)
    {
        var what = k.Id == "DEMONIC" ? "FIRE" : k.Id == "NEGATE" ? k.Text : null;
        if (what is null || !NegateNames.Any(n => n.Key == what))
        {
            return false;
        }
        negates.Add(what);
        return true;
    }

    // Roster stage R5b (U106): the model keywords the engine plays, by the book's word (NEGATE's value for NEGATE), with the
    // engine's name. STRONG is NEGATE HEAVY in a match (its two-handed weapon part is the builder's, p. 57).
    private static readonly Dictionary<string, string> TraitKeywords = new(StringComparer.Ordinal)
    {
        ["FEAR"] = "Fear",
        ["NEGATE FEAR"] = "NegateFear",
        ["TOUGH"] = "Tough",
        ["STRONG"] = "NegateHeavy",
        ["NEGATE HEAVY"] = "NegateHeavy",
        ["LEADER"] = "Leader",
        // Roster stage R6a (U117): keywords other rules look for.
        ["PRINCIPALITY"] = "Principality",
        ["CULT"] = "Cult",
        // Rules 1.1 (U137, U138): deployment and the PILGRIM Dash rule.
        ["INFILTRATOR"] = "Infiltrator",
        ["ELITE"] = "Elite",
        ["PILGRIM"] = "Pilgrim",
        // Rules 1.1 (U146): the Combat Engineer and the Sapper never set off a MINED piece.
        ["NEGATE MINED"] = "NegateMined",
        // Rules 1.1 GOLEM (U180): Body of Gold, the Scripture Guardian.
        ["GOLEM"] = "Golem",
        // Rules 1.1 (U163): what the Al-inbiq Kit mends.
        ["ARTIFICIAL"] = "Artificial",
        ["HERETIC"] = "Heretic",
    };

    // The engine's trait names in its order (Rules.Core ModelTraits).
    private static readonly string[] TraitNames = ["Fear", "NegateFear", "Tough", "NegateHeavy", "Leader", "Principality", "Cult", "Demonic", "Infiltrator", "Elite", "Pilgrim", "NegateMined", "Artificial", "Golem", "Heretic"];

    // What a model takes from its keywords and battlekit: NEGATE values and traits.
    private sealed record Gains(HashSet<string> Negates, HashSet<string> Traits)
    {
        // Rules 1.1 (U200): keywords played as Perks.
        public HashSet<string> Perks { get; } = new(StringComparer.Ordinal);
    }

    private static readonly Dictionary<string, string> PerkKeywords = new(StringComparer.Ordinal)
    {
        ["FLYING"] = "Flying",
        ["REGENERATE"] = "Regenerates",
        ["NEGATE DIFFICULT TERRAIN"] = "SureFooted",
        ["IGNORE OFF-HAND"] = "BothHands",
        ["IGNORE OFF-HAND WEAPON"] = "BothHands",
    };

    // A keyword the engine plays on the model: a played NEGATE, a trait, or HELD, CONSUMABLE and INNATE (HELD's one hand is
    // the builder's, p. 55; CONSUMABLE, p. 53, and INNATE, rules 1.1, matter only in a campaign). Adds it and says so.
    private static bool Gain(KeywordUse k, Gains gains)
    {
        // DEMONIC is NEGATE FIRE below, and a keyword Finish the Fallen looks for (roster stage R6a).
        if (k.Id == "DEMONIC")
        {
            gains.Traits.Add("Demonic");
        }
        if (AddNegate(k, gains.Negates))
        {
            return true;
        }
        if (TraitKeywords.TryGetValue(k.Id == "NEGATE" ? $"NEGATE {k.Text}" : k.Id, out var trait))
        {
            gains.Traits.Add(trait);
            // Rules 1.1 GOLEM (U180): it has NEGATE FEAR and NEGATE GAS.
            if (trait == "Golem")
            {
                gains.Traits.Add("NegateFear");
                AddNegate(new KeywordUse("NEGATE", null, "GAS"), gains.Negates);
            }
            return true;
        }
        if (PerkKeywords.TryGetValue(k.Id is "NEGATE" or "IGNORE" ? $"{k.Id} {k.Text}" : k.Id, out var perk))
        {
            gains.Perks.Add(perk);
            return true;
        }
        // COURT, SULTANATE and NEGATE CUMBERSOME are the builder's (what the model may buy and carry).
        if (k.Id is "COURT" or "SULTANATE" || k is { Id: "NEGATE", Text: "CUMBERSOME" })
        {
            return true;
        }
        // MERCENARY (U168) changes nothing in a match: the Faction Special Rules go by faction keywords it lacks.
        // DEPLOYABLE (U189): the Field Shrine, the only DEPLOYABLE piece played, sets itself up.
        return k.Id is "BLESSED" or "HELD" or "CONSUMABLE" or "INNATE" or "MERCENARY" or "DEPLOYABLE";
    }

    // Roster stage R5b (U106): equipment whose own rule the engine plays, by catalogue id: dice added to the model's
    // Ranged or Melee Characteristic, or a keyword it gains (NotFor: a keyword whose models it does nothing for). Its
    // keywords are played as above.
    // Roster stage R5c (U107): or INJURY DICE on attacks that hit the model, or an INJURY MODIFIER on its Melee Attacks.
    // Roster stage R5f (U110): or COVER while dug in (Unplayed: the part of its rule a match plays without).
    // Roster stage R5g (U112): or BLOOD MARKERS on enemies within 1" (BurnsAtEnd, BurnsWhenOut).
    // Roster stage R5h (U113): or the Treat ACTION and Holy Water's +1 DICE to it.
    // Roster stage R5e (U109): or the Urn's -1 DICE aura on Ranged Attacks, or the Lamb's ward against the first BLOOD MARKER.
    // Roster stage R5d (U108): or what a failed Risky roll ends, climb DICE, the Dash DICE it gives friends within 4", or
    // Cover's -2 DICE against the model.
    private sealed record PlayedPiece(int RangedDice = 0, int MeleeDice = 0, string? Trait = null, string? NotFor = null, int InjuryDiceTaken = 0, int MeleeInjury = 0,
        bool KeepsGoing = false, int ClimbDice = 0, bool Fanfare = false, bool BlendsIn = false, bool Whispers = false, bool Warded = false,
        bool DigsIn = false, string? Unplayed = null, string? AsWeapon = null, bool BurnsAtEnd = false, bool BurnsWhenOut = false, bool Treats = false, bool HealingWaters = false, bool Grinds = false, bool Talisman = false, bool Minehelm = false, bool Mends = false, bool Shrine = false, string[]? Perks = null, int Blessed = 0, string? Rite = null);

    private static readonly Dictionary<string, PlayedPiece> PlayedEquipment = new(StringComparer.Ordinal)
    {
        // Rules 1.1 (U204).
        ["cruel-helmet"] = new(Perks: ["StartsDown"], Unplayed: "drawing out its wearer's suffering"),
        ["great-banner-of-the-principality"] = new(Perks: ["GreatBanner"]),
        ["homunculus-bird"] = new(Perks: ["BirdWarded", "BirdHeld"]),
        ["standard-of-greed"] = new(Perks: ["HoldsDown", "GreedFells"]),
        ["holy-diesel-engine"] = new(Rite: "DieselEngine"),
        ["chalice-of-rot"] = new(),
        ["bestial-skin-cloak"] = new(Perks: ["BeastCloak"]),
        ["book-of-battle-prayers"] = new(Rite: "SpeakBlessing", Perks: ["NoDash"]),
        ["golden-calf-altar"] = new(Rite: "PlaceAltar", Perks: ["AltarBearer", "Altar"]),
        ["winged-barricade"] = new(Rite: "SetBarricade", Perks: ["Barricade"]),
        ["explosive-charges"] = new(Rite: "Detonate", Perks: ["Charges"]),
        ["wind-amulet"] = new(Rite: "WindAmulet"),
        ["banner-of-desert-wind"] = new(Perks: ["DesertWind"]),
        ["smokescreen"] = new(Perks: ["Smokescreen"]),
        ["piece-of-silver"] = new(Perks: ["LuckySilver"]),
        ["sin-vessel"] = new(Rite: "BreakVessel"),
        ["wrathful-cherub-face"] = new(Perks: ["CherubFace"]),
        ["unholy-relic"] = new(),
        ["troop-flag"] = new(),
        // Rules 1.1 (U189): the Field Shrine, set up after its model deploys.
        ["field-shrine"] = new(Shrine: true),
        ["iron-capirote"] = new(),
        ["anfarro"] = new(MeleeDice: 1),
        ["sacred-geometry"] = new(RangedDice: 1),
        ["compound-eyes-helmet"] = new(RangedDice: 1),
        ["elixir-of-life"] = new(Trait: "Tough", NotFor: "ARTIFICIAL"),
        ["assassins-leaf"] = new(Trait: "NegateHeavy"),
        ["holy-smoke"] = new(Trait: "NegateFear", InjuryDiceTaken: -1),
        ["zealots-draught"] = new(Trait: "NegateFear", InjuryDiceTaken: -1),
        ["grovelling-devotee"] = new(MeleeInjury: 1),
        ["pontiffs-crucifix"] = new(KeepsGoing: true),
        ["mountaineer-kit"] = new(ClimbDice: 1),
        ["musical-instrument"] = new(Fanfare: true),
        ["cloak-of-the-mountain"] = new(BlendsIn: true),
        ["urn-of-the-bitter-ashes"] = new(Whispers: true),
        ["sacrificial-lamb"] = new(Warded: true),
        // The Shovels' melee use (AsWeapon): a 2-handed Melee Weapon with no other rules, or a Trench Club.
        ["shovel"] = new(DigsIn: true, AsWeapon: "2-handed"),
        ["bronze-shovel"] = new(DigsIn: true, AsWeapon: "trench-club"),
        // Roster stage R5g (U112): BLOOD MARKERS on the enemies within 1".
        ["crown-of-hellfire"] = new(BurnsAtEnd: true),
        ["damned-pact"] = new(BurnsWhenOut: true),
        // Roster stage R5h (U113): the Treat ACTION, and Holy Water's +1 DICE to it.
        ["medi-kit"] = new(Treats: true),
        // Rules 1.1 (U154): its bearer's attacks get past NEGATE FIRE (ModelProfile.AlchemicalFire).
        ["alchemical-fire"] = new(),
        ["holy-water-of-lalibela"] = new(HealingWaters: true),
        // Roster stage R5i (U114).
        ["piston-legs"] = new(Grinds: true),
        // Roster stage R5k (U116): a Talisman each, used once per game after a failed Risky roll.
        // Rules 1.1 (U162): the Minehelm (ModelProfile.Minehelm).
        ["minehelm"] = new(Minehelm: true),
        // Rules 1.1 (U163): the Al-inbiq Kit's Mend ACTION (ModelProfile.Mends).
        ["al-inbiq-kit"] = new(Mends: true),
        ["blessed-icon"] = new(Talisman: true),
        // Rules 1.1 (U200): pieces played through Perks, one number, or a keyword only.
        ["binoculars"] = new(Perks: ["Watchful"]),
        ["broken-crown"] = new(Perks: ["BrokenCrown"]),
        ["grand-reliquary"] = new(Perks: ["Procession"]),
        ["tabot"] = new(Perks: ["Tabot"]),
        ["the-mark-of-cain"] = new(Perks: ["Retribution"]),
        ["restraining-muzzle"] = new(RangedDice: 1),
        ["gas-filters"] = new(),
        ["holy-relic"] = new(Blessed: 1),
        ["unholy-trinket"] = new(Talisman: true),
    };

    // Roster stage R5c (U107): AMMUNITION (X), what it gives the weapon: +X DICE or a keyword the engine plays.
    private sealed record Ammo(string Name, int Dice, string? Keyword);

    // The guns AMMUNITION may go on: not one with BLAST, FIRE, GAS or SHRAPNEL (p. 52). Alchemical Ammunition goes only on
    // an Alaybozan, Halberd-Gun, Jezzail or Siege Jezzail (even the Alaybozan, which has SHRAPNEL; Warbands p. 76).
    private static readonly string[] AlchemicalGuns = ["alaybozan", "halberd-gun", "jezzail", "siege-jezzail"];

    // Rules 1.1: Corrosive Ammunition goes on the same four guns.
    private static bool TakesAmmunition(CatalogueEntry ammunition, CatalogueEntry gun) => ammunition.Id is "alchemical-ammunition" or "corrosive-ammunition"
        ? AlchemicalGuns.Contains(gun.Id)
        : !gun.Keywords.Any(k => k.Id is "BLAST" or "FIRE" or "GAS" or "SHRAPNEL");

    // The AMMUNITION a model's first and second guns get (rules 1.1, U188). Each piece goes on the gun the roster names for
    // it (AmmoGuns, the n-th piece's gun by catalogue id), or else on the first gun that can take it; a gun takes one type
    // of AMMUNITION only (p. 52), so a second piece goes on the other gun. A piece with no gun left that can take it does
    // nothing and is named; one naming a gun that cannot take it, or one the engine does not play, is refused by name.
    private static (Ammo? First, Ammo? Second) Ammunition(string who, List<CatalogueEntry> ammunition, List<CatalogueEntry> guns, IReadOnlyList<string> ammoGuns, List<string> refused, List<string> without)
    {
        var loaded = new Ammo?[guns.Count];
        for (var n = 0; n < ammunition.Count; n++)
        {
            var piece = ammunition[n];
            var takers = guns.Select((g, i) => (g, i)).Where(x => TakesAmmunition(piece, x.g) && loaded[x.i] is null).ToList();
            if (n < ammoGuns.Count)
            {
                var named = takers.FirstOrDefault(x => x.g.Id == ammoGuns[n]);
                if (named.g is null)
                {
                    refused.Add($"{who}: {piece.Name} (it cannot be used for {ammoGuns[n]}: that gun has BLAST, FIRE, GAS or SHRAPNEL, already has AMMUNITION, or the model does not carry it)");
                    return (null, null);
                }
                takers = [named];
            }
            if (takers.Count == 0)
            {
                without.Add($"{who}: {piece.Name} (no ranged weapon it can be used with, p. 52)");
                continue;
            }
            var what = piece.Keywords.First(k => k.Id == "AMMUNITION").Text ?? "";
            var ammo = what.EndsWith(" DICE", StringComparison.Ordinal) && int.TryParse(what[..^5], System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var dice)
                ? new Ammo(piece.Name, dice, null)
                : PlayedKeywords.GetValueOrDefault(what) is { Length: > 0 } keyword ? new Ammo(piece.Name, 0, keyword) : null;
            if (ammo is null)
            {
                refused.Add($"{who}: {piece.Name} (the engine does not play AMMUNITION ({what}) yet)");
                return (null, null);
            }
            loaded[takers[0].i] = ammo;
        }
        return (loaded.Length > 0 ? loaded[0] : null, loaded.Length > 1 ? loaded[1] : null);
    }

    // Rules 1.1 AMMUNITION (U188): the guns each AMMUNITION piece on the model could go on, for the builder's choice.
    public static IReadOnlyList<(string Ammunition, IReadOnlyList<string> Guns)> AmmunitionChoices(Catalogue catalogue, IEnumerable<string> kit)
    {
        var pieces = kit.Select(k => catalogue.Find(KitRef.Split(k).Kit)).OfType<CatalogueEntry>().ToList();
        var guns = pieces.Where(p => p.Category == KitCategory.Ranged).ToList();
        return [.. pieces.Where(p => p.Category == KitCategory.Equipment && p.Keywords.Any(k => k.Id == "AMMUNITION"))
            .Select(a => (a.Id, (IReadOnlyList<string>)[.. guns.Where(g => TakesAmmunition(a, g)).Select(g => g.Id).Distinct()]))];
    }

    // Rules 1.1 Mastery of the Elements (U140): the element on every weapon the model has.
    private static ReadyModel WithElement(ReadyModel model, string element)
    {
        IReadOnlyList<string> Add(IReadOnlyList<string> keywords) => keywords.Contains(element) ? keywords : [.. keywords, element];
        int Slot(bool has, IReadOnlyList<string> keywords, int slot) => has && !keywords.Contains(element) ? slot : 0;
        var slots = Slot(model.RangeInches > 0, model.RangedWeaponKeywords, 1) | Slot(model.HasMeleeWeapon, model.MeleeWeaponKeywords, 2)
            | Slot(model.SecondRangedWeapon is not null, model.SecondRangedWeapon?.Keywords ?? [], 4)
            | Slot(model.SecondMeleeWeapon is not null, model.SecondMeleeWeapon?.Keywords ?? [], 8)
            | Slot(model.Grenade is not null, model.Grenade?.Keywords ?? [], 16);
        return model with
        {
            Element = element,
            ElementSlots = slots,
            RangedWeaponKeywords = model.RangeInches > 0 ? Add(model.RangedWeaponKeywords) : model.RangedWeaponKeywords,
            MeleeWeaponKeywords = model.HasMeleeWeapon ? Add(model.MeleeWeaponKeywords) : model.MeleeWeaponKeywords,
            SecondRangedWeapon = model.SecondRangedWeapon is { } r ? r with { Keywords = Add(r.Keywords) } : null,
            SecondMeleeWeapon = model.SecondMeleeWeapon is { } m ? m with { Keywords = Add(m.Keywords) } : null,
            Grenade = model.Grenade is { } g ? g with { Keywords = Add(g.Keywords) } : null,
        };
    }

    private static IReadOnlyList<string> WithAmmunition(IReadOnlyList<string> keywords, Ammo? ammo) =>
        ammo?.Keyword is { } k && !keywords.Contains(k) ? [.. keywords, k] : keywords;

    private static ReadyWeapon Loaded(ReadyWeapon weapon, Ammo? ammo, string who, List<string> without) => ammo is null ? weapon
        : weapon with { Dice = Dice(weapon.Dice + ammo.Dice, who, $"{weapon.Name}'s DICE", without), Keywords = WithAmmunition(weapon.Keywords, ammo) };

    // Grovelling Devotees: +1 INJURY MODIFIER each, up to what the engine holds.
    private static int MeleeInjury(int bonus, string who, List<string> without)
    {
        if (bonus > MaxModifier)
        {
            without.Add($"{who}: melee INJURY MODIFIER beyond +{MaxModifier} (played as +{MaxModifier})");
        }
        return Math.Clamp(bonus, 0, MaxModifier);
    }

    private static string KeywordText(KeywordUse k) => k.Id == "NEGATE" && k.Text is { } what ? $"NEGATE {what}" : k.Id;

    // Roster stage R3: the keywords of armour and shields the engine plays.
    private static readonly HashSet<string> PlayedArmourKeywords = new(StringComparer.Ordinal) { "IMPERVIOUS", "COVER" };

    private static string KeywordName(KeywordUse k) => k.Id == "IGNORE" && k.Text is { } what ? $"IGNORE {what}" : k is { Id: "AUTOMATIC", Number: { } shots } ? $"AUTOMATIC {shots}" : k.Id;

    public static bool IsPlayed(KeywordUse k) => PlayedKeywords.ContainsKey(KeywordName(k));

    private static IReadOnlyList<string> Played(CatalogueEntry weapon) =>
        weapon.Keywords.Select(k => PlayedKeywords.GetValueOrDefault(KeywordName(k))).Concat(OwnRules.GetValueOrDefault(weapon.Id) ?? []).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList()!;

    // What a played piece loses: its keywords (a weapon's range, injury modifier, "/Melee", DICE and INJURY DICE are
    // played; armour and shields play only their injury modifier, so their dice are named too).
    // Roster stage R4a: armour, shields and equipment play their NEGATE SHRAPNEL, GAS or FIRE (into negates), and every
    // played piece's own rule is named.
    // Roster stage R5b: and their played model keywords (into gains); a piece in PlayedEquipment plays its rule too.
    private static void Without(string who, CatalogueEntry piece, List<string> without, bool diceToo = false, Gains? gains = null, bool ruleToo = true)
    {
        var parts = piece.Keywords
            .Where(k => diceToo ? !PlayedArmourKeywords.Contains(k.Id) && !(gains is not null && Gain(k, gains)) : !IsPlayed(k))
            .Select(k => k.Id == "NEGATE" ? KeywordText(k) : KeywordName(k)).ToList();
        if (diceToo && piece.Dice != 0)
        {
            parts.Add($"{piece.Dice:+0;-0} DICE");
        }
        if (diceToo && piece.InjuryDice != 0)
        {
            parts.Add($"{piece.InjuryDice:+0;-0} INJURY DICE");
        }
        if (parts.Count > 0)
        {
            without.Add($"{who}: {piece.Name}'s {string.Join(", ", parts)}");
        }
        if (ruleToo && piece.Rule is { } rule)
        {
            without.Add($"{who}: {piece.Name}'s own rule (p. {rule.Page})");
        }
    }

    private static string Words(KitCategory category) => category switch
    {
        KitCategory.Grenade => "grenades",
        KitCategory.Equipment => "equipment",
        _ => "special battlekit",
    };
}
