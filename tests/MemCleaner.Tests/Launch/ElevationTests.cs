using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using MemCleaner.Launch;

namespace MemCleaner.Tests.Launch;

public sealed partial class ElevationTests
{
    private readonly EnvironmentMock _environment = new();
    private readonly ReportingMock _reporting = new();
    private readonly ShellRunAsMock _runAs = new();

    private Elevation Elevation => new(_runAs, _environment, _reporting.Reporter);

    [Theory]
    [InlineData]
    [InlineData("--uninstall")]
    [InlineData("two words")]
    [InlineData("")]
    [InlineData("tab\there")]
    [InlineData("say \"hi\"")]
    [InlineData(@"C:\dir\")]
    [InlineData(@"C:\my dir\")]
    [InlineData(@"a\""b", @"back\\slash")]
    [InlineData("\"")]
    [InlineData(@"\")]
    [InlineData(@"\\")]
    [InlineData(@"a b\\")]
    [InlineData(@"\""")]
    [InlineData(@"--path=C:\my dir\")]
    [InlineData("ünïcødé ✓")]
    [InlineData("  ")]
    public void CommandLine_RoundTripsThroughWindowsParser(params string[] arguments)
    {
        Assert.Equal(arguments, Parse(Elevation.CommandLine(arguments)));
    }

    [Theory]
    [InlineData("--uninstall")]
    [InlineData(@"C:\dir\file.exe")]
    public void CommandLine_LeavesPlainArgumentsUnquoted(string argument)
    {
        Assert.Equal(argument, Elevation.CommandLine([argument]));
    }

    [Fact]
    public void CommandLine_SeparatesArgumentsWithOneSpace()
    {
        Assert.Equal("--a --b", Elevation.CommandLine(["--a", "--b"]));
    }

    [Fact]
    public void RelaunchAsAdministrator_StartsThisExeWithTheSameArguments()
    {
        Assert.Equal(0, Elevation.RelaunchAsAdministrator(["--uninstall", "two words"], "to uninstall"));
        Assert.Equal((EnvironmentMock.InstalledExe, "--uninstall \"two words\""), _runAs.Started);
        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void RelaunchAsAdministrator_WhenTheUserSaysNo_ExplainsWhyAdminIsNeeded()
    {
        _runAs.Error = (int)WIN32_ERROR.ERROR_CANCELLED;

        Assert.Equal(1, Elevation.RelaunchAsAdministrator([], "to clean memory"));
        Assert.Equal(
            new Notification("Not started", "MemCleaner needs administrator rights to clean memory.",
                NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING), Assert.Single(_reporting.Notifier.Shown));
    }

    [Fact]
    public void RelaunchAsAdministrator_WhenWindowsFails_ShowsItsMessage()
    {
        _runAs.Error = (int)WIN32_ERROR.ERROR_FILE_NOT_FOUND;

        Assert.Equal(1, Elevation.RelaunchAsAdministrator([], "to clean memory"));
        var shown = Assert.Single(_reporting.Notifier.Shown);
        Assert.Equal("Could not restart as administrator", shown.Title);
        Assert.Equal(new Win32Exception((int)WIN32_ERROR.ERROR_FILE_NOT_FOUND).Message, shown.Text);
        Assert.Equal(NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR, shown.Flags);
    }

    [Fact]
    public void RelaunchAsAdministrator_WithoutAnExePath_DoesNotTry()
    {
        _environment.ProcessPath = null;

        Assert.Equal(1, Elevation.RelaunchAsAdministrator([], "to clean memory"));
        Assert.Null(_runAs.Started);
        Assert.Equal("Could not find the path of this executable.", Assert.Single(_reporting.Notifier.Shown).Text);
    }

    private static string[] Parse(string commandLine)
    {
        var argv = CommandLineToArgvW("program.exe " + commandLine, out var count);
        Assert.NotEqual(IntPtr.Zero, argv);

        var arguments = new string[count - 1];
        for (var i = 1; i < count; i++)
            arguments[i - 1] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size))!;

        Assert.Equal(IntPtr.Zero, LocalFree(argv));
        return arguments;
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr CommandLineToArgvW(string commandLine, out int count);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr LocalFree(IntPtr memory);
}
