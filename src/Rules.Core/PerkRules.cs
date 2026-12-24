using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// One reason a roll has more or fewer dice (or a different modifier), for the client's breakdown.
public readonly record struct PerkPart(string Reason, int Value);

// Rules 1.1 (U200): the dice, modifiers and keywords that abilities, upgrades and battlekit (Perks, and the weapon rules
// among WeaponKeywords) give a roll, worked out from the state when the roll is set up. The reducer adds them and the
// client's previews show them, from the same lists.
public static class PerkRules
{
    public const string Ref = "1.1";

    private static readonly Length AuraReach = Length.FromInches(8);
    private static readonly Length Touch = Length.FromInches(1);
    private const int MostChewa = 2;

    public static bool Has(MatchState state, ModelId model, Perks perk) => state.Setup?.ProfileOf(model) is { } p && (p.Perks & perk) != 0;

    // Whether any model in the match has one of these, so matches without them pay nothing.
    private static bool Any(MatchState state, Perks perks) => state.Setup is { } setup && setup.Models.Any(m => m.Profile is { } p && (p.Perks & perks) != 0);

    private static bool EnemyWithin(MatchState state, ModelState model, Perks perk, Length reach) =>
        Any(state, perk) && Board.BodyOf(state, model) is { } body && state.Models.Any(m => m.Seat != model.Seat && m.Status != ModelStatus.OutOfAction
            && Has(state, m.Id, perk) && Board.BodyOf(state, m) is { } other && Measure.IsWithin(body, other, reach));

    // ---- Success Rolls ----

    // What applies to any Success Roll the model makes. `plain`: neither an attack nor a Dash.
    public static List<PerkPart> RollParts(MatchState state, ModelId actor, bool plain)
    {
        var parts = new List<PerkPart>();
        if (state.FindModel(actor) is not { } model)
        {
            return parts;
        }
        if (EnemyWithin(state, model, Perks.UnholyHymns, AuraReach))
        {
            parts.Add(new("Unholy Hymns", -1));
        }
        if (plain && Has(state, actor, Perks.StaffOfRites))
        {
            parts.Add(new("Blasphemous Staff", 1));
        }
        return parts;
    }

    // An attack's Success Roll at that target (null: at a point), beside the numbers AttackDice has.
    public static List<PerkPart> HitParts(MatchState state, ModelId attackerId, ModelId? targetId, AttackKind kind, int weapon)
    {
        var parts = RollParts(state, attackerId, plain: false);
        if (state.Setup?.ProfileOf(attackerId) is not { } shooter || state.FindModel(attackerId) is not { } attacker || Board.BodyOf(state, attacker) is not { } from)
        {
            return parts;
        }
        if (targetId is not { } aimed || state.Setup.ProfileOf(aimed) is not { } struck || state.FindModel(aimed) is not { } target || Board.BodyOf(state, target) is not { } to)
        {
            return parts;
        }
        var ranged = kind == AttackKind.Ranged;
        var armed = shooter.Using(kind, weapon);
        var spoken = ranged && armed.RangedWeaponKeywords.HasFlag(WeaponKeywords.Spoken);
        if (spoken && armed.RangedWeaponKeywords.HasFlag(WeaponKeywords.Nears) && ShortRange(state, armed, from, to))
        {
            parts.Add(new("within 9\"", 1));
        }
        // An ACTION's own Success Roll is no Ranged or Melee Attack (U205).
        if (spoken)
        {
            return parts;
        }
        if (ranged && Smoked(state, from, to))
        {
            parts.Add(new("Smokescreen", -1));
        }
        if (!ranged && Cloaked(state, attackerId))
        {
            parts.Add(new("Bestial Skin Cloak", 1));
        }
        if (ranged && struck.Perks.HasFlag(Perks.Whirling))
        {
            parts.Add(new("Whirling Dervish", -1));
        }
        if (struck.Perks.HasFlag(Perks.Blurred))
        {
            parts.Add(new("hard to follow", -1));
        }
        if (!ranged && struck.Perks.HasFlag(Perks.Hypnotic) && !shooter.Perks.HasFlag(Perks.Sightless) && !shooter.Traits.HasFlag(ModelTraits.Cult))
        {
            parts.Add(new("Hypnotic Eyes", -1));
        }
        if (ranged && struck.Perks.HasFlag(Perks.Throng) && !shooter.Traits.HasFlag(ModelTraits.NegateFear) && ShortRange(state, armed, from, to))
        {
            parts.Add(new("Tapeworm Throng", -1));
        }
        if (!ranged && shooter.Perks.HasFlag(Perks.Chewa) && Math.Min(MostChewa, state.Models.Count(m => m.Seat == attacker.Seat && m.Id != attacker.Id && m.Status != ModelStatus.OutOfAction
                && Board.BodyOf(state, m) is { } friend && Measure.IsWithin(friend, to, Touch) && !Shunned(state, m))) is > 0 and var beside)
        {
            parts.Add(new("Chewa", beside));
        }
        if (!ranged && state.Struck is { How: WeaponKeywords.Snaps } snapped && snapped.Target == targetId && state.ActiveModel == attackerId)
        {
            parts.Add(new("Jaws of Iron", 1));
        }
        if (ranged && armed.RangedWeaponKeywords.HasFlag(WeaponKeywords.Quiet) && FromBehind(state, from, to))
        {
            parts.Add(new("shooting from behind terrain", 1));
        }
        return parts;
    }

    // Within half the weapon's range.
    private static bool ShortRange(MatchState state, ModelProfile armed, ModelBody from, ModelBody to) =>
        Measure.IsWithin(from, to, Length.FromThousandths(Board.RangeOf(state, armed).Thousandths / 2));

