namespace Rules.Core.Dice;

public enum InjuryOutcome
{
    NoEffect,
    MinorHit,
    Down,
    OutOfAction,
}

// Total, outcome and Blood Markers are worked out from the dice and modifier, never stored
// separately. The constructor checks the dice match the net injury dice and that the
// modifier respects the -3 floor, so a loaded result is as trustworthy as a fresh one.
public sealed record InjuryRollResult
{
    public InjuryRollResult(RollRecord dice, int netDice, int modifier, bool targetAlreadyDown)
    {
        ArgumentNullException.ThrowIfNull(dice);
        // DEADLY (p. 54, U104): three dice kept instead of two; a Martyrdom Device's bearer (U115): 4D6 added together.
        // A Bloodbath Roll (U123) keeps one more (3, or 4 with DEADLY). The count kept says which roll it was, together with
        // InjuryRolled.Bloodbath. A Torture Instrument (U210) keeps one die.
        dice.EnsureKeptFor(dice.Kept.Count is InjuryRoll.SingleDie or InjuryRoll.DeadlyKeptDice or InjuryRoll.AllFourDice ? dice.Kept.Count : InjuryRoll.KeptDice, netDice, nameof(dice));
        // Combined modifiers can't be below the floor: negatives are floored, positives only add.
        ArgumentOutOfRangeException.ThrowIfLessThan(modifier, InjuryRoll.NegativeModifierFloor);
        Dice = dice;
        NetDice = netDice;
        Modifier = modifier;
        TargetAlreadyDown = targetAlreadyDown;
    }

    public RollRecord Dice { get; }
    public int NetDice { get; }
    public int Modifier { get; }
    public bool TargetAlreadyDown { get; }
    // Only when it is not a Bloodbath Roll (InjuryRolled.Bloodbath), which keeps one more.
    public bool Deadly => Dice.Kept.Count == InjuryRoll.DeadlyKeptDice;
    public bool AllFour => Dice.Kept.Count == InjuryRoll.AllFourDice;
    public int Total => Dice.Total + Modifier;
    public InjuryOutcome Outcome => InjuryRoll.Classify(Total);
    public int BloodMarkers => InjuryRoll.BloodMarkersFor(Outcome, TargetAlreadyDown);
}

// Injury Rolls, rulebook 1.0.2 pp. 46 and 48. Summary in docs/rules-notes.md.
// Extra injury dice from a critical hit or a melee attack on a Down target are added by
// the attack that causes the roll (M4); this class only takes the totals.
public static class InjuryRoll
{
    public const int SingleDie = 1;
    public const int KeptDice = 2;
    public const int DeadlyKeptDice = 3;
    public const int AllFourDice = 4;
    public const int NegativeModifierFloor = -3;

    public static InjuryRollResult Roll(
        IDiceSource dice,
        int bonusDice = 0,
        int penaltyDice = 0,
        IEnumerable<int>? modifiers = null,
        bool targetAlreadyDown = false,
        bool deadly = false,
        bool allFour = false,
        bool bloodbath = false,
        bool single = false)
    {
        var net = RollRecord.NetDice(bonusDice, penaltyDice);
        var record = RollRecord.RollAndKeep(dice, KeptFor(deadly, allFour, bloodbath, single), net);
        return new InjuryRollResult(record, net, CombineModifiers(modifiers ?? []), targetAlreadyDown);
    }

    // The dice an Injury Roll keeps: 2, 3 with DEADLY (p. 54), one more for a Bloodbath Roll (p. 47, U123), and a Martyrdom
    // Device's bearer 4D6 (U115).
    // A Torture Instrument's roll (single, U210) keeps one die fewer.
    public static int KeptFor(bool deadly, bool allFour, bool bloodbath, bool single = false) =>
        allFour ? AllFourDice : (single ? SingleDie : KeptDice) + (deadly ? 1 : 0) + (bloodbath ? 1 : 0);

    // All the modifiers are added up, and the total counts for no less than -3 (rules 1.1, U128: in 1.0.2 only the negative
    // ones were floored before the positive ones were added). Positive totals are not capped.
    public static int CombineModifiers(IEnumerable<int> modifiers) =>
        Math.Max(modifiers.Sum(), NegativeModifierFloor);

    public static InjuryOutcome Classify(int total) => total switch
    {
        >= 9 => InjuryOutcome.OutOfAction,
        >= 7 => InjuryOutcome.Down,
        >= 2 => InjuryOutcome.MinorHit,
        _ => InjuryOutcome.NoEffect,
    };

    public static int BloodMarkersFor(InjuryOutcome outcome, bool targetAlreadyDown) => outcome switch
    {
        InjuryOutcome.MinorHit => 1,
        InjuryOutcome.Down => targetAlreadyDown ? 2 : 1,
        _ => 0,
    };
}
