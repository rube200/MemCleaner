using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using MemCleaner.Reporting;

namespace MemCleaner.Setup;

internal sealed class Uninstaller(
    ICom com,
    IRunningInstance runningInstance,
    StartupTask startupTask,
    IFileDeletion files,
    IEnvironment environment,
    ProblemReporter reporter)
{
    public const string Switch = "--uninstall";

    private const string FailedTitle = "Not uninstalled";
    private const uint ExitTimeoutMs = 5000;
    private const string ParkedExtension = ".deleted";

    public int Run()
    {
        var comResult = com.Initialize();
        if (comResult.Failed)
            return Fail($"Could not start COM (error 0x{comResult.Value:X8}).");

        bool stopped;
        try
        {
            stopped = runningInstance.Stop(ExitTimeoutMs);
        }
        catch (Win32Exception ex)
        {
            return Fail($"Could not close the running {App.Name}: {ex.Message}");
        }

        if (!stopped)
            return Fail($"{App.Name} is still running. Exit it and try again.");

        bool removedTask;
        try
        {
            removedTask = startupTask.Disable();
        }
        catch (Exception ex)
        {
            return Fail($"Could not remove the Start with Windows task: {ex.Message}");
        }

        var removed = removedTask ? "Removed the startup task. " : "";
        var deletion = environment.ProcessPath is { } exePath
            ? RemoveExe(exePath)
            : $"You can delete {App.Name}.exe now.";
        reporter.Inform("Uninstalled", removed + deletion);
        return 0;
    }

    public string RemoveExe(string exePath)
    {
        var folder = Path.GetDirectoryName(exePath);
        var parked = Path.Combine(environment.TempFolder, $"{App.Name}-{Guid.NewGuid():N}{ParkedExtension}");
        if (!files.Move(exePath, parked))
            return RemoveAtRestart(exePath, IsOwnFolder(folder) ? folder : null);

        var message = $"Deleted {Path.GetFileName(exePath)}.";
        if (IsOwnFolder(folder) && !files.RemoveEmptyFolder(folder))
            message += " Its folder was kept because it still has other files in it.";
        if (!files.AtRestart(parked))
            message += $" A copy was left at {parked}; you can delete it.";
        return message;
    }

    private int Fail(string text)
    {
        reporter.ReportWithoutTray(FailedTitle, text, Severity.Error);
        return 1;
    }

    private static bool IsOwnFolder([NotNullWhen(true)] string? folder)
    {
        return folder is not null &&
               string.Equals(Path.GetFileName(folder), App.Name, StringComparison.OrdinalIgnoreCase);
    }

    private string RemoveAtRestart(string exePath, string? ownFolder)
    {
        var exeName = Path.GetFileName(exePath);
        var renamed = exePath + ParkedExtension;
        if (!files.Move(exePath, renamed))
            return $"You can delete {exeName} now.";

        if (!files.AtRestart(renamed))
            return $"You can delete {Path.GetFileName(renamed)} now.";

        if (ownFolder is not null && !files.AtRestart(ownFolder))
            return $"{exeName} will be deleted when you restart Windows; delete its folder afterwards.";

        return $"{exeName} will be deleted when you restart Windows.";
    }
}