    // The shooter touches a terrain piece at least 1/2" high that the straight line between the two bases crosses.
    private static bool FromBehind(MatchState state, ModelBody from, ModelBody to) =>
        Board.ScenarioOf(state)!.Battlefield.Terrain.Any(t => !t.IsTrench && SightHeights.TopOf(t) >= Cover.MinimumHeight
            && t.Footprint.Touches(from) && t.Footprint.SegmentCrossesInside(from.Centre, to.Centre));

    // ---- Risky ----

    // Maddening Buzzing: every Success Roll of an enemy within 8" is Risky.
    public static bool Buzzed(MatchState state, ModelId model) => state.FindModel(model) is { } m && EnemyWithin(state, m, Perks.Buzzing, AuraReach);

    // ---- Injury Rolls ----

    // INJURY DICE of an attack's Injury Roll on that model, beside AttackDice's. `keywords`: the attack's.
    public static List<PerkPart> InjuryParts(MatchState state, ModelId attackerId, ModelId targetId, AttackKind kind, ModelProfile? armed)
    {
        var parts = new List<PerkPart>();
        if (state.Setup?.ProfileOf(targetId) is not { } struck || state.FindModel(targetId) is not { } target)
        {
            return parts;
        }
        if (EnemyWithin(state, target, Perks.WailingWire, AuraReach))
        {
            parts.Add(new("Wailing Wire", 1));
        }
        if (armed is null)
        {
            return parts;
        }
        var keywords = armed.AttackKeywords(kind);
        foreach (var (perk, keyword, name) in Proofs)
        {
            if (struck.Perks.HasFlag(perk) && keywords.HasFlag(keyword))
            {
                parts.Add(new($"protected against {name}", -1));
                // "FIRE or GAS": once for a weapon with both.
                if (perk == Perks.FireProofed && struck.Perks.HasFlag(Perks.GasProofed))
                {
                    keywords &= ~WeaponKeywords.Gas;
                }
            }
        }
        if (keywords.HasFlag(WeaponKeywords.Weighs) && struck.Armour < 0)
        {
            parts.Add(new("the target's Armour", -struck.Armour));
        }
        if (keywords.HasFlag(WeaponKeywords.Accuses) && state.InProgress is { Critical: true } && target.BloodMarkers > 0)
        {
            parts.Add(new("its BLOOD MARKERS", target.BloodMarkers));
        }
        if (kind == AttackKind.Ranged && !keywords.HasFlag(WeaponKeywords.Spoken) && struck.Perks.HasFlag(Perks.SemiCorporeal))
        {
            parts.Add(new("Semi-corporeal", -1));
        }
        if (kind == AttackKind.Ranged && keywords.HasFlag(WeaponKeywords.ShortRange) && state.FindModel(attackerId) is { } attacker
            && Board.BodyOf(state, attacker) is { } from && Board.BodyOf(state, target) is { } to && ShortRange(state, armed, from, to))
        {
            parts.Add(new("Short Range", 1));
        }
        if (keywords.HasFlag(WeaponKeywords.FellArrows) && !IgnoresRather(state, targetId))
        {
            parts.Add(new("Fell Arrows", 2));
        }
        return parts;
    }

    // Bow of Lethe (U201): IGNORE ARMOUR is the better choice from an Armour of -3 on, +2 INJURY DICE below that.
    private static bool IgnoresRather(MatchState state, ModelId target) => state.Setup!.ProfileOf(target) is { } p && p.Armour - p.ImperviousArmour <= -3;

    private static readonly (Perks, WeaponKeywords, string)[] Proofs =
        [(Perks.FireProofed, WeaponKeywords.Fire, "FIRE"), (Perks.GasProofed, WeaponKeywords.Gas, "GAS"), (Perks.ShrapnelProofed, WeaponKeywords.Shrapnel, "SHRAPNEL")];

    // INJURY MODIFIERS beside the weapon's and the Armour.
    public static List<PerkPart> ModifierParts(MatchState state, ModelId targetId, AttackKind kind, ModelProfile armed)
    {
        var parts = new List<PerkPart>();
        var keywords = armed.AttackKeywords(kind);
        if (kind == AttackKind.Melee && keywords.HasFlag(WeaponKeywords.Ambush) && state.FindModel(targetId) is { ActivatedThisTurn: false })
        {
            parts.Add(new("not yet Activated this Turn", 2));
        }
        if (keywords.HasFlag(WeaponKeywords.Accuses) && state.FindModel(targetId) is { BloodMarkers: > 0 and var held })
        {
            parts.Add(new("its BLOOD MARKERS", held));
        }
        if (kind == AttackKind.Melee && keywords.HasFlag(WeaponKeywords.RoundShield) && Has(state, targetId, Perks.Shielded))
        {
            // The Armour with the weapon's own keywords, with and without the Shield.
            var struck = state.Setup!.ProfileOf(targetId)!;
            var gained = AttackDice.ArmourAgainst(keywords, struck.Armour + 1, struck.ImperviousArmour) - AttackDice.ArmourAgainst(keywords, struck.Armour, struck.ImperviousArmour);
            if (gained > 0)
            {
                parts.Add(new("around the Shield", gained));
            }
        }
        return parts;
    }

    // ---- Keywords a weapon gains in the attack being made ----

