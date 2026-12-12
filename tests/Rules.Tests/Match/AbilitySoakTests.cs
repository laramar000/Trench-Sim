using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using Sim;

namespace Rules.Tests.Match;

// Rules 1.1 (U137-U149): whole bot matches in which the melee warbands carry the newer abilities (spread over the models,
// a different mix per seed). Runner checks every event against the rules, the invariants and a replay of the log; this
// requires every match to end and each ability to come up at least once over the seeds.
public class AbilitySoakTests
{
    [Fact]
    [Trait("Rule", "Rules 1.1 abilities in whole simulated matches")]
    public void BotMatchesWithTheNewerAbilitiesEnd()
    {
        var warbands = Content.Load(Content.MeleePath());
        var failures = new List<string>();
        var seen = new HashSet<string>();
        for (var seed = 1; seed <= 60; seed++)
        {
            var mixed = warbands.Select((w, wi) => w with
            {
                Models = [.. w.Models.Select((m, i) => m with { Profile = Mix(m.Profile, i + seed + wi) })],
            }).ToList();
            var result = Runner.Run(seed, mixed);
            if (!result.Terminal)
            {
                failures.Add(result.Describe());
            }
            for (var i = 0; i < result.Log.Count; i++)
            {
                var e = result.Log[i];
                // U149: once a split is named, the Assassin's next attack is at the charge's target, never at another.
                if (e is SplitDeclared named && result.Log.Skip(i + 1).TakeWhile(x => x is not ActivationEnded).OfType<MeleeAttackDeclared>()
                    .FirstOrDefault(m => m.Attacker == named.Model) is { } opening)
                {
                    if (opening.Target != named.First)
                    {
                        failures.Add($"seed {seed}: {named.Model} split ({named.First}, then {named.Second}) but attacked {opening.Target} first");
                    }
                    seen.Add("FirstFight");
                }
                // After a split, the next attack the Assassin declares is at its second target.
                if (e is TimeSplit split && result.Log.Skip(i + 1).OfType<MeleeAttackDeclared>().FirstOrDefault(m => m.Attacker == split.Model) is { } next
                    && next.Target == split.Target)
                {
                    seen.Add("SecondFight");
                }
                seen.Add(e is SelfActionDeclared declared ? $"{declared.Action}" : e.GetType().Name);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        string[] expected = ["PuppetMoved", "RallyMoved", "TimeSplit", "TimeSlipped", "HitTakenByGuard", "BlessingsSpent", "MineExploded",
            "Ram", "SetMine", "Defuse", "Hide", "SplitDeclared", "FirstFight", "SecondFight", "GutSpent", "ElementGas", "ClawMoved", "PointBlastHit"];
        Assert.All(expected, e => Assert.Contains(e, seen));
    }

    // Rules 1.1 (U130): a model taken Down by a free strike while retreating past a friend fell where it left the striker's
    // 1", on the friend's base (found by this soak at seed 581); it now falls at the first clear place along its path.
    // Since the Temporal Assassin's split follows the book's order (U149, 2026-12-12) seed 581 plays differently and has
    // no such fall; seed 59 is the first that has one (the Runner's invariants check no base overlaps another).
    [Fact]
    [Trait("Rule", "U130 a retreating model taken Down never falls onto another base")]
    public void ARetreatFallLandsClearOfOtherBases()
    {
        const int seed = 59;
        var mixed = Content.Load(Content.MeleePath()).Select((w, wi) => w with
        {
            Models = [.. w.Models.Select((m, i) => m with { Profile = Mix(m.Profile, i + seed + wi) })],
        }).ToList();
        var result = Runner.Run(seed, mixed);
        Assert.True(result.Terminal, result.Describe());
        Assert.Contains(result.Log, e => e is RetreatResolved { Fell: true });
    }

    // Rules 1.1 (U150, U151): one warband (which one by seed) is Court DEMONIC models with Mortal Suffering, spread over the
    // SIN abilities and the four spells; the other places BLOOD MARKERS on them, so Perversion of God's Law comes up.
    [Fact]
    [Trait("Rule", "Rules 1.1 SIN MARKERS and Goetic spells in whole simulated matches")]
    public void BotMatchesWithSinAndSpellsEnd()
    {
        var warbands = Content.Load(Content.MeleePath());
        var failures = new List<string>();
        var seen = new HashSet<string>();
        for (var seed = 1; seed <= 48; seed++)
        {
            var mixed = warbands.Select((w, wi) => w with
            {
                // The other side's fighters have Abyssal Claws (U158), so Perversion and the claws' move meet.
                Models = [.. w.Models.Select((m, i) => m with { Profile = (seed + wi) % 2 == 0 ? (seed % 8 == 7 ? Cloaked(m.Profile) : seed % 8 == 5 ? Vanisher(m.Profile) : seed > 40 ? Envious(m.Profile, i) : Sinful(m.Profile, i + seed)) : m.Profile with { AbyssalClaws = m.Profile.HasMeleeWeapon } })],
            }).ToList();
            var result = Runner.Run(seed, mixed);
            if (!result.Terminal)
            {
                failures.Add(result.Describe());
            }
            foreach (var e in result.Log)
            {
                seen.Add(e switch
                {
                    SpellCast cast => $"{cast.Spell}",
                    InjuryRolled { Suffering: true } => "Suffering",
                    InjuryRolled { Cloaked: true } => "Cloaked",
                    FiendOrdered f => $"Order{f.Order}",
                    _ => e.GetType().Name,
                });
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        string[] expected = ["Suffering", "LawPerverted", "BlackHeart", "BloodMagic", "RainingBlood", "BurningInferno", "BloodRained",
            "SerpentMoon", "Slavemaster", "OrderFight", "OrderMove", "OrderShoot", "OrderSacrifice", "CommandEnded", "ShadowWalker", "ClawMoved", "OracleCloak", "InjuryForeseen", "Cloaked", "ModelVanished", "ExquisitePain", "HexTaken"];
        Assert.All(expected, e => Assert.Contains(e, seen));
    }

    // Rules 1.1 (U159): a side that gathers SIN MARKERS and spends them only on Oracle Beast Cloak and Shadow-walker (the
    // other spells would use them up first).
    private static ModelProfile Cloaked(ModelProfile p) =>
        p with { Traits = p.Traits | ModelTraits.Demonic, MortalSuffering = true, Totemic = true, OracleCloak = true, ShadowWalker = true };

    private static ModelProfile Vanisher(ModelProfile p) =>
        p with { Traits = p.Traits | ModelTraits.Demonic, MortalSuffering = true, Totemic = true, LeftHandPath = true, ShadowWalker = true };

    // Rules 1.1 Court variant powers (U165, U166).
    private static ModelProfile Envious(ModelProfile p, int n)
    {
        var demon = p with { Traits = p.Traits | ModelTraits.Demonic, MortalSuffering = true, Totemic = true, ShadowWalker = true, ProudDefiance = n == 0 };
        return (n % 3) switch
        {
            0 => demon with { ExquisitePain = true, MorpheanMind = true },
            1 => demon with { StealsMarkers = true, CovetedPosition = true, BellyOfTheBeast = true },
            _ => demon with { EaterOfTheFlesh = true, ExquisitePain = true },
        };
    }

    private static ModelProfile Sinful(ModelProfile p, int n)
    {
        var demon = p with { Traits = p.Traits | ModelTraits.Demonic, MortalSuffering = true, ShadowWalker = true };
        return (n % 5) switch
        {
            0 => demon with { BeaconOfCorruption = true, BlackHeart = true, Slavemaster = true },
            1 => demon with { BloodMagic = true, GloryLost = true, ChainFiend = true, SerpentMoon = true },
            2 => demon with { RainingBlood = true, Totemic = true, ChainFiend = true },
            3 => demon with { BurningInferno = true, BeaconOfCorruption = true, SerpentMoon = true },
            _ => demon with { BlackHeart = true, RainingBlood = true, Totemic = true, Slavemaster = true },
        };
    }

    private static ModelProfile Mix(ModelProfile p, int n)
    {
        var keywords = p.Traits | ModelTraits.Pilgrim | ModelTraits.Cult;
        return (n % 6) switch
        {
            0 => p with { PuppetMaster = true, Guards = true, Traits = keywords },
            // The Flame Cannon's line (U160) on its ranged weapon.
            1 => p with { Loudspeakers = true, Absorbs = true, Traits = keywords, FlameWeapon = p.RangedRange > Length.Zero ? 1 : 0 },
            2 => p with { TemporalAssassin = true, TimeSlip = true, Traits = keywords },
            3 => p with { SetsMines = true, Defuses = true, BatteringRam = true, AbyssalClaws = p.HasMeleeWeapon, Traits = keywords },
            // NEGATE FIRE: an Alchemist with FIRE switches to another element (U157).
            4 => p with { FlyLord = true, ParasiteHost = true, GreedyHearts = true, Valuable = true, Negates = WeaponKeywords.Fire, Traits = keywords },
            _ when p.RangedRange > Length.Zero => p with
            {
                Hides = true, Valuable = true, PathOfRighteousness = true, BurstingGut = true, AlchemicalFire = true, Traits = keywords,
                RangedWeaponKeywords = p.RangedWeaponKeywords | WeaponKeywords.Fire, Element = WeaponKeywords.Fire,
                ElementSlots = p.RangedWeaponKeywords.HasFlag(WeaponKeywords.Fire) ? 0 : 1, ElementalChange = true,
            },
            _ => p with { Hides = true, Valuable = true, PathOfRighteousness = true, BurstingGut = true, AlchemicalFire = true, Traits = keywords },
        };
    }
}
