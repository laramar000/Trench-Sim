using Match.Protocol;
using Match.Server;
using Rules.Core.Dice;

namespace Server.Tests;

public sealed class FairDiceTests
{
    [Fact]
    public void ACommitMatchesOnlyTheSeedThatMadeIt()
    {
        var seed = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
        var hash = FairDice.HashSeed(seed);
        Assert.True(FairDice.CommitMatches(hash, seed));
        seed[0] ^= 1;
        Assert.False(FairDice.CommitMatches(hash, seed));
        Assert.False(FairDice.CommitMatches("00", seed));
    }

    [Fact]
    public void CombinedSeedDependsOnBothPlayersAndOnOrder()
    {
        var host = Enumerable.Repeat((byte)1, 32).ToArray();
        var guest = Enumerable.Repeat((byte)2, 32).ToArray();
        var a = FairDice.CombinedSeed(host, guest);
        var b = FairDice.CombinedSeed(host, guest);
        var swapped = FairDice.CombinedSeed(guest, host);
        guest[0] = 3;
        var changed = FairDice.CombinedSeed(host, guest);
        Assert.Equal(a, b);
        Assert.NotEqual(a, swapped);
        Assert.NotEqual(a, changed);
        Assert.True(a >= 0);
    }

    [Fact]
    public void SkippingRollsRestoresTheSameSequence()
    {
        var first = new CountingSeededDice(42);
        var spent = Enumerable.Range(0, 7).Select(_ => first.RollD6()).ToArray();
        Assert.Equal(7, first.Rolls);
        var restored = new CountingSeededDice(42, skip: 7);
        var next = first.RollD6();
        Assert.Equal(next, restored.RollD6());
        Assert.Equal(8, restored.Rolls);
        Assert.Equal(7, spent.Length);
    }

    [Fact]
    public void DeferredDiceRefuseUntilTheSeedIsSet()
    {
        var dice = new DeferredDice();
        Assert.False(dice.Ready);
        Assert.Throws<InvalidOperationException>(() => dice.RollD6());
        dice.Use(9);
        Assert.True(dice.Ready);
        Assert.InRange(dice.RollD6(), 1, 6);
        Assert.Equal(1, dice.Rolls);
    }
}
