using System.Collections.Generic;
using MemCleaner.Cleaning;
using MemCleaner.Reporting;
using MemCleaner.Setup;
using MemCleaner.Tray.UI;

namespace MemCleaner.Tray;

internal static class TrayApp
{
    private const int SignalAttempts = 20;
    private const int SignalRetryMs = 100;

    private const long MillisecondsPerMinute = 60_000;
    private const long MinutesPerHour = 60;
    private const long MinutesPerDay = 24 * MinutesPerHour;

    private static MemoryStatus? _lastStatus;
    private static bool _startWithWindows;
    private static (long AtMs, ulong? Freed)? _lastClean;

    private static string ClickHint =>
        TrayWindow.HotkeyRegistered ? $"\nClick or {TrayWindow.HotkeyName} to clean" : "\nClick to clean";

    public static int SignalStartingInstance()
    {
        for (var attempt = 0; attempt < SignalAttempts; attempt++)
        {
            Thread.Sleep(SignalRetryMs);
            if (RunningInstance.SignalClean())
                return 0;
        }

        ProblemReporter.Report("Not cleaned", $"Another {App.Name} is running but didn't respond.", false);
        return 1;
    }

    public static int Run()
    {
        var comResult = Com.Initialize();
        BackgroundMode.Enter();

        TrayWindow.CleanRequested += StartClean;
        TrayWindow.RefreshRequested += Refresh;
        TrayWindow.CleanFinished += OnCleanFinished;
        TrayWindow.MenuRequested += ShowMenu;
        if (TrayWindow.Create() is { } problem)
        {
            ProblemReporter.Report("Could not start", problem, true);
            return 1;
        }

        var warnings = Start(comResult);
        if (warnings.Count > 0)
            ProblemReporter.Report(App.Name, string.Join("\n", warnings), false);

        TrayWindow.RunMessageLoop();
        return 0;
    }

    public static string TimeAgo(long elapsedMs)
    {
        var minutes = elapsedMs / MillisecondsPerMinute;
        return minutes switch
        {
            < 1 => "just now",
            < MinutesPerHour => $"{minutes} min ago",
            < MinutesPerDay => $"{minutes / MinutesPerHour} h {minutes % MinutesPerHour} min ago",
            _ => $"{minutes / MinutesPerDay} d {minutes % MinutesPerDay / MinutesPerHour} h ago"
        };
    }

    private static List<string> Start(HRESULT comResult)
    {
        var warnings = TrayWindow.Start();
        if (!Cleaner.EnablePrivileges())
            warnings.Add("Could not enable the privileges needed to clean memory; cleaning may fail.");

        Refresh();
        if (ErrorLog.RegisterEventSource() is { } eventSourceError)
            warnings.Add($"Could not register the Event Log source: {eventSourceError}");

        if (comResult.Failed)
        {
            warnings.Add($"Could not start COM (error 0x{comResult.Value:X8}); Start with Windows won't work.");
            return warnings;
        }

        try
        {
            (_startWithWindows, var locationWarning) = StartupTask.CheckAtStartup();
            if (locationWarning is not null)
                warnings.Add(locationWarning);
        }
        catch (Exception ex)
        {
            warnings.Add($"Could not check Start with Windows: {ex.Message}");
        }

        return warnings;
    }

    private static void ShowMenu(int x, int y)
    {
        var command = TrayWindow.ShowMenu(x, y, CleanJob.IsRunning, _startWithWindows);
        switch (command)
        {
            case MenuCommand.None:
                break;
            case MenuCommand.Clean:
                StartClean();
                break;
            case MenuCommand.StartWithWindows:
                ToggleStartWithWindows();
                break;
            case MenuCommand.Exit:
                TrayWindow.Close();
                break;
            default:
                throw new InvalidOperationException($"Unknown menu command {(int)command}.");
        }
    }

    private static void StartClean()
    {
        if (CleanJob.TryStart(TrayWindow.PostCleanDone))
            Refresh();
    }

    private static void OnCleanFinished()
    {
        var (result, exception) = CleanJob.Finish();
        if (result is not null)
            _lastClean = (Environment.TickCount64, result.TotalFreed);
        Refresh();

        if (result is null)
            ProblemReporter.Report("Memory clean failed", exception?.Message ?? "Unknown error", true,
                exception?.ToString());
        else if (result.Failures.Count == 0)
            TrayIcon.ShowBalloon(result.Title, result.Summary, NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO);
        else
            ProblemReporter.Report(result.Title, result.Summary, false);
    }

    private static void ToggleStartWithWindows()
    {
        try
        {
            if (_startWithWindows)
            {
                StartupTask.Disable();
            }
            else if (StartupTask.Enable() is { } locationProblem)
            {
                ProblemReporter.Report("Can't start with Windows from here", locationProblem, false);
                return;
            }

            _startWithWindows = !_startWithWindows;
        }
        catch (Exception ex)
        {
            ProblemReporter.Report("Could not change Start with Windows", ex.Message, true, ex.ToString());
        }
    }

    private static void Refresh()
    {
        _lastStatus = Cleaner.ReadStatus() ?? _lastStatus;
        TrayIcon.Update(_lastStatus?.UsedPercent ?? IconRenderer.UnknownPercent, Tooltip(_lastStatus));
    }

    private static string Tooltip(MemoryStatus? status)
    {
        if (CleanJob.IsRunning)
            return $"{App.Name} — cleaning…";

        var text = status is { } current
            ? $"RAM {current.UsedPercent}% — {ByteSize.Format(current.Used)} / {ByteSize.Format(current.Total)}"
            : $"{App.Name} — memory use unavailable";
        if (status?.Cached is { } cached)
            text += $"\nCache {ByteSize.Format(cached)}";
        if (_lastClean is not { } lastClean)
            return text + ClickHint;

        var freed = lastClean.Freed is { } bytes ? $" (−{ByteSize.Format(bytes)})" : "";
        text += $"\nLast cleaned {TimeAgo(Environment.TickCount64 - lastClean.AtMs)}{freed}";
        return text + ClickHint;
    }
}
