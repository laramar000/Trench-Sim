using Rules.Core.State;

namespace Client.Core;

// Battlefield UI 3, stage U4: one compact line beside the action bar while an action is being chosen, so the numbers
// that matter for it are in view without the full unit card. Every value is the rules' own: the profile in the match
// setup and the allowance the previews use (halved after standing up). Nothing new is worked out here.
public static class ActionStats
{
    // Roster stage R3: weapon 1 is the model's second weapon for a Shoot or a Fight.
    public static string? For(MatchState state, Seat seat, ModelId actor, InteractionMode mode, int weapon = 0)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Setup?.ProfileOf(actor) is not { } owned)
        {
            return null;
        }
        var kind = mode is InteractionMode.Shoot or InteractionMode.Blast ? AttackKind.Ranged : AttackKind.Melee;
        var profile = weapon > 0 && owned.Has(kind, weapon) ? owned.Using(kind, weapon) : owned;
        var second = ReferenceEquals(profile, owned) ? "" : ModelProfile.InfernoCost(weapon) is > 0 and var sins ? $" (Burning Inferno, {sins} Sin)" : weapon == ModelProfile.GrenadeWeapon ? " (grenades)" : " (2nd weapon)";
        var halved = state.MovementHalved ? " (halved after standing up)" : "";
        return mode switch
        {
            InteractionMode.Move or InteractionMode.Dash or InteractionMode.Retreat => Previews.Reach(state, seat, actor) is { } reach
                ? $"{Interaction.Words(mode)}: up to {BoardScene.Inch(reach)}{halved}"
                : null,
            InteractionMode.Shoot => profile.HasRangedWeapon || weapon == ModelProfile.GrenadeWeapon && owned.Has(kind, weapon) ? $"Shoot{second}: weapon range {BoardScene.Inch(TableRect.Inches(profile.RangedRange))}" : "Shoot: no Ranged Weapon",
            InteractionMode.Blast => $"Blast{second}: weapon range {BoardScene.Inch(TableRect.Inches(profile.RangedRange))}, BLAST {BoardScene.Inch(profile.RangedWeaponBlast)}",
            InteractionMode.Charge => $"Charge: reach Movement {BoardScene.Inch(TableRect.Inches(profile.Movement))} plus a D6, at most {TableRect.Inches(Rules.Core.Geometry.Charging.MaxMovement).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}\"{halved}",
            InteractionMode.Fight when weapon == ModelProfile.TrampleWeapon => owned.Tramples ? "Trample: no Melee Weapon, IGNORE ARMOUR, a Down enemy within 1\"" : "Trample: not one of its abilities",
            InteractionMode.Fight when weapon == ModelProfile.GrindWeapon => owned.GrindsToDust ? "Grind to Dust: no Melee Weapon, a Down enemy within 1\" on a base of 32 mm or smaller" : "Grind to Dust: no Piston Legs",
            InteractionMode.Fight => profile.HasMeleeWeapon ? $"Fight{second}: Melee Weapon, against an engaged enemy"
                : profile.RangedAlsoMelee ? "Fight: its ranged weapon (also Melee), against an engaged enemy"
                : "Fight: no Melee Weapon",
            // Roster stage R5h: the Treat ACTION's reach and roll.
            InteractionMode.Detonate => owned.Martyrdom ? "Detonate: Injury Rolls within 3\", +1 INJURY DICE within 1\", once per game" : "Detonate: no Martyrdom Device",
            InteractionMode.Aim => owned.Aims ? "Aim: Risky roll at +2 DICE, then +2 DICE on its Ranged Attacks this activation" : "Aim: not one of its abilities",
            InteractionMode.Fortify => owned.Fortifies ? "Fortify: Risky roll, then COVER until it moves" : "Fortify: not one of its abilities",
            InteractionMode.Orthodoxy => owned.EnforcesOrthodoxy ? "Enforced Orthodoxy: Risky roll at +1 DICE, then every Down friend within 8\" stands up" : "Enforced Orthodoxy: not one of its abilities",
            InteractionMode.Mend => owned.Mends ? "Mend: itself or a friendly ARTIFICIAL model within 1\", Risky roll, -D3 Blood or Infection Markers" : "Mend: no Al-inbiq Kit",
            InteractionMode.LayHands => owned.LaysOnHands ? $"Laying on of Hands: itself or a friend within 6\", Success Roll{(owned.HealingWaters ? " +1 DICE (Holy Water)" : "")}, -1 Blood Marker (-3 on a Critical)" : "Laying on of Hands: not one of its abilities",
            InteractionMode.Hide => owned.Hides ? "Hide: touching terrain 1/2\" high, Risky roll at +1 DICE, then no shots or charges at it until it acts or an enemy comes within 1.5\"" : "Hide: not one of its abilities",
            InteractionMode.PuppetMaster => owned.PuppetMaster ? "Puppet Master: Risky; move another model within 12\" in sight up to D6\" in a straight line" : "Puppet Master: not one of its abilities",
            InteractionMode.Loudspeakers => owned.Loudspeakers ? "Loudspeakers: Risky, +2 DICE; friends within 8\" move up to 3\" at the nearest enemy" : "Loudspeakers: not one of its abilities",
            InteractionMode.RainingBlood => owned.RainingBlood ? "Raining Blood: a spell, 1 to 3 Sin Markers; 1 Blood Marker on that many enemies within 18\"" : "Raining Blood: not one of its spells",
            InteractionMode.Split => owned.TemporalAssassin ? "Split Through Time: after its charge's Fight, fight a second enemy the charge could reach" : "Split Through Time: not one of its abilities",
            InteractionMode.SetMine => owned.SetsMines ? "Set Mine: touching a terrain piece up to 8\" by 8\", +2 DICE; MINED on a Success" : "Set Mine: not one of its abilities",
            InteractionMode.Defuse => owned.Defuses ? "Defuse Mine: touching a MINED piece, a Risky roll; no longer MINED on a Success" : "Defuse Mine: not one of its abilities",
            InteractionMode.Element => owned.ElementalChange ? $"Elemental Change: Risky roll at +1 DICE; its weapons' {owned.Element.ToString().ToUpperInvariant()} becomes one of the other two" : "Elemental Change: not one of its abilities",
            InteractionMode.Ram => owned.BatteringRam ? "Living Battering Ram: right after a Charge, a Success Roll against each standing model within 1\" (-1 DICE against 40 mm or larger); Down on a Success" : "Living Battering Ram: not one of its abilities",
            InteractionMode.Treat => owned.Treats ? $"Treat: itself or a friend within 1\", Risky roll{(owned.HealingWaters ? " +1 DICE (Holy Water)" : "")}" : "Treat: no Medi-kit",
            _ => null,
        };
    }
}
