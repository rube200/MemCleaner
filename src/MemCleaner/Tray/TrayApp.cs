using System.Collections.Generic;
using MemCleaner.Cleaning;
using MemCleaner.Reporting;
using MemCleaner.Setup;

namespace MemCleaner.Tray;

internal sealed class TrayApp(
    ITrayWindow window,
    ITrayIcon icon,
    Cleaner cleaner,
    CleanJob cleanJob,
    StartupTask startupTask,
    ProblemReporter reporter,
    IEventLog eventLog,
    IBackgroundMode backgroundMode,
    ICom com,
    TimeProvider time) : ITrayWindowListener
{
    private static readonly TimeSpan RemoteCleanCooldown = TimeSpan.FromSeconds(10);

    private (long At, ulong? Freed)? _lastClean;
    private MemoryStatus? _lastStatus;
    private bool _startWithWindows;

    private (TimeSpan Ago, ulong? Freed)? LastClean =>
        _lastClean is { } clean ? (time.GetElapsedTime(clean.At), clean.Freed) : null;

    public void OnCleanRequested()
    {
        if (cleanJob.TryStart(window.PostCleanDone))
            Refresh();
    }

    public void OnRemoteCleanRequested()
    {
        if (_lastClean is { } lastClean && time.GetElapsedTime(lastClean.At) < RemoteCleanCooldown)
            return;

        OnCleanRequested();
    }

    public void OnCleanFinished()
    {
        switch (cleanJob.Finish())
        {
            case ({ } result, _):
                _lastClean = (time.GetTimestamp(), result.TotalFreed);
                Refresh();
                if (result.Failures.Count == 0)
                    icon.Show(new Notification(result.Title, result.Summary, NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO));
                else
                    reporter.Report(result.Title, result.Summary, Severity.Warning);
                break;
            case (_, { } exception):
                Refresh();
                reporter.Report("Memory clean failed", exception.Message, Severity.Error, exception.ToString());
                break;
        }
    }

    public void OnRefreshRequested()
    {
        Refresh();
    }

    public void OnMenuRequested(int x, int y)
    {
        var command = window.ShowMenu(x, y, cleanJob.IsRunning, _startWithWindows);
        switch (command)
        {
            case MenuCommand.None:
                break;
            case MenuCommand.Clean:
                OnCleanRequested();
                break;
            case MenuCommand.StartWithWindows:
                ToggleStartWithWindows();
                break;
            case MenuCommand.Exit:
                window.Close();
                break;
            default:
                throw new InvalidOperationException($"Unknown menu command {(int)command}.");
        }
    }

    public int Run()
    {
        if (window.Create(this) is { } problem)
        {
            reporter.Report("Could not start", problem, Severity.Error);
            return 1;
        }

        var warnings = Start();
        if (warnings.Count > 0)
            reporter.Report(App.Name, string.Join("\n", warnings), Severity.Warning);

        window.RunMessageLoop();
        return 0;
    }

    private List<string> Start()
    {
        var warnings = window.Start();
        try
        {
            startupTask.LockExe();
        }
        catch (Exception ex)
        {
            warnings.Add($"Could not lock {App.Name}.exe, so it can't copy itself to Program Files: {ex.Message}");
        }

        if (!backgroundMode.Enter())
            warnings.Add("Could not turn on efficiency mode.");

        if (!cleaner.EnablePrivileges())
            warnings.Add("Could not enable the privileges needed to clean memory; cleaning may fail.");

        Refresh();
        if (eventLog.RegisterSource() is { } eventSourceError)
            warnings.Add($"Could not register the Event Log source: {eventSourceError}");

        if (com.Initialize() is { Failed: true } comResult)
        {
            warnings.Add($"Could not start COM (error 0x{comResult.Value:X8}); Start with Windows won't work.");
            return warnings;
        }

        try
        {
            if (startupTask.OutdatedCopy() is { } outdated)
            {
                _startWithWindows = true;
                if (Update(outdated) is { } updateProblem)
                    warnings.Add(updateProblem);
                else
                    ShowInstalled($"{App.Name} is updated", outdated);

                return warnings;
            }

            (_startWithWindows, var locationWarning) = startupTask.SyncAtStartup();
            if (locationWarning is not null)
                warnings.Add(locationWarning);
        }
        catch (Exception ex)
        {
            warnings.Add($"Could not check Start with Windows: {ex.Message}");
        }

        return warnings;
    }

    private string? Update(string path)
    {
        try
        {
            return startupTask.InstallAndEnable(path);
        }
        catch (Exception ex)
        {
            return $"Could not update {path}: {ex.Message}";
        }
    }

    private void Refresh()
    {
        _lastStatus = cleaner.ReadStatus() ?? _lastStatus;
        icon.Update(_lastStatus?.UsedPercent,
            Tooltip.Build(_lastStatus, cleanJob.IsRunning, LastClean, window.RegisteredHotkey));
    }

    private void ToggleStartWithWindows()
    {
        try
        {
            if (_startWithWindows)
            {
                if (!startupTask.Disable())
                    reporter.Report("Start with Windows", "It was already turned off outside MemCleaner.",
                        Severity.Warning);
            }
            else if (startupTask.InstallPath() is { } path)
            {
                InstallAndStartWithWindows(path);
                return;
            }
            else if (startupTask.Enable() is { } locationProblem)
            {
                reporter.Report("Can't start with Windows from here", locationProblem, Severity.Warning);
                return;
            }

            _startWithWindows = !_startWithWindows;
        }
        catch (Exception ex)
        {
            reporter.Report("Could not change Start with Windows", ex.Message, Severity.Error, ex.ToString());
        }
    }

    private void InstallAndStartWithWindows(string path)
    {
        if (startupTask.InstallAndEnable(path) is { } problem)
        {
            reporter.Report("Can't start with Windows", problem, Severity.Warning);
            return;
        }

        _startWithWindows = true;
        ShowInstalled("Start with Windows is on", path);
    }

    private void ShowInstalled(string title, string path)
    {
        icon.Show(new Notification(title,
            $"{App.Name} will start from {path}. Use that copy from now on; you can delete this one after you exit it.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO));
    }
}
