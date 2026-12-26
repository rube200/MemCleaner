using MemCleaner.Cleaning;
using MemCleaner.Launch;
using MemCleaner.Reporting;
using MemCleaner.Setup;
using MemCleaner.Tray;

namespace MemCleaner;

internal sealed class CompositionRoot : ILaunchActions
{
    private readonly ProblemReporter _reporter;
    private readonly SystemServices _services;
    private readonly TrayIcon _trayIcon;

    public CompositionRoot(SystemServices services)
    {
        _services = services;
        _reporter = new ProblemReporter(new ErrorLog(services.LogFile, services.EventLog), services.Notifier);
        _trayIcon = new TrayIcon(_reporter, services.NotifyIconShell, services.IconFactory);
    }

    public int Uninstall()
    {
        var uninstaller = new Uninstaller(_services.Com, _services.RunningInstance, CreateStartupTask(),
            _services.FileDeletion, _services.Environment, _reporter);
        return uninstaller.Run();
    }

    public int RelaunchAsAdministrator(string[] args, string purpose)
    {
        return new Elevation(_services.ShellRunAs, _services.Environment, _reporter)
            .RelaunchAsAdministrator(args, purpose);
    }

    public void ReportUnknownVersion(string problem)
    {
        _reporter.Report($"Could not check the version of the running {App.Name}", problem, Severity.Warning);
    }

    public bool CloseOlderVersion()
    {
        if (_services.RunningInstance.Close() is not { } problem)
            return true;

        _reporter.Report("Could not start the newer version", problem, Severity.Error);
        return false;
    }

    public int RunTray()
    {
        var cleaner = new Cleaner(_services.Memory, _services.Privileges);
        var window = new TrayWindow(_services.Window, _trayIcon, _reporter,
            new UnexpectedErrors(_reporter, _services.Time));
        var tray = new TrayApp(window, _trayIcon, cleaner, new CleanJob(cleaner, _services.BackgroundMode),
            CreateStartupTask(), _reporter, _services.EventLog, _services.BackgroundMode, _services.Com,
            _services.Time);
        return tray.Run();
    }

    public int SignalStartingInstance()
    {
        return new StartingInstance(_services.RunningInstance, _reporter).Signal();
    }

    public int Run(string[] args)
    {
        return new Launcher(_services.Environment, _services.RunningInstance, _services.SingleInstance,
            _services.ExeCopy, this).Run(args);
    }

    public void ReportCrash(object exceptionObject)
    {
        var exception = exceptionObject as Exception;
        _trayIcon.Remove();
        _reporter.ReportWithoutTray("Unexpected error, closing", exception?.Message ?? "Unknown error", Severity.Error,
            exception?.ToString());
    }

    private StartupTask CreateStartupTask()
    {
        return new StartupTask(_services.ScheduledTasks, _services.FileAccess, _services.ExeCopy,
            _services.Environment);
    }
}
