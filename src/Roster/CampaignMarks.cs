namespace Roster;

// Campaign play (docs/campaign.md): what a model carries into a match from earlier ones, by id: promotion to ELITE,
// skills and injuries. A mark changes numbers and keywords the engine already plays, so Rules.Core needs nothing new.
// Skills and injuries the engine cannot play are not in the campaign's tables at all.
public static class CampaignMarks
{
    public const string Promoted = "elite";
    public const string BadCompany = "bad-company";
    public const string Shaken = "shaken"; // Shell Shock came out this match

    public sealed record Mark(string Id, string Name, string Rule);

    public static IReadOnlyList<Mark> Skills { get; } =
    [
        new("melee-proficiency", "Melee Proficiency", "+1 DICE in melee."),
        new("mighty", "Mighty", "STRONG, and +1 INJURY DICE with Melee Weapons."),
        new("surgical-strike", "Surgical Strike", "Its first Melee Weapon has IGNORE ARMOUR."),
        new("champion", "Champion", "Its Melee Weapons have CLEAVE 2."),
        new("hunter", "Hunter", "Its shots ignore COVER."),
        new("gunslinger", "Gunslinger", "Its PISTOLS have ASSAULT."),
        new("far-shot", "Far Shot", "+6\" Range with pistols and rifles."),
        new("sharp-eyes", "Sharp Eyes", "Its shots ignore LONG RANGE."),
        new("ranged-proficiency", "Ranged Proficiency", "+1 DICE when shooting."),
        new("hip-shot", "Hip Shot", "Its Ranged Weapons have ASSAULT."),
        new("athletic", "Athletic", "+1 DICE when climbing."),
        new("sprinter", "Sprinter", "+1 DICE when dashing."),
        new("incoming", "Incoming", "Rolls an extra die for its Charge Bonus."),
        new("nimble", "Nimble", "Stands up without losing movement."),
        new("dodge", "Dodge", "-1 DICE to shots at it."),
        new("war-luck", "War Luck", "Bears one more scar."),
        new("only-a-scratch", "Only a Scratch", "Rolls again after a bad injury."),
        new(BadCompany, "Bad Company", "The warband may have 7 ELITES."),
        new("scavenger", "Scavenger", "+1 exploration die."),
        new("show-off", "Show Off", "+1 promotion die."),
        new("high-friends", "Friends in High Places", "+1 exploration re-roll."),
        new("glory-hound", "Glory Hound", "+1 Glory if on the battlefield at the end."),
        new("war-stories", "War Stories", "Two other ELITES gain 1 XP after each match."),
    ];

    public static IReadOnlyList<Mark> Injuries { get; } =
    [
        new("frayed-nerves", "Frayed Nerves", "Its attacks are RISKY."),
        new("hand-wound", "Hand Wound", "-1 DICE with its first Melee Weapon."),
        new("lost-eye", "Lost Eye", "-1 DICE when shooting. A second one ends its war."),
        new("chest-wound", "Chest Wound", "+1 INJURY DICE against it."),
        new("sleepless", "Sleepless", "Loses INFILTRATOR."),
        new("head-wound", "Head Wound", "Gains no XP until a promotion die shows 6."),
        new("shell-shock", "Shell Shock", "Each match, on a D6 of 1-2, -1 DICE when shooting and in melee."),
        new("dark-memory", "Dark Memory", "-1 DICE in melee against this enemy."),
        new("lost-arm", "Lost Arm", "Holds one 1-handed weapon or shield."),
        new("leg-wound", "Leg Wound", "-2\" Movement."),
        new("costly-care", "Costly Care", "10 ducats each time it fights."),
        new("torn-muscle", "Torn Muscle", "Cannot use HEAVY battlekit."),
        new("hardened", "Hardened", "NEGATE FEAR."),
        new("grudge", "Grudge", "+1 DICE in melee against this enemy."),
    ];

    private static readonly Dictionary<string, Mark> ById = Skills.Concat(Injuries)
        .Append(new(Promoted, "Elite", "")).Append(new(Shaken, "Shaken", "")).ToDictionary(m => m.Id, StringComparer.Ordinal);

    public static bool Known(string id) => ById.ContainsKey(id);

    public static Mark Of(string id) => ById[id];

    public static bool IsSkill(string id) => Skills.Any(s => s.Id == id);

    public static bool IsInjury(string id) => Injuries.Any(s => s.Id == id);

    // The model keywords a mark gives, for the limits on battlekit.
    public static IReadOnlyList<string> Keywords(string mark) => mark switch
    {
        Promoted => ["ELITE"],
        "mighty" => ["STRONG"],
        _ => [],
    };

    // The battlekit an injury forbids (kit included in the model's own entry is left alone).
    public static string? KitProblem(IReadOnlyList<string> marks, IEnumerable<CatalogueEntry> bought)
    {
        var kit = bought.ToList();
        if (marks.Contains("torn-muscle") && kit.FirstOrDefault(k => k.Keywords.Any(w => w.Id == "HEAVY")) is { } heavy)
            return $"a Torn Muscle rules out {heavy.Name} (HEAVY)";
        if (marks.Contains("lost-arm"))
        {
            var held = kit.Where(InHand).ToList();
            if (held.FirstOrDefault(k => k.Hands == 2) is { } two)
                return $"with one arm it cannot use {two.Name} (2-handed)";
            if (held.Count > 1)
                return $"with one arm it cannot hold both {held[0].Name} and {held[1].Name}";
        }
        return null;
    }

