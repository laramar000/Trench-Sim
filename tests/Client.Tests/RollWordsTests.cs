using Client.Core;
using Rules.Core.State;
using Xunit;

namespace Client.Tests;

public sealed class RollWordsTests
{
    [Fact]
    public void ARollInProgressIsSaidInPlainWordsNeverItsInternalName()
    {
        foreach (var stage in Enum.GetValues<RollStage>())
        {
            Assert.DoesNotContain(stage.ToString(), Words.Rolling(stage), StringComparison.Ordinal);
            Assert.Matches("^[a-z]", Words.Rolling(stage));
        }

        Assert.Equal("shoots", Words.Rolling(RollStage.ShotRoll));
    }
}