    internal static ModelProfile Situational(MatchState state, RollInProgress progress, ModelProfile armed)
    {
        var keywords = armed.AttackKeywords(progress.Kind);
        var geared = keywords.HasFlag(WeaponKeywords.Geared) ? GearRules.Keywords(state, progress) : WeaponKeywords.None;
        if (geared == WeaponKeywords.None && (keywords & (ModelProfile.SituationalKeywords | WeaponKeywords.Pistol)) == 0 && !(progress.Kind == AttackKind.Melee && progress.Target is { } bird && Has(state, bird, Perks.BirdWarded)))
        {
            return armed;
        }
        var more = geared;
        if (progress.Critical && keywords.HasFlag(WeaponKeywords.CriticalPierces))
        {
            more |= WeaponKeywords.IgnoreArmour;
        }
        if (progress.Critical && keywords.HasFlag(WeaponKeywords.CriticalInfects))
        {
            more |= WeaponKeywords.Infection;
        }
        if (progress.Kind == AttackKind.Melee && keywords.HasFlag(WeaponKeywords.PiercesDown) && progress.Target is { } low && state.FindModel(low) is { Status: ModelStatus.Down })
        {
            more |= WeaponKeywords.IgnoreArmour;
        }
        if (keywords.HasFlag(WeaponKeywords.DirectHit) && Direct(state, progress))
        {
            more |= WeaponKeywords.Deadly;
        }
        if (keywords.HasFlag(WeaponKeywords.FellArrows) && progress.Stage == RollStage.InjuryRoll && progress.Target is { } pierced && IgnoresRather(state, pierced))
        {
            more |= WeaponKeywords.IgnoreArmour;
        }
        if (progress.Kind == AttackKind.Melee && progress.Target is { } perched && Has(state, perched, Perks.BirdWarded))
        {
            more |= WeaponKeywords.Risky;
        }
        return more == WeaponKeywords.None ? armed
            : progress.Kind == AttackKind.Melee && armed.HasMeleeWeapon ? armed with { MeleeWeaponKeywords = armed.MeleeWeaponKeywords | more }
            : armed with { RangedWeaponKeywords = armed.RangedWeaponKeywords | more };
    }

    // The model a BLAST hit itself: the one aimed at, or the one whose base a shot at a point (or a scattered one) landed on.
    internal static bool Direct(MatchState state, RollInProgress progress) => progress.Target is { } hit
        && (progress.BlastAt is { } at
            ? state.FindModel(hit) is { } struck && Board.BodyOf(state, struck) is { } body && Measure.PlanNear(body, at, Length.Zero, strict: false)
            : progress.Aimed == hit);

    // Thunder Bombard: a model its blast catches without a direct hit is taken Down; its Injury Roll does not count.
    internal static bool Flattens(MatchState state, RollInProgress progress) =>
        progress is { Kind: AttackKind.Ranged, Martyrdom: false } && Reducer.AttackProfile(state, progress).RangedWeaponKeywords.HasFlag(WeaponKeywords.Flattens) && !Direct(state, progress);

    // Divine Judgement (U205): Out of Action is Down instead.
    internal static bool Spares(MatchState state, RollInProgress progress, InjuryOutcome outcome) => outcome == InjuryOutcome.OutOfAction
        && progress is { Kind: AttackKind.Ranged, Martyrdom: false } && Reducer.AttackProfile(state, progress).RangedWeaponKeywords.HasFlag(WeaponKeywords.Merciful);

    // ---- Battlekit (U204) ----

    private static bool Cloaked(MatchState state, ModelId model) => Has(state, model, Perks.BeastCloak) && state.FindModel(model) is { } m && !m.KitSpent.HasFlag(KitUses.BeastCloak);

    // Which quarters of the battlefield the line between the two bases crosses, against those in smoke.
    private static bool Smoked(MatchState state, ModelBody from, ModelBody to) => state.SmokeQuarters != 0 && Board.ScenarioOf(state) is { } s
        && Enumerable.Range(0, 4).Any(q => (state.SmokeQuarters & (1 << q)) != 0 && Quarter(s.Battlefield, q).SegmentCrossesInside(from.Centre, to.Centre));

    private static Footprint Quarter(Battlefield field, int quarter)
    {
        var (w, h) = (field.Width.Thousandths, field.Height.Thousandths);
        var (x, y) = (quarter % 2 * (w / 2), quarter / 2 * (h / 2));
        return Footprint.Of(new Rect(new Point2(Length.FromThousandths(x), Length.FromThousandths(y)), new Point2(Length.FromThousandths(x + w / 2), Length.FromThousandths(y + h / 2))));
    }

    // As the first Turn starts: the quarter each Smokescreen's bearer was set up in.
    private static int Swathed(MatchState state)
    {
        var field = Board.ScenarioOf(state)!.Battlefield;
        return state.Models.Where(m => m.Position is not null && Has(state, m.Id, Perks.Smokescreen)).Aggregate(0, (all, m) =>
            all | 1 << ((m.Position!.Value.X.Thousandths * 2 >= field.Width.Thousandths ? 1 : 0) + (m.Position!.Value.Y.Thousandths * 2 >= field.Height.Thousandths ? 2 : 0)));
    }

    // Great Banner: a Morale Check is not rolled.
    public static bool BannerFlies(MatchState state, Seat seat) => Any(state, Perks.GreatBanner) && state.Models.Any(m => m.Seat == seat && m.Position is not null && Has(state, m.Id, Perks.GreatBanner));

    // Piece of Silver: the bearer whose next 6 this attack roll takes.
    private static ModelState? Lucky(MatchState state, RollInProgress p) => p.Stage is RollStage.ShotRoll or RollStage.FightRoll && !Burning(state, p) && Any(state, Perks.LuckySilver) && state.FindModel(p.Actor) is { } actor
        ? state.Models.FirstOrDefault(m => m.Seat == actor.Seat && m.Position is not null && m.LuckSpent < 3 && Has(state, m.Id, Perks.LuckySilver)) : null;

    internal static IDiceSource Luck(MatchState state, IDiceSource dice) => state.InProgress is { } p && !state.CharmUsed && Lucky(state, p) is not null ? new FirstSix(dice) : dice;

    // Wrathful Cherub Face: why the active model cannot do that now, or null. `retreat`: a Retreat; `risky`: it needs a Risky roll.
    public static string? Overawed(MatchState state, ModelState model, bool retreat, bool risky) =>
        retreat || state.Setup?.ProfileOf(model.Id) is not { } p || p.Traits.HasFlag(ModelTraits.Fear) || state.Actions != ActionsTaken.None && !risky || !EnemyWithin(state, model, Perks.CherubFace, Touch) ? null
        : state.Actions == ActionsTaken.None ? "Wrathful Cherub Face: a model that starts its activation within 1\" of it can only Retreat."
        : "Wrathful Cherub Face: no ACTION with a Risky roll within 1\" of it.";

