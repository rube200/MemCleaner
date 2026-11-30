using MemCleaner.Launch;

namespace MemCleaner.Tests.Launch;

public sealed class LauncherTests
{
    private static readonly string[] NoArgs = [];
    private static readonly string[] UninstallArgs = ["--uninstall"];

    private readonly LaunchActionsMock _actions = new();
    private readonly EnvironmentMock _environment = new();
    private readonly RunningInstanceMock _runningInstance = new();
    private readonly SingleInstanceMock _singleInstance = new();

    private Launcher Launcher => new(_environment, _runningInstance, _singleInstance, _actions);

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
}
