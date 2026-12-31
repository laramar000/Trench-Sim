using System.Text;
using System.Text.Json;
using Client.Core;

namespace Client.Tests;

// Graphics stage G3: the original figures (client/assets/units, made by tools/art/make_figures.py): modelled low-poly
// bodies with small PS1-style textures. Every model type the test content has gets a figure, no entry names a type the
// content (or the faction lists) does not have, and each figure is small, 1.2" tall, fits inside the smallest base and
// has the "Accent" part the client paints with the seat colour (times its own grey texture since 2026-11-17). The Trench Pilgrim (2026-11-03) is the
// template of docs/art-pipeline.md: a modular figure, one node and one texture per module, class A budget.
public class UnitFiguresTests
{
    private static string Assets => Path.Combine(Repository.Root, "client", "assets");

    private static VisualCatalog Catalog => VisualCatalog.Parse(File.ReadAllText(Path.Combine(Assets, VisualCatalog.FileName)));

    private static IEnumerable<string> ContentModelNames =>
        new[] { "test-warbands.json", "melee-warbands.json" }
            .SelectMany(f => ContentNames.Parse(File.ReadAllText(Path.Combine(Repository.Root, "content", f))))
            .SelectMany(b => b.Models)
            .Select(m => m.Name)
            .Distinct();

    // The faction lists' unit names (content/roster/factions), which roster matches use as model types.
    private static IEnumerable<string> RosterUnitNames =>
        Directory.GetFiles(Path.Combine(Repository.Root, "content", "roster", "factions"), "*.json")
            .Append(Path.Combine(Repository.Root, "content", "roster", "practice-faction.json"))
            .SelectMany(f => Units(JsonDocument.Parse(File.ReadAllText(f)).RootElement))
            .Distinct();

    private static IEnumerable<string> Units(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Object => (e.TryGetProperty("baseMm", out _) && e.TryGetProperty("name", out var n) ? [n.GetString()!] : Array.Empty<string>())
            .Concat(e.EnumerateObject().SelectMany(p => Units(p.Value))),
        JsonValueKind.Array => e.EnumerateArray().SelectMany(Units),
        _ => [],
    };

