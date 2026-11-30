using MemCleaner.Setup;

namespace MemCleaner.Launch;

internal sealed class Launcher(
    IEnvironment environment,
    IRunningInstance runningInstance,
    ISingleInstance singleInstance,
    ILaunchActions actions)
{
    public int Run(string[] args)
    {
        if (args is [Uninstaller.Switch])
            return environment.IsAdministrator
                ? actions.Uninstall()
                : actions.RelaunchAsAdministrator(args, "to uninstall");

        if (runningInstance.SignalClean())
            return 0;

        if (!environment.IsAdministrator)
            return actions.RelaunchAsAdministrator(args, "to clean memory");

        using var claim = singleInstance.TryClaim();
        return claim is null ? actions.SignalStartingInstance() : actions.RunTray();
    }
}
