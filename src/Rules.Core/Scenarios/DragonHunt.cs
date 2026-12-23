using System.Collections.Immutable;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario VI, "Dragon Hunt" (U194), with rules 1.1 (no Peasants).
//
// Built: the neutral Dragon arrives at the start of Turn 2 at the north or south edge; after each activation a D6, on a 6
// it activates, and at the latest once all models are done. It takes its prey (the closest model that attacked it this or
// last Turn, else the closest), moves up to 10" and attacks with Deadly Teeth and Claws (then Tail Swipe) within 1", or
// Fire Breath (two hits) within 10"; models it passes over are Crushed. Models attack it with their Shoot or Fight
// ACTION. Undying: three times an Out of Action result only places an Undying Marker and clears its BLOOD MARKERS; then
// it is Defiant (Out of Action counts as Down) until it holds 6 BLOOD MARKERS. VP: 4 per Undying Marker, 6 for the kill,
// 1 per enemy model taken Out of Action (at most 4 a Turn), 1 per deed. Turn 5 on a 3+.
// Our readings (U194): it flies over terrain (none is removed); no one climbs onto it, so Dragon Slayer and Off My Back
// are not built; its markers are not spent; blasts do not catch it; arrival edge and attack targets are not choices.
public static class DragonHunt
{
    public const string ScenarioId = CampaignTables.DragonHunt;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const int TurnLimit = 5;
    public const int LengthRollTurn = 4;
    public const int EndsOnOrBelow = 2;
    public const string DragonId = "dragon";
    public const string Ref = "1.0.2 Dragon Hunt, 1.1";
    public const int Armour = -3;
    public const int UndyingMarks = 3;
    public const int UndyingPoints = 4;
    public const int SlainPoints = 6;
    public const int KillCap = 4;
    public const int AttackDiceBonus = 4; // +3 Melee and the Teeth's +1
    public static readonly Length Radius = Length.FromMillimetres(60);
    public static readonly Length Move = Length.FromInches(10);
    public static readonly Length Breath = Length.FromInches(10);
    public static readonly Length Reach = Length.Inch;
    private static readonly Length Gap = Length.FromThousandths(150);

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 0, Archetype.NoMansLand));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    public static bool Present(MatchState state) => state.Dragon is { Slain: false };

    private static IEnumerable<ModelState> Targets(MatchState state) =>
        state.Models.Where(m => m.Position is not null && m.Status != ModelStatus.OutOfAction).OrderBy(m => m.Id.Value, StringComparer.Ordinal);

    private static Length RadiusOf(MatchState state, ModelState model) => state.Setup!.ProfileOf(model.Id)!.BaseRadius;

    // The model's base is within that distance of the Dragon's.
    public static bool Within(MatchState state, ModelState model, Length distance) =>
        Present(state) && ExactMath.Near(model.Position!.Value, state.Dragon!.At, RadiusOf(state, model) + Radius + distance, strict: false);

    public static ModelId? Prey(MatchState state, ModelId? not = null)
    {
        var dragon = state.Dragon!;
        var recent = dragon.Attackers.Where(a => a.Turn >= state.Turn - 1).Select(a => a.Model).ToHashSet();
        return Targets(state).Where(m => m.Id != not)
            .OrderByDescending(m => recent.Contains(m.Id))
            .ThenBy(m => ExactMath.DistanceSquared(m.Position!.Value, dragon.At))
            .Select(m => (ModelId?)m.Id)
            .FirstOrDefault();
    }

    // Where the Dragon's Move takes it, and the models it passes over.
    public static (Point2 To, ImmutableArray<ModelId> Crushed) Flight(MatchState state)
    {
        var dragon = state.Dragon!;
        var from = dragon.At;
        if (dragon.Prey is not { } id || state.FindModel(id)?.Position is not { } goal)
        {
            return (from, []);
        }
        var field = state.Setup!.Scenario!.Battlefield;
        double dx = goal.X.Thousandths - from.X.Thousandths, dy = goal.Y.Thousandths - from.Y.Thousandths;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var wanted = Math.Min(Move.Thousandths, distance - RadiusOf(state, state.FindModel(id)!).Thousandths - Radius.Thousandths - Gap.Thousandths);
        var to = from;
        for (var length = wanted; length > 0; length -= 250)
        {
            var at = new Point2(Length.FromThousandths(from.X.Thousandths + (long)Math.Round(dx * length / distance)),
                Length.FromThousandths(from.Y.Thousandths + (long)Math.Round(dy * length / distance)));
            if (at.X >= Radius && at.Y >= Radius && at.X <= field.Width - Radius && at.Y <= field.Height - Radius
                && Targets(state).All(m => !ExactMath.Near(m.Position!.Value, at, RadiusOf(state, m) + Radius + Gap, strict: false)))
            {
                to = at;
                break;
            }
        }
        if (to == from)
        {
            return (from, []);
        }
        double ex = to.X.Thousandths - from.X.Thousandths, ey = to.Y.Thousandths - from.Y.Thousandths;
        var crushed = Targets(state).Where(m =>
        {
            var p = m.Position!.Value;
            double px = p.X.Thousandths - from.X.Thousandths, py = p.Y.Thousandths - from.Y.Thousandths;
            var t = Math.Clamp((px * ex + py * ey) / (ex * ex + ey * ey), 0, 1);
            double cx = px - t * ex, cy = py - t * ey, r = Radius.Thousandths + RadiusOf(state, m).Thousandths;
            return t > 0 && cx * cx + cy * cy < r * r;
        }).Select(m => m.Id);
        return (to, crushed.ToImmutableArray());
    }

    // What its attack hits from where it stands.
    public static ImmutableArray<DragonBlow> Aim(MatchState state)
    {
        var dragon = state.Dragon!;
        var prey = dragon.Prey is { } id && state.FindModel(id) is { Status: not ModelStatus.OutOfAction, Position: not null } alive ? alive : null;
        var others = Targets(state).Where(m => m.Id != prey?.Id).OrderBy(m => ExactMath.DistanceSquared(m.Position!.Value, dragon.At)).ToList();
        var ordered = prey is null ? others : others.Prepend(prey).ToList();
        if (ordered.FirstOrDefault(m => Within(state, m, Reach)) is { } bitten)
        {
            return ordered.Where(m => m.Id != bitten.Id && Within(state, m, Reach)).Select(m => new DragonBlow(m.Id, DragonHit.Tail))
                .Prepend(new DragonBlow(bitten.Id, DragonHit.Teeth)).ToImmutableArray();
        }
        var burnt = ordered.Where(m => Within(state, m, Breath)).Take(2).ToList();
        // Fire Breath, AUTOMATIC 2: a different target for each where possible.
        return burnt.Count == 0 ? []
            : [new DragonBlow(burnt[0].Id, DragonHit.Breath), new DragonBlow(burnt[^1].Id, DragonHit.Breath)];
    }

    public static WeaponKeywords Keywords(DragonHit hit) => hit switch
    {
        DragonHit.Teeth => WeaponKeywords.ArmourPiercing,
        DragonHit.Breath => WeaponKeywords.Fire | WeaponKeywords.IgnoreArmour,
        DragonHit.Crushed => WeaponKeywords.IgnoreArmour,
        _ => WeaponKeywords.None,
    };

    // The dice and modifiers of a blow's Injury Roll.
    public static (int Bonus, int Penalty, int Modifier) InjuryOf(MatchState state, ModelId target, DragonHit hit, bool critical)
    {
        var profile = state.Setup!.ProfileOf(target)!;
        var keywords = Keywords(hit);
        var down = state.FindModel(target)!.Status == ModelStatus.Down;
        var dice = (critical ? 1 : 0) + (hit == DragonHit.Teeth ? 1 + (down ? 1 : 0) : 0) + AttackDice.TakenDice(profile, keywords);
        var (bonus, penalty) = AttackDice.With(0, 0, dice);
        var modifier = InjuryRoll.CombineModifiers([hit is DragonHit.Tail or DragonHit.Crushed ? 1 : 0, AttackDice.ArmourAgainst(keywords, profile.Armour, profile.ImperviousArmour)]);
        return (bonus, penalty, modifier);
    }

    public static int ExtraMarkers(MatchState state, ModelId target, DragonHit hit) =>
        hit == DragonHit.Breath && !state.Setup!.ProfileOf(target)!.Negates.HasFlag(WeaponKeywords.Fire) ? 1 : 0;

    // ---- A model's attack on the Dragon ----

    public static string? AttackRefusal(MatchState state, ModelState attacker, AttackKind kind, int weapon)
    {
        if (!Is(state.Setup) || !Present(state))
        {
            return "There is no Dragon on the battlefield.";
        }
        if (Board.BodyOf(state, attacker) is not { } from || attacker.Status != ModelStatus.Standing)
        {
            return "Only a standing model on the battlefield can attack the Dragon.";
        }
        var owned = state.Setup!.ProfileOf(attacker.Id)!;
        if (!owned.Has(kind, weapon) || weapon >= ModelProfile.GrenadeWeapon)
        {
            return kind == AttackKind.Ranged ? Board.NoSuchGun(weapon) : "The model has no such Melee Weapon.";
        }
        if (kind == AttackKind.Melee)
        {
            return Within(state, attacker, Reach) ? null : "A Melee Attack needs the Dragon within 1\".";
        }
        if (owned.Flames(weapon))
        {
            return "The Flame Cannon is aimed at a point, not at the Dragon.";
        }
        if (Board.IsEngaged(state, attacker) || Within(state, attacker, Reach))
        {
            return "A model within 1\" of an enemy cannot make a Ranged Attack.";
        }
        if (!HeightSight.SeesPoint(state.Setup.Scenario!.Battlefield, from, state.Dragon!.At))
        {
            return "The Dragon is not in the attacker's Line of Sight.";
        }
        return Within(state, attacker, Board.RangeOf(state, owned.Using(kind, weapon))) ? null : "The Dragon is beyond the weapon's range.";
    }

    public static int AttackDiceFor(MatchState state, ModelState attacker, AttackKind kind, int weapon)
    {
        var profile = state.Setup!.ProfileOf(attacker.Id)!.Using(kind, weapon);
        var own = AttackDice.OwnDice(profile, kind);
        if (kind == AttackKind.Melee)
        {
            return own;
        }
        var half = Length.FromThousandths(Board.RangeOf(state, profile).Thousandths / 2);
        return own - (Within(state, attacker, half) ? 0 : 1);
    }

    // The Injury Roll of a hit on the Dragon: Inexorable -1 INJURY DICE, Armour -3 that nothing removes.
    public static (int Bonus, int Penalty, int Modifier) WoundOf(MatchState state, ModelState attacker, AttackKind kind, int weapon, bool critical)
    {
        var profile = state.Setup!.ProfileOf(attacker.Id)!.Using(kind, weapon);
        var dice = (critical ? AttackDice.CriticalInjuryDice(profile.AttackKeywords(kind)) : 0) + (kind == AttackKind.Melee && state.Dragon!.Down ? 1 : 0)
            + AttackDice.OwnInjuryDice(profile, kind) - 1;
        var (bonus, penalty) = AttackDice.With(0, 0, dice);
        var modifier = InjuryRoll.CombineModifiers([kind == AttackKind.Melee ? profile.MeleeAttackInjuryModifier : profile.RangedInjuryModifier, Armour]);
        return (bonus, penalty, modifier);
    }

    public static int WoundMarkers(MatchState state, ModelState attacker, AttackKind kind, int weapon) =>
        System.Numerics.BitOperations.PopCount((uint)(state.Setup!.ProfileOf(attacker.Id)!.Using(kind, weapon).AttackKeywords(kind) & ModelProfile.MarkerKeywords));

    // The north (die 1-3) or south edge, touching its middle.
    public static Point2 Entry(MatchState state, int die)
    {
        var field = state.Setup!.Scenario!.Battlefield;
        return new Point2(Length.FromThousandths(field.Width.Thousandths / 2), die <= 3 ? Radius : field.Height - Radius);
    }
}
