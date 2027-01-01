using Client.Core;
using Roster;
using Rules.Core.State;

namespace Client.Tests;

// Roster stage 5a: a legal roster becomes the engine's warband content, and what the engine cannot play is named.
public class MatchReadinessTests
{
    private static RosterBuilder Principality(params (string Entry, string[] Kit)[] models)
    {
        var builder = RosterBuilder.Shipped();
        foreach (var (entry, kit) in models)
        {
            builder.Select(builder.Add(entry));
            foreach (var k in kit)
            {
                builder.AddKit(k);
            }
        }
        return builder;
    }

    [Fact]
    public void ALegalRosterBecomesWarbandContentTheEngineLoads()
    {
        var builder = Principality(("lieutenant", ["pistol", "sword-axe", "standard-armour"]), ("yeoman", ["bolt-action-rifle"]));
        var ready = builder.MatchCheck();
        Assert.True(ready.Ok, string.Join("; ", ready.Refused.Concat(ready.RosterProblems)));
        var loaded = Sim.Content.Parse(ready.ToContentJson("my-band", "My Band")).Single();
        Assert.Equal(("my-band", "My Band", 2), (loaded.Id, loaded.Name, loaded.Models.Count));
        var lieutenant = loaded.Models[0].Profile;
        Assert.Equal((12_000, -1, true, true), (lieutenant.RangedRange.Thousandths, lieutenant.Armour, lieutenant.HasMeleeWeapon, lieutenant.RangedAlsoMelee));
        var yeoman = loaded.Models[1].Profile;
        Assert.Equal((24_000, 0, false), (yeoman.RangedRange.Thousandths, yeoman.Armour, yeoman.HasMeleeWeapon));
        Assert.StartsWith("For a match: ready (2 models)", builder.MatchLines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void KitTheEngineCannotPlayIsRefusedByName()
    {
        // All equipment is played now, or named as played without; an Alchemist still has to choose its element.
        var builder = Of("sultanate", "alchemist", "pistol");
        var ready = builder.MatchCheck();
        Assert.False(ready.Ok);
        Assert.Contains(ready.Refused, r => r.Contains("choose its element", StringComparison.Ordinal));
        Assert.Contains(builder.MatchLines, l => l.StartsWith("✕ Not playable yet:", StringComparison.Ordinal) && l.Contains("choose its element", StringComparison.Ordinal));
    }

    private static RosterBuilder Of(string faction, string entry, params string[] kit)
    {
        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction(faction);
        builder.Select(builder.Add(entry));
        foreach (var k in kit)
        {
            builder.AddKit(k);
        }
        return builder;
    }

    private static ModelProfile Loaded(MatchReady ready) => Sim.Content.Parse(ready.ToContentJson("r3", "R3")).Single().Models[0].Profile;

    // Roster stage R3 (U100): two pistols are two ranged weapons, and (no Melee Weapon) both may fight.
    [Fact]
    public void ASecondRangedWeaponIsPlayed()
    {
        var ready = Principality(("lieutenant", ["pistol", "pistol"])).MatchCheck();
        Assert.True(ready.Ok, string.Join("; ", ready.Refused.Concat(ready.RosterProblems)));
        var profile = Loaded(ready);
        Assert.Equal((2, 2, 12_000), (profile.Weapons(AttackKind.Ranged), profile.Weapons(AttackKind.Melee), profile.SecondRangedWeapon!.Range.Thousandths));
        Assert.True(profile.SecondRangedWeapon.AlsoMelee);
        Assert.True(profile.SecondMeleeWeapon!.Keywords.HasFlag(WeaponKeywords.Pistol));
    }

    [Fact]
    public void APistolIsTheOffHandWeaponBesideASword()
    {
        var ready = Principality(("lieutenant", ["pistol", "sword-axe"])).MatchCheck();
        Assert.True(ready.Ok, string.Join("; ", ready.Refused.Concat(ready.RosterProblems)));
        var profile = Loaded(ready);
        Assert.Equal((1, 2), (profile.Weapons(AttackKind.Ranged), profile.Weapons(AttackKind.Melee)));
        Assert.True(profile.MeleeWeaponKeywords.HasFlag(WeaponKeywords.Critical));
        Assert.Equal(WeaponKeywords.Pistol, profile.SecondMeleeWeapon!.Keywords);
        Assert.Equal(0, profile.SecondMeleeWeapon.Range.Thousandths);
        // A Yeoman with a rifle and a knife has one weapon of each kind.
        var plain = Loaded(Principality(("yeoman", ["bolt-action-rifle", "trench-knife"])).MatchCheck());
        Assert.Equal((1, 1), (plain.Weapons(AttackKind.Ranged), plain.Weapons(AttackKind.Melee)));
    }

    [Fact]
    public void CleaveBlockAndImperviousArePlayed()
    {
        var axe = Of("heretics", "heretic-priest", "executioners-axe").MatchCheck();
        Assert.Empty(axe.Refused);
        Assert.Equal(2, Loaded(axe).MeleeWeaponCleave);
        Assert.DoesNotContain(axe.PlayedWithout, w => w.Contains("CLEAVE", StringComparison.Ordinal));

        var polearm = Principality(("lieutenant", ["polearm"])).MatchCheck();
        Assert.True(polearm.Ok, string.Join("; ", polearm.Refused.Concat(polearm.RosterProblems)));
        Assert.True(Loaded(polearm).HasBlock);
        Assert.DoesNotContain(polearm.PlayedWithout, w => w.Contains("BLOCK", StringComparison.Ordinal));

        var armour = Of("sultanate", "yuzbasi", "damascus-armour").MatchCheck();
        Assert.Empty(armour.Refused);
        Assert.Equal((-2, -2), (Loaded(armour).Armour, Loaded(armour).ImperviousArmour));
        Assert.DoesNotContain(armour.PlayedWithout, w => w.Contains("IMPERVIOUS", StringComparison.Ordinal));

        // Plain armour is not IMPERVIOUS, and no new field is written for a model without these.
        var standard = Principality(("lieutenant", ["pistol", "standard-armour"])).MatchCheck();
        Assert.Equal(0, Loaded(standard).ImperviousArmour);
        var json = standard.ToContentJson("plain", "Plain");
        Assert.All(new[] { "secondRangedWeapon", "secondMeleeWeapon", "meleeWeaponCleave", "imperviousArmour" }, f => Assert.DoesNotContain(f, json, StringComparison.Ordinal));
    }

    [Fact]
    public void WhatTheEngineLeavesOutIsNamed()
    {
        var ready = Principality(("lieutenant", ["automatic-rifle"])).MatchCheck();
        Assert.True(ready.Ok);
        // Rules 1.1 (U203): AUTOMATIC is played, and the Lieutenant's own ACTION (U207).
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("AUTOMATIC", StringComparison.Ordinal));
        Assert.Equal(Rites.HoldFire, Loaded(ready).Rites);
        // Rules 1.1 (U138): ELITE is played now (the PILGRIM Dash rule looks for it), so the Lieutenant's keywords are all played.
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("its keywords", StringComparison.Ordinal));
    }

