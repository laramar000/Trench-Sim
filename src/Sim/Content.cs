using System.Text.Json;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Sim;

public sealed record ModelEntry(string Name, ModelProfile Profile);

public sealed record Warband(string Id, string Name, IReadOnlyList<ModelEntry> Models);

// Warband content lives here, outside Rules.Core: the rules engine only ever sees profiles and opaque ids.
public static class Content
{
    public static IReadOnlyList<Warband> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var warbands = new List<Warband>();
        foreach (var band in doc.RootElement.GetProperty("warbands").EnumerateArray())
        {
            var models = new List<ModelEntry>();
            foreach (var m in band.GetProperty("models").EnumerateArray())
            {
                // A 25 mm base is 25 mm across, so the radius is half the diameter (rounded down to a thousandth, even).
                var diameter = Length.FromMillimetres(m.GetProperty("baseMm").GetInt32());
                var radius = Length.FromThousandths(diameter.Thousandths / 2);
                models.Add(new ModelEntry(
                    m.GetProperty("name").GetString()!,
                    new ModelProfile(
                        Length.Parse(m.GetProperty("movementInches").GetString()!),
                        radius,
                        Length.Parse(m.GetProperty("rangeInches").GetString()!),
                        m.GetProperty("weaponInjuryModifier").GetInt32(),
                        m.GetProperty("armour").GetInt32(),
                        m.TryGetProperty("meleeInjuryModifier", out var melee),
                        melee.ValueKind == JsonValueKind.Number ? melee.GetInt32() : 0)
                    {
                        NarrowRadius = m.TryGetProperty("baseShortMm", out var shortMm) ? Length.FromThousandths(Length.FromMillimetres(shortMm.GetInt32()).Thousandths / 2) : null,
                        RangedAlsoMelee = m.TryGetProperty("rangedAlsoMelee", out var also) && also.GetBoolean(),
                        RangedDice = Dice(m, "rangedDice"),
                        MeleeDice = Dice(m, "meleeDice"),
                        RangedWeaponDice = Dice(m, "rangedWeaponDice"),
                        RangedWeaponInjuryDice = Dice(m, "rangedWeaponInjuryDice"),
                        MeleeWeaponDice = Dice(m, "meleeWeaponDice"),
                        MeleeWeaponInjuryDice = Dice(m, "meleeWeaponInjuryDice"),
                        RangedWeaponKeywords = Keywords(m, "rangedWeaponKeywords"),
                        MeleeWeaponKeywords = Keywords(m, "meleeWeaponKeywords"),
                        // Roster stage R3: after the fields they depend on (a second weapon needs a first one).
                        MeleeWeaponCleave = Dice(m, "meleeWeaponCleave"),
                        RangedWeaponBlast = Dice(m, "rangedWeaponBlast"),
                        Block = m.TryGetProperty("block", out var block) && block.GetBoolean(),
                        ImperviousArmour = Dice(m, "imperviousArmour"),
                        SecondRangedWeapon = SecondWeapon(m, "secondRangedWeapon"),
                        SecondMeleeWeapon = SecondWeapon(m, "secondMeleeWeapon"),
                        Grenade = SecondWeapon(m, "grenade"),
                        Negates = Keywords(m, "negates"),
                        Element = Keywords(m, "element"),
                        ElementSlots = m.TryGetProperty("elementSlots", out var elementSlots) ? elementSlots.GetInt32() : 0,
                        FlameWeapon = m.TryGetProperty("flameWeapon", out var flameWeapon) ? flameWeapon.GetInt32() : 0,
                        Traits = Traits(m),
                        Perks = Perks(m),
                        Gear = Gear(m),
                        Rites = Rites(m),
                        InjuryDiceTaken = Dice(m, "injuryDiceTaken"),
                        MeleeInjuryBonus = Dice(m, "meleeInjuryBonus"),
                        KeepsGoingAfterRisky = m.TryGetProperty("keepsGoingAfterRisky", out var keeps) && keeps.GetBoolean(),
                        ClimbDice = Dice(m, "climbDice"),
                        Fanfare = m.TryGetProperty("fanfare", out var fanfare) && fanfare.GetBoolean(),
                        BlendsIn = m.TryGetProperty("blendsIn", out var blends) && blends.GetBoolean(),
                        SinisterWhispers = m.TryGetProperty("sinisterWhispers", out var whispers) && whispers.GetBoolean(),
                        WardedByBlood = m.TryGetProperty("wardedByBlood", out var warded) && warded.GetBoolean(),
                        BurnsAtActivationEnd = m.TryGetProperty("burnsAtActivationEnd", out var burnsAtEnd) && burnsAtEnd.GetBoolean(),
                        BurnsWhenTakenOut = m.TryGetProperty("burnsWhenTakenOut", out var burnsWhenOut) && burnsWhenOut.GetBoolean(),
                        Treats = m.TryGetProperty("treats", out var treats) && treats.GetBoolean(),
                        HealingWaters = m.TryGetProperty("healingWaters", out var healingWaters) && healingWaters.GetBoolean(),
                        GrindsToDust = m.TryGetProperty("grindsToDust", out var grinds) && grinds.GetBoolean(),
                        Martyrdom = m.TryGetProperty("martyrdom", out var martyrdom) && martyrdom.GetBoolean(),
                        Talismans = Dice(m, "talismans"),
                        Blessed = Dice(m, "blessed"),
                        CostDucats = Dice(m, "costDucats"),
                        CostGlory = Dice(m, "costGlory"),
                        ShotsIgnoreMarkers = m.TryGetProperty("shotsIgnoreMarkers", out var shotsIgnoreMarkers) && shotsIgnoreMarkers.GetBoolean(),
                        ExpertMedic = m.TryGetProperty("expertMedic", out var expertMedic) && expertMedic.GetBoolean(),
                        FinishesTheFallen = m.TryGetProperty("finishesTheFallen", out var finishesTheFallen) && finishesTheFallen.GetBoolean(),
                        ExtraChargeDie = m.TryGetProperty("extraChargeDie", out var extraChargeDie) && extraChargeDie.GetBoolean(),
                        InspiresFaithful = m.TryGetProperty("inspiresFaithful", out var inspiresFaithful) && inspiresFaithful.GetBoolean(),
                        Aims = m.TryGetProperty("aims", out var aims) && aims.GetBoolean(),
                        Fortifies = m.TryGetProperty("fortifies", out var fortifies) && fortifies.GetBoolean(),
                        Agile = m.TryGetProperty("agile", out var agile) && agile.GetBoolean(),
                        SwiftDash = m.TryGetProperty("swiftDash", out var swiftDash) && swiftDash.GetBoolean(),
                        QuickToRise = m.TryGetProperty("quickToRise", out var quickToRise) && quickToRise.GetBoolean(),
                        UndeadFortitude = m.TryGetProperty("undeadFortitude", out var undeadFortitude) && undeadFortitude.GetBoolean(),
                        AbioticLife = m.TryGetProperty("abioticLife", out var abioticLife) && abioticLife.GetBoolean(),
                        Stealthy = m.TryGetProperty("stealthy", out var stealthy) && stealthy.GetBoolean(),
                        HuntsTheTough = m.TryGetProperty("huntsTheTough", out var huntsTheTough) && huntsTheTough.GetBoolean(),
                        CounterCharge = m.TryGetProperty("counterCharge", out var counterCharge) && counterCharge.GetBoolean(),
                        MementoMori = m.TryGetProperty("mementoMori", out var mementoMori) && mementoMori.GetBoolean(),
                        Horde = m.TryGetProperty("horde", out var horde) && horde.GetBoolean(),
                        Tramples = m.TryGetProperty("tramples", out var tramples) && tramples.GetBoolean(),
                        EnforcesOrthodoxy = m.TryGetProperty("enforcesOrthodoxy", out var enforcesOrthodoxy) && enforcesOrthodoxy.GetBoolean(),
                        LaysOnHands = m.TryGetProperty("laysOnHands", out var laysOnHands) && laysOnHands.GetBoolean(),
                        Hateful = m.TryGetProperty("hateful", out var hateful) && hateful.GetBoolean(),
                        Hides = m.TryGetProperty("hides", out var hides) && hides.GetBoolean(),
                        Mehteran = m.TryGetProperty("mehteran", out var mehteran) && mehteran.GetBoolean(),
                        CovetedPosition = m.TryGetProperty("covetedPosition", out var covetedPositionValue) && covetedPositionValue.GetBoolean(),
                        TooProud = m.TryGetProperty("tooProud", out var tooProudValue) && tooProudValue.GetBoolean(),
                        FieldShrine = m.TryGetProperty("fieldShrine", out var fieldShrineValue) && fieldShrineValue.GetBoolean(),
                        LightOfSamael = m.TryGetProperty("lightOfSamael", out var lightOfSamaelValue) && lightOfSamaelValue.GetBoolean(),
                        ChargeOfHatred = m.TryGetProperty("chargeOfHatred", out var chargeOfHatredValue) && chargeOfHatredValue.GetBoolean(),
                        CharmOfAcedia = m.TryGetProperty("charmOfAcedia", out var charmOfAcediaValue) && charmOfAcediaValue.GetBoolean(),
                        ForbiddenPleasures = m.TryGetProperty("forbiddenPleasures", out var forbiddenPleasuresValue) && forbiddenPleasuresValue.GetBoolean(),
                        Daemonium = m.TryGetProperty("daemonium", out var daemoniumValue) && daemoniumValue.GetBoolean(),
                        CallOfTheFlesh = m.TryGetProperty("callOfTheFlesh", out var callOfTheFleshValue) && callOfTheFleshValue.GetBoolean(),
                        ExquisitePain = m.TryGetProperty("exquisitePain", out var exquisitePainValue) && exquisitePainValue.GetBoolean(),
                        StealsMarkers = m.TryGetProperty("stealsMarkers", out var stealsMarkersValue) && stealsMarkersValue.GetBoolean(),
                        EaterOfTheFlesh = m.TryGetProperty("eaterOfTheFlesh", out var eaterOfTheFleshValue) && eaterOfTheFleshValue.GetBoolean(),
                        BellyOfTheBeast = m.TryGetProperty("bellyOfTheBeast", out var bellyOfTheBeastValue) && bellyOfTheBeastValue.GetBoolean(),
                        MorpheanMind = m.TryGetProperty("morpheanMind", out var morpheanMindValue) && morpheanMindValue.GetBoolean(),
                        ProudDefiance = m.TryGetProperty("proudDefiance", out var proudDefianceValue) && proudDefianceValue.GetBoolean(),
                        Mends = m.TryGetProperty("mends", out var mendsValue) && mendsValue.GetBoolean(),
                        Minehelm = m.TryGetProperty("minehelm", out var minehelmValue) && minehelmValue.GetBoolean(),
                        LeftHandPath = m.TryGetProperty("leftHandPath", out var leftHandPathValue) && leftHandPathValue.GetBoolean(),
                        OracleCloak = m.TryGetProperty("oracleCloak", out var oracleCloakValue) && oracleCloakValue.GetBoolean(),
                        AbyssalClaws = m.TryGetProperty("abyssalClaws", out var abyssalClawsValue) && abyssalClawsValue.GetBoolean(),
                        ElementalChange = m.TryGetProperty("elementalChange", out var elementalChangeValue) && elementalChangeValue.GetBoolean(),
                        BurstingGut = m.TryGetProperty("burstingGut", out var burstingGutValue) && burstingGutValue.GetBoolean(),
                        ShadowWalker = m.TryGetProperty("shadowWalker", out var shadowWalkerValue) && shadowWalkerValue.GetBoolean(),
                        AlchemicalFire = m.TryGetProperty("alchemicalFire", out var alchemicalFireValue) && alchemicalFireValue.GetBoolean(),
                        ChainFiend = m.TryGetProperty("chainFiend", out var chainFiendValue) && chainFiendValue.GetBoolean(),
                        Slavemaster = m.TryGetProperty("slavemaster", out var slavemasterValue) && slavemasterValue.GetBoolean(),
                        SerpentMoon = m.TryGetProperty("serpentMoon", out var serpentMoonValue) && serpentMoonValue.GetBoolean(),
                        BurningInferno = m.TryGetProperty("burningInferno", out var burningInfernoValue) && burningInfernoValue.GetBoolean(),
                        RainingBlood = m.TryGetProperty("rainingBlood", out var rainingBloodValue) && rainingBloodValue.GetBoolean(),
                        BloodMagic = m.TryGetProperty("bloodMagic", out var bloodMagicValue) && bloodMagicValue.GetBoolean(),
                        BlackHeart = m.TryGetProperty("blackHeart", out var blackHeartValue) && blackHeartValue.GetBoolean(),
                        GloryLost = m.TryGetProperty("gloryLost", out var gloryLostValue) && gloryLostValue.GetBoolean(),
                        Totemic = m.TryGetProperty("totemic", out var totemicValue) && totemicValue.GetBoolean(),
                        BeaconOfCorruption = m.TryGetProperty("beaconOfCorruption", out var beaconOfCorruptionValue) && beaconOfCorruptionValue.GetBoolean(),
                        MortalSuffering = m.TryGetProperty("mortalSuffering", out var mortalSufferingValue) && mortalSufferingValue.GetBoolean(),
                        TemporalAssassin = m.TryGetProperty("temporalAssassin", out var temporalAssassinValue) && temporalAssassinValue.GetBoolean(),
                        Loudspeakers = m.TryGetProperty("loudspeakers", out var loudspeakersValue) && loudspeakersValue.GetBoolean(),
                        PuppetMaster = m.TryGetProperty("puppetMaster", out var puppetMasterValue) && puppetMasterValue.GetBoolean(),
                        Defuses = m.TryGetProperty("defuses", out var defusesValue) && defusesValue.GetBoolean(),
                        SetsMines = m.TryGetProperty("setsMines", out var setsMinesValue) && setsMinesValue.GetBoolean(),
                        GreedyHearts = m.TryGetProperty("greedyHearts", out var greedyHeartsValue) && greedyHeartsValue.GetBoolean(),
                        Valuable = m.TryGetProperty("valuable", out var valuableValue) && valuableValue.GetBoolean(),
                        Proboscis = m.TryGetProperty("proboscis", out var proboscisValue) && proboscisValue.GetBoolean(),
                        ParasiteHost = m.TryGetProperty("parasiteHost", out var parasiteHostValue) && parasiteHostValue.GetBoolean(),
                        FlyLord = m.TryGetProperty("flyLord", out var flyLordValue) && flyLordValue.GetBoolean(),
                        TimeSlip = m.TryGetProperty("timeSlip", out var timeSlipValue) && timeSlipValue.GetBoolean(),
                        Guards = m.TryGetProperty("guards", out var guardsValue) && guardsValue.GetBoolean(),
                        Absorbs = m.TryGetProperty("absorbs", out var absorbsValue) && absorbsValue.GetBoolean(),
                        BatteringRam = m.TryGetProperty("batteringRam", out var batteringRamValue) && batteringRamValue.GetBoolean(),
                        PathOfRighteousness = m.TryGetProperty("pathOfRighteousness", out var pathOfRighteousnessValue) && pathOfRighteousnessValue.GetBoolean(),
                        ForwardPositions = m.TryGetProperty("forwardPositions", out var forwardPositionsValue) && forwardPositionsValue.GetBoolean(),
                        HasCover = m.TryGetProperty("hasCover", out var covered) && covered.GetBoolean(),
                        DigsIn = m.TryGetProperty("digsIn", out var digs) && digs.GetBoolean(),
                    }));
            }
            warbands.Add(new Warband(band.GetProperty("id").GetString()!, band.GetProperty("name").GetString()!, models));
        }
        return warbands;
    }

    // Roster stage R3: a second ranged or Melee Weapon, null when not given: { "rangeInches": "12", "injuryModifier": 0,
    // "dice": 0, "injuryDice": 0, "keywords": [...], "alsoMelee": false, "cleave": 0 }, each field optional (range 0).
    private static Weapon? SecondWeapon(JsonElement model, string name) =>
        model.TryGetProperty(name, out var w)
            ? new Weapon(
                w.TryGetProperty("rangeInches", out var range) ? Length.Parse(range.GetString()!) : Length.Zero,
                Dice(w, "injuryModifier"),
                Dice(w, "dice"),
                Dice(w, "injuryDice"),
                Keywords(w, "keywords"),
                w.TryGetProperty("alsoMelee", out var also) && also.GetBoolean(),
                Dice(w, "cleave"))
            { Blast = Dice(w, "blast") }
            : null;

    // Roster stage R1: a model's dice (profile Ranged and Melee, weapon DICE and INJURY DICE), zero when not given.
    private static int Dice(JsonElement model, string name) =>
        model.TryGetProperty(name, out var value) ? value.GetInt32() : 0;

    // Roster stage R2: a weapon's played keywords, by the engine's names (Rules.Core WeaponKeywords); none when not given.
    private static WeaponKeywords Keywords(JsonElement model, string name) =>
        model.TryGetProperty(name, out var value)
            ? value.EnumerateArray().Aggregate(WeaponKeywords.None, (all, k) => all | Keyword(k.GetString()!))
            : WeaponKeywords.None;

    // Roster stage R5b: the model's played traits (Rules.Core ModelTraits: FEAR, TOUGH, LEADER...); none when not given.
    private static ModelTraits Traits(JsonElement model) =>
        model.TryGetProperty("traits", out var value)
            ? value.EnumerateArray().Aggregate(ModelTraits.None, (all, t) => all | Trait(t.GetString()!))
            : ModelTraits.None;

    // Rules 1.1 (U200): what the model's abilities, upgrades and battlekit do (Rules.Core Perks); none when not given.
    // The same list also names Rules.Core Gear (U208).
    private static Perks Perks(JsonElement model) =>
        PerkNames(model).Aggregate(Rules.Core.State.Perks.None, (all, name) => all | (Named<Perks>(name) ?? (Named<Gear>(name) is null ? throw new FormatException($"Unknown perk {name}.") : Rules.Core.State.Perks.None)));

    private static Gear Gear(JsonElement model) => PerkNames(model).Aggregate(Rules.Core.State.Gear.None, (all, name) => all | (Named<Gear>(name) ?? Rules.Core.State.Gear.None));

    private static IEnumerable<string> PerkNames(JsonElement model) => model.TryGetProperty("perks", out var value) ? value.EnumerateArray().Select(p => p.GetString() ?? "") : [];

    private static T? Named<T>(string name) where T : struct, Enum => Enum.TryParse<T>(name, out var found) && Enum.IsDefined(found) ? found : null;

    // Rules 1.1 (U204, U205): the ACTIONs of their own they give (Rules.Core Rites); none when not given.
    private static Rites Rites(JsonElement model) =>
        model.TryGetProperty("rites", out var value)
            ? value.EnumerateArray().Aggregate(Rules.Core.State.Rites.None, (all, r) => all | (Enum.TryParse<Rites>(r.GetString(), out var rite) && Enum.IsDefined(rite) ? rite : throw new FormatException($"Unknown rite \"{r.GetString()}\".")))
            : Rules.Core.State.Rites.None;

    private static ModelTraits Trait(string name) =>
        Enum.GetValues<ModelTraits>().FirstOrDefault(t => t != ModelTraits.None && t.ToString() == name) is var t && t != ModelTraits.None
            ? t
            : throw new FormatException($"Unknown model trait {name}.");

    private static WeaponKeywords Keyword(string name) =>
        Enum.GetValues<WeaponKeywords>().FirstOrDefault(k => k != WeaponKeywords.None && k.ToString() == name) is var k && k != WeaponKeywords.None
            ? k
            : throw new FormatException($"Unknown weapon keyword {name}.");

    public static IReadOnlyList<Warband> Load(string path) => Parse(File.ReadAllText(path));

    public static string MeleePath() => Path.Combine(AppContext.BaseDirectory, "content", "melee-warbands.json");

    public static string DefaultPath() => Path.Combine(AppContext.BaseDirectory, "content", "test-warbands.json");
}
