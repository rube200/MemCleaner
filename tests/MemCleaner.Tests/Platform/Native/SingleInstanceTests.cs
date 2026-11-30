using MemCleaner.Platform.Native;

namespace MemCleaner.Tests.Platform.Native;

public sealed class SingleInstanceTests
{
    [Fact]
    public void OnlyTheFirstClaimWins()
    {
        var singleInstance = new SingleInstance($@"Local\MemCleaner test {Guid.NewGuid():N}");

        using var first = singleInstance.TryClaim();

        Assert.NotNull(first);
        Assert.Null(singleInstance.TryClaim());
    }

    [Fact]
    public void AfterTheFirstEnds_CanBeClaimedAgain()
    {
        var singleInstance = new SingleInstance($@"Local\MemCleaner test {Guid.NewGuid():N}");
        var first = singleInstance.TryClaim();
        Assert.NotNull(first);
        first.Dispose();

        using var second = singleInstance.TryClaim();

        Assert.NotNull(second);
    }
}