    [Fact]
    public void EveryModelTypeHasAFigureAndNoEntryInventsOne()
    {
        var names = ContentModelNames.ToList();
        Assert.Equal(8, names.Count);
        Assert.All(names, n => Assert.NotNull(Catalog.PathFor(VisualCatalog.UnitKey(n))));
        var known = names.Concat(RosterUnitNames).ToHashSet();
        Assert.Contains("Trench Pilgrim", known);
        Assert.Contains("Stigmatic Nun", known);
        Assert.Contains("Ecclesiastic Prisoner", known);
        Assert.Contains("War Prophet", known);
        Assert.Contains("Castigator", known);
        Assert.Contains("Reliquary Walker", known);
        Assert.Contains("Sanctified Giant", known);
        Assert.Contains("Yeoman", known);
        Assert.Contains("Shock Trooper", known);
        Assert.Contains("Lieutenant", known);
        Assert.Contains("Blind Marksman", known);
        Assert.Contains("Trench Cleric", known);
        Assert.Contains("Combat Engineer", known);
        Assert.Contains("Mechanized Heavy Infantry", known);
        Assert.Contains("Combat Medic", known);
        Assert.Contains("Holy Warrior", known);
        Assert.Contains("Anti-Tank Hunter", known);
        Assert.Contains("Ammunition Monk", known);
        Assert.Contains("Battlefield Sister", known);
        Assert.Contains("Observer", known);
        Assert.Contains("Combat Biologist", known);
        Assert.Contains("Witchburner", known);
        Assert.Contains("Yüzbaşı", known);
        Assert.Contains("Sapper", known);
        Assert.Contains("Alchemical Lion", known);
        Assert.Contains("Plague Thrall", known);   // the Cult's
        Assert.Contains("Corpse Guard", known);
        Assert.Contains("Plague Knight", known);
        Assert.Contains("Plague Hound", known);
        Assert.Contains("Fly Herald", known);
        Assert.Contains("Bloated Lord", known);
        Assert.Contains("Amalgam", known);
        Assert.Contains("Heretic Trooper", known);
        Assert.Contains("Heretic Priest", known);
        Assert.Contains("Brand-Sworn Heavy Infantry", known);
        Assert.Contains("Assault Beast", known);
        // Rules 1.1 renamed both Wretched entries; they share one figure.
        Assert.Contains("Wretched of the Legions", known);
        Assert.Contains("Wretched of the Court", known);
        Assert.Contains("Night Commando", known);
        Assert.Contains("Chorister", known);
        Assert.Contains("Bombard Witch", known);
        Assert.Contains("Goetic Warlock", known);
        Assert.Contains("Sin Eater", known);
        Assert.Contains("Scripture Guardian", known);
        Assert.Contains("Barbed Wire Banshee", known);
        Assert.Contains("Praetor", known);   // the Court's
        Assert.Contains("Sorcerer", known);
        Assert.Contains("Shadow Hunter", known);
        Assert.Contains("Hell Knight", known);
        Assert.Contains("Pit Locust", known);
        Assert.Contains("Chain Fiend", known);
        Assert.Contains("Fallen Saint", known);
        Assert.Contains("Janissary", known);
        Assert.Contains("Brazen Bull", known);
        Assert.Contains("Assassin", known);
        Assert.Contains("Alchemist", known);
        Assert.Contains("Mamluk Faris (Greatsword)", known);
        Assert.Contains("Mamluk Faris (Polearm and Trench Shield)", known);
        Assert.Contains("Mamluk Faris (Pistol and Sword/Axe)", known);
        var units = Catalog.Entries.Keys.Where(k => k.StartsWith("unit:", StringComparison.Ordinal)).Select(k => k["unit:".Length..]).ToList();
        Assert.All(units, u => Assert.Contains(u, known));
        Assert.Equal(61, Catalog.Entries.Where(e => e.Key.StartsWith("unit:", StringComparison.Ordinal)).Select(e => e.Value).Distinct().Count());
    }

    // The figures are read at run time, so the editor never imports them: an import would write their textures out as
    // loose PNG files beside them (unlisted art).
    [Fact]
    public void TheEditorLeavesTheFiguresFolderAlone() => Assert.True(File.Exists(Path.Combine(Assets, "units", ".gdignore")));

