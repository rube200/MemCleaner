using MemCleaner.Cleaning;
using MemCleaner.Reporting;
using MemCleaner.Setup;
using MemCleaner.Tray;

namespace MemCleaner;

internal sealed record SystemServices(
    ICom Com,
    IEnvironment Environment,
    ISingleInstance SingleInstance,
    IRunningInstance RunningInstance,
    IShellRunAs ShellRunAs,
    ILogFile LogFile,
    IEventLog EventLog,
    INotifier Notifier,
    IScheduledTasks ScheduledTasks,
    IFileDeletion FileDeletion,
    IFileAccess FileAccess,
    IExeCopy ExeCopy,
    IMemory Memory,
    IPrivileges Privileges,
    IBackgroundMode BackgroundMode,
    INotifyIconShell NotifyIconShell,
    IIconFactory IconFactory,
    INativeWindow Window,
    TimeProvider Time);