    // Machine Armour, Tank Palanquin, Winged Plate: a Down result on the Injury Table is a Minor Hit instead.
    internal static bool Steadies(MatchState state, ModelId model, InjuryOutcome outcome) => outcome == InjuryOutcome.Down && Has(state, model, Perks.Steadfast);

    // FLAMETHROWER: this attack's Success Roll is not rolled.
    internal static bool Burning(MatchState state, RollInProgress? progress) => progress is { Stage: RollStage.ShotRoll, Kind: AttackKind.Ranged }
        && state.Setup!.ProfileOf(progress.Actor)!.Using(AttackKind.Ranged, progress.Weapon).RangedWeaponKeywords.HasFlag(WeaponKeywords.Flamethrower);

    // Levitate: this climb or jump is not rolled.
    internal static bool Floats(MatchState state, RollInProgress? progress) => progress is { Stage: RollStage.ClimbRoll } && Has(state, progress.Actor, Perks.Levitates);

    // Demonic Aura Grenade: twice the markers; its BLAST needs no Line of Sight.
    internal static bool Doubles(MatchState state, RollInProgress progress) => !progress.Martyrdom && Reducer.AttackProfile(state, progress).AttackKeywords(progress.Kind).HasFlag(WeaponKeywords.Doubles);

    internal static bool Pierces(MatchState state, ModelState attacker, int weapon) => state.Setup!.ProfileOf(attacker.Id)!.Using(AttackKind.Ranged, weapon).RangedWeaponKeywords.HasFlag(WeaponKeywords.Doubles);

    // Tenderiser Maul: the attacks still to come at the other enemies within 1".
    internal static bool Sweeps(MatchState state, ModelId attacker, int weapon) => state.Setup!.ProfileOf(attacker)!.Using(AttackKind.Melee, weapon).MeleeWeaponKeywords.HasFlag(WeaponKeywords.Sweeps);

    internal static IEnumerable<MeleeAttackSlot> Sweep(MatchState state, ModelState attacker, ModelState target, int weapon) =>
        !Sweeps(state, attacker.Id, weapon) || Board.BodyOf(state, attacker) is not { } body ? []
        : EnemiesWithin(state, attacker, body, Touch).Where(e => e.Id != target.Id).Select(_ => new MeleeAttackSlot(weapon, false));

    // Trench Mortar: nothing within 6".
    public static bool TooClose(ModelProfile armed, ModelBody from, Point2 at) =>
        armed.RangedWeaponKeywords.HasFlag(WeaponKeywords.Minimum) && Measure.PlanNear(from, at, MinimumReach, strict: false);

    public static bool TooClose(ModelProfile armed, ModelBody from, ModelBody to) =>
        armed.RangedWeaponKeywords.HasFlag(WeaponKeywords.Minimum) && Measure.PlanNear(from, to, MinimumReach, strict: false);

    public const string TooCloseText = "That weapon cannot be aimed within 6\" of the model.";

    private static readonly Length MinimumReach = Length.FromInches(6);

    // ---- AUTOMATIC (U203) ----

    private static readonly Length Spread = Length.FromInches(6);

    // How many Ranged Attacks one Shoot ACTION with the weapon makes.
    public static int Shots(WeaponKeywords k) => k.HasFlag(WeaponKeywords.Driven | WeaponKeywords.FullAuto) ? 5 : k.HasFlag(WeaponKeywords.Driven | WeaponKeywords.Excruciates) ? 2 : k.HasFlag(WeaponKeywords.Automatic3) ? 3 : (k & (WeaponKeywords.Automatic2 | WeaponKeywords.Twice)) != 0 ? 2 : 1;

    // Why that model cannot be the next target of the weapon's attacks, or null.
    public static string? VolleyRefusal(MatchState state, ModelState target, int weapon)
    {
        if (state.InProgress is not null || state.Volley is not { Left: > 0 } volley || volley.Weapon != weapon || state.ActiveModel is not { } shooter
            || state.Setup!.ProfileOf(shooter)!.Using(AttackKind.Ranged, weapon).RangedWeaponKeywords is var k && k.HasFlag(WeaponKeywords.Twice))
        {
            return null;
        }
        if (k.HasFlag(WeaponKeywords.SameTarget))
        {
            return volley.Targets.Contains(target.Id) ? null : ActionLimits.SameTargetText;
        }
        return Board.BodyOf(state, target) is { } body && volley.Targets.All(t => t == target.Id || state.FindModel(t) is not { } other || Board.BodyOf(state, other) is not { } earlier || Measure.IsWithin(body, earlier, Spread))
            ? null : ActionLimits.VolleyTargetText;
    }

    // The attacks left after an event: counted from each shot, lost to any other ACTION (but a Submachine Gun's are not).
    internal static MatchState Volley(MatchState before, GameEvent e, MatchState next)
    {
        if (e is RangedAttackDeclared or PointAttackDeclared)
        {
            var (gun, target) = e is RangedAttackDeclared r ? (r.Weapon, (ModelId?)r.Target) : (((PointAttackDeclared)e).Weapon, null);
            var k = next.ActiveModel is { } shooter && next.Setup!.ProfileOf(shooter) is { } p && p.Has(AttackKind.Ranged, gun) && ModelProfile.InfernoCost(gun) == 0
                ? RiteRules.Drive(next, shooter, p.Using(AttackKind.Ranged, gun)).RangedWeaponKeywords : WeaponKeywords.None;
            var left = before.Volley is { } going && going.Weapon == gun ? going.Left - 1 : Shots(k) - 1;
            return left <= 0 ? next.Volley is null ? next : next with { Volley = null }
                : next with { Volley = new(gun, left, [.. before.Volley?.Targets ?? [], .. target is { } at ? [at] : Array.Empty<ModelId>()], k.HasFlag(WeaponKeywords.Reload)) };
        }
        if (next.Volley is not { } volley)
        {
            return next;
        }
        if (volley.Reload && next.ActiveModel is not null && next.Actions != before.Actions)
        {
            throw new InvalidEventException(ActionLimits.VolleyReloadText);
        }
        if (next.ActiveModel is not { } active || next.MustEndActivation || next.FindModel(active) is not { Status: ModelStatus.Standing }
            || next.Actions != before.Actions && !next.Setup!.ProfileOf(active)!.Using(AttackKind.Ranged, volley.Weapon).RangedWeaponKeywords.HasFlag(WeaponKeywords.Twice))
        {
            return next with { Volley = null };
        }
        return next.ReloadEnds ? next with { ReloadEnds = false } : next;
    }

