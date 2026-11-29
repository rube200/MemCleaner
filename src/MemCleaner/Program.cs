using MemCleaner;
using MemCleaner.Reporting;
using MemCleaner.Setup;
using MemCleaner.Tray;
using MemCleaner.Tray.UI;

const string singleInstanceMutex = @"Local\MemCleaner.SingleInstance";

AppDomain.CurrentDomain.UnhandledException += static (_, e) =>
{
    var exception = e.ExceptionObject as Exception;
    TrayIcon.Remove();
    ProblemReporter.ReportWithoutTray("Unexpected error, closing", exception?.Message ?? "Unknown error", true,
        exception?.ToString());
};

if (args is [Uninstaller.Switch])
    return Environment.IsPrivilegedProcess
        ? Uninstaller.Run()
        : Elevation.RelaunchAsAdministrator(args, "to uninstall");

if (RunningInstance.SignalClean())
    return 0;

if (!Environment.IsPrivilegedProcess)
    return Elevation.RelaunchAsAdministrator(args, "to clean memory");

using var singleInstance = new Mutex(true, singleInstanceMutex, out var isFirstInstance);
return isFirstInstance ? TrayApp.Run() : TrayApp.SignalStartingInstance();
