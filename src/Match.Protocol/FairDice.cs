using System.Security.Cryptography;

namespace Match.Protocol;

// Commit-reveal dice for a match hosted in a player's page (docs/web.md, player hosting). Each side commits
// SHA-256 of a 32-byte seed, then reveals the seed. The combined seed drives the host's dice. Between friends:
// this stops a host from choosing rolls after seeing the guest's seed, and lets either side check the hashes.
public static class FairDice
{
    public const int SeedBytes = 32;

    public static string HashSeed(ReadOnlySpan<byte> seed) =>
        Convert.ToHexStringLower(SHA256.HashData(seed));

    public static bool CommitMatches(string hash, ReadOnlySpan<byte> seed)
    {
        if (hash.Length != 64 || seed.Length != SeedBytes)
        {
            return false;
        }
        try
        {
            var actual = SHA256.HashData(seed);
            var expected = Convert.FromHexString(hash);
            return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // A non-negative seed for System.Random, from both players' seeds in host-then-guest order.
    public static int CombinedSeed(ReadOnlySpan<byte> host, ReadOnlySpan<byte> guest)
    {
        if (host.Length != SeedBytes || guest.Length != SeedBytes)
        {
            throw new ArgumentException("Each seed is 32 bytes.");
        }
        var buf = new byte[SeedBytes * 2];
        host.CopyTo(buf);
        guest.CopyTo(buf.AsSpan(SeedBytes));
        var hash = SHA256.HashData(buf);
        return BitConverter.ToInt32(hash, 0) & int.MaxValue;
    }
}
