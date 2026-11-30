namespace MemCleaner.Tests.Cleaning;

public sealed class CleanerTests
{
    private static readonly MemoryStatus Before = new(16 * Gb, 8 * Gb, 50, 2 * Gb, 0, 1 * Gb);
    private static readonly MemoryStatus After = new(16 * Gb, 12 * Gb, 25, 0, 0, 5 * Gb);

    private static readonly string[] AllSteps =
    [
        "EmptyWorkingSets", "FlushSystemFileCache", "FlushModifiedList", "PurgeStandbyList", "CombinePages",
        "FlushRegistryCache"
    ];

    private static readonly string[] NamedFailures = ["standby list (Access is denied)", "registry cache (0xC0000022)"];

    private static readonly string[] CleaningPrivileges =
        ["SeProfileSingleProcessPrivilege", "SeIncreaseQuotaPrivilege"];

    private readonly MemoryMock _memory = new();
    private readonly PrivilegesMock _privileges = new();

    private Cleaner Cleaner => new(_memory, _privileges);

    [Fact]
    public void Clean_RunsEveryStepInOrder()
    {
        Assert.Empty(Cleaner.Clean().Failures);

        Assert.Equal(AllSteps, _memory.Ran);
    }

    [Fact]
    public void Clean_ReadsMemoryBeforeAndAfter()
    {
        _memory.Status = Before;
        _memory.StatusAfterClean = After;

        var result = Cleaner.Clean();

        Assert.Equal(Before, result.Before);
        Assert.Equal(After, result.After);
        Assert.Empty(result.Failures);
        Assert.True(result.Duration >= TimeSpan.Zero);
    }

    [Fact]
    public void Clean_NamesEachFailedStepWithItsProblem()
    {
        _memory.Problems["PurgeStandbyList"] = "Access is denied";
        _memory.Problems["FlushRegistryCache"] = "0xC0000022";

        var result = Cleaner.Clean();

        Assert.Equal(NamedFailures, result.Failures);
        Assert.Equal(6, _memory.Ran.Count);
    }

    [Fact]
    public void Clean_WhenAStepThrows_LetsItThrough()
    {
        _memory.Throws = new InvalidOperationException("broken");

        Assert.Equal("broken", Assert.Throws<InvalidOperationException>(Cleaner.Clean).Message);
    }

    [Fact]
    public void ReadStatus_ReturnsWhatMemoryReports()
    {
        _memory.Status = Before;
        Assert.Equal(Before, Cleaner.ReadStatus());

        _memory.Status = null;
        Assert.Null(Cleaner.ReadStatus());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EnablePrivileges_AsksForTheCleaningPrivileges(bool granted)
    {
        _privileges.Result = granted;

        Assert.Equal(granted, Cleaner.EnablePrivileges());
        Assert.Equal(CleaningPrivileges, _privileges.Requested);
    }
}