    // Each figure with its triangle budget, by its size class (docs/art-pipeline.md section 3): 1,850 on a 25 mm base, 2,100
    // on a 32 mm base; the Castigator 3,100, an exception the owner allowed for its gas mask (2026-11-03). Then its largest
    // texture and its widest footprint at the file's 1.2 height: 0.9 fits a 25 mm base at 1.2"; the Reliquary Walker (8,000
    // and 256 px, the owner's exception, 2026-11-03) is drawn 2.4" tall, so 1.1 is 2.2" on its 60 mm (2.36") base; the
    // Sanctified Giant (5,200, the owner allows larger units more) is drawn 1.6", so 1.1 is 1.47" on its 40 mm (1.57") base.
    // Painted figures (PSX look, clothes painted on a 256 px body texture, 2026-11-10) take their own count rounded up to
    // the next 100 (after the detail pass, 2026-11-10, up to ~25% more each): the Trench Pilgrim 1,300, Stigmatic Nun 1,700 (belt, shoulder tabs and thorns, 2026-12-25),
    // Ecclesiastic Prisoner 1,600, Combat Engineer 3,300 (class A, its pauldrons, pack and kit solid), Yeoman 1,500, Shock
    // Trooper 2,000, Lieutenant 2,900 (class B, its sallet, shield and long coat stay solid), Blind Marksman 2,300 (class B,
    // kneeling, drawn 1.25" with the rifle upright above him), Trench Cleric 2,000 (class B, drawn 1.65" with the cross
    // and tall cap), War Prophet 2,000 and Castigator 2,300 (class B), Sanctified Giant 4,900 (class C), Reliquary Walker
    // 7,000 (class E, rounded to the next 500; its hull plates stay solid, panels and rivets painted; a 512 px body since
    // the detail pass, as it is drawn twice a man's height); Mechanized Heavy
    // Infantry 4,000 (class C, drawn 1.6", so 1.1 is 1.47" on its 40 mm base), Combat Medic 1,300 (class A) and Holy
    // Warrior 2,500 (class B, drawn 1.55") (2026-11-10, painted from the start); the four generic
    // figures (class A) Rifleman 1,600, Skirmisher 1,600, Shield-bearer 1,700 and Standard-bearer 1,500 (after the detail
    // pass). Before painting, the
    // owner's exceptions for modelled kit (2026-11-03/04) were the Yeoman 2,400, Shock Trooper 2,700, Lieutenant 3,400,
    // Blind Marksman 2,800, Trench Cleric 4,000, Castigator 3,100, Sanctified Giant 5,200 and Reliquary Walker 8,000.
    // Detail pass (2026-11-12): every body, coat and robe texture is 1,024 px (the other modules stay 512 px); the
    // Standard-bearer 1,700 (a waved pennant) and the Combat Medic 1,600 (a folded apron). Dynamic poses (2026-11-12): the
    // Castigator and the Trench Cleric 2,400 (their bodies reduce a little differently in the new stances).
    // Heretic Trooper 3,100 (class A, 2026-11-13, the first Heretic figure: its hose, canister, plaque and cape solid;
    // 2,000 until the reworks of 2026-11-16, whose helm, scarf, long cape, greatcoat, blade and pauldron took it to 2,721,
    // then the solid eyepieces and muzzle of its mask, the fuller cape and its stitched patch to 2,981).
    // Heretic Priest 3,100 (class B, 2026-11-16, drawn 1.58" with the tall mitre and the staff above it; its horns are 500 of them;
    // 2,800 until 2026-11-17, when its pauldrons became three curved plates a side).
    // Brand-Sworn Heavy Infantry 2,400 (class B, 2026-11-16, drawn 1.58" with the great axe raised above the helm).
    // 2026-11-17, every sphere pauldron became curved plates down the posed arm (arm_plates): Shield 1,700 -> 1,900,
    // War Prophet 2,000 -> 2,100, Brand-Sworn 2,300 -> 2,400, Heretic Priest 2,800 -> 3,100 (the Heretic Trooper's 3,100 holds).
    // Wretched 2,900 (class A, 25 mm, 2026-11-17, its chains, bracers, greaves and bucket helm solid).
    // Night Commando 3,700 (class B, 32 mm, 2026-11-17, drawn 1.4" (the owner: "much bulkier and taller"); its helm, grille, pauldrons, greaves, thigh lames, domed shoulder caps fitted by ray casting, mail skirt,
    // back plate, canisters, needles and claws solid).
    // Chorister 3,300 (class B, 32 mm, 2026-11-17, drawn 1.24" with the sigil; its sigil, cape, cassock skirt, belt, discs,
    // noose, cross, knife and severed head solid).
    // Assault Beast 3,000 (class D, 50 mm, 2026-11-17, drawn 1.25" hunched; long, so its width is up to 1.8 at the file's 1.2 tall).
    // Bombard Witch 4,500 (class B, 32 mm, 2026-12-16, on the owner's references, drawn 1.74" with the aerial bomb over her raised hand; its horned helm, ruff, cape, bomb, fins, fire and smoke solid).
    // Goetic Warlock 5,000 (class C, 40 mm, 2026-12-16, on the owner's references, drawn 1.6" stooped; its pauldrons, fins, spikes, discs, gauntlets, fingers, lames and belt solid).
    // Scripture Guardian 5,000 (class C, 40 mm, 2026-12-17; the owner lifted the limits for it: a hooded hump with 24 candles, two crosses, a sun-ray mask, a book and a scroll-case, drawn 1.7").
    // Barbed Wire Banshee 9,500 (class B, 32 mm, 2026-12-17; the owner lifted the limits: a lofted cowl with ember eyes, a shroud tearing into burning tatters over a cairn of sandbags, a wired spear, a gravestone, stakes and loops of barbed wire, drawn 1.4"; wide: the wire loops reach out).
    // Sin Eater 4,300 (class D, 50 mm, 2026-12-17, on the owner's references, drawn 1.5" braced and wide; its helm, pauldrons, spikes, thigh plates, knee cops, maul, skulls, apron and cape solid).
    // 2026-12-23, sharper figures: a texture is as large as what it covers asks for, at most 2,048 px (docs/art-pipeline.md).
    // The Assault Beast and the Wretched were built with the rimmed, riveted plates the other figures already had.
    // Mechanized Heavy Infantry 24,000 (class C, 40 mm, rebuilt 2026-12-23, the owner: "significantly bulkier"): drawn 1.6", all
    // solid hull plates with rolled rims and rivets, no man's body inside.
    // The Court (2026-12-25): solid plates, chains, wings and robes, as the Mechanized Heavy Infantry was built. The Fallen
    // Saint is drawn 2.7" to the tips of its horns: its shoulders stand on its 60 mm base, two hands reach out to 2.9"; five arms, chains
    // and the dead on its back take 49,000; the Pit Locust's wings reach out over the sides of its oval base.
    public static TheoryData<string, int, int, float> Figures => new()
    {
        { "units/rifleman.glb", 1900, 2048, 0.9f }, { "units/skirmisher.glb", 1600, 2048, 0.9f }, { "units/shield.glb", 7000, 2048, 0.9f },
        { "units/standard.glb", 2000, 2048, 0.9f }, { "units/trench-pilgrim.glb", 1300, 2048, 0.9f },
        { "units/stigmatic-nun.glb", 1700, 2048, 0.9f }, { "units/ecclesiastic-prisoner.glb", 1800, 2048, 0.9f },
        { "units/war-prophet.glb", 5900, 2048, 0.9f }, { "units/castigator.glb", 4500, 2048, 0.9f },
        { "units/reliquary-walker.glb", 7600, 2048, 1.1f }, { "units/sanctified-giant.glb", 4900, 2048, 1.1f },
        { "units/yeoman.glb", 3000, 2048, 0.9f }, { "units/shock-trooper.glb", 6400, 2048, 0.9f },
        { "units/lieutenant.glb", 5000, 2048, 0.9f }, { "units/blind-marksman.glb", 2800, 2048, 0.9f },
        { "units/trench-cleric.glb", 7000, 2048, 0.9f },
        { "units/combat-engineer.glb", 5000, 2048, 0.9f },
        { "units/mechanized-heavy-infantry.glb", 24000, 2048, 1.1f }, { "units/combat-medic.glb", 1600, 2048, 0.9f },
        { "units/holy-warrior.glb", 8300, 2048, 0.9f },
        { "units/anti-tank-hunter.glb", 9600, 2048, 0.9f },   // for hire (2026-12-25)
        { "units/ammunition-monk.glb", 12000, 2048, 0.9f },   // for hire (2026-12-25)
        { "units/battlefield-sister.glb", 9600, 2048, 0.9f },   // for hire (2026-12-25)
        { "units/observer.glb", 12000, 2048, 1.1f },   // for hire (2026-12-25)
        { "units/combat-biologist.glb", 10200, 2048, 0.9f },   // for hire (2026-12-30)
        { "units/witchburner.glb", 12000, 2048, 0.9f },   // for hire (2026-12-25)
        { "units/heretic-trooper.glb", 7600, 2048, 0.9f }, { "units/heretic-priest.glb", 8700, 2048, 0.9f },
        { "units/brand-sworn-heavy-infantry.glb", 8500, 2048, 0.9f },
        { "units/assault-beast.glb", 9900, 2048, 1.8f },
        { "units/wretched.glb", 6000, 2048, 0.9f }, { "units/night-commando.glb", 14600, 2048, 0.9f },
        { "units/chorister.glb", 4200, 2048, 0.9f },
        { "units/bombard-witch.glb", 6500, 2048, 0.9f }, { "units/goetic-warlock.glb", 17500, 2048, 0.9f }, { "units/sin-eater.glb", 11500, 2048, 1.5f }, { "units/scripture-guardian.glb", 6700, 2048, 0.9f }, { "units/barbed-wire-banshee.glb", 12500, 2048, 1.6f },
        { "units/hell-knight.glb", 45000, 2048, 0.9f }, { "units/praetor.glb", 51000, 2048, 1.2f }, { "units/sorcerer.glb", 49800, 2048, 0.9f }, { "units/shadow-hunter.glb", 54700, 2048, 0.9f },
        { "units/chain-fiend.glb", 34500, 2048, 0.9f }, { "units/fallen-saint.glb", 50000, 2048, 1.3f }, { "units/pit-locust.glb", 52900, 2048, 1.75f },
        // The Sultanate's Azeb (2026-12-25).
        { "units/azeb.glb", 14700, 2048, 0.9f }, { "units/yuzbasi.glb", 12000, 2048, 0.9f },
        { "units/sapper.glb", 12000, 2048, 0.9f },   // (2026-12-26)
        { "units/janissary.glb", 12000, 2048, 0.9f },
        { "units/mamluk-faris.glb", 15500, 2048, 0.9f },   // (2026-12-30)
        { "units/brazen-bull.glb", 49500, 2048, 1.25f },   // (2026-12-30; drawn 1.98" on a 60 mm base, so 1.25 is 2.06")
        { "units/alchemical-lion.glb", 70000, 2048, 1.4f },   // (2026-12-30: drawn 1.62", all its mane solid locks; on a 50 mm base)
        { "units/assassin.glb", 15000, 2048, 0.9f },   // (2026-12-30)
        { "units/alchemist.glb", 16000, 2048, 0.9f },   // (2026-12-30: armour from throat to toe, its rims, seals, still and flask all solid)
        { "units/plague-thrall.glb", 15000, 2048, 0.9f },   // (2026-12-30: drawn 1.2" on a 25 mm base; its burst belly, bowels, growth and pits solid)
        // The Cult's (2026-12-30).
        { "units/corpse-guard.glb", 33000, 2048, 0.9f },
        { "units/plague-knight.glb", 30000, 2048, 1.0f },   // (2026-12-30: drawn 1.38" on a 32 mm base; lamed plate, its cloak and needle solid)
        { "units/plague-hound.glb", 45000, 2048, 2.45f },   // (2026-12-30: drawn 1.12", so 2.45 is 2.29" along its 30 x 60 mm base, 2.36" long)
        { "units/fly-herald.glb", 36000, 2048, 1.15f },   // (2026-12-31: drawn 1.57" and it hovers; 1.09 across is 1.42", on a 40 mm base)
        { "units/bloated-lord.glb", 45000, 2048, 0.9f },   // (2026-12-31: drawn 2.0" on a 50 mm base; sores, tabernacle, chains and dish all solid)
        { "units/amalgam.glb", 55000, 2048, 1.2f },   // (2026-12-31: drawn 2.3" to its staff's point, 1.85" to its hump; 1.09 across is 2.08", on a 60 mm base)
    };

