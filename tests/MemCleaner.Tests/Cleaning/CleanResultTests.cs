namespace MemCleaner.Tests.Cleaning;

public sealed class CleanResultTests
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(1.5);

    private static readonly MemoryStatus Before = Status(8, 50, 1, 2);
    private static readonly MemoryStatus After = Status(12, 25, 0, 6);

    [Fact]
    public void Title_AfterFullClean_LeadsWithTotalFreed()
    {
        Assert.Equal("Freed 4.0 GB in 1.5 s", Result(Before, After).Title);
    }

    [Fact]
    public void Summary_SplitsFreedIntoAppsAndFileCache()
    {
        Assert.Equal("RAM 50% → 25%\nFrom apps 3.0 GB · From file cache 1.0 GB", Result(Before, After).Summary);
    }

    [Fact]
    public void Summary_FromAppsNeverExceedsFreed()
    {
        var after = Status(12, 25, 0, 3);

        Assert.Equal("RAM 50% → 25%\nFrom apps 1.0 GB · From file cache 0 MB", Result(Before, after).Summary);
    }

    [Fact]
    public void TotalFreed_WithoutFreeReadings_FallsBackToInUseDrop()
    {
        var result = Result(Before with { Free = null }, After with { Free = null });

        Assert.Equal(3 * Gb, result.TotalFreed);
        Assert.Equal("RAM 50% → 25%", result.Summary);
    }

    [Fact]
    public void TotalFreed_WhenFreeMemoryShrank_IsZero()
    {
        var result = Result(After, Before);

        Assert.Equal(0UL, result.TotalFreed);
        Assert.Equal("Freed 0 MB in 1.5 s", result.Title);
    }

    [Fact]
    public void Title_WithFailures_SaysPartlyCleaned()
    {
        Assert.Equal("Partly cleaned: freed 4.0 GB in 1.5 s", Result(Before, After, "standby list (denied)").Title);
    }

    [Fact]
    public void Summary_WithFailures_ListsThem()
    {
        var result = Result(Before, After, "standby list (denied)", "registry cache (denied)");

        Assert.EndsWith("\nFailed: standby list (denied), registry cache (denied)", result.Summary);
    }

    [Fact]
    public void Result_WithoutReadings_SaysCleanedAndThatUseIsUnknown()
    {
        var result = Result(null, After);

        Assert.Null(result.TotalFreed);
        Assert.Equal("Cleaned in 1.5 s", result.Title);
        Assert.Equal("Memory use could not be read.", result.Summary);
    }

    [Fact]
    public void Title_WithoutReadingsAndWithFailures_SaysPartlyCleaned()
    {
        Assert.Equal("Partly cleaned in 1.5 s", Result(Before, null, "working sets (denied)").Title);
    }

    private static CleanResult Result(MemoryStatus? before, MemoryStatus? after, params string[] failures)
    {
        return new CleanResult(before, after, failures, Duration);
    }

    private static MemoryStatus Status(ulong available, int percent, ulong modified, ulong free)
    {
        return new MemoryStatus(16 * Gb, available * Gb, percent, null,
            modified * Gb, free * Gb);
    }
}
