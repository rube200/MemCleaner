using System.ComponentModel;
using MemCleaner.Launch;

namespace MemCleaner.Tests.Launch;

public sealed class LauncherTests
{
    private const string RunningExe = @"C:\Old\MemCleaner.exe";

    private static readonly string[] NoArgs = [];
    private static readonly string[] UninstallArgs = ["--uninstall"];

    private readonly LaunchActionsMock _actions = new();
    private readonly EnvironmentMock _environment = new();
    private readonly ExeCopyMock _exeCopy = new();
    private readonly RunningInstanceMock _runningInstance = new();
    private readonly SingleInstanceMock _singleInstance = new();

    private Launcher Launcher => new(_environment, _runningInstance, _singleInstance, _exeCopy, _actions);

    [Fact]
    public void Run_UninstallAsAdministrator_Uninstalls()
    {
        Assert.Equal(LaunchActionsMock.UninstallResult, Launcher.Run(UninstallArgs));
        Assert.Equal(nameof(ILaunchActions.Uninstall), _actions.Ran);
    }

    [Fact]
    public void Run_UninstallWithoutAdministrator_RelaunchesToUninstall()
    {
        _environment.IsAdministrator = false;

        Assert.Equal(LaunchActionsMock.RelaunchResult, Launcher.Run(UninstallArgs));
        Assert.Equal((UninstallArgs, "to uninstall"), _actions.Relaunched);
    }

    [Fact]
    public void Run_UninstallWithMoreArguments_StartsNormally()
    {
        Assert.Equal(LaunchActionsMock.TrayResult, Launcher.Run(["--uninstall", "--now"]));
    }

    [Fact]
    public void Run_WhenTheTrayIsAlreadyRunning_AsksItToCleanAndStops()
    {
        _runningInstance.AnswersAfter = 1;

        Assert.Equal(0, Launcher.Run(NoArgs));
        Assert.Null(_actions.Ran);
    }

    [Fact]
    public void Run_WithoutAdministratorWhileTheTrayIsRunning_OnlyAsksItToClean()
    {
        _environment.IsAdministrator = false;
        _runningInstance.AnswersAfter = 1;

        Assert.Equal(0, Launcher.Run(NoArgs));
        Assert.Null(_actions.Relaunched);
    }

    [Fact]
    public void Run_WithoutAdministrator_RelaunchesToCleanMemory()
    {
        _environment.IsAdministrator = false;

        Assert.Equal(LaunchActionsMock.RelaunchResult, Launcher.Run(NoArgs));
        Assert.Equal((NoArgs, "to clean memory"), _actions.Relaunched);
    }

    [Fact]
    public void Run_FirstInstance_RunsTheTrayAndReleasesTheClaimAfter()
    {
        Assert.Equal(LaunchActionsMock.TrayResult, Launcher.Run(NoArgs));
        Assert.Equal(nameof(ILaunchActions.RunTray), _actions.Ran);
        Assert.True(_singleInstance.Released);
    }

    [Fact]
    public void Run_WhileAnotherCopyIsStarting_SignalsIt()
    {
        _singleInstance.AlreadyClaimed = true;

        Assert.Equal(LaunchActionsMock.SignalResult, Launcher.Run(NoArgs));
        Assert.Equal(nameof(ILaunchActions.SignalStartingInstance), _actions.Ran);
    }

    [Fact]
    public void Run_NewerThanTheRunningOne_ClosesItAndRunsTheTray()
    {
        RunOlderVersion();

        Assert.Equal(LaunchActionsMock.TrayResult, Launcher.Run(NoArgs));
        Assert.True(_actions.ClosedOlderVersion);
    }

    [Fact]
    public void Run_NewerThanTheRunningOneWithoutAdministrator_RelaunchesToReplaceIt()
    {
        RunOlderVersion();
        _environment.IsAdministrator = false;

        Assert.Equal(LaunchActionsMock.RelaunchResult, Launcher.Run(NoArgs));
        Assert.Equal((NoArgs, "to replace the older version that is running"), _actions.Relaunched);
        Assert.False(_actions.ClosedOlderVersion);
    }

    [Fact]
    public void Run_WhenTheOlderVersionDoesNotClose_Stops()
    {
        RunOlderVersion();
        _actions.OlderVersionCloses = false;

        Assert.Equal(1, Launcher.Run(NoArgs));
        Assert.Null(_actions.Ran);
    }

    [Theory]
    [InlineData("1.2")]
    [InlineData("1.3")]
    public void Run_NotNewerThanTheRunningOne_OnlyAsksItToClean(string running)
    {
        RunOlderVersion();
        _exeCopy.Versions[RunningExe] = Version.Parse(running);

        AssertOnlyCleans();
    }

    [Fact]
    public void Run_WhenTheRunningExeIsGone_OnlyAsksItToClean()
    {
        RunOlderVersion();
        Assert.True(_exeCopy.Missing.Add(RunningExe));

        AssertOnlyCleans();
    }

    [Fact]
    public void Run_WithoutAnOwnPath_OnlyAsksItToClean()
    {
        RunOlderVersion();
        _environment.ProcessPath = null;

        AssertOnlyCleans();
    }

    [Fact]
    public void Run_WhenTheRunningVersionCannotBeRead_ReportsItAndOnlyAsksItToClean()
    {
        RunOlderVersion();
        _runningInstance.ExePathFails = new Win32Exception(5, "Access is denied.");

        AssertOnlyCleans();
        Assert.Equal("Access is denied.", _actions.UnknownVersion);
    }

    private void RunOlderVersion()
    {
        _runningInstance.Exe = RunningExe;
        _runningInstance.AnswersAfter = 1;
        _exeCopy.Installed = true;
        _exeCopy.Versions[RunningExe] = new Version(1, 1);
        _exeCopy.Versions[EnvironmentMock.InstalledExe] = new Version(1, 2);
    }

    private void AssertOnlyCleans()
    {
        Assert.Equal(0, Launcher.Run(NoArgs));
        Assert.Null(_actions.Ran);
        Assert.False(_actions.ClosedOlderVersion);
    }
}