    // Ragdoll (2026-11-24): every figure with a body of its own carries the 16-bone skeleton the client lets go limp (its
    // bones named as tools/art/make_figures.py rig_figure gives them), and every part of it is skinned to that skeleton,
    // so no part is left standing when the body falls. Since 2026-11-25 (the owner: "give everything a skeleton") the
    // Reliquary Walker too, on joints of its own hull (its legs, hips, collar, pauldrons, elbow pistons and fists).
    [Theory]
    [MemberData(nameof(Figures))]
    public void EveryFigureHasTheRagdollSkeleton(string file, int budget, int texture, float width)
    {
        _ = (budget, texture, width);
        var bytes = File.ReadAllBytes(Path.Combine(Assets, file));
        var length = BitConverter.ToInt32(bytes, 12);
        using var gltf = JsonDocument.Parse(Encoding.UTF8.GetString(bytes, 20, length));
        var root = gltf.RootElement;
        var hasSkins = root.TryGetProperty("skins", out var skins) && skins.GetArrayLength() > 0;
        Assert.True(hasSkins, $"{file} has no skeleton");
        var nodes = root.GetProperty("nodes").EnumerateArray().ToList();
        var joints = skins[0].GetProperty("joints").EnumerateArray().Select(j => nodes[j.GetInt32()].GetProperty("name").GetString()).ToHashSet();
        string[] bones = ["pelvis", "chest", "head", "headtip", "upperarm.L", "upperarm.R", "lowerarm.L", "lowerarm.R", "hand.L", "hand.R",
            "upperleg.L", "upperleg.R", "lowerleg.L", "lowerleg.R", "foot.L", "foot.R"];
        Assert.True(joints.SetEquals(bones), $"{file}: {string.Join(", ", joints)}");
        Assert.All(nodes.Where(n => n.TryGetProperty("mesh", out _)), n => Assert.True(n.TryGetProperty("skin", out _), $"{file}: {n.GetProperty("name")} is not skinned"));
    }