    // Whether the match has any of these rules, for the client's breakdown of a roll.
    public static bool Play(MatchSetup setup) => setup.Models.Any(m => m.Profile is { } p && (p.Perks != Perks.None || p.Rites != Rites.None || p.HasOwnWeaponRules));

    // Tank-Splitter Sword: the first die of its Injury Roll on a target with Armour is a 6.
    internal static bool SplitsArmour(MatchState state, RollInProgress progress) => !progress.Martyrdom && progress.Target is { } struck && state.Setup!.ProfileOf(struck)!.Armour < 0
        && Reducer.AttackProfile(state, progress).AttackKeywords(progress.Kind).HasFlag(WeaponKeywords.Splits);

    // ---- Dashing, moving, standing up, retreating ----

    public static List<PerkPart> DashParts(MatchState state, ModelId model)
    {
        var parts = new List<PerkPart>();
        if (Has(state, model, Perks.Quickened))
        {
            parts.Add(new("Startling Speed or Thunderbolt", 1));
        }
        if (RiteRules.BoostOf(state, model).HasFlag(Boosts.Fired))
        {
            parts.Add(new("Holy Diesel Engine", 2));
        }
        if (Cloaked(state, model))
        {
            parts.Add(new("Bestial Skin Cloak", 1));
        }
        if (Has(state, model, Perks.Weighed))
        {
            parts.Add(new("Iron Penitent Plate", -1));
        }
        if (Has(state, model, Perks.GoadedForth) && state.FindModel(model) is { } goaded && Board.BodyOf(state, goaded) is { } body
            && state.Models.Any(f => f.Seat == goaded.Seat && f.Id != model && f.Status != ModelStatus.OutOfAction && state.Setup!.ProfileOf(f.Id)!.ChainFiend
                && Board.BodyOf(state, f) is { } fiend && Measure.IsWithin(body, fiend, AuraReach)
                && Cover.Of(Board.ScenarioOf(state)!.Battlefield, body, fiend).Sight.Visibility != Visibility.None))
        {
            parts.Add(new("Goaded Forth", 1));
        }
        return parts;
    }

    private static readonly Length SlowReach = Length.FromInches(3);

    // Why the model cannot Dash that far (or at all), or null.
    public static string? DashRefusal(MatchState state, ModelState model, Length cost) =>
        Has(state, model.Id, Perks.NoDash) ? "This model cannot take a Dash ACTION."
        : Has(state, model.Id, Perks.SlowDash) && cost > (state.MovementHalved ? Length.FromThousandths(SlowReach.Thousandths / 2) : SlowReach) ? "This model Dashes with a Movement of 3\"."
        : null;

    // Whether that enemy holds the model: not an Unstoppable one unless on a base over 32 mm, never one with a Grand Reliquary.
    internal static bool Holds(MatchState state, ModelState enemy, ModelState model) =>
        state.Setup?.ProfileOf(model.Id) is not { } p || !p.Perks.HasFlag(Perks.Procession)
        && !(p.Perks.HasFlag(Perks.Unstoppable) && state.Setup.ProfileOf(enemy.Id)!.BaseRadius <= SmallBase);

    // Whether the model is within 1" of enemies none of which holds it: it may Move and Charge away.
    public static bool Unheld(MatchState state, ModelState model) => Has(state, model.Id, Perks.Unstoppable | Perks.Procession) && Board.BodyOf(state, model) is { } body
        && EnemiesWithin(state, model, body, Touch).ToList() is { Count: > 0 } near && near.All(e => !Holds(state, e, model));

    // 32 mm and 40 mm bases, as radii.
    private static readonly Length SmallBase = Length.FromThousandths(630);
    private static readonly Length MediumBase = Length.FromThousandths(788);

    private static IEnumerable<ModelState> EnemiesWithin(MatchState state, ModelState model, ModelBody body, Length reach) =>
        state.Models.Where(m => m.Seat != model.Seat && m.Status != ModelStatus.OutOfAction && Board.BodyOf(state, m) is { } other && Measure.IsWithin(body, other, reach));

    // Pin, Standard of Greed: the Down model stays Down as it activates. A Down enemy holds nobody down.
    public static bool HeldDown(MatchState state, ModelId id) => Any(state, Perks.Pins | Perks.HoldsDown) && state.FindModel(id) is { Status: ModelStatus.Down } model && Board.BodyOf(state, model) is { } body
        && EnemiesWithin(state, model, body, Touch).Any(e => e.Status == ModelStatus.Standing
            && (Has(state, e.Id, Perks.HoldsDown) || Has(state, e.Id, Perks.Pins) && state.Setup!.ProfileOf(id)!.BaseRadius <= MediumBase));

    public const string EmbraceText = "Barbed Embrace: a model within 1\" of that enemy cannot Retreat.";

    public static bool Embraced(MatchState state, ModelState model) => EnemyWithin(state, model, Perks.Embrace, Touch);

