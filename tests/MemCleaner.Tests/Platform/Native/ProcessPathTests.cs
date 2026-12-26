using System.Diagnostics;
using System.IO;
using MemCleaner.Platform.Native;
using MemCleaner.Setup.Native;

namespace MemCleaner.Tests.Platform.Native;

public sealed class ProcessPathTests
{
    [Fact]
    public void Of_ThisProcess_LeadsToItsExe()
    {
        var exe = Environment.ProcessPath;
        Assert.NotNull(exe);

        var path = ProcessPath.Of((uint)Environment.ProcessId);

        Assert.NotNull(path);
        Assert.EndsWith(exe[Path.GetPathRoot(exe)!.Length..], path, StringComparison.OrdinalIgnoreCase);
        var copy = new ExeCopy();
        Assert.True(copy.Exists(path));
        Assert.Equal(copy.VersionOf(exe), copy.VersionOf(path));
    }

    [Fact]
    public void Of_AProcessOfAnotherAccount_LeadsToItsExe()
    {
        var processes = Process.GetProcessesByName("winlogon");
        Assert.NotEmpty(processes);

        var path = ProcessPath.Of((uint)processes[0].Id);

        Assert.EndsWith(@"\System32\winlogon.exe", path, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Of_AProcessThatEnded_IsNull()
    {
        Assert.Null(ProcessPath.Of(uint.MaxValue - 3));
    }
}