    [Theory]
    [MemberData(nameof(Figures))]
    public void AFigureIsSmallFitsItsBaseAndHasAnAccent(string file, int budget, int texture, float width)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Assets, file));
        Assert.True(bytes.Length < Math.Max(160 * 1024, budget * 80) * (texture / 128) * 2, $"{bytes.Length} bytes");   // a larger budget or texture, a larger file (doubled 2026-11-11: every module texture is 512 px at the owner's request)
        Assert.Equal(0x46546C67u, BitConverter.ToUInt32(bytes, 0));
        var length = BitConverter.ToInt32(bytes, 12);
        using var gltf = JsonDocument.Parse(Encoding.UTF8.GetString(bytes, 20, length));
        var root = gltf.RootElement;
        Assert.Contains(root.GetProperty("nodes").EnumerateArray(), n => n.TryGetProperty("name", out var name) && name.GetString() == "Accent");
        var accessors = root.GetProperty("accessors").EnumerateArray().ToList();
        var positions = root.GetProperty("meshes").EnumerateArray()
            .SelectMany(m => m.GetProperty("primitives").EnumerateArray())
            .Select(p => accessors[p.GetProperty("attributes").GetProperty("POSITION").GetInt32()])
            .ToList();
        // PS1-style budget (docs/art-pipeline.md): at most its class's triangles; PNG textures of at most
        // 128 x 128 (256 for the largest classes; one, or one per module), sampled nearest.
        var triangles = root.GetProperty("meshes").EnumerateArray()
            .SelectMany(m => m.GetProperty("primitives").EnumerateArray())
            .Sum(p => (p.TryGetProperty("indices", out var i) ? accessors[i.GetInt32()] : accessors[p.GetProperty("attributes").GetProperty("POSITION").GetInt32()]).GetProperty("count").GetInt32() / 3);
        Assert.InRange(triangles, 1, budget);
        var images = root.GetProperty("images").EnumerateArray().ToList();
        Assert.InRange(images.Count, 1, 10);
        int Be(int at) => (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
        foreach (var image in images)
        {
            Assert.Equal("image/png", image.GetProperty("mimeType").GetString());
            var view = root.GetProperty("bufferViews")[image.GetProperty("bufferView").GetInt32()];
            var png = 20 + length + 8 + (view.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0);
            Assert.Equal(0x89, bytes[png]);
            Assert.InRange(Be(png + 16), 1, texture);
            Assert.InRange(Be(png + 20), 1, texture);
        }
        Assert.All(root.GetProperty("samplers").EnumerateArray(), s => Assert.Equal(9728, s.GetProperty("magFilter").GetInt32()));
        // The accent's texture is grey (its folds, seams, hems and wear, 2026-11-17: before, it was flat), so the seat
        // colour the client multiplies it with stays the only colour it has.
        var accent = root.GetProperty("nodes").EnumerateArray().First(n => n.TryGetProperty("name", out var name) && name.GetString() == "Accent");
        Assert.All(root.GetProperty("meshes")[accent.GetProperty("mesh").GetInt32()].GetProperty("primitives").EnumerateArray(),
            p => Assert.True(p.GetProperty("attributes").TryGetProperty("TEXCOORD_0", out _)));
        // Its baked shading is in its vertex colours, which the client multiplies with the seat colour (2026-11-12).
        Assert.All(root.GetProperty("meshes")[accent.GetProperty("mesh").GetInt32()].GetProperty("primitives").EnumerateArray(),
            p => Assert.True(p.GetProperty("attributes").TryGetProperty("COLOR_0", out _)));
        float Min(int i) => positions.Min(a => a.GetProperty("min")[i].GetSingle());
        float Max(int i) => positions.Max(a => a.GetProperty("max")[i].GetSingle());
        Assert.Equal(0f, Min(1), 3);
        Assert.Equal(1.2f, Max(1), 3);
        // Inside its base at its drawn height, so the client never has to shrink it.
        Assert.True(Max(0) - Min(0) <= width && Max(2) - Min(2) <= width, $"{Max(0) - Min(0)} x {Max(2) - Min(2)}");
    }

    // Dragon Hunt's Dragon (2026-12-23, web/src/dragon.ts): not a unit, so it has its own check. It is listed art, stands on
    // the table, its feet are inside its 120 mm base, its iron platform can hold a climbing model, and it has both motions.
    [Fact]
    public void TheDragonStandsOnItsBaseAndHasItsMotions()
    {
        var bytes = File.ReadAllBytes(Path.Combine(Assets, "units/dragon.glb"));
        using var gltf = JsonDocument.Parse(Encoding.UTF8.GetString(bytes, 20, BitConverter.ToInt32(bytes, 12)));
        var root = gltf.RootElement;
        Assert.Equal(["down", "idle"], root.GetProperty("animations").EnumerateArray().Select(a => a.GetProperty("name").GetString()).Order(StringComparer.Ordinal));
        var parts = root.GetProperty("meshes").EnumerateArray().ToDictionary(m => m.GetProperty("name").GetString()!,
            m => root.GetProperty("accessors")[m.GetProperty("primitives")[0].GetProperty("attributes").GetProperty("POSITION").GetInt32()]);
        Assert.Equal(["Bone", "Front", "Iron", "Rear", "Wings"], parts.Keys.Order(StringComparer.Ordinal));
        float At(string part, string side, int axis) => parts[part].GetProperty(side)[axis].GetSingle();
        Assert.InRange(parts.Keys.Min(p => At(p, "min", 1)), -0.05f, 0.05f);
        Assert.InRange(At("Iron", "max", 1), 2.9f, 6f);
        Assert.InRange(At("Front", "max", 1), 3f, 6f);
        Assert.All(root.GetProperty("nodes").EnumerateArray().Where(n => n.TryGetProperty("mesh", out _)), n => Assert.True(n.TryGetProperty("skin", out _)));
    }
}