    // Binoculars and Guard Dog: an enemy set up outside its zone must be more than 16" or 12" away.
    internal static PlacementResult? Watched(MatchState state, Seat seat, Battlefield field, ModelBody body)
    {
        if (!Any(state, Perks.Watchful | Perks.Watchdog) || state.SeatFor(seat).ZoneId is not { } zone || field.Zone(zone)?.Area.Inside(body) != false)
        {
            return null;
        }
        foreach (var watcher in state.Models.Where(m => m.Seat != seat && m.Status != ModelStatus.OutOfAction))
        {
            var reach = Has(state, watcher.Id, Perks.Watchful) ? 16 : Has(state, watcher.Id, Perks.Watchdog) ? 12 : 0;
            if (reach > 0 && Board.BodyOf(state, watcher) is { } other && Measure.IsWithin(body, other, Length.FromInches(reach)))
            {
                return PlacementResult.Refuse(PlacementRefusal.OutsideZone, $"{watcher.Id} keeps watch: a model set up outside its zone must be more than {reach}\" away from it.", Ref, zone);
            }
        }
        return null;
    }

    // Aura of Sin: within 6" of an enemy with it the model is no friend to its side's abilities.
    internal static bool Shunned(MatchState state, ModelState model) => Any(state, Perks.SinAura) && EnemyWithin(state, model, Perks.SinAura, SinReach);

    private static readonly Length SinReach = Length.FromInches(6);

    // ---- Morale ----

    internal static int SteadyDice(MatchState state, Seat seat) =>
        state.Models.Any(m => m.Seat == seat && m.Status == ModelStatus.Standing && m.Position is not null && Has(state, m.Id, Perks.Steadies)) ? 1 : 0;

    internal static bool AwaitedAway(MatchState state, ModelState model) => model is { Status: ModelStatus.OutOfAction, MartyrdomSpent: true } && Has(state, model.Id, Perks.Awaited);

    // ---- What happens after an event ----

    private const Perks Afterwards = Perks.NeverBleeds | Perks.Regenerates | Perks.Stigmata | Perks.DiseaseCarrier | Perks.BrokenCrown | Perks.DarkBlessing
        | Perks.PrizeSpecimens | Perks.Penitent | Perks.Tabot | Perks.Retribution | Perks.LeechGrip
        | Perks.StartsDown | Perks.BeastCloak | Perks.DesertWind | Perks.Smokescreen | Perks.LuckySilver;

