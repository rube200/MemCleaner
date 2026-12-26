using MemCleaner.Cleaning.Native;
using MemCleaner.Platform.Native;
using MemCleaner.Reporting;
using MemCleaner.Reporting.Native;
using MemCleaner.Setup.Native;
using MemCleaner.Tray.Native;

namespace MemCleaner;

internal static class Program
{
    private const string SingleInstanceMutex = @"Local\" + App.Name + ".SingleInstance";

    private static int Main(string[] args)
    {
        var environment = new SystemEnvironment();
        using var exeCopy = new ExeCopy();
        var root = new CompositionRoot(new SystemServices(new Com(), environment,
            new SingleInstance(SingleInstanceMutex), new RunningInstance(), new ShellRunAs(),
            new LogFile(LogFile.DefaultFolder(environment), environment.IsAdministrator),
            new EventLogWriter(), new StandaloneNotification(), new ScheduledTasks(), new FileDeletion(),
            new AdminFileAccess(), exeCopy, new Memory(),
            new Privileges(), new BackgroundMode(), new NotifyIconShell(), new IconFactory(),
            new NativeWindow(), TimeProvider.System));
        AppDomain.CurrentDomain.UnhandledException += (_, e) => root.ReportCrash(e.ExceptionObject);
        return root.Run(args);
    }
}
