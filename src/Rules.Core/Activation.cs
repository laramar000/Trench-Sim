using System.Collections.Immutable;
using Rules.Core.Commands;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// Read-only, for the client (battlefield UI 2, stage N2, decision D3 approved by Jason on 2026-10-21): whether the
// activating model has nothing left to do. Nothing new in the rules: it asks only TurnSequence.Check, the very check
// Decide makes, and it says true only when
// - no roll, decision or free attack is waiting (Pending, InProgress, Retreat) and the rules are not about to end the
//   activation themselves (MustEndActivation, after a failed Risky roll);
// - the rules refuse a Move, a Dash and a Retreat for a reason no path can change (the action already taken or excluded,
//   a model not standing or not on the table, not engaged for a Retreat); a refusal about the path itself never counts,
//   as another path might be accepted;
// - the rules refuse a Shoot, a Charge and a Fight at every model of the match.
// Then the only command the rules accept from that seat is EndActivation; the client may send it, and the server decides.
public static class Activation
{
    // The refusals of a Move, Dash or Retreat that hold whatever the path.
    private static readonly ImmutableHashSet<ReasonCode> Closed =
    [
        ReasonCode.ActionAlreadyTaken,
        ReasonCode.ActionExcluded,
        ReasonCode.ModelNotStanding,
        ReasonCode.ModelNotOnTable,
        ReasonCode.ModelOutOfAction,
        ReasonCode.NotEngaged,
    ];

