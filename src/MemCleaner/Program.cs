using System.IO;
using MemCleaner.Cleaning;
using MemCleaner.Cleaning.Native;
using MemCleaner.Platform.Native;
using MemCleaner.Reporting;
using MemCleaner.Reporting.Native;
using MemCleaner.Reporting.UI;
using MemCleaner.Setup;
using MemCleaner.Setup.Native;
using MemCleaner.Tray;
using MemCleaner.Tray.UI;

namespace MemCleaner;

internal sealed class Program : ILaunchActions
{
    private const string SingleInstanceMutex = @"Local\" + App.Name + ".SingleInstance";

    private readonly Com _com = new();
    private readonly SystemEnvironment _environment = new();
    private readonly IEventLog _eventLog = new EventLogWriter();
    private readonly ProblemReporter _reporter;
    private readonly IRunningInstance _runningInstance = new RunningInstance();
    private readonly TimeProvider _time = TimeProvider.System;
    private readonly TrayIcon _trayIcon;

    private Program()
    {
        _reporter = new ProblemReporter(new ErrorLog(new LogFile(LogFolder()), _eventLog),
            new StandaloneNotification());
        _trayIcon = new TrayIcon(_reporter);
    }

    public int Uninstall()
    {
        var uninstaller = new Uninstaller(_com, _runningInstance, CreateStartupTask(), new FileDeletion(),
            _environment, _reporter);
        return uninstaller.Run();
    }

    public int RelaunchAsAdministrator(string[] args, string purpose)
    {
        return new Elevation(new ShellRunAs(), _environment, _reporter).RelaunchAsAdministrator(args, purpose);
    }

    public int RunTray()
    {
        IBackgroundMode backgroundMode = new BackgroundMode();
        var cleaner = new Cleaner(new Memory(), new Privileges());
        ITrayWindow window = new TrayWindow(_trayIcon, _reporter, new UnexpectedErrors(_reporter, _time));
        var tray = new TrayApp(window, _trayIcon, cleaner, new CleanJob(cleaner, backgroundMode), CreateStartupTask(),
            _reporter, _eventLog, backgroundMode, _com, _time);
        return tray.Run();
    }

    public int SignalStartingInstance()
    {
        return new StartingInstance(_runningInstance, _reporter).Signal();
    }

    private static int Main(string[] args)
    {
        return new Program().Launch(args);
    }

    private int Launch(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportCrash(e.ExceptionObject);
        return new Launcher(_environment, _runningInstance, new SingleInstance(SingleInstanceMutex), this).Run(args);
    }

    private string LogFolder()
    {
        var root = _environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root.Length > 0 ? root : _environment.TempFolder, App.Name);
    }

    private void ReportCrash(object exceptionObject)
    {
        var exception = exceptionObject as Exception;
        _trayIcon.Remove();
        _reporter.ReportWithoutTray("Unexpected error, closing", exception?.Message ?? "Unknown error", Severity.Error,
            exception?.ToString());
    }

    private StartupTask CreateStartupTask()
    {
        return new StartupTask(new ScheduledTasks(), _environment);
    }
}
