namespace MemCleaner.Tests.Cleaning;

public sealed class MemoryStatusTests
{
    [Fact]
    public void Used_IsTotalMinusAvailable()
    {
        Assert.Equal(10 * Gb, Status(null).Used);
    }

    [Fact]
    public void InUse_LeavesOutModifiedPages()
    {
        Assert.Equal(7 * Gb, Status(3 * Gb).InUse);
    }

    [Fact]
    public void InUse_WithoutModifiedReading_IsUsed()
    {
        Assert.Equal(10 * Gb, Status(null).InUse);
    }

    [Fact]
    public void InUse_NeverGoesBelowZero()
    {
        Assert.Equal(0UL, Status(12 * Gb).InUse);
    }

    private static MemoryStatus Status(ulong? modified)
    {
        return new MemoryStatus(16 * Gb, 6 * Gb, 62, null,
            modified, null);
    }
}