    [Fact]
    public void TheModelsAndWeaponsDiceArePlayed()
    {
        // Roster stage R1: the Lieutenant's Ranged +2 and Melee +2, the Sniper Rifle's +1 DICE, the Great Sword's +1
        // INJURY DICE and the Trench Knife's -1 DICE travel in the content and are no longer listed as played without.
        var builder = Principality(("lieutenant", ["sniper-rifle", "great-sword-axe"]), ("yeoman", ["shotgun", "trench-knife"]));
        var ready = builder.MatchCheck();
        Assert.True(ready.Ok, string.Join("; ", ready.Refused.Concat(ready.RosterProblems)));
        var json = ready.ToContentJson("dice", "Dice");
        var loaded = Sim.Content.Parse(json).Single();
        var lieutenant = loaded.Models[0].Profile;
        Assert.Equal((2, 2, 1, 0, 0, 1), (lieutenant.RangedDice, lieutenant.MeleeDice, lieutenant.RangedWeaponDice,
            lieutenant.RangedWeaponInjuryDice, lieutenant.MeleeWeaponDice, lieutenant.MeleeWeaponInjuryDice));
        Assert.Equal((3, 2), (lieutenant.RangedAttackDice, lieutenant.MeleeAttackDice));
        var yeoman = loaded.Models[1].Profile;
        Assert.Equal((0, 0, 1, -1), (yeoman.RangedDice, yeoman.MeleeDice, yeoman.RangedWeaponDice, yeoman.MeleeWeaponDice));
        Assert.Equal(lieutenant, ContentNames.Parse(json).Single().Models[0].Profile);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("DICE", StringComparison.Ordinal));
        Assert.DoesNotContain("\"meleeDice\"", Principality(("yeoman", ["bolt-action-rifle"])).MatchCheck().ToContentJson("y", "Y"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheWeaponKeywordsTheEngineKnowsArePlayed()
    {
        // Roster stage R2: the Sniper Rifle's CRITICAL and RISKY, the Great Sword's CRITICAL and the Pistol's PISTOL travel
        // in the content, and since stage R2b the Great Sword's HEAVY too.
        var ready = Principality(("lieutenant", ["sniper-rifle", "great-sword-axe"]), ("lieutenant", ["pistol"])).MatchCheck();
        Assert.Empty(ready.Refused);
        var json = ready.ToContentJson("k", "K");
        var models = Sim.Content.Parse(json).Single().Models;
        Assert.Equal((WeaponKeywords.Critical | WeaponKeywords.Risky | WeaponKeywords.CriticalPierces, WeaponKeywords.Critical | WeaponKeywords.Heavy), (models[0].Profile.RangedWeaponKeywords, models[0].Profile.MeleeWeaponKeywords));
        Assert.Equal(WeaponKeywords.Pistol, models[1].Profile.RangedWeaponKeywords);
        Assert.Equal(models[0].Profile, ContentNames.Parse(json).Single().Models[0].Profile);
        Assert.DoesNotContain(ready.PlayedWithout, w => new[] { "CRITICAL", "RISKY", "PISTOL", "HEAVY" }.Any(k => w.Contains(k, StringComparison.Ordinal)));
        // Roster stage R2b: the Machine Gun's HEAVY and RELOAD and the Automatic Rifle's ASSAULT are played.
        var guns = Principality(("lieutenant", ["machine-gun"]), ("lieutenant", ["automatic-rifle"])).MatchCheck();
        var gunModels = Sim.Content.Parse(guns.ToContentJson("g", "G")).Single().Models;
        Assert.Equal((WeaponKeywords.Heavy | WeaponKeywords.Reload | WeaponKeywords.Automatic3, WeaponKeywords.Assault | WeaponKeywords.Automatic2 | WeaponKeywords.SameTarget),
            (gunModels[0].Profile.RangedWeaponKeywords, gunModels[1].Profile.RangedWeaponKeywords));
    }

    [Fact]
    public void WhatAModelCarriesTravelsForItsFigure()
    {
        // Display only: the weapons and shield by their catalogue ids, for the page to draw. Other gear is not in it, and the copy
        // of the parser the simulator uses does not mind it.
        var ready = Principality(("lieutenant", ["sniper-rifle", "trench-club", "gas-mask"]), ("lieutenant", ["pistol", "trench-club", "trench-shield", "frag-grenades"]), ("lieutenant", [])).MatchCheck();
        Assert.Empty(ready.Refused);
        var json = ready.ToContentJson("w", "W");
        var models = ContentNames.Parse(json).Single().Models;
        Assert.Equal(["sniper-rifle", "trench-club"], models[0].Arms!);
        Assert.Equal(["pistol", "trench-club", "frag-grenades", "trench-shield"], models[1].Arms!);
        Assert.Empty(models[2].Arms!);
        Assert.Equal(models.Select(m => m.Profile), Sim.Content.Parse(json).Single().Models.Select(m => m.Profile));
    }

    [Fact]
    public void AModelWithRangedDashTakesNoRangedWeaponIntoAMatch()
    {
        // A Plague Thrall's Ranged is "-" (it may not make Ranged Attacks): a ranged weapon written into its roster by
        // hand is refused by name, not played.
        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction("cult");
        var vocabulary = KeywordVocabulary.Parse(ContentNames.Read("roster/keywords.json")).Value!;
        var catalogue = Catalogue.Parse(ContentNames.Read("roster/catalogue.json"), vocabulary).Value!;
        var roster = builder.Roster with { Models = [new RosterModel("plague-thrall", null, ["bolt-action-rifle"], [])] };
        var ready = MatchReadiness.Check(roster, builder.Faction, catalogue);
        Assert.Contains(ready.Refused, r => r.Contains("Ranged is \"-\"", StringComparison.Ordinal));
        Assert.Empty(ready.Models);
    }

    [Fact]
    public void AGrenadeAndNegateArePlayed()
    {
        // Roster stage R4a (U101): Frag Grenades are the model's grenade, with SHRAPNEL, ASSAULT and the two IGNOREs, and
        // (R4b, U102) BLAST 2". A Gas Mask and a Combat Helmet are equipment that is only NEGATE: played.
        var ready = Principality(("lieutenant", ["bolt-action-rifle", "frag-grenades", "gas-mask", "combat-helmet"])).MatchCheck();
        Assert.True(ready.Ok, string.Join("; ", ready.Refused.Concat(ready.RosterProblems)));
        var json = ready.ToContentJson("g", "G");
        var profile = Sim.Content.Parse(json).Single().Models[0].Profile;
        Assert.Equal(profile, ContentNames.Parse(json).Single().Models[0].Profile);
        var grenade = profile.Grenade!;
        // Rules 1.1 (U132): FUMBLE on Frag Grenades, played.
        Assert.Equal((8_000, WeaponKeywords.Assault | WeaponKeywords.IgnoreCover | WeaponKeywords.IgnoreLongRange | WeaponKeywords.Shrapnel | WeaponKeywords.Fumble),
            (grenade.Range.Thousandths, grenade.Keywords));
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("FUMBLE", StringComparison.Ordinal));
        Assert.Equal(WeaponKeywords.Gas | WeaponKeywords.Shrapnel, profile.Negates);
        Assert.Equal(2, grenade.Blast);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("BLAST", StringComparison.Ordinal));
        Assert.Contains("\"blast\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"blast\"", Principality(("yeoman", ["bolt-action-rifle"])).MatchCheck().ToContentJson("y", "Y"), StringComparison.Ordinal);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("Gas Mask", StringComparison.Ordinal) || w.Contains("Combat Helmet", StringComparison.Ordinal) || w.Contains("SHRAPNEL", StringComparison.Ordinal));
        Assert.DoesNotContain("\"grenade\"", Principality(("yeoman", ["bolt-action-rifle"])).MatchCheck().ToContentJson("y", "Y"), StringComparison.Ordinal);
        Assert.DoesNotContain("\"negates\"", Principality(("yeoman", ["bolt-action-rifle"])).MatchCheck().ToContentJson("y", "Y"), StringComparison.Ordinal);
    }

    [Fact]
    public void BlastAndScatterArePlayed()
    {
        // Roster stages R4b and R4c (U102, U103): a Grenade Launcher's BLAST 3" on the gun, a Satchel Charge's BLAST 3" and
        // SCATTER on the grenade; neither is named under "plays without", nor its CONSUMABLE.
        var ready = Principality(("yeoman", ["grenade-launcher"]), ("lieutenant", ["bolt-action-rifle", "satchel-charge"])).MatchCheck();
        Assert.True(ready.Ok, string.Join("; ", ready.Refused.Concat(ready.RosterProblems)));
        var models = Sim.Content.Parse(ready.ToContentJson("b", "B")).Single().Models;
        Assert.Equal(models.Select(m => m.Profile), ContentNames.Parse(ready.ToContentJson("b", "B")).Single().Models.Select(m => m.Profile));
        Assert.Equal(3, models[0].Profile.RangedWeaponBlast);
        Assert.Equal(WeaponKeywords.None, models[0].Profile.RangedWeaponKeywords & WeaponKeywords.Scatter);
        var profile = models[1].Profile;
        Assert.Equal(0, profile.RangedWeaponBlast);
        Assert.Equal(3, profile.Grenade!.Blast);
        Assert.Equal(WeaponKeywords.Scatter, profile.Grenade.Keywords & WeaponKeywords.Scatter);
        Assert.Equal(WeaponKeywords.Scatter, profile.Using(AttackKind.Ranged, ModelProfile.GrenadeWeapon).RangedWeaponKeywords & WeaponKeywords.Scatter);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("BLAST", StringComparison.Ordinal) || w.Contains("SCATTER", StringComparison.Ordinal));
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("CONSUMABLE", StringComparison.Ordinal));
    }

    [Fact]
    public void DeadlyIsPlayed()
    {
        // Roster stage R5a (U104): the Reliquary Walker's Catherine Wheel is DEADLY; it is played, not named.
        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction("pilgrims");
        builder.Add("war-prophet");
        builder.Add("reliquary-walker");
        var ready = builder.MatchCheck();
        Assert.True(ready.Ok, string.Join("; ", ready.Refused.Concat(ready.RosterProblems)));
        var profile = Sim.Content.Parse(ready.ToContentJson("p", "P")).Single().Models[1].Profile;
        // Its Bonebreaker Mace is the first Melee Weapon, the Catherine Wheel the second.
        Assert.Equal(WeaponKeywords.None, profile.AttackKeywords(AttackKind.Melee) & WeaponKeywords.Deadly);
        Assert.Equal(WeaponKeywords.Deadly, profile.Using(AttackKind.Melee, 1).AttackKeywords(AttackKind.Melee) & WeaponKeywords.Deadly);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("DEADLY", StringComparison.Ordinal));
    }

    // Roster stage R5b (U106): the model keywords FEAR, NEGATE FEAR, TOUGH, STRONG (NEGATE HEAVY) and LEADER are played.
    [Fact]
    public void ModelKeywordsArePlayedAsTraits()
    {
        var lieutenant = Of("principality", "lieutenant", "pistol");
        var ready = lieutenant.MatchCheck();
        // Roster stage R6a (U117): the faction keyword PRINCIPALITY is played too (Onward Christian Soldiers! looks for it).
        Assert.Equal(ModelTraits.Leader | ModelTraits.Tough | ModelTraits.Principality | ModelTraits.Elite, Loaded(ready).Traits);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("its keywords (ELITE)", StringComparison.Ordinal));
        Assert.Contains("\"traits\"", ready.ToContentJson("p", "P"), StringComparison.Ordinal);

        Assert.Equal(ModelTraits.NegateFear | ModelTraits.Principality | ModelTraits.Elite, Loaded(Of("principality", "trench-cleric", "pistol").MatchCheck()).Traits);
        Assert.Equal(ModelTraits.NegateHeavy | ModelTraits.Principality, Loaded(Of("principality", "mechanized-heavy-infantry").MatchCheck()).Traits);
        var bull = Loaded(Of("sultanate", "brazen-bull").MatchCheck());
        Assert.Equal(ModelTraits.Fear | ModelTraits.Tough | ModelTraits.NegateHeavy | ModelTraits.Artificial, bull.Traits);
        // A model with none writes nothing new (a Sultanate model: its faction keyword plays no rule yet).
        var azeb = Of("sultanate", "azeb").MatchCheck();
        Assert.Equal(ModelTraits.None, Loaded(azeb).Traits);
        Assert.DoesNotContain("traits", azeb.ToContentJson("s", "S"), StringComparison.Ordinal);
    }

    // Roster stage R5b (U106): equipment whose rule is a keyword or dice is played in full; the rest is still refused.
    [Fact]
    public void EquipmentThatGivesKeywordsOrDiceIsPlayed()
    {
        static void Played(MatchReady ready, string piece)
        {
            Assert.Empty(ready.Refused);
            Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains(piece, StringComparison.Ordinal));
        }

        var flag = Of("principality", "yeoman", "troop-flag").MatchCheck();
        Played(flag, "Troop Flag");
        Assert.DoesNotContain(flag.RosterProblems, p => p.Contains("HELD", StringComparison.Ordinal));
        Assert.Equal(ModelTraits.Leader | ModelTraits.Principality, Loaded(flag).Traits);

        var relic = Of("heretics", "heretic-trooper", "unholy-relic").MatchCheck();
        Played(relic, "Unholy Relic");
        Assert.Equal(ModelTraits.Fear | ModelTraits.Heretic, Loaded(relic).Traits);

        var capirote = Of("pilgrims", "trench-pilgrim", "iron-capirote").MatchCheck();
        Played(capirote, "Iron Capirote");
        Assert.Equal((ModelTraits.NegateFear | ModelTraits.Pilgrim, WeaponKeywords.Shrapnel), (Loaded(capirote).Traits, Loaded(capirote).Negates));

        var eyes = Of("cult", "corpse-guard", "compound-eyes-helmet").MatchCheck();
        Played(eyes, "Compound Eyes Helmet");
        Assert.Equal((1, 1, WeaponKeywords.Gas | WeaponKeywords.Shrapnel), (Loaded(eyes).RangedDice, Loaded(eyes).MeleeDice, Loaded(eyes).Negates));

        var abyssinian = RosterBuilder.Shipped();
        abyssinian.ChooseVariant("abyssinian-expedition");
        abyssinian.Select(abyssinian.Add("lieutenant"));
        abyssinian.AddKit("anfarro");
        var crowned = abyssinian.MatchCheck();
        Played(crowned, "Anfarro");
        Assert.Equal((2, 3, ModelTraits.Leader | ModelTraits.Tough | ModelTraits.NegateFear | ModelTraits.Principality | ModelTraits.Elite), (Loaded(crowned).RangedDice, Loaded(crowned).MeleeDice, Loaded(crowned).Traits));

        var monastery = RosterBuilder.Shipped();
        monastery.ChooseFaction("pilgrims");
        monastery.ChooseVariant("mountain-monastery-pilgrimage");
        monastery.Select(monastery.Add("reliquary-walker"));
        monastery.AddKit("sacred-geometry");
        var geometry = monastery.MatchCheck();
        Assert.Empty(geometry.Refused);
        Assert.DoesNotContain(geometry.PlayedWithout, w => w.Contains("Sacred Geometry", StringComparison.Ordinal));
        Assert.Equal(1, Loaded(geometry).RangedDice);

        var cabal = RosterBuilder.Shipped();
        cabal.ChooseFaction("sultanate");
        cabal.ChooseVariant("cabal-of-the-mountain");
        cabal.Select(cabal.Add("azeb"));
        cabal.AddKit("assassins-leaf");
        Played(cabal.MatchCheck(), "Assassin");
        Assert.Equal(ModelTraits.NegateHeavy, Loaded(cabal.MatchCheck()).Traits);

        // The Elixir of Life makes a model TOUGH, but does nothing for an ARTIFICIAL one (it is named).
        var house = RosterBuilder.Shipped();
        house.ChooseFaction("sultanate");
        house.ChooseVariant("house-of-wisdom");
        house.Select(house.Add("azeb"));
        house.AddKit("elixir-of-life");
        Played(house.MatchCheck(), "Elixir");
        Assert.Equal(ModelTraits.Tough, Loaded(house.MatchCheck()).Traits);
        var lion = RosterBuilder.Shipped();
        lion.ChooseFaction("sultanate");
        lion.ChooseVariant("house-of-wisdom");
        lion.Select(lion.Add("alchemical-lion"));
        lion.AddKit("elixir-of-life");
        var artificial = lion.MatchCheck();
        Assert.Empty(artificial.Refused);
        Assert.Contains(artificial.PlayedWithout, w => w.Contains("Elixir of Life (no effect on an ARTIFICIAL model", StringComparison.Ordinal));
        Assert.Equal(ModelTraits.Artificial, Loaded(artificial).Traits);
    }

    // Roster stage R5c (U107): AMMUNITION goes on the one gun that can take it; Holy Smoke, Zealot's Draught and Grovelling
    // Devotees change Injury Rolls.
    [Fact]
    public void AmmunitionIsLoadedIntoItsGun()
    {
        static RosterBuilder Listed(string faction, string? variant, string entry, params string[] kit)
        {
            var b = RosterBuilder.Shipped();
            b.ChooseFaction(faction);
            b.ChooseVariant(variant);
            b.Select(b.Add(entry));
            foreach (var k in kit)
            {
                b.AddKit(k);
            }
            return b;
        }

        // A keyword: the gun gains it; the piece is played, not named.
        var fire = Listed("heretics", null, "heretic-trooper", "bolt-action-rifle", "incendiary-ammunition").MatchCheck();
        Assert.Empty(fire.Refused);
        Assert.DoesNotContain(fire.PlayedWithout, w => w.Contains("Incendiary Ammunition", StringComparison.Ordinal));
        Assert.Equal(WeaponKeywords.Fire, Loaded(fire).RangedWeaponKeywords);
        var piercing = Listed("principality", "hibernian-rangers", "yeoman", "bolt-action-rifle", "armour-piercing-bullets").MatchCheck();
        Assert.Equal(WeaponKeywords.ArmourPiercing, Loaded(piercing).RangedWeaponKeywords);
        var dumDum = Listed("principality", "highland-assault-detachment", "yeoman", "bolt-action-rifle", "dum-dum-bullets").MatchCheck();
        Assert.Equal(WeaponKeywords.Critical, Loaded(dumDum).RangedWeaponKeywords);

        // +1 DICE: Alchemical Ammunition goes on a Jezzail (or an Alaybozan, Halberd-Gun or Siege Jezzail), and on no other gun.
        var jezzail = Listed("sultanate", null, "azeb", "jezzail", "alchemical-ammunition").MatchCheck();
        Assert.Empty(jezzail.Refused);
        Assert.DoesNotContain(jezzail.PlayedWithout, w => w.Contains("Alchemical", StringComparison.Ordinal));
        Assert.Equal(1, Loaded(jezzail).RangedWeaponDice);
        var musket = Listed("sultanate", null, "azeb", "musket", "alchemical-ammunition").MatchCheck();
        Assert.Contains(musket.PlayedWithout, w => w.Contains("Alchemical Ammunition (no ranged weapon it can be used with", StringComparison.Ordinal));
        Assert.Equal(0, Loaded(musket).RangedWeaponDice);

        // Not on a FIRE gun; with two guns that could take it the choice is the player's (U188).
        var flamer = Listed("heretics", null, "heretic-trooper", "flamethrower", "incendiary-ammunition").MatchCheck();
        Assert.Contains(flamer.PlayedWithout, w => w.Contains("no ranged weapon it can be used with", StringComparison.Ordinal));
        var both = Listed("heretics", null, "heretic-trooper", "pistol", "silenced-pistol", "incendiary-ammunition");
        both.Select(both.Add("heretic-priest"));
        both.AddKit("pistol");
        both.AddKit("silenced-pistol");
        both.AddKit("incendiary-ammunition");
        // Rules 1.1 (U188): the gun is the roster's pick, by default the first that can take it; the builder moves it.
        Assert.DoesNotContain(both.MatchCheck().Refused, r => r.Contains("Incendiary", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, both.Ammunition.Single().Choices);
        var firstGun = both.Ammunition.Single().GunName;
        static ModelProfile Priest(RosterBuilder b) => Sim.Content.Parse(b.MatchCheck().ToContentJson("r3", "R3")).Single().Models[1].Profile;
        Assert.Equal(WeaponKeywords.Fire, Priest(both).RangedWeaponKeywords & WeaponKeywords.Fire);
        both.NextAmmoGun(0);
        Assert.NotEqual(firstGun, both.Ammunition.Single().GunName);
        Assert.Equal(WeaponKeywords.None, Priest(both).RangedWeaponKeywords & WeaponKeywords.Fire);
        Assert.Equal(WeaponKeywords.Fire, Priest(both).SecondRangedWeapon!.Keywords & WeaponKeywords.Fire);
        // The pick is saved with the roster and read back.
        var saved = global::Roster.WarbandRoster.Parse(both.Roster.ToJson()).Value!;
        Assert.Single(saved.Models[1].AmmoGuns);
        // With the flamethrower as the other gun, only the pistol can take it.
        var one = Listed("heretics", null, "heretic-priest", "pistol", "flamethrower", "incendiary-ammunition").MatchCheck();
        Assert.Empty(one.Refused);
        var priest = Loaded(one);
        Assert.Equal(WeaponKeywords.Fire, (priest.RangedAlsoMelee ? priest.RangedWeaponKeywords : priest.SecondRangedWeapon!.Keywords) & WeaponKeywords.Fire);
    }

    [Fact]
    public void SmokeDraughtAndDevoteesArePlayed()
    {
        var cleric = RosterBuilder.Shipped();
        cleric.ChooseVariant("prussian-stormtroopers");
        cleric.Select(cleric.Add("trench-cleric"));
        cleric.AddKit("holy-smoke");
        var smoked = cleric.MatchCheck();
        Assert.Empty(smoked.Refused);
        Assert.DoesNotContain(smoked.PlayedWithout, w => w.Contains("Holy Smoke", StringComparison.Ordinal));
        Assert.Equal((-1, ModelTraits.NegateFear | ModelTraits.Principality | ModelTraits.Elite), (Loaded(smoked).InjuryDiceTaken, Loaded(smoked).Traits));
        Assert.Contains("\"injuryDiceTaken\": -1", smoked.ToContentJson("p", "P"), StringComparison.Ordinal);

        var pilgrim = Of("pilgrims", "trench-pilgrim", "zealots-draught").MatchCheck();
        Assert.Equal((-1, ModelTraits.NegateFear | ModelTraits.Pilgrim), (Loaded(pilgrim).InjuryDiceTaken, Loaded(pilgrim).Traits));

        var guard = Of("cult", "corpse-guard", "grovelling-devotee", "grovelling-devotee");
        Assert.DoesNotContain(guard.Check().Problems, p => p.Contains("Devotee", StringComparison.Ordinal));
        var followed = guard.MatchCheck();
        Assert.Empty(followed.Refused);
        Assert.Equal(2, Loaded(followed).MeleeInjuryBonus);
        Assert.Equal(1, Loaded(Of("cult", "corpse-guard", "grovelling-devotee").MatchCheck()).MeleeInjuryBonus);
        Assert.Contains(Of("cult", "corpse-guard", "grovelling-devotee", "grovelling-devotee", "grovelling-devotee").Check().Problems, p => p.Contains("at most 2 Grovelling Devotee", StringComparison.Ordinal));
    }

    // Roster stage R5d (U108): the Crucifix, the Mountaineer Kit, the Musical Instrument and the Cloak of the Mountain.
    [Fact]
    public void RiskyAndCoverBattlekitIsPlayed()
    {
        var task = RosterBuilder.Shipped();
        task.ChooseFaction("principality");
        task.ChooseVariant("pontifical-task-force");
        task.Select(task.Add("lieutenant"));
        task.AddKit("pontiffs-crucifix");
        var blessed = task.MatchCheck();
        Assert.Empty(blessed.Refused);
        Assert.DoesNotContain(blessed.PlayedWithout, w => w.Contains("Crucifix", StringComparison.Ordinal));
        Assert.True(Loaded(blessed).KeepsGoingAfterRisky);
        Assert.Contains("\"keepsGoingAfterRisky\": true", blessed.ToContentJson("p", "P"), StringComparison.Ordinal);

        var officer = Of("sultanate", "yuzbasi", "mountaineer-kit", "musical-instrument", "cloak-of-the-mountain");
        Assert.Empty(officer.Check().Problems);
        var ready = officer.MatchCheck();
        Assert.Empty(ready.Refused);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("Mountaineer", StringComparison.Ordinal) || w.Contains("Musical", StringComparison.Ordinal) || w.Contains("Cloak", StringComparison.Ordinal));
        var profile = Loaded(ready);
        Assert.Equal((false, 1, true, true), (profile.KeepsGoingAfterRisky, profile.ClimbDice, profile.Fanfare, profile.BlendsIn));

        // Without them nothing is written.
        var plain = Of("sultanate", "yuzbasi").MatchCheck().ToContentJson("p", "P");
        foreach (var field in new[] { "keepsGoingAfterRisky", "climbDice", "fanfare", "blendsIn" })
        {
            Assert.DoesNotContain(field, plain, StringComparison.Ordinal);
        }
    }

    // Roster stage R5e (U109): the Urn of the Bitter Ashes and the Sacrificial Lamb.
    [Fact]
    public void UrnAndLambArePlayed()
    {
        var procession = RosterBuilder.Shipped();
        procession.ChooseFaction("cult");
        procession.ChooseVariant("mourning-procession");
        procession.Select(procession.Add("executor"));
        procession.AddKit("standard-armour");
        procession.AddKit("urn-of-the-bitter-ashes");
        var urn = procession.MatchCheck();
        Assert.Empty(urn.Refused);
        Assert.DoesNotContain(urn.PlayedWithout, w => w.Contains("Urn", StringComparison.Ordinal));
        Assert.True(Loaded(urn).SinisterWhispers);
        Assert.Contains("\"sinisterWhispers\": true", urn.ToContentJson("p", "P"), StringComparison.Ordinal);

        var cavalcade = RosterBuilder.Shipped();
        cavalcade.ChooseFaction("pilgrims");
        cavalcade.ChooseVariant("lambsblood-cavalcade");
        cavalcade.Select(cavalcade.Add("trench-pilgrim"));
        cavalcade.AddKit("sacrificial-lamb");
        Assert.DoesNotContain(cavalcade.Check().Problems, p => p.Contains("Sacrificial Lamb", StringComparison.Ordinal));
        var lamb = cavalcade.MatchCheck();
        Assert.Empty(lamb.Refused);
        Assert.DoesNotContain(lamb.PlayedWithout, w => w.Contains("Sacrificial Lamb", StringComparison.Ordinal));
        Assert.True(Loaded(lamb).WardedByBlood);

        var plain = Of("pilgrims", "trench-pilgrim").MatchCheck().ToContentJson("p", "P");
        Assert.DoesNotContain("sinisterWhispers", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("wardedByBlood", plain, StringComparison.Ordinal);
    }

    // Roster stage R5f (U110): a shield's COVER and a Shovel's Dug In.
    [Fact]
    public void CoverFromShieldsAndShovelsIsPlayed()
    {
        var shield = Of("principality", "lieutenant", "machine-armour", "heavy-ballistic-shield").MatchCheck();
        Assert.Empty(shield.Refused);
        Assert.DoesNotContain(shield.PlayedWithout, w => w.Contains("COVER", StringComparison.Ordinal));
        Assert.True(Loaded(shield).HasCover);
        Assert.Contains("\"hasCover\": true", shield.ToContentJson("p", "P"), StringComparison.Ordinal);

        // U111: a model with no other Melee Weapon fights with its Shovel; with one, it is named.
        var digger = Of("principality", "yeoman", "shovel").MatchCheck();
        Assert.Empty(digger.Refused);
        Assert.DoesNotContain(digger.PlayedWithout, w => w.Contains("Shovel", StringComparison.Ordinal));
        Assert.Equal((false, true, true), (Loaded(digger).HasCover, Loaded(digger).DigsIn, Loaded(digger).HasMeleeWeapon));
        Assert.Equal(WeaponKeywords.None, Loaded(digger).MeleeWeaponKeywords);
        var armed = Of("principality", "yeoman", "trench-club", "shovel").MatchCheck();
        Assert.Empty(armed.Refused);
        Assert.Contains("model 1, Yeoman: Shovel used as a 2-handed Melee Weapon (it fights with its other Melee Weapon)", armed.PlayedWithout);
        Assert.True(Loaded(armed).DigsIn);

        // The Bronze Shovel is a Trench Club with its HEAVY (no Charge Bonus) when it is the Melee Weapon.
        var bull = Of("sultanate", "brazen-bull", "bronze-shovel").MatchCheck();
        Assert.Empty(bull.Refused);
        Assert.DoesNotContain(bull.PlayedWithout, w => w.Contains("Bronze Shovel", StringComparison.Ordinal));
        Assert.Equal((true, true), (Loaded(bull).DigsIn, Loaded(bull).HasMeleeWeapon));
        Assert.Equal(WeaponKeywords.Heavy, Loaded(bull).MeleeWeaponKeywords);

        var plain = Of("principality", "yeoman").MatchCheck().ToContentJson("p", "P");
        Assert.DoesNotContain("hasCover", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("digsIn", plain, StringComparison.Ordinal);
    }

    // Roster stage R5g (U112): the Crown of Hellfire and the Damned Pact.
    [Fact]
    public void CrownAndPactArePlayed()
    {
        var crown = Of("court", "hell-knight", "crown-of-hellfire").MatchCheck();
        Assert.True(crown.Refused.Count == 0, string.Join("; ", crown.Refused));
        Assert.DoesNotContain(crown.PlayedWithout, w => w.Contains("Crown", StringComparison.Ordinal));
        Assert.Equal((true, false), (Loaded(crown).BurnsAtActivationEnd, Loaded(crown).BurnsWhenTakenOut));
        Assert.Contains("\"burnsAtActivationEnd\": true", crown.ToContentJson("p", "P"), StringComparison.Ordinal);

        var pact = Of("heretics", "heretic-trooper", "damned-pact").MatchCheck();
        Assert.Empty(pact.Refused);
        Assert.DoesNotContain(pact.PlayedWithout, w => w.Contains("Damned Pact", StringComparison.Ordinal));
        Assert.Equal((false, true), (Loaded(pact).BurnsAtActivationEnd, Loaded(pact).BurnsWhenTakenOut));

        var plain = Of("heretics", "heretic-trooper").MatchCheck().ToContentJson("p", "P");
        Assert.DoesNotContain("burns", plain, StringComparison.Ordinal);
    }

    // Roster stage R5h (U113): a Medi-kit gives the Treat ACTION; Holy Water of Lalibela +1 DICE to it.
    [Fact]
    public void MediKitAndHolyWaterArePlayed()
    {
        var medic = Of("principality", "lieutenant", "medi-kit").MatchCheck();
        Assert.True(medic.Refused.Count == 0, string.Join("; ", medic.Refused));
        Assert.DoesNotContain(medic.PlayedWithout, w => w.Contains("Medi-kit", StringComparison.Ordinal));
        Assert.Equal((true, false), (Loaded(medic).Treats, Loaded(medic).HealingWaters));
        Assert.Contains("\"treats\": true", medic.ToContentJson("p", "P"), StringComparison.Ordinal);

        var abyssinian = RosterBuilder.Shipped();
        abyssinian.ChooseVariant("abyssinian-expedition");
        abyssinian.Select(abyssinian.Add("lieutenant"));
        abyssinian.AddKit("medi-kit");
        abyssinian.AddKit("holy-water-of-lalibela");
        var watered = abyssinian.MatchCheck();
        Assert.True(watered.Refused.Count == 0, string.Join("; ", watered.Refused));
        Assert.DoesNotContain(watered.PlayedWithout, w => w.Contains("Holy Water", StringComparison.Ordinal));
        Assert.Equal((true, true), (Loaded(watered).Treats, Loaded(watered).HealingWaters));

        var plain = Of("principality", "lieutenant").MatchCheck().ToContentJson("p", "P");
        Assert.DoesNotContain("treats", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("healingWaters", plain, StringComparison.Ordinal);
    }

    // Roster stage R5i (U114): Piston Legs give the Grind to Dust ACTION.
    [Fact]
    public void PistonLegsArePlayed()
    {
        var monastery = RosterBuilder.Shipped();
        monastery.ChooseFaction("pilgrims");
        monastery.ChooseVariant("mountain-monastery-pilgrimage");
        monastery.Select(monastery.Add("reliquary-walker"));
        monastery.AddKit("piston-legs");
        var legs = monastery.MatchCheck();
        Assert.True(legs.Refused.Count == 0, string.Join("; ", legs.Refused));
        Assert.DoesNotContain(legs.PlayedWithout, w => w.Contains("Piston Legs", StringComparison.Ordinal));
        Assert.True(Loaded(legs).GrindsToDust);
        Assert.Contains("\"grindsToDust\": true", legs.ToContentJson("p", "P"), StringComparison.Ordinal);
        Assert.DoesNotContain("grindsToDust", Of("pilgrims", "trench-pilgrim").MatchCheck().ToContentJson("p", "P"), StringComparison.Ordinal);
    }

    // Roster stage R5j (U115): the Martyrdom Device upgrade gives the Trigger Martyrdom Device ACTION.
    [Fact]
    public void TheMartyrdomDeviceIsPlayed()
    {
        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction("pilgrims");
        builder.Select(builder.Add("ecclesiastic-prisoner"));
        var plain = builder.MatchCheck();
        Assert.False(Loaded(plain).Martyrdom);
        Assert.DoesNotContain("martyrdom", plain.ToContentJson("p", "P"), StringComparison.Ordinal);
        builder.ToggleUpgrade("martyrdom-device");
        var device = builder.MatchCheck();
        Assert.True(device.Refused.Count == 0, string.Join("; ", device.Refused));
        Assert.DoesNotContain(device.PlayedWithout, w => w.Contains("Martyrdom Device", StringComparison.Ordinal));
        Assert.True(Loaded(device).Martyrdom);
        Assert.Contains("\"martyrdom\": true", device.ToContentJson("p", "P"), StringComparison.Ordinal);
    }

    // Roster stage R5k (U116): a Blessed Icon or an Unholy Trinket is a Talisman, used once per game after a failed Risky roll.
    [Fact]
    public void TalismansArePlayed()
    {
        var icon = Of("pilgrims", "trench-pilgrim", "blessed-icon").MatchCheck();
        Assert.True(icon.Refused.Count == 0, string.Join("; ", icon.Refused));
        Assert.DoesNotContain(icon.PlayedWithout, w => w.Contains("Blessed Icon", StringComparison.Ordinal));
        Assert.Equal(1, Loaded(icon).Talismans);
        Assert.Contains("\"talismans\": 1", icon.ToContentJson("p", "P"), StringComparison.Ordinal);

        var trinket = Of("heretics", "heretic-trooper", "unholy-trinket").MatchCheck();
        Assert.True(trinket.Refused.Count == 0, string.Join("; ", trinket.Refused));
        Assert.DoesNotContain(trinket.PlayedWithout, w => w.Contains("Unholy Trinket", StringComparison.Ordinal));
        Assert.Equal(1, Loaded(trinket).Talismans);

        Assert.DoesNotContain("talismans", Of("pilgrims", "trench-pilgrim").MatchCheck().ToContentJson("p", "P"), StringComparison.Ordinal);
    }

    // Roster stage R6a (U117): New Antioch unit abilities a match plays; the others are still named.
    [Fact]
    public void NewAntiochAbilitiesArePlayed()
    {
        void Played(MatchReady ready, params string[] names)
        {
            Assert.True(ready.Refused.Count == 0, string.Join("; ", ready.Refused));
            Assert.All(names, n => Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains(n, StringComparison.Ordinal)));
        }
        var priest = Of("principality", "blind-marksman", "sniper-rifle").MatchCheck();
        // Roster stage R6b (U118): and its Aim ACTION.
        Played(priest, "Absolute Faith", "Aim ACTION");
        Assert.Equal((true, true), (Loaded(priest).ShotsIgnoreMarkers, Loaded(priest).Aims));
        Assert.Contains("\"aims\": true", priest.ToContentJson("p", "P"), StringComparison.Ordinal);
        Assert.Contains("\"shotsIgnoreMarkers\": true", priest.ToContentJson("p", "P"), StringComparison.Ordinal);

        var medic = Of("principality", "combat-medic").MatchCheck();
        Played(medic, "Expert Medic", "Finish the Fallen");
        Assert.Equal((true, true, true), (Loaded(medic).ExpertMedic, Loaded(medic).FinishesTheFallen, Loaded(medic).Treats));

        var cleric = Of("principality", "trench-cleric", "pistol").MatchCheck();
        Played(cleric, "Onward Christian Soldiers!");
        Assert.True(Loaded(cleric).InspiresFaithful);

        // Assault Drill: the HEAVY of 1 Melee Weapon has no effect, so the Charge Bonus is rolled.
        var trooper = Of("principality", "shock-trooper", "great-hammer-maul").MatchCheck();
        Played(trooper, "Assault Drill", "Shock Charge");
        Assert.Equal((true, WeaponKeywords.None, false), (Loaded(trooper).ExtraChargeDie, Loaded(trooper).MeleeWeaponKeywords & WeaponKeywords.Heavy, Loaded(trooper).NoChargeBonus));
        Assert.True(Loaded(Of("principality", "yeoman", "great-hammer-maul").MatchCheck()).NoChargeBonus);

        // Battlefield Demolition: the same for its Satchel Charge.
        var engineer = Of("principality", "combat-engineer", "pistol", "satchel-charge").MatchCheck();
        Played(engineer, "Battlefield Demolition", "Fortify ACTION");
        Assert.True(Loaded(engineer).Fortifies);
        // The Sultanate's Fortify ACTION too (Warbands p. 85).
        var sapper = Of("sultanate", "sapper").MatchCheck();
        Played(sapper, "Fortify ACTION");
        Assert.Equal((true, false), (Loaded(sapper).Fortifies, Loaded(sapper).Aims));
        Assert.Equal(WeaponKeywords.None, Loaded(engineer).Grenade!.Keywords & WeaponKeywords.Heavy);
        Assert.NotEqual(WeaponKeywords.None, Loaded(Of("principality", "yeoman", "pistol", "satchel-charge").MatchCheck()).Grenade!.Keywords & WeaponKeywords.Heavy);

        var plain = Of("principality", "yeoman", "pistol").MatchCheck().ToContentJson("p", "P");
        Assert.All(new[] { "shotsIgnoreMarkers", "expertMedic", "finishesTheFallen", "extraChargeDie", "inspiresFaithful", "aims", "fortifies" },
            f => Assert.DoesNotContain(f, plain, StringComparison.Ordinal));
    }

    // Roster stage R6c (U119): abilities that change a number, played by name.
    [Fact]
    public void NumberAbilitiesArePlayed()
    {
        ModelProfile Played(string faction, string unit, string ability, params string[] kit)
        {
            var ready = Of(faction, unit, kit).MatchCheck();
            Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains(ability, StringComparison.Ordinal));
            return Loaded(ready);
        }
        Assert.True(Played("cult", "plague-knight", "Undead Fortitude", "trench-club").UndeadFortitude);
        Assert.True(Played("heretics", "night-commando", "Stealth Generator", "pistol").Stealthy);
        Assert.True(Played("heretics", "bombard-witch", "Abiotic Life").AbioticLife);
        var prophet = Played("pilgrims", "war-prophet", "Memento Mori", "trench-club");
        Assert.Equal((true, false), (prophet.MementoMori, prophet.Traits.HasFlag(ModelTraits.Tough)));
        var nun = Played("pilgrims", "stigmatic-nun", "Agile", "trench-club");
        Assert.Equal((true, false), (nun.Agile, nun.SwiftDash));
        Assert.True(Played("pilgrims", "ecclesiastic-prisoner", "Mad Dash", "trench-club").SwiftDash);
        Assert.True(Played("sultanate", "yuzbasi", "Mubarizun", "trench-club").HuntsTheTough);
        Assert.True(Played("sultanate", "janissary", "Mehterân", "trench-club").Mehteran);
        // Rules 1.1 (U137): Forward Positions (the Sapper's) travels as a flag; INFILTRATOR on the entry is a trait.
        Assert.True(Played("sultanate", "sapper", "Forward Positions", "alaybozan").ForwardPositions);
        Assert.True(Loaded(Of("heretics", "night-commando").MatchCheck()).Traits.HasFlag(ModelTraits.Infiltrator));
        // Rules 1.1: the Nailed Cross is the giant's own INNATE equipment, NEGATE FEAR, GAS and SHRAPNEL.
        var giant = Played("pilgrims", "sanctified-giant", "Nailed Cross");
        Assert.True(giant.Negates.HasFlag(WeaponKeywords.Gas) && giant.Negates.HasFlag(WeaponKeywords.Shrapnel));
        Assert.True(giant.Traits.HasFlag(ModelTraits.NegateFear));
        var bull = Of("sultanate", "brazen-bull").MatchCheck();
        Assert.DoesNotContain(bull.PlayedWithout, w => w.Contains("Artificial Life", StringComparison.Ordinal));
        Assert.Equal(-1, Loaded(bull).InjuryDiceTaken);

        var plain = Of("principality", "yeoman", "pistol").MatchCheck().ToContentJson("p", "P");
        Assert.All(new[] { "agile", "swiftDash", "quickToRise", "undeadFortitude", "abioticLife", "stealthy", "huntsTheTough", "counterCharge", "mementoMori" },
            f => Assert.DoesNotContain(f, plain, StringComparison.Ordinal));
    }

    // Roster stage R6d (U120): an ability that fights without a weapon is the attack of a model with no Melee Weapon; with
    // one, it fights with that and the ability's attack is named. Trample and Overwhelming Horde travel as flags.
    [Fact]
    public void AttacksWithoutAWeaponArePlayed()
    {
        var lion = Of("sultanate", "alchemical-lion").MatchCheck();
        Assert.DoesNotContain(lion.PlayedWithout, w => w.Contains("Teeth and Claws", StringComparison.Ordinal));
        var lionProfile = Loaded(lion);
        Assert.Equal((true, 0, 0, 1), (lionProfile.HasMeleeWeapon, lionProfile.MeleeInjuryModifier, lionProfile.MeleeWeaponDice, lionProfile.MeleeAttacksWith(0)));

        var lord = Loaded(Of("cult", "bloated-lord").MatchCheck());
        Assert.Equal((true, 2), (lord.HasMeleeWeapon, lord.MeleeWeaponCleave));
        var armedLord = Of("cult", "bloated-lord", "trench-club").MatchCheck();
        Assert.Contains(armedLord.PlayedWithout, w => w.Contains("Crushing Blows's attack without a weapon (it fights with its Melee Weapon)", StringComparison.Ordinal));
        Assert.Equal(1, Loaded(armedLord).MeleeAttacksWith(0));

        var thrall = Loaded(Of("cult", "plague-thrall").MatchCheck());
        Assert.Equal((true, true), (thrall.HasMeleeWeapon, thrall.Horde));
        Assert.False(Loaded(Of("cult", "plague-thrall", "trench-club").MatchCheck()).Horde);

        Assert.Equal(-1, Loaded(Of("pilgrims", "ecclesiastic-prisoner").MatchCheck()).MeleeWeaponDice);

        var amalgam = Loaded(Of("cult", "amalgam").MatchCheck());
        Assert.Equal((true, -2), (amalgam.Tramples, amalgam.InjuryDiceTaken));
        Assert.True(Loaded(Of("sultanate", "brazen-bull").MatchCheck()).Tramples);

        // U235: oval bases are played as they are.
        Assert.DoesNotContain(Of("cult", "plague-hound").MatchCheck().PlayedWithout, r => r.Contains("oval", StringComparison.Ordinal));
        Assert.DoesNotContain(Of("court", "pit-locust").MatchCheck().PlayedWithout, r => r.Contains("oval", StringComparison.Ordinal));

        var plain = Of("principality", "yeoman", "pistol").MatchCheck().ToContentJson("p", "P");
        Assert.DoesNotContain("tramples", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("horde", plain, StringComparison.Ordinal);
    }

    // Roster stage R6e (U121): Enforced Orthodoxy and Laying on of Hands, played by name.
    [Fact]
    public void HelpingActionsArePlayed()
    {
        var castigator = Of("pilgrims", "castigator", "trench-club").MatchCheck();
        Assert.DoesNotContain(castigator.PlayedWithout, w => w.Contains("Enforced Orthodoxy", StringComparison.Ordinal));
        Assert.True(Loaded(castigator).EnforcesOrthodoxy);
        var prophet = Of("pilgrims", "war-prophet", "trench-club").MatchCheck();
        Assert.DoesNotContain(prophet.PlayedWithout, w => w.Contains("Laying on of Hands", StringComparison.Ordinal));
        Assert.True(Loaded(prophet).LaysOnHands);
        var plain = Of("principality", "yeoman", "pistol").MatchCheck().ToContentJson("p", "P");
        Assert.DoesNotContain("enforcesOrthodoxy", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("laysOnHands", plain, StringComparison.Ordinal);
    }

    // Roster stage R6f (U122): the upgrades the engine plays: Legionnaire, Zealot Strength (and a Trench Pilgrim's 32 mm
    // base), Janissary Veteran, Fearsome and Kavass; the others are still named.
    [Fact]
    public void UpgradesArePlayed()
    {
        ModelProfile With(string faction, string? variant, string entry, string upgrade, params string[] kit)
        {
            var builder = RosterBuilder.Shipped();
            builder.ChooseFaction(faction);
            builder.ChooseVariant(variant);
            builder.Select(builder.Add(entry));
            foreach (var k in kit)
            {
                builder.AddKit(k);
            }
            builder.ToggleUpgrade(upgrade);
            Assert.Equal([upgrade], builder.Roster.Models.Single().Upgrades);
            var ready = builder.MatchCheck();
            Assert.True(ready.Refused.Count == 0, string.Join("; ", ready.Refused));
            Assert.DoesNotContain(ready.PlayedWithout, w => w.EndsWith(": " + UpgradeName(faction, upgrade), StringComparison.Ordinal) || w.Contains(UpgradeName(faction, upgrade) + "'s keywords", StringComparison.Ordinal));
            return Loaded(ready);
        }
        static string UpgradeName(string faction, string id) => id switch
        {
            "legionnaire-ranged" => "Legionnaire (Ranged +1)",
            "legionnaire-melee" => "Legionnaire (Melee +1)",
            "zealot-strength" => "Zealot Strength",
            "janissary-veteran" or "silahdar-veteran" => "Janissary Veteran",
            "cleave" => "CLEAVE 2",
            "fear" => "Fearsome",
            "trench-mole" => "Trench Mole",
            "forward-position" => "Forward Position",
            "unseen-advance" => "Unseen Advance",
            _ => "Kavass",
        };
        var plainTrooper = Loaded(Of("heretics", "heretic-trooper", "trench-club").MatchCheck());
        Assert.Equal(plainTrooper.RangedDice + 1, With("heretics", null, "heretic-trooper", "legionnaire-ranged", "trench-club").RangedDice);
        Assert.Equal(plainTrooper.MeleeDice + 1, With("heretics", null, "heretic-trooper", "legionnaire-melee", "trench-club").MeleeDice);
        var castigator = With("pilgrims", null, "castigator", "zealot-strength", "trench-club");
        Assert.True(castigator.Traits.HasFlag(ModelTraits.NegateHeavy));
        var pilgrim = With("pilgrims", null, "trench-pilgrim", "zealot-strength", "trench-club");
        Assert.Equal(Loaded(Of("pilgrims", "castigator", "trench-club").MatchCheck()).BaseRadius, pilgrim.BaseRadius);
        var veteran = With("sultanate", null, "yuzbasi", "janissary-veteran", "trench-club");
        // Rules 1.1 (U135): the Yuzbasi is always STRONG and the upgrade gives Mehteran, no longer Counter-Charge.
        Assert.Equal((false, true, true), (veteran.CounterCharge, veteran.Mehteran, veteran.Traits.HasFlag(ModelTraits.NegateHeavy)));
        Assert.True(Loaded(Of("sultanate", "yuzbasi", "trench-club").MatchCheck()).Traits.HasFlag(ModelTraits.NegateHeavy));
        var silahdar = With("sultanate", "wall-garrison", "silahdar", "silahdar-veteran", "trench-club");
        Assert.Equal((true, false), (silahdar.CounterCharge, silahdar.Mehteran));
        Assert.True(Loaded(Of("sultanate", "janissary", "trench-club").MatchCheck()).Mehteran);
        Assert.Equal(2, With("sultanate", null, "alchemical-lion", "cleave").MeleeWeaponCleave);
        Assert.True(With("sultanate", null, "alchemical-lion", "fear").Traits.HasFlag(ModelTraits.Fear));
        Assert.Equal(0, With("sultanate", "house-of-wisdom", "azeb", "kavass", "trench-club").MeleeDice);
        // Rules 1.1 (U137): upgrades that give INFILTRATOR are played through the keyword.
        Assert.True(With("principality", null, "yeoman", "trench-mole", "pistol").Traits.HasFlag(ModelTraits.Infiltrator));
        var unseen = With("heretics", "naval-raiders", "heretic-trooper", "unseen-advance", "trench-club");
        Assert.True(unseen.Traits.HasFlag(ModelTraits.Infiltrator), unseen.Traits.ToString());
        Assert.False(plainTrooper.Traits.HasFlag(ModelTraits.Infiltrator));
        // An upgrade the engine does not play (SKIRMISHER) is still named.
        var fianna = RosterBuilder.Shipped();
        fianna.ChooseFaction("principality");
        fianna.ChooseVariant("hibernian-rangers");
        fianna.Select(fianna.Add("shock-trooper"));
        fianna.ToggleUpgrade("fianna");
        Assert.Equal(["fianna"], fianna.Roster.Models.Single().Upgrades);
        Assert.Contains(fianna.MatchCheck().PlayedWithout, w => w.Contains("Fianna", StringComparison.Ordinal));
    }

    // Rules 1.1 roster changes the engine plays or refuses.
    [Fact]
    public void RulesOnePointOneKitIsPlayedOrNamed()
    {
        // Living Battering Ram (U139) and Absorb (U141) travel as flags.
        Assert.True(Loaded(Of("sultanate", "brazen-bull").MatchCheck()).BatteringRam);
        var amalgam = Of("cult", "amalgam").MatchCheck();
        Assert.True(Loaded(amalgam).Absorbs);
        Assert.DoesNotContain(amalgam.PlayedWithout, w => w.Contains("Absorb", StringComparison.Ordinal));
        // Bodyguard (U142) and Time Slip (U143) travel as flags.
        var giant = Of("pilgrims", "sanctified-giant").MatchCheck();
        Assert.True(Loaded(giant).Guards);
        Assert.DoesNotContain(giant.PlayedWithout, w => w.Contains("Bodyguard", StringComparison.Ordinal));
        Assert.True(Loaded(Of("cult", "corpse-guard").MatchCheck()).Guards);
        var assassin = Of("sultanate", "assassin", "pistol").MatchCheck();
        Assert.True(Loaded(assassin).TimeSlip);
        Assert.DoesNotContain(assassin.PlayedWithout, w => w.Contains("Time Slip", StringComparison.Ordinal));
        // Temporal Assassin (U149), Puppet Master (U147) and Loudspeakers (U148) travel as flags.
        Assert.True(Loaded(assassin).TemporalAssassin);
        Assert.DoesNotContain(assassin.PlayedWithout, w => w.Contains("Temporal", StringComparison.Ordinal));
        var priest = Of("heretics", "heretic-priest", "executioners-axe").MatchCheck();
        Assert.True(Loaded(priest).PuppetMaster);
        Assert.DoesNotContain(priest.PlayedWithout, w => w.Contains("Puppet", StringComparison.Ordinal));
        var prophet = Of("pilgrims", "war-prophet").MatchCheck();
        Assert.True(Loaded(prophet).Loudspeakers);
        Assert.DoesNotContain(prophet.PlayedWithout, w => w.Contains("Loudspeakers", StringComparison.Ordinal));
        // INFECTION MARKERS (U144): the Fly Herald's attack without a weapon infects; the Fly Lord and Parasite Host travel
        // as flags. BLESSING MARKERS (U145): a model worth 150 ducats or more is Valuable.
        var herald = Of("cult", "fly-herald").MatchCheck();
        Assert.True(Loaded(herald).MeleeWeaponKeywords.HasFlag(WeaponKeywords.Infection) && Loaded(herald).Proboscis);
        Assert.True(Loaded(Of("cult", "bloated-lord").MatchCheck()).FlyLord);
        Assert.True(Loaded(Of("cult", "corpse-guard").MatchCheck()).ParasiteHost);
        Assert.False(Loaded(Of("pilgrims", "sanctified-giant").MatchCheck()).Valuable);
        Assert.True(Loaded(Of("pilgrims", "sanctified-giant", "anti-tank-hammer", "reinforced-armour").MatchCheck()).Valuable);
        // Set Mine and Defuse Mine (U146) travel as flags, NEGATE MINED as a trait.
        foreach (var (faction, unit) in new[] { ("principality", "combat-engineer"), ("sultanate", "sapper") })
        {
            var check = Of(faction, unit).MatchCheck();
            var miner = Loaded(check);
            Assert.True(miner.SetsMines && miner.Defuses && miner.Traits.HasFlag(ModelTraits.NegateMined), unit);
            Assert.DoesNotContain(check.PlayedWithout, w => w.Contains("Mine", StringComparison.Ordinal));
        }
        Assert.False(Loaded(Of("principality", "yeoman", "pistol").MatchCheck()).Valuable);
        // Mastery of the Elements (U140): the Alchemist needs its element; then every weapon has it.
        var alchemist = Of("sultanate", "alchemist", "pistol", "trench-club");
        Assert.Contains(alchemist.MatchCheck().Refused, r => r.Contains("Mastery of the Elements", StringComparison.Ordinal));
        alchemist.ToggleUpgrade("mastery-gas");
        var gas = alchemist.MatchCheck();
        Assert.Empty(gas.Refused);
        Assert.True(Loaded(gas).RangedWeaponKeywords.HasFlag(WeaponKeywords.Gas) && Loaded(gas).MeleeWeaponKeywords.HasFlag(WeaponKeywords.Gas));
        // U157: the Elemental Change ACTION is played: the element and the weapons Mastery gave it to (pistol 1 and 2 as its
        // melee use, club 8 as the second melee weapon).
        Assert.DoesNotContain(gas.PlayedWithout, w => w.Contains("Elemental Change", StringComparison.Ordinal));
        Assert.True(Loaded(gas).ElementalChange);
        Assert.Equal((WeaponKeywords.Gas, 11), (Loaded(gas).Element, Loaded(gas).ElementSlots));
        alchemist.ToggleUpgrade("mastery-fire");
        Assert.False(alchemist.MatchCheck().Ok);

        // U158: a Night Commando's Abyssal Claws are played (its first Melee Weapon), not named as played without.
        var commando = Of("heretics", "night-commando", "abyssal-claws").MatchCheck();
        Assert.Empty(commando.Refused);
        Assert.True(Loaded(commando).AbyssalClaws);
        Assert.DoesNotContain(commando.PlayedWithout, w => w.Contains("Abyssal Claws's own rule", StringComparison.Ordinal));
        // U246: after a free strike too.
        Assert.True(Loaded(commando).Gear.HasFlag(Gear.ClawsStrike));
        Assert.DoesNotContain(commando.PlayedWithout, w => w.Contains("free strike", StringComparison.Ordinal));

        // U154: Alchemical Fire is played: its bearer's FIRE is not stopped by NEGATE FIRE.
        var burning = Of("sultanate", "alchemist", "pistol", "trench-club", "alchemical-fire");
        burning.ToggleUpgrade("mastery-fire");
        var fire = burning.MatchCheck();
        Assert.Empty(fire.Refused);
        Assert.True(Loaded(fire).AlchemicalFire);

        // Corrosive Ammunition gives its one gun ARMOUR PIERCING.
        var sapper = Of("sultanate", "sapper", "alaybozan", "corrosive-ammunition").MatchCheck();
        Assert.Empty(sapper.Refused);
        Assert.True(Loaded(sapper).RangedWeaponKeywords.HasFlag(WeaponKeywords.ArmourPiercing));
        // The Swarm Host strain flies (U202).
        var thrall = Of("cult", "plague-thrall");
        thrall.ToggleUpgrade("swarm-host");
        Assert.Empty(thrall.MatchCheck().Refused);
        Assert.True(Loaded(thrall.MatchCheck()).Perks.HasFlag(Perks.Flying));
        // U162: a Minehelm is played on a Martyrdom Device's bearer, and its Melee Attacks lose Feeble Flailing's -1 DICE.
        var prisoner = Of("pilgrims", "ecclesiastic-prisoner", "minehelm");
        prisoner.ToggleUpgrade("martyrdom-device");
        var helmed = prisoner.MatchCheck();
        Assert.Empty(helmed.Refused);
        Assert.True(Loaded(helmed) is { Minehelm: true, Martyrdom: true, MeleeWeaponDice: 0 });
        // U163: an Al-inbiq Kit gives the Mend ACTION; ARTIFICIAL is a keyword the match knows.
        var mender = Of("sultanate", "alchemist", "pistol", "trench-club", "al-inbiq-kit");
        mender.ToggleUpgrade("mastery-fire");
        var mending = mender.MatchCheck();
        Assert.Empty(mending.Refused);
        Assert.True(Loaded(mending).Mends);
        Assert.True(Loaded(Of("sultanate", "alchemical-lion").MatchCheck()).Traits.HasFlag(ModelTraits.Artificial));
        // Infernal Challenge is +1 INJURY DICE against TOUGH, and a Sorcerer may buy LEADER.
        var knight = Of("court", "hell-knight", "trench-club");
        knight.ToggleUpgrade("infernal-challenge");
        Assert.True(Loaded(knight.MatchCheck()).HuntsTheTough);
        var sorcerer = Of("court", "sorcerer", "trench-club");
        sorcerer.ToggleUpgrade("leader");
        Assert.DoesNotContain(sorcerer.MatchCheck().PlayedWithout, w => w.Contains("LEADER", StringComparison.Ordinal));
        // The Pit Locust's renamed stingers are still its attack.
        Assert.DoesNotContain(Of("court", "pit-locust").MatchCheck().PlayedWithout, w => w.Contains("Insectile Stingers", StringComparison.Ordinal));
    }

    // Rules 1.1 (U150, U151): the Court's SIN MARKER abilities and the four built spells are played.
    // Mercenaries (U168): hired with Glory, fixed kit, armour in the profile; each is played in a match.
    [Theory]
    [InlineData("principality", "combat-biologist")]
    [InlineData("principality", "anti-tank-hunter")]
    [InlineData("pilgrims", "ammunition-monk")]
    [InlineData("pilgrims", "observer")]
    [InlineData("pilgrims", "battlefield-sister")]
    [InlineData("pilgrims", "witchburner")]
    [InlineData("heretics", "goetic-warlock")]
    [InlineData("cult", "sin-eater")]
    [InlineData("court", "scripture-guardian", "great-hammer-maul")]
    [InlineData("principality", "mamluk-faris-greatsword")]
    [InlineData("sultanate", "mamluk-faris-polearm")]
    [InlineData("sultanate", "mamluk-faris-pistol")]
    public void AMercenaryIsPlayed(string faction, string merc, params string[] kit)
    {
        var builder = Of(faction, merc, kit);
        var ready = builder.MatchCheck();
        Assert.True(ready.Refused.Count == 0, string.Join("; ", ready.Refused));
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("MERCENARY", StringComparison.Ordinal));
        var profile = Loaded(ready);
        Assert.True(profile.BaseRadius.Thousandths > 0);
    }

    [Fact]
    public void MercenaryFistsAndClawsAreItsMeleeWeapon()
    {
        var hunter = Loaded(Of("pilgrims", "anti-tank-hunter").MatchCheck());
        Assert.True(hunter.HasMeleeWeapon);
        Assert.Equal(2, hunter.MeleeWeaponCleave);
        var warlock = Loaded(Of("court", "goetic-warlock").MatchCheck());
        Assert.True(warlock.MeleeWeaponKeywords.HasFlag(WeaponKeywords.Critical));
    }

    // U171: a model carries its Cost into the match (entry, special price and armoury kit), in ducats and in Glory.
    [Fact]
    public void AModelCarriesItsCostIntoTheMatch()
    {
        var yeoman = Loaded(Of("principality", "yeoman", "bolt-action-rifle", "standard-armour", "combat-helmet").MatchCheck());
        Assert.Equal(30 + 5 + 15 + 5, yeoman.CostDucats);
        Assert.Equal(0, yeoman.CostGlory);
        var faris = Loaded(Of("principality", "mamluk-faris-greatsword").MatchCheck());
        Assert.Equal(0, faris.CostDucats);
        Assert.Equal(4, faris.CostGlory);
    }

    // U168: the Mamluk Faris, one model in three loadouts: its Greatsword without HEAVY, its Jezzail with ASSAULT,
    // Armour -3 with the shield.
    [Fact]
    public void TheMamlukFarisLoadoutsArePlayed()
    {
        var great = Loaded(Of("principality", "mamluk-faris-greatsword").MatchCheck());
        Assert.False(great.MeleeWeaponKeywords.HasFlag(WeaponKeywords.Heavy));
        Assert.True(great.MeleeWeaponKeywords.HasFlag(WeaponKeywords.Critical));
        Assert.True(great.RangedWeaponKeywords.HasFlag(WeaponKeywords.Assault));
        var shield = Loaded(Of("sultanate", "mamluk-faris-polearm").MatchCheck());
        Assert.True(shield.MeleeWeaponKeywords.HasFlag(WeaponKeywords.Block));
        Assert.Equal(great.Armour - 1, shield.Armour);
    }

    [Fact]
    public void TheCourtsSinAndSpellsArePlayed()
    {
        var praetor = Of("court", "praetor", "trench-club");
        praetor.ToggleUpgrade("black-heart");
        praetor.ToggleUpgrade("raining-blood");
        var ready = praetor.MatchCheck();
        var loaded = Loaded(ready);
        Assert.True(loaded.MortalSuffering && loaded.BeaconOfCorruption && loaded.BlackHeart && loaded.RainingBlood);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("Beacon of Corruption", StringComparison.Ordinal) || w.Contains("Black Heart", StringComparison.Ordinal) || w.Contains("Raining Blood", StringComparison.Ordinal));
        Assert.True(Loaded(Of("court", "sorcerer", "trench-club").MatchCheck()).BurningInferno);
        Assert.True(Loaded(Of("court", "hell-knight", "trench-club").MatchCheck()).BloodMagic);
        // Rules 1.1 (U152, U153): Blessing of the Serpent Moon and Slavemaster as bought; the Chain Fiend is commanded.
        var sorcerer = Of("court", "sorcerer", "trench-club");
        sorcerer.ToggleUpgrade("blessing-of-the-serpent-moon");
        sorcerer.ToggleUpgrade("slavemaster");
        var sorcererReady = sorcerer.MatchCheck();
        Assert.True(Loaded(sorcererReady) is { SerpentMoon: true, Slavemaster: true });
        Assert.DoesNotContain(sorcererReady.PlayedWithout, w => w.Contains("Serpent Moon", StringComparison.Ordinal) || w.Contains("Slavemaster", StringComparison.Ordinal));
        Assert.False(Loaded(Of("court", "sorcerer", "trench-club").MatchCheck()) is { SerpentMoon: true } or { Slavemaster: true });
        Assert.True(Loaded(Of("court", "chain-fiend", "trench-club").MatchCheck()).ChainFiend);
        // Rules 1.1 (U155, U159, U161): the Shadow Hunter's three spells are played.
        var hunter = Of("court", "shadow-hunter").MatchCheck();
        Assert.True(Loaded(hunter) is { ShadowWalker: true, OracleCloak: true, LeftHandPath: true });
        Assert.DoesNotContain(hunter.PlayedWithout, w => w.Contains("Shadow-walker", StringComparison.Ordinal) || w.Contains("Oracle Beast Cloak", StringComparison.Ordinal)
            || w.Contains("Left-Hand Path", StringComparison.Ordinal));
        // Rules 1.1 (U160): the Brazen Bull's Flame Cannon is its first ranged weapon, and its line is played.
        var bull = Of("sultanate", "brazen-bull", "flame-cannon").MatchCheck();
        Assert.Equal(1, Loaded(bull).FlameWeapon);
        Assert.DoesNotContain(bull.PlayedWithout, w => w.Contains("Flame Cannon", StringComparison.Ordinal) && w.Contains("line", StringComparison.Ordinal));
        // Rules 1.1 (U156): a Plague Thrall's Bursting Gut is played.
        var thrall = Of("cult", "plague-thrall");
        thrall.ToggleUpgrade("bursting-gut");
        var gut = thrall.MatchCheck();
        Assert.True(Loaded(gut).BurstingGut);
        Assert.DoesNotContain(gut.PlayedWithout, w => w.Contains("Bursting Gut", StringComparison.Ordinal));
        // A model of another faction has no Mortal Suffering.
        Assert.False(Loaded(Of("principality", "lieutenant", "pistol").MatchCheck()).MortalSuffering);
    }

    // Rules 1.1 Field Shrine (U189): played, and no longer named as played without.
    [Fact]
    public void AFieldShrineIsPlayed()
    {
        var ready = Of("pilgrims", "war-prophet", "trench-club", "field-shrine").MatchCheck();
        Assert.Empty(ready.Refused);
        Assert.True(Loaded(ready).FieldShrine);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("Field Shrine", StringComparison.Ordinal));
    }

    // Rules 1.1 Court variant powers (U180-U187, U220) are played by name in a match.
    [Fact]
    public void TheCourtsVariantPowersArePlayed()
    {
        static MatchReady Variant(string variant, string entry, params string[] upgrades)
        {
            var builder = RosterBuilder.Shipped();
            builder.ChooseFaction("court");
            builder.ChooseVariant(variant);
            builder.Select(builder.Add(entry));
            builder.AddKit("trench-club");
            foreach (var u in upgrades)
            {
                builder.ToggleUpgrade(u);
            }
            return builder.MatchCheck();
        }
        var pride = Variant("dedicated-to-pride", "sorcerer", "too-proud-to-fall", "light-of-samael");
        Assert.True(Loaded(pride) is { TooProud: true, LightOfSamael: true });
        var greed = Variant("dedicated-to-greed", "hell-knight", "body-of-gold");
        Assert.True(Loaded(greed).Traits.HasFlag(ModelTraits.Golem) && Loaded(greed).Traits.HasFlag(ModelTraits.NegateFear) && !Loaded(greed).Traits.HasFlag(ModelTraits.Tough));
        var wrath = Variant("dedicated-to-wrath", "hell-knight", "charge-of-hatred");
        Assert.True(Loaded(wrath).ChargeOfHatred);
        var sloth = Variant("dedicated-to-sloth", "hell-knight", "charm-of-acedia", "daemonium-meridianum");
        Assert.True(Loaded(sloth) is { CharmOfAcedia: true, Daemonium: true });
        var lust = Variant("dedicated-to-lust", "sorcerer", "call-of-the-flesh", "forbidden-pleasures");
        Assert.True(Loaded(lust) is { CallOfTheFlesh: true, ForbiddenPleasures: true });
        foreach (var ready in new[] { pride, greed, wrath, sloth, lust })
        {
            Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("Too Proud", StringComparison.Ordinal) || w.Contains("Samael", StringComparison.Ordinal)
                || w.Contains("Body of Gold", StringComparison.Ordinal) || w.Contains("Hatred", StringComparison.Ordinal) || w.Contains("Acedia", StringComparison.Ordinal)
                || w.Contains("Daemonium", StringComparison.Ordinal) || w.Contains("Call of the Flesh", StringComparison.Ordinal) || w.Contains("Forbidden", StringComparison.Ordinal));
        }
        var glutton = Variant("dedicated-to-gluttony", "hell-knight", "uncaring-gluttony");
        Assert.True(Loaded(glutton).Perks.HasFlag(Perks.Gluttonous));
        Assert.DoesNotContain(glutton.PlayedWithout, w => w.Contains("Uncaring Gluttony", StringComparison.Ordinal));
    }

    // Rules 1.1 (U220): what a model is without each piece of the Equipment it was given goes with it to the match.
    [Fact]
    public void AModelCarriesWhatItIsWithoutItsEquipment()
    {
        var medic = Loaded(Principality(("lieutenant", ["bolt-action-rifle", "medi-kit", "gas-mask", "standard-armour"])).MatchCheck());
        Assert.Equal(["gas-mask", "medi-kit"], medic.KitPieces().Select(k => k.Id).Order());
        var bare = medic.KitPieces().First(k => k.Id == "medi-kit").Without;
        Assert.True(medic.Treats && !bare.Treats);
        Assert.True(bare.Negates == medic.Negates && bare.Armour == medic.Armour && bare.RangedRange == medic.RangedRange && bare.CostDucats == medic.CostDucats);
        Assert.Null(bare.Kit);
    }

    // HELD (p. 55): a Troop Flag takes a hand, so the model carries one 1-handed weapon or a shield.
    [Fact]
    public void HeldKitLeavesOneHand()
    {
        Assert.DoesNotContain(Of("principality", "lieutenant", "pistol", "troop-flag").Check().Problems, p => p.Contains("HELD", StringComparison.Ordinal));
        Assert.Contains(Of("principality", "lieutenant", "pistol", "sword-axe", "troop-flag").Check().Problems, p => p.Contains("(HELD) it can carry only one 1-handed weapon or a shield", StringComparison.Ordinal));
        Assert.Contains(Of("principality", "yeoman", "bolt-action-rifle", "troop-flag").Check().Problems, p => p.Contains("(HELD)", StringComparison.Ordinal));
    }

    [Fact]
    public void ASecondGrenadeAndGrenadesWithoutRangedAreRefused()
    {
        var two = Principality(("lieutenant", ["frag-grenades", "incendiary-grenades"])).MatchCheck();
        Assert.Contains(two.Refused, r => r.Contains("Incendiary Grenades (a model carries one type of grenade, p. 69)", StringComparison.Ordinal));

        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction("cult");
        var vocabulary = KeywordVocabulary.Parse(ContentNames.Read("roster/keywords.json")).Value!;
        var catalogue = Catalogue.Parse(ContentNames.Read("roster/catalogue.json"), vocabulary).Value!;
        var thrower = builder.Roster with { Models = [new RosterModel("plague-thrall", null, ["frag-grenades"], [])] };
        Assert.Contains(MatchReadiness.Check(thrower, builder.Faction, catalogue).Refused, r => r.Contains("it may not throw grenades", StringComparison.Ordinal));

        // A Plague Thrall's NEGATE GAS and (roster stage R5b) its FEAR are played, and (R6a) its CULT tag.
        var thrall = MatchReadiness.Check(builder.Roster with { Models = [new RosterModel("plague-thrall", null, [], [])] }, builder.Faction, catalogue);
        var thrallProfile = Sim.Content.Parse(thrall.ToContentJson("t", "T")).Single().Models[0].Profile;
        Assert.Equal((WeaponKeywords.Gas, ModelTraits.Fear | ModelTraits.Cult), (thrallProfile.Negates, thrallProfile.Traits));
        Assert.DoesNotContain(thrall.PlayedWithout, w => w.Contains("its keywords", StringComparison.Ordinal));
    }

    [Fact]
    public void DemonicIsNegateFireAndAPiecesOwnRuleIsNamed()
    {
        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction("court");
        builder.Add("praetor");
        var ready = builder.MatchCheck();
        Assert.Equal(WeaponKeywords.Fire, Sim.Content.Parse(ready.ToContentJson("c", "C")).Single().Models[0].Profile.Negates);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("DEMONIC", StringComparison.Ordinal));

        // Incendiary Grenades: FIRE is played, and so is its own rule (a Critical gives IGNORE ARMOUR, p. 78; U200).
        var fire = Principality(("lieutenant", ["incendiary-grenades"])).MatchCheck();
        Assert.True(fire.Ok, string.Join("; ", fire.Refused.Concat(fire.RosterProblems)));
        Assert.Equal(WeaponKeywords.Fire, Sim.Content.Parse(fire.ToContentJson("f", "F")).Single().Models[0].Profile.Grenade!.Keywords & WeaponKeywords.Fire);
        Assert.DoesNotContain(fire.PlayedWithout, w => w.Contains("Incendiary Grenades", StringComparison.Ordinal));
        var medic = Principality(("lieutenant", ["bolt-action-rifle", "binoculars"])).MatchCheck();
        Assert.Empty(medic.Refused);
        Assert.True(Loaded(medic).Perks.HasFlag(Perks.Watchful));
        // A piece's own rule the engine does not play is named.
        Assert.Contains(Of("sultanate", "yuzbasi", "masterwork-jezzail").MatchCheck().PlayedWithout, w => w.Contains("Masterwork Jezzail's own rule", StringComparison.Ordinal));
    }

    // Rules 1.1 (U204): battlekit that was refused is played, through a perk or an ACTION of its own.
    [Theory]
    [InlineData("heretics", "heretic-priest", "wind-amulet", Perks.None, Rites.WindAmulet)]
    [InlineData("heretics", "heretic-priest", "golden-calf-altar", Perks.AltarBearer, Rites.PlaceAltar)]
    [InlineData("heretics", "heretic-priest", "smokescreen", Perks.Smokescreen, Rites.None)]
    [InlineData("heretics", "heretic-priest", "book-of-battle-prayers", Perks.NoDash, Rites.SpeakBlessing)]
    [InlineData("heretics", "heretic-priest", "homunculus-bird", Perks.BirdWarded, Rites.None)]
    [InlineData("heretics", "heretic-priest", "standard-of-greed", Perks.HoldsDown, Rites.None)]
    [InlineData("heretics", "heretic-priest", "great-banner-of-the-principality", Perks.GreatBanner, Rites.None)]
    [InlineData("pilgrims", "war-prophet", "holy-diesel-engine", Perks.None, Rites.DieselEngine)]
    [InlineData("pilgrims", "war-prophet", "wrathful-cherub-face", Perks.CherubFace, Rites.None)]
    [InlineData("sultanate", "yuzbasi", "banner-of-desert-wind", Perks.DesertWind, Rites.None)]
    public void BattlekitIsPlayedInAMatch(string faction, string entry, string kit, Perks perk, Rites rites)
    {
        var ready = Of(faction, entry, kit).MatchCheck();
        Assert.Empty(ready.Refused);
        var profile = Loaded(ready);
        Assert.Equal(perk, profile.Perks & perk);
        Assert.Equal(rites, profile.Rites);
        var json = ready.ToContentJson("k", "K");
        Assert.Equal(profile, ContentNames.Parse(json).Single().Models[0].Profile);
    }

    // Rules 1.1 (U208 on): what plays as Gear is no longer named as played without, and travels with the warband.
    [Theory]
    [InlineData("heretics", "heretic-priest", "homunculus-bird", Gear.BirdHeld)]
    [InlineData("heretics", "heretic-priest", "standard-of-greed", Gear.GreedFells)]
    public void GearIsPlayedInAMatch(string faction, string entry, string kit, Gear gear)
    {
        var ready = Of(faction, entry, kit).MatchCheck();
        Assert.Empty(ready.Refused);
        Assert.Equal(gear, Loaded(ready).Gear & gear);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains(RosterBuilder.Shipped().Catalogue.Find(kit)!.Name, StringComparison.OrdinalIgnoreCase));
    }

    // Rules 1.1 (U207): weapons whose own rule was named as played without.
    [Theory]
    [InlineData("pilgrims", "castigator", "punt-gun", WeaponKeywords.Overcharges, Rites.Overdrive)]
    [InlineData("pilgrims", "castigator", "autocannon", WeaponKeywords.FullAuto, Rites.Overdrive)]
    [InlineData("court", "chain-fiend", "bound-gatling-gun", WeaponKeywords.Excruciates, Rites.Overdrive)]
    [InlineData("court", "chain-fiend", "jaws-of-iron", WeaponKeywords.Snaps, Rites.None)]
    [InlineData("cult", "corpse-guard", "viscera-cannon", WeaponKeywords.Feeds, Rites.SelfSacrifice)]
    [InlineData("heretics", "chorister", "demonic-aura-grenade", WeaponKeywords.Doubles, Rites.None)]
    public void AGunsOwnRuleIsPlayed(string faction, string entry, string kit, WeaponKeywords rule, Rites rites)
    {
        var ready = Of(faction, entry, kit).MatchCheck();
        Assert.Empty(ready.Refused);
        Assert.Equal((true, rites), ((Loaded(ready).Grenade?.Keywords ?? Loaded(ready).RangedWeaponKeywords).HasFlag(rule), Loaded(ready).Rites));
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("own rule", StringComparison.Ordinal));
    }

    // U244: the disguise travels as INFILTRATOR with its own flag. U245: the Horde's Arsenal may be fired as a bombardment.
    [Fact]
    public void TheDisguiseAndTheBombardmentArePlayed()
    {
        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction("sultanate");
        builder.ChooseVariant("cabal-of-the-mountain");
        builder.Add("assassin");
        Assert.DoesNotContain("Disguise", string.Join(";", builder.MatchCheck().PlayedWithout), StringComparison.Ordinal);
        builder.ToggleUpgrade("hallucinogen-disguise");
        var ready = builder.MatchCheck();
        Assert.Empty(ready.Refused);
        Assert.DoesNotContain(ready.PlayedWithout, w => w.Contains("Hallucinogen", StringComparison.Ordinal));
        var profile = Loaded(ready);
        Assert.True(profile.Gear.HasFlag(Gear.Disguised) && profile.Traits.HasFlag(ModelTraits.Infiltrator));
        Assert.Equal(profile, ContentNames.Parse(ready.ToContentJson("s", "S")).Single().Models[0].Profile);

        var amalgam = Of("cult", "amalgam", "devouring-arsenal");
        Assert.False(Loaded(amalgam.MatchCheck()).RangedWeaponKeywords.HasFlag(WeaponKeywords.Bombards));
        amalgam.ToggleUpgrade("bombardment-horde");
        var horde = amalgam.MatchCheck();
        Assert.Empty(horde.Refused);
        Assert.DoesNotContain(horde.PlayedWithout, w => w.Contains("Bombardment", StringComparison.Ordinal));
        Assert.Equal((true, Rites.Overdrive), (Loaded(horde).RangedWeaponKeywords.HasFlag(WeaponKeywords.Bombards | WeaponKeywords.Automatic3), Loaded(horde).Rites));
    }

    // Rules 1.1 (U204): a Trench Companion is a model of its own, after the warband's others; its training is on it.
    [Fact]
    public void ADogIsAModelOfItsOwn()
    {
        var ready = Of("pilgrims", "war-prophet", "trench-dog", "martyrdom-dog").MatchCheck();
        Assert.Empty(ready.Refused);
        var models = Sim.Content.Parse(ready.ToContentJson("d", "D")).Single().Models;
        Assert.Equal(2, models.Count);
        var dog = models[1].Profile;
        Assert.True(dog.Martyrdom && dog.Agile && dog.HasMeleeWeapon && dog.Perks == Perks.Companion);
        Assert.Equal(8_000, dog.Movement.Thousandths);
        var hound = Sim.Content.Parse(Of("heretics", "heretic-priest", "trench-dog", "hellhound").MatchCheck().ToContentJson("d", "D")).Single().Models[1].Profile;
        Assert.Equal((WeaponKeywords.Fire, WeaponKeywords.Fire, 1), (hound.MeleeWeaponKeywords, hound.Negates, hound.MeleeWeaponDice));
        // A Swarm Mantle fights with its swarm.
        var swarm = Loaded(Of("cult", "corpse-guard", "swarm-mantle").MatchCheck());
        Assert.Equal((4, true), (swarm.MeleeWeaponCleave, swarm.HasMeleeWeapon));
    }

    // Rules 1.1 (U204, U205): the ACTIONs of the Cleric, the Warlock and the hired models are played by name.
    [Theory]
    [InlineData("principality", null, "trench-cleric", Rites.GodIsWithUs)]
    [InlineData("principality", "abyssinian-expedition", "holy-warrior", Rites.GodIsWithUs | Rites.BlessedPsalm | Rites.Arise)]
    [InlineData("pilgrims", "lambsblood-cavalcade", "war-prophet", Rites.DayOfHisWrath)]
    [InlineData("heretics", "gilded-knights", "heretic-priest", Rites.PriceOfGreed)]
    [InlineData("heretics", null, "goetic-warlock", Rites.GoeticGaze)]
    [InlineData("principality", null, "witchburner", Rites.DivineJudgement)]
    [InlineData("principality", null, "scripture-guardian", Rites.VengefulScripture)]
    public void AbilitiesThatAreActionsArePlayed(string faction, string? variant, string entry, Rites rites)
    {
        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction(faction);
        if (variant is not null)
        {
            builder.ChooseVariant(variant);
        }
        builder.Add(entry);
        Assert.Equal(rites, Loaded(builder.MatchCheck()).Rites & rites);
    }

    [Fact]
    public void AnOvalBaseIsPlayedAsAnOval()
    {
        var builder = RosterBuilder.Shipped();
        builder.ChooseFaction("court");
        builder.Add("praetor");
        builder.Add("pit-locust");
        var ready = builder.MatchCheck();
        Assert.DoesNotContain(ready.Refused, r => r.Contains("oval", StringComparison.Ordinal));
        Assert.DoesNotContain(ready.PlayedWithout, r => r.Contains("oval", StringComparison.Ordinal));
        var locust = Sim.Content.Parse(ready.ToContentJson("c", "C")).Single().Models[1].Profile;
        Assert.Equal(Rules.Core.Geometry.Length.FromThousandths(Rules.Core.Geometry.Length.FromMillimetres(30).Thousandths / 2), locust.NarrowRadius);
        Assert.Equal(Rules.Core.Geometry.Length.FromThousandths(Rules.Core.Geometry.Length.FromMillimetres(60).Thousandths / 2), locust.LongRadius);
        Assert.Equal(locust.LongRadius!.Value - locust.NarrowRadius!.Value, locust.HalfSpine);
        var round = Sim.Content.Parse(ready.ToContentJson("c", "C")).Single().Models[0].Profile;
        Assert.Null(round.NarrowRadius);
        Assert.Null(round.LongRadius);
        Assert.Equal(locust, ContentNames.Parse(ready.ToContentJson("c", "C")).Single().Models[1].Profile);
        Assert.Equal(42, MatchReadiness.OvalAsRoundMm(30, 60));
        Assert.Equal(42, MatchReadiness.OvalAsRoundMm(60, 30));
    }

    [Fact]
    public void AnIllegalRosterIsNotReady()
    {
        var builder = Principality(("yeoman", []));
        var ready = builder.MatchCheck();
        Assert.False(ready.Ok);
        Assert.StartsWith("For a match: fix the problems above first.", builder.MatchLines[0], StringComparison.Ordinal);
    }
}
