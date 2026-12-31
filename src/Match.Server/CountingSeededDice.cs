using Rules.Core.Dice;

namespace Match.Server;

// Repeatable D6 from a seed, with a roll count so a restored host can skip the dice already spent.
public sealed class CountingSeededDice : IDiceSource
{
    private readonly Random _random;

    public CountingSeededDice(int seed, int skip = 0)
    {
        Seed = seed;
        _random = new Random(seed);
        for (var i = 0; i < skip; i++)
        {
            _random.Next(1, 7);
        }
        Rolls = skip;
    }

    public int Seed { get; }

    public int Rolls { get; private set; }

    public int RollD6()
    {
        Rolls++;
        return _random.Next(1, 7);
    }
}

// Dice that wait until the commit-reveal finishes, then roll from the combined seed.
public sealed class DeferredDice : IDiceSource
{
    private CountingSeededDice? _inner;

    public int Seed => _inner?.Seed ?? 0;

    public int Rolls => _inner?.Rolls ?? 0;

    public bool Ready => _inner is not null;

    public void Use(int seed, int skip = 0) => _inner = new CountingSeededDice(seed, skip);

    public void Clear() => _inner = null;

    public int RollD6() =>
        _inner?.RollD6() ?? throw new InvalidOperationException("The match dice are not ready yet.");
}
