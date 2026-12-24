namespace Rules.Core.Dice;

public enum SuccessOutcome
{
    Failure,
    Success,
    CriticalSuccess,
}

// The outcome is worked out from the dice, never stored separately, so a result can't
// claim an outcome its dice don't support. The constructor checks the dice match the net
// bonus or penalty dice, so a result loaded from a log is as trustworthy as a fresh one.
public sealed record SuccessRollResult
{
    public SuccessRollResult(RollRecord dice, int netDice, bool risky)
    {
        ArgumentNullException.ThrowIfNull(dice);
        dice.EnsureKeptFor(SuccessRoll.KeptDice, netDice, nameof(dice));
        Dice = dice;
        NetDice = netDice;
        Risky = risky;
    }

    public RollRecord Dice { get; }
    public int NetDice { get; }
    public bool Risky { get; }
    public SuccessOutcome Outcome => Felled ? SuccessOutcome.Failure : SuccessRoll.Classify(Dice.Total, Lowered);

    // Rules 1.1 Eye of God (U228): a failed roll made again, which fails if any of its dice shows a 1; left out when false.
    public bool Rerolled { get; init; }
    public bool Felled => Rerolled && Dice.Rolled.Contains(1);

    // Rules 1.1 (U214): how much less than 12 a Critical Success needs (never less than a Success); left out when 0.
    public int Lowered { get; init; }

    // Rules 1.1 Charm of Acedia (U184): an automatic Success, no dice rolled. Dice then holds a stand-in record (kept 4 and
    // 3, any extra dice the net dice need at the far end) so the result keeps its form; left out when false.
    public bool Automatic { get; init; }

    // A failed Risky roll ends the model's activation (or the ACTION, outside an activation).
    // Applying that is the turn sequence's job; this only reports it.
    public bool RiskyFailure => Risky && Outcome == SuccessOutcome.Failure;
}

// Success Rolls, rulebook 1.0.2 pp. 24-25. Summary in docs/rules-notes.md.
public static class SuccessRoll
{
    public const int KeptDice = 2;
    public const int SuccessFrom = 7;
    public const int CriticalFrom = 12;

    public static SuccessRollResult Roll(IDiceSource dice, int bonusDice = 0, int penaltyDice = 0, bool risky = false)
    {
        var net = RollRecord.NetDice(bonusDice, penaltyDice);
        var record = RollRecord.RollAndKeep(dice, KeptDice, net);
        return new SuccessRollResult(record, net, risky);
    }

    // Rules 1.1 Charm of Acedia (U184): an automatic Success with no dice rolled.
    public static SuccessRollResult Automatic(int bonusDice = 0, int penaltyDice = 0, bool risky = false)
    {
        var net = RollRecord.NetDice(bonusDice, penaltyDice);
        var rolled = new List<int> { 4, 3 };
        rolled.AddRange(Enumerable.Repeat(net >= 0 ? 1 : 6, Math.Abs(net)));
        return new SuccessRollResult(new RollRecord(rolled, [4, 3]), net, risky) { Automatic = true };
    }

    public static SuccessOutcome Classify(int total, int lowered = 0) => total switch
    {
        >= CriticalFrom => SuccessOutcome.CriticalSuccess,
        >= SuccessFrom when total >= CriticalFrom - lowered => SuccessOutcome.CriticalSuccess,
        >= SuccessFrom => SuccessOutcome.Success,
        _ => SuccessOutcome.Failure,
    };
}