    internal static MatchState Aftermath(MatchState before, GameEvent e, MatchState next)
    {
        if (next.Setup is null)
        {
            return next;
        }
        // Used once per game (U203).
        if ((e switch { RangedAttackDeclared r => (r.Attacker, r.Weapon), PointAttackDeclared p => (p.Attacker, p.Weapon), _ => ((ModelId, int)?)null }) is var (shooter, gun)
            && next.Setup.ProfileOf(shooter) is { } owner && owner.Has(AttackKind.Ranged, gun) && owner.Using(AttackKind.Ranged, gun).RangedWeaponKeywords.HasFlag(WeaponKeywords.Once))
        {
            var spent = next.FindModel(shooter)!;
            next = TurnRules.WithModel(next, spent with { WeaponsSpent = spent.WeaponsSpent | (1 << gun) });
        }
        // Holy Diesel Engine: it Dashes, with 1 BLOOD MARKER.
        if (e is DashDeclared dash && RiteRules.BoostOf(next, dash.Model) is var boost && boost.HasFlag(Boosts.Fired))
        {
            next = Reducer.BleedFrom(next, next.FindModel(dash.Model)!, 1) with { Boost = (boost & ~Boosts.Fired) is var kept && kept == Boosts.None ? null : new(dash.Model, kept) };
        }
        // What a hit leaves behind for the activation (U207), and an overcharged Punt Gun's marker.
        if (e is RangedSuccessRolled or PointSuccessRolled && before.InProgress is { } loosed)
        {
            var fired = Reducer.AttackProfile(before, loosed).RangedWeaponKeywords;
            if (fired.HasFlag(WeaponKeywords.Driven | WeaponKeywords.Overcharges))
            {
                next = Reducer.BleedFrom(next, next.FindModel(loosed.Actor)!, 1);
            }
            if (e is RangedSuccessRolled { Check.Outcome: not SuccessOutcome.Failure, Fumbled: false } landed && (fired & (WeaponKeywords.Snaps | WeaponKeywords.Feeds)) is not WeaponKeywords.None and var how && next.ActiveModel == loosed.Actor)
            {
                next = next with { Struck = new(landed.Target, how) };
            }
        }
        if (e is InjuryRolled { Suffering: false, PlacedMarkers: > 0 } cut && before.InProgress is { Kind: AttackKind.Melee, Martyrdom: false, FreeFight: false } blow && next.ActiveModel == cut.Attacker
            && Reducer.AttackProfile(before, blow).MeleeWeaponKeywords.HasFlag(WeaponKeywords.Covers))
        {
            next = next with { Struck = new(cut.Target, WeaponKeywords.Covers) };
        }
        // The weapon's own markers on its bearer.
        if (e is MeleeSuccessRolled { Check.Outcome: not SuccessOutcome.Failure } hit && before.InProgress is { } swing && Reducer.AttackProfile(before, swing).MeleeWeaponKeywords.HasFlag(WeaponKeywords.Recoils))
        {
            next = Bleed(next, hit.Attacker, 1);
        }
        if (e is InjuryRolled { Suffering: false, PlacedMarkers: > 0 } paid && before.InProgress is { } strike && paid.Attacker != paid.Target && !Reducer.Infects(before, strike)
            && Reducer.AttackProfile(before, strike).AttackKeywords(strike.Kind).HasFlag(WeaponKeywords.Pays))
        {
            next = Bless(next, paid.Attacker);
        }
        if (!Any(next, Afterwards))
        {
            return next;
        }
        switch (e)
        {
            // Battlekit (U204).
            case ModelDeployed or ReinforcementPlaced:
                foreach (var set in next.Models.Where(m => m.Position is not null && before.FindModel(m.Id)!.Position is null && m.Status == ModelStatus.Standing && Has(next, m.Id, Perks.StartsDown)).ToList())
                {
                    next = TurnRules.WithModel(next, set with { Status = ModelStatus.Down });
                }
                break;
            case TurnStarted turn:
                next = next with { SmokeQuarters = turn.Turn == 1 ? Swathed(next) : next.SmokeQuarters, Models = [.. next.Models.Select(m => m.KitSpent.HasFlag(KitUses.BeastCloak) ? m with { KitSpent = m.KitSpent & ~KitUses.BeastCloak } : m)] };
                break;
            case MeleeAttackDeclared or DashDeclared when next.InProgress is { } rolling && Cloaked(next, rolling.Actor):
                var cloaked = next.FindModel(rolling.Actor)!;
                next = TurnRules.WithModel(next, cloaked with { KitSpent = cloaked.KitSpent | KitUses.BeastCloak });
                break;
            case RangedSuccessRolled { Check.Automatic: false } or PointSuccessRolled { Check.Automatic: false } or MeleeSuccessRolled { Check.Automatic: false }
                when before.InProgress is { } thrown && Lucky(before, thrown) is { } bearer && next.FindModel(bearer.Id) is { } now:
                next = TurnRules.WithModel(next, now with { LuckSpent = now.LuckSpent + 1 });
                break;
            case ActivationStarted started:
                next = Activated(before, next, started.Model);
                break;
            case RetreatDeclared retreat when next.FindModel(retreat.Model) is { } leaving && EnemyWithin(before, before.FindModel(retreat.Model)!, Perks.LeechGrip, Touch):
                next = Bleed(next, leaving.Id, 1);
                break;
            case InjuryRolled { Result: InjuryOutcome.OutOfAction } taken when before.InProgress is { Kind: AttackKind.Melee, Martyrdom: false } && Has(next, taken.Attacker, Perks.PrizeSpecimens)
                && taken.Attacker != taken.Target && (next.Setup!.ProfileOf(taken.Target)!.Traits & (ModelTraits.Cult | ModelTraits.Demonic)) != 0:
                next = Bless(next, taken.Attacker);
                break;
        }
        // The Mark of Cain: what an enemy's own ACTION puts on the bearer.
        var actor = e switch { InjuryRolled i when before.InProgress is { FreeFight: false, Martyrdom: false } => i.Attacker, SelfActionRolled a => a.Model, _ => (ModelId?)null };
        if (actor is { } hand && Any(next, Perks.Retribution))
        {
            foreach (var marked in next.Models.Where(m => Has(next, m.Id, Perks.Retribution) && m.Seat != next.FindModel(hand)!.Seat).ToList())
            {
                if (marked.BloodMarkers - before.FindModel(marked.Id)!.BloodMarkers is > 0 and var given)
                {
                    next = Bleed(next, hand, given);
                }
            }
        }
        // Tabot: a friendly ACTION took markers off friends.
        if (e is TreatRolled or SelfActionRolled && next.ActiveModel is { } healer && next.FindModel(healer)!.Seat is var side
            && next.Models.Any(m => m.Seat == side && before.FindModel(m.Id) is { } was && was.BloodMarkers + was.InfectionMarkers > m.BloodMarkers + m.InfectionMarkers))
        {
            foreach (var bearer in next.Models.Where(m => m.Seat == side && m.Position is not null && Has(next, m.Id, Perks.Tabot)).ToList())
            {
                next = Bless(next, bearer.Id);
            }
        }
        // A model taken Out of Action.
        foreach (var fallen in next.Models.Where(m => m.Status == ModelStatus.OutOfAction && before.FindModel(m.Id)!.Status != ModelStatus.OutOfAction).ToList())
        {
            foreach (var penitent in next.Models.Where(m => m.Seat == fallen.Seat && m.Id != fallen.Id && m.Position is not null && Has(next, m.Id, Perks.Penitent)).ToList())
            {
                next = Bless(next, penitent.Id);
            }
            if (Has(next, fallen.Id, Perks.DarkBlessing) && before.FindModel(fallen.Id)!.Position is { } fell
                && next.Models.Where(m => m.Seat == fallen.Seat && m.Id != fallen.Id && m.Position is not null
                        && (next.Setup!.ProfileOf(m.Id)!.Traits & (ModelTraits.Elite | ModelTraits.Heretic)) == (ModelTraits.Elite | ModelTraits.Heretic))
                    .OrderBy(m => ExactMath.DistanceSquared(m.Position!.Value, fell)).ThenBy(m => m.Id.Value, StringComparer.Ordinal).FirstOrDefault() is { } blessed)
            {
                next = Bless(next, blessed.Id);
            }
        }
        // Berserker, Wrath of God: whatever placed them, no BLOOD MARKERS stay on it.
        foreach (var raging in next.Models.Where(m => m.BloodMarkers > 0 && Has(next, m.Id, Perks.NeverBleeds)).ToList())
        {
            next = TurnRules.WithModel(next, raging with { BloodMarkers = 0 });
        }
        return next;
    }