    public static bool InHand(CatalogueEntry k) =>
        k.Category is KitCategory.Ranged or KitCategory.Melee or KitCategory.Shield || k.Keywords.Any(w => w.Id == "HELD");

    // The model as the match plays it with its marks. guns: its ranged weapons, in the order the ready model holds them.
    public static ReadyModel Apply(ReadyModel m, IReadOnlyList<string> marks, IReadOnlyList<CatalogueEntry> guns)
    {
        const int max = MatchReadiness.MaxDice;
        static int Dice(int dice) => Math.Clamp(dice, -max, max);
        static IReadOnlyList<string> Add(IReadOnlyList<string> words, string word) => words.Contains(word) ? words : [.. words, word];
        ReadyModel Trait(string t) => m with { Traits = Add(m.Traits, t) };
        // One change to every ranged weapon the model has, told which gun it is.
        ReadyModel Guns(Func<CatalogueEntry, bool> fits, string? keyword, int range)
        {
            var r = m;
            if (m.RangeInches > 0 && guns.Count > 0 && fits(guns[0]))
                r = r with { RangeInches = Longer(m.RangeInches, range), RangedWeaponKeywords = keyword is null ? m.RangedWeaponKeywords : Add(m.RangedWeaponKeywords, keyword) };
            if (m.SecondRangedWeapon is { } second && guns.Count > 1 && fits(guns[1]))
                r = r with { SecondRangedWeapon = second with { RangeInches = Longer(second.RangeInches, range), Keywords = keyword is null ? second.Keywords : Add(second.Keywords, keyword) } };
            return r;
        }
        static int Longer(int inches, int by) => Math.Min(inches + by, MatchReadiness.MaxRangeInches);
        static bool Pistol(CatalogueEntry g) => g.Keywords.Any(k => k.Id == "PISTOL");
        static bool Rolls(CatalogueEntry g) => g.Keywords.All(k => k.Id != "FLAMETHROWER") && g.Id != "flame-cannon";

        foreach (var mark in marks)
        {
            m = mark switch
            {
                Promoted => Trait("Elite"),
                "melee-proficiency" or "grudge" => m with { MeleeDice = Dice(m.MeleeDice + 1) },
                "dark-memory" => m with { MeleeDice = Dice(m.MeleeDice - 1) },
                "ranged-proficiency" => m with { RangedDice = Dice(m.RangedDice + 1) },
                "lost-eye" => m with { RangedDice = Dice(m.RangedDice - 1) },
                Shaken => m with { RangedDice = Dice(m.RangedDice - 1), MeleeDice = Dice(m.MeleeDice - 1) },
                "mighty" => Trait("NegateHeavy") with
                {
                    MeleeWeaponInjuryDice = m.HasMeleeWeapon ? Dice(m.MeleeWeaponInjuryDice + 1) : 0,
                    SecondMeleeWeapon = m.SecondMeleeWeapon is { } s ? s with { InjuryDice = Dice(s.InjuryDice + 1) } : null,
                },
                "surgical-strike" when m.HasMeleeWeapon => m with { MeleeWeaponKeywords = Add(m.MeleeWeaponKeywords, "IgnoreArmour") },
                "champion" => m with
                {
                    MeleeWeaponCleave = m.HasMeleeWeapon ? Math.Max(2, m.MeleeWeaponCleave) : 0,
                    // A Pistol held as the second Melee Weapon is not one.
                    SecondMeleeWeapon = m.SecondMeleeWeapon is { } s && !s.Keywords.Contains("Pistol") ? s with { Cleave = Math.Max(2, s.Cleave) } : m.SecondMeleeWeapon,
                },
                "hand-wound" when m.HasMeleeWeapon => m with { MeleeWeaponDice = Dice(m.MeleeWeaponDice - 1) },
                "hunter" => Guns(_ => true, "IgnoreCover", 0),
                "sharp-eyes" => Guns(_ => true, "IgnoreLongRange", 0),
                "hip-shot" => Guns(_ => true, "Assault", 0),
                "gunslinger" => Guns(Pistol, "Assault", 0),
                "far-shot" => Guns(g => Pistol(g) || g.Id.Contains("rifle", StringComparison.Ordinal) || g.Id.Contains("jezzail", StringComparison.Ordinal) || g.Id == "arquebus", null, 6),
                "frayed-nerves" => Guns(Rolls, "Risky", 0) with
                {
                    MeleeWeaponKeywords = m.HasMeleeWeapon ? Add(m.MeleeWeaponKeywords, "Risky") : m.MeleeWeaponKeywords,
                    SecondMeleeWeapon = m.SecondMeleeWeapon is { } s ? s with { Keywords = Add(s.Keywords, "Risky") } : null,
                },
                "athletic" => m with { ClimbDice = Math.Min(max, m.ClimbDice + 1) },
                "sprinter" => m with { SwiftDash = true },
                "incoming" => m with { ExtraChargeDie = true },
                "nimble" => m with { QuickToRise = true },
                "dodge" => m with { Stealthy = true },
                "chest-wound" => m with { InjuryDiceTaken = Dice(m.InjuryDiceTaken + 1) },
                "sleepless" => m with { Traits = [.. m.Traits.Where(t => t != "Infiltrator")] },
                "leg-wound" => m with { MovementInches = Math.Max(1, m.MovementInches - 2) },
                "hardened" => Trait("NegateFear"),
                _ => m,
            };
        }
        return m;
    }
}