    public static bool Finished(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Phase != Phase.Activation || state.ActiveModel is not { } active || state.Pending is not null || state.InProgress is not null
            || state.Retreat is not null || state.MustEndActivation || state.FindModel(active) is not { } model)
        {
            return false;
        }
        var seat = model.Seat;
        if (TurnSequence.Check(state, new EndActivation(seat)) is not null)
        {
            return false;
        }
        // A one-point path to where the model stands: enough to reach every check that does not depend on the path.
        ImmutableArray<Point2> here = model.Position is { } at ? [at] : [];
        foreach (var move in new Command[] { new MoveModel(seat, active, here), new DashModel(seat, active, here), new RetreatModel(seat, active, here) })
        {
            if (TurnSequence.Check(state, move) is not { } refused || !Closed.Contains(refused.Code))
            {
                return false;
            }
        }
        foreach (var other in state.Models)
        {
            // Roster stage R3: with each of the model's weapons (a Fight with attacks to come goes on with its next weapon).
            var profile = state.Setup!.ProfileOf(active)!;
            var attacks = new List<Command> { new Shoot(seat, active, other.Id), new ChargeModel(seat, active, other.Id), new FightModel(seat, active, other.Id) };
            if (profile.Weapons(AttackKind.Ranged) == 2)
            {
                attacks.Add(new Shoot(seat, active, other.Id) { Weapon = 1 });
            }
            // Hunt for Heroes (U190): the defence works' guns within 1".
            if (other.Seat != seat && Board.WorksRefusal(state, state.FindModel(active)!, ModelProfile.BatteryWeapon) is null && Board.WorksUsedBy(state, state.FindModel(active)!, ModelProfile.BatteryWeapon) is not null)
            {
                attacks.Add(new Shoot(seat, active, other.Id) { Weapon = ModelProfile.BatteryWeapon });
            }
            if (other.Seat != seat && Board.WorksRefusal(state, state.FindModel(active)!, ModelProfile.EmplacementWeapon) is null && Board.WorksUsedBy(state, state.FindModel(active)!, ModelProfile.EmplacementWeapon) is not null)
            {
                attacks.Add(new Shoot(seat, active, other.Id) { Weapon = ModelProfile.EmplacementWeapon });
            }
            if (profile.Has(AttackKind.Ranged, ModelProfile.GrenadeWeapon))
            {
                attacks.Add(new Shoot(seat, active, other.Id) { Weapon = ModelProfile.GrenadeWeapon });
            }
            // Rules 1.1 (U160): the Flame Cannon's line, aimed at each other model.
            if (profile.FlameWeapon > 0 && other.Id != active && other.Position is { } flameAt)
            {
                attacks.Add(new ShootPoint(seat, active, flameAt) { Weapon = profile.FlameWeapon - 1 });
            }
            if (profile.Weapons(AttackKind.Melee) == 2)
            {
                attacks.Add(new FightModel(seat, active, other.Id) { Weapon = 1 });
            }
            // Rules 1.1 (U151): Burning Inferno at the cheapest cost, and Raining Blood on one enemy.
            if (profile.BurningInferno)
            {
                attacks.Add(new Shoot(seat, active, other.Id) { Weapon = ModelProfile.InfernoWeapon });
            }
            if (profile.RainingBlood && other.Seat != seat)
            {
                attacks.Add(new RainBlood(seat, active, [other.Id]));
            }
            attacks.AddRange(Hexes(state, active, other));
            // Roster stage R5j (U115): the Trigger Martyrdom Device ACTION (once, not per target).
            if ((profile.Martyrdom || profile.BurstingGut) && other.Id == active)
            {
                attacks.Add(new TriggerMartyrdom(seat, active));
            }
            // Roster stage R6b (U118): the Aim and Fortify ACTIONS (once, not per target).
            if (other.Id == active)
            {
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.Aim));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.Fortify));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.EnforcedOrthodoxy));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.Hide));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.Ram));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.SetMine));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.Defuse));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.ClaimRelic));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.UnlockWagon));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.DrawSupplies));
                foreach (var weapon in new[] { 0, 1 })
                {
                    attacks.Add(new AttackDragon(seat, active, AttackKind.Ranged, weapon));
                    attacks.Add(new AttackDragon(seat, active, AttackKind.Melee, weapon));
                }
                // Rules 1.1 (U157): an Elemental Change to each element.
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.ElementFire));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.ElementGas));
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.ElementShrapnel));
                // Rules 1.1 (U148): Loudspeakers calls every friend it can.
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.Loudspeakers) { Movers = [.. TurnSequence.RallyCandidates(state, active)] });
            }
            // Roster stage R5i (U114): Piston Legs' Grind to Dust ACTION; roster stage R6d (U120): a Trample ACTION.
            if (profile.GrindsToDust)
            {
                attacks.Add(new FightModel(seat, active, other.Id) { Weapon = ModelProfile.GrindWeapon });
            }
            if (profile.Tramples)
            {
                attacks.Add(new FightModel(seat, active, other.Id) { Weapon = ModelProfile.TrampleWeapon });
            }
            // Roster stage R6e (U121): a Laying on of Hands on the model itself or a friend.
            if (profile.LaysOnHands && other.Seat == seat)
            {
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.LayingOnHands) { Target = other.Id });
            }
            // Rules 1.1 (U163): the Al-inbiq Kit's Mend on the model itself or a friend.
            if (profile.Mends && other.Seat == seat)
            {
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.Mend) { Target = other.Id });
            }
            // Rules 1.1 (U147): Puppet Master on any other model. (U149: a Temporal Assassin's split is a decision, LegalCommands.)
            if (profile.PuppetMaster && other.Id != active)
            {
                attacks.Add(new TakeSelfAction(seat, active, SelfActionKind.PuppetMaster) { Target = other.Id });
            }
            // Roster stage R5h (U113): a Medi-kit's Treat ACTION on the model itself or a friend.
            if (profile.Treats && other.Seat == seat)
            {
                attacks.Add(new TreatModel(seat, active, other.Id, TreatChoice.RemoveMarker));
                attacks.Add(new TreatModel(seat, active, other.Id, TreatChoice.StandUp));
            }
            foreach (var attack in attacks)
            {
                if (TurnSequence.Check(state, attack) is null)
                {
                    return false;
                }
            }
        }
        // Rules 1.1 (U204, U205).
        return !RiteRules.Open(state, seat, active).Any();
    }

    // Every hex the caster has, at that model (at the caster itself for those with no target), whether or not the rules allow it now.
    internal static IReadOnlyList<CastHex> Hexes(MatchState state, ModelId active, ModelState other)
    {
        var profile = state.Setup!.ProfileOf(active)!;
        var seat = state.FindModel(active)!.Seat;
        var hexes = new List<CastHex>();
        // Rules 1.1 Court variant spells (U166): each hex at the model, at its cheapest cost.
        if (profile.StealsMarkers && other.Id != active)
        {
            hexes.Add(new CastHex(seat, active, SpellKind.WhatIsYours, other.Id));
            hexes.Add(new CastHex(seat, active, SpellKind.WhatIsYours, other.Id, Blessing: true));
        }
        if (profile.ExquisitePain && other.Id != active)
        {
            hexes.Add(new CastHex(seat, active, SpellKind.ExquisitePain, other.Id));
            hexes.Add(new CastHex(seat, active, SpellKind.ExquisitePain, other.Id, 2));
        }
        // Rules 1.1 (U184, U187): cast on the caster itself, once (not per target).
        if (profile.CharmOfAcedia && other.Id == active)
        {
            hexes.Add(new CastHex(seat, active, SpellKind.CharmOfAcedia, active));
        }
        if (profile.CallOfTheFlesh && other.Id == active)
        {
            hexes.Add(new CastHex(seat, active, SpellKind.CallOfTheFlesh, active, 2));
        }
        if (profile.Perks.HasFlag(Perks.Gluttonous) && other.Seat != seat)
        {
            hexes.AddRange(state.Setup!.ProfileOf(other.Id)!.KitPieces().Select(k => new CastHex(seat, active, SpellKind.UncaringGluttony, other.Id, 2) { Piece = k.Id }));
        }
        if (profile.LightOfSamael && other.Seat != seat)
        {
            hexes.Add(new CastHex(seat, active, SpellKind.LightOfSamael, other.Id, 2));
        }
        if (profile.CovetedPosition && other.Id != active)
        {
            hexes.Add(new CastHex(seat, active, SpellKind.CovetedPosition, other.Id, 2));
        }
        return hexes;
    }
}
