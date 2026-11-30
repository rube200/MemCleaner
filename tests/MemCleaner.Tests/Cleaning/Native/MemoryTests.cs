using System.ComponentModel;
using Windows.Win32.Foundation;
using MemCleaner.Cleaning.Native;

namespace MemCleaner.Tests.Cleaning.Native;

public sealed class MemoryTests
{
    private const int StatusPrivilegeNotHeld = unchecked((int)0xC0000061);
    private const int ErrorPrivilegeNotHeld = 1314;
    private const int ErrorAccessDenied = 5;

    [Fact]
    public void GetStatus_ReadsConsistentNumbers()
    {
        var current = Assert.NotNull(new Memory().GetStatus());
        Assert.True(current.Total > 0);
        Assert.InRange(current.Available, 0UL, current.Total);
        Assert.InRange(current.UsedPercent, 0, 100);
        Assert.InRange(current.InUse, 0UL, current.Used);
    }

    [Fact]
    public void GetStatus_PageListsAreAllReadOrAllMissing()
    {
        var status = Assert.NotNull(new Memory().GetStatus());

        Assert.Equal(status.Cached is null, status.Modified is null);
        Assert.Equal(status.Cached is null, status.Free is null);
    }

    [Fact]
    public void GetStatus_PageListsFitInPhysicalMemory()
    {
        var status = Assert.NotNull(new Memory().GetStatus());
        Assert.SkipWhen(status.Cached is null, "Reading the page lists needs administrator rights.");
        var (cached, modified, free) = (status.Cached!.Value, status.Modified!.Value, status.Free!.Value);

        Assert.InRange(modified, 0UL, cached);
        Assert.InRange(cached + free, 0UL, status.Total);
    }

    [Theory]
    [InlineData(nameof(Memory.EmptyWorkingSets), ErrorPrivilegeNotHeld)]
    [InlineData(nameof(Memory.PurgeStandbyList), ErrorPrivilegeNotHeld)]
    [InlineData(nameof(Memory.FlushSystemFileCache), ErrorAccessDenied)]
    public void CleanStep_WithoutAdministratorRights_IsRefused(string step, int error)
    {
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "As administrator this would really clean memory.");
        var memory = new Memory();

        var problem = step switch
        {
            nameof(Memory.EmptyWorkingSets) => memory.EmptyWorkingSets(),
            nameof(Memory.PurgeStandbyList) => memory.PurgeStandbyList(),
            _ => memory.FlushSystemFileCache()
        };

        Assert.Equal(new Win32Exception(error).Message.TrimEnd('.'), problem);
    }

    [Fact]
    public void DescribeNtStatus_UsesTheWindowsMessage()
    {
        Assert.Equal(new Win32Exception(ErrorPrivilegeNotHeld).Message.TrimEnd('.'),
            Memory.DescribeNtStatus((NTSTATUS)StatusPrivilegeNotHeld));
    }

    [Theory]
    [InlineData(0xC0FFFFFFu, "0xC0FFFFFF")]
    [InlineData(0xE0001234u, "0xE0001234")]
    public void DescribeNtStatus_WithoutAWindowsMessage_ShowsTheCode(uint status, string expected)
    {
        Assert.Equal(expected, Memory.DescribeNtStatus((NTSTATUS)unchecked((int)status)));
    }
}