    private static MatchState Activated(MatchState before, MatchState next, ModelId id)
    {
        var model = next.FindModel(id)!;
        if (Any(next, Perks.DesertWind) && Board.BodyOf(next, model) is { } windward && EnemiesWithin(next, model, windward, Length.FromInches(24)).Any(m => m.Status == ModelStatus.Standing && Has(next, m.Id, Perks.DesertWind)))
        {
            next = next with { Boost = new(id, Boosts.Slowed) };
        }
        if (Has(next, id, Perks.Regenerates) && model.BloodMarkers > 0 && !Reducer.MarkersLocked(next, model, model.Seat))
        {
            next = TurnRules.WithModel(next, model with { BloodMarkers = model.BloodMarkers - 1 });
            if (Has(next, id, Perks.Stigmata))
            {
                next = Bless(next, id);
            }
        }
        if (EnemyWithin(before, before.FindModel(id)!, Perks.DiseaseCarrier, Touch))
        {
            // Placed first, so a model without any then gains the one a model with INFECTION MARKERS does (U144).
            next = Infect(next, id, before.FindModel(id)!.InfectionMarkers > 0 ? 1 : 2);
        }
        if (Has(next, id, Perks.BrokenCrown) && Board.BodyOf(next, model) is { } body)
        {
            foreach (var near in EnemiesWithin(next, model, body, Touch).ToList())
            {
                next = Infect(next, near.Id, 1);
            }
        }
        return next;
    }

    private static MatchState Bleed(MatchState state, ModelId id, int count) => state.FindModel(id) is { Status: not ModelStatus.OutOfAction } m
        ? TurnRules.WithModel(state, m with { BloodMarkers = Math.Min(BloodMarkers.Max, m.BloodMarkers + count) }) : state;

    private static MatchState Infect(MatchState state, ModelId id, int count) => state.FindModel(id) is { } m
        ? TurnRules.WithModel(state, m with { InfectionMarkers = Math.Min(BloodMarkers.Max, m.InfectionMarkers + count) }) : state;

    internal static MatchState Bless(MatchState state, ModelId id) => state.FindModel(id) is { Status: not ModelStatus.OutOfAction } m
        ? TurnRules.WithModel(state, m with { BlessingMarkers = Math.Min(BloodMarkers.Max, m.BlessingMarkers + 1) }) : state;

    // Law of Hell: a model that has just taken an enemy ELITE model Out of Action goes free: it leaves the battlefield, unless
    // it is its side's last one there.
    internal static MatchState Freed(MatchState before, GameEvent e, MatchState next)
    {
        if (e is not InjuryRolled { Result: InjuryOutcome.OutOfAction } taken || !Has(next, taken.Attacker, Perks.LawOfHell) || before.InProgress is { Martyrdom: true } || next.InProgress is not null
            || next.FindModel(taken.Attacker) is not { Position: not null } freed || next.FindModel(taken.Target)!.Seat == freed.Seat
            || !next.Setup!.ProfileOf(taken.Target)!.Traits.HasFlag(ModelTraits.Elite) || !next.Models.Any(m => m.Seat == freed.Seat && m.Id != freed.Id && m.Position is not null))
        {
            return next;
        }
        return TurnRules.WithModel(next, freed with { Status = ModelStatus.OutOfAction, Position = null }) with { AttacksLeft = null, ClawsOwed = null, MustEndActivation = false, ReloadEnds = false };
    }

    // ---- Adding them to the roll being set up ----

    // Whether an event set up a new roll (or an Injury Roll on another model): its perk dice are added then, once.
    internal static MatchState Enter(MatchState before, MatchState next)
    {
        if (next.InProgress is not { } p || next.Setup is null || before.InProgress is { } was && was.Stage == p.Stage && was.Actor == p.Actor && was.Target == p.Target && Queue(was) == Queue(p))
        {
            return next;
        }
        IEnumerable<PerkPart>? dice = p.Stage switch
        {
            RollStage.ShotRoll => HitParts(next, p.Actor, p.Target, AttackKind.Ranged, p.Weapon),
            RollStage.FightRoll => HitParts(next, p.Actor, p.Target, AttackKind.Melee, p.Weapon).Concat(p.OffHand ? OffHandParts(next, p.Actor, p.Weapon) : []),
            RollStage.DashRoll => RollParts(next, p.Actor, plain: false).Concat(DashParts(next, p.Actor)),
            RollStage.SelfRoll when RiteRules.Penalty(next, p.SelfAction, p.Target) is > 0 and var harder => RollParts(next, p.Actor, plain: true).Append(new("a base of 40 mm or larger", -harder)),
            RollStage.ClimbRoll or RollStage.DiveRoll or RollStage.HatredRoll or RollStage.TreatRoll or RollStage.GearRoll or RollStage.SelfRoll => RollParts(next, p.Actor, plain: true),
            RollStage.InjuryRoll when p.Target is { } target && !p.Wears(target) => InjuryParts(next, p.Actor, target, p.Kind, p.Martyrdom && !p.Gut ? null : Reducer.AttackProfile(next, p)),
            _ => null,
        };
        var sum = dice?.Sum(d => d.Value) ?? 0;
        if (sum == 0)
        {
            return next;
        }
        var (bonus, penalty) = AttackDice.With(p.BonusDice, p.PenaltyDice, sum);
        return next with { InProgress = p with { BonusDice = bonus, PenaltyDice = penalty } };
    }

    // An Off-Hand attack: IGNORE OFF-HAND takes its -1 DICE away; a Flail's or Scourge's own +1 DICE is for the main hand.
    private static List<PerkPart> OffHandParts(MatchState state, ModelId actor, int weapon)
    {
        var parts = new List<PerkPart>();
        if (Has(state, actor, Perks.BothHands))
        {
            parts.Add(new("IGNORE OFF-HAND", 1));
        }
        if (state.Setup!.ProfileOf(actor)!.Using(AttackKind.Melee, weapon).MeleeWeaponKeywords.HasFlag(WeaponKeywords.MainHand))
        {
            parts.Add(new("Off-Hand Flail or Scourge", -1));
        }
        return parts;
    }

    private static int Queue(RollInProgress p) => p.BlastQueue.IsDefaultOrEmpty ? 0 : p.BlastQueue.Length;
}

// Tank-Splitter Sword: a roll whose first die is a 6.
internal sealed class FirstSix(IDiceSource dice) : IDiceSource
{
    private bool _taken;

    public int RollD6()
    {
        if (_taken)
        {
            return dice.RollD6();
        }
        _taken = true;
        return 6;
    }
}
