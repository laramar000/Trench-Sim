using Rules.Core.Dice;
using Rules.Core.State;

namespace Sim;

// The computer player's arithmetic: the exact chances of the rules' own rolls (2D6 plus or minus dice, keeping the best or
// worst two) and what a hit is worth. The dice pools come from Rules.Core's AttackDice; nothing here decides a rule.
public static class Odds
{
    private const int MaxNet = 4;

    // By kept dice (2 or 3) and net dice: the chance of each total.
    private static readonly double[][] Two = Table(2);
    private static readonly Lazy<double[][]> Three = new(() => Table(3));

    // How much of a model an Injury Roll result takes away (1 = the whole model).
    public const double DownWorth = 0.42;
    public const double MarkerWorth = 0.09;

    private static double[][] Table(int keep) =>
        [.. Enumerable.Range(-Most(keep), 2 * Most(keep) + 1).Select(net => Sum(keep, net))];

    private static int Most(int keep) => keep == 2 ? MaxNet : MaxNet - 1;

    private static double[] Sum(int keep, int net)
    {
        var count = keep + Math.Abs(net);
        var totals = new double[keep * 6 + 1];
        var dice = new int[count];
        var ways = 1;
        for (var i = 0; i < count; i++)
        {
            ways *= 6;
        }
        for (var n = 0; n < ways; n++)
        {
            for (int i = 0, rest = n; i < count; i++, rest /= 6)
            {
                dice[i] = rest % 6 + 1;
            }
            Array.Sort(dice);
            var total = 0;
            for (var i = 0; i < keep; i++)
            {
                total += net >= 0 ? dice[count - 1 - i] : dice[i];
            }
            totals[total] += 1.0 / ways;
        }
        return totals;
    }

    public static double AtLeast(int total, int net, int keep = 2)
    {
        var table = (keep == 2 ? Two : Three.Value)[Math.Clamp(net, -Most(keep), Most(keep)) + Most(keep)];
        var sum = 0.0;
        for (var i = Math.Max(0, total); i < table.Length; i++)
        {
            sum += table[i];
        }
        return sum;
    }

    // The DICE an attack at that model loses to its own abilities, wherever the attacker stands (PerkRules knows the rest).
    public static int Dodges(ModelProfile target, AttackKind kind) =>
        (target.Perks.HasFlag(Perks.Blurred) ? 1 : 0) + (target.Perks.HasFlag(kind == AttackKind.Ranged ? Perks.Whirling : Perks.Hypnotic) ? 1 : 0);

    // What one attack takes off the target on average, with these net dice on the Success Roll.
    public static double Attack(ModelProfile attacker, ModelProfile target, AttackKind kind, int successDice, int injuryLater, bool targetDown, int targetMarkers)
    {
        var hit = AtLeast(SuccessRoll.SuccessFrom, successDice);
        var critical = AtLeast(SuccessRoll.CriticalFrom, successDice);
        return (hit - critical) * Injury(attacker, target, kind, false, injuryLater, targetDown, targetMarkers)
            + critical * Injury(attacker, target, kind, true, injuryLater, targetDown, targetMarkers);
    }

    private static double Injury(ModelProfile attacker, ModelProfile target, AttackKind kind, bool critical, int later, bool targetDown, int markers)
    {
        var (bonus, penalty) = AttackDice.InjuryDice(attacker, kind, critical, kind == AttackKind.Melee && targetDown, later, target);
        var net = bonus - penalty + Math.Min(2, markers);
        var modifier = InjuryRoll.CombineModifiers(AttackDice.InjuryModifiers(attacker, target, kind));
        var keep = attacker.AttackKeywords(kind).HasFlag(WeaponKeywords.Deadly) ? 3 : 2;
        var outOf = AtLeast(9 - modifier, net, keep);
        var down = AtLeast(7 - modifier, net, keep) - outOf;
        var minor = AtLeast(2 - modifier, net, keep) - outOf - down;
        if (target.Perks.HasFlag(Perks.Steadfast))
        {
            (down, minor) = (0, minor + down);
        }
        if (target.Traits.HasFlag(ModelTraits.Tough))
        {
            (outOf, down) = (outOf * 0.4, down + outOf * 0.6);
        }
        return outOf + down * (targetDown ? 2 * MarkerWorth : DownWorth) + (minor + AttackDice.ExtraMarkers(attacker, kind, target)) * MarkerWorth;
    }
}
