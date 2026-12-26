using System.ComponentModel;
using MemCleaner.Setup;

namespace MemCleaner.Launch;

internal sealed class Launcher(
    IEnvironment environment,
    IRunningInstance runningInstance,
    ISingleInstance singleInstance,
    IExeCopy exeCopy,
    ILaunchActions actions)
{
    public int Run(string[] args)
    {
        if (args is [Uninstaller.Switch])
            return environment.IsAdministrator
                ? actions.Uninstall()
                : actions.RelaunchAsAdministrator(args, "to uninstall");

        var isUpdate = IsNewerThanRunning();
        if (!isUpdate && runningInstance.SignalClean())
            return 0;

        if (!environment.IsAdministrator)
            return actions.RelaunchAsAdministrator(args,
                isUpdate ? "to replace the older version that is running" : "to clean memory");

        if (isUpdate && !actions.CloseOlderVersion())
            return 1;

        using var claim = singleInstance.TryClaim();
        return claim is null ? actions.SignalStartingInstance() : actions.RunTray();
    }

    private bool IsNewerThanRunning()
    {
        try
        {
            return environment.ProcessPath is { } exe && runningInstance.ExePath() is { } running &&
                   exeCopy.Exists(running) && exeCopy.VersionOf(exe) > exeCopy.VersionOf(running);
        }
        catch (Win32Exception ex)
        {
            actions.ReportUnknownVersion(ex.Message);
            return false;
        }
    }
}
