using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Com;

namespace MemCleaner;

internal static class Uninstaller
{
    public const string Switch = "--uninstall";

    private const string FailedTitle = "Not uninstalled";
    private const uint ExitTimeoutMs = 5000;
    private const string ParkedExtension = ".deleted";

    public static int Run()
    {
        var comResult = PInvoke.CoInitializeEx(COINIT.COINIT_MULTITHREADED);
        if (comResult.Failed)
            return Fail($"Could not start COM (error 0x{comResult.Value:X8}).");

        bool stopped;
        try
        {
            stopped = StopRunningInstance();
        }
        catch (Win32Exception ex)
        {
            return Fail($"Could not close the running {TrayApp.AppName}: {ex.Message}");
        }

        if (!stopped)
            return Fail($"{TrayApp.AppName} is still running. Exit it and try again.");

        bool removedTask;
        try
        {
            removedTask = StartupTask.Disable();
        }
        catch (Exception ex)
        {
            return Fail($"Could not remove the Start with Windows task: {ex.Message}");
        }

        var removed = removedTask ? "Removed the startup task. " : "";
        var deletion = Environment.ProcessPath is { } exePath
            ? RemoveExe(exePath, Path.GetTempPath())
            : $"You can delete {TrayApp.AppName}.exe now.";
        StandaloneNotification.Show("Uninstalled", removed + deletion, NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO);
        return 0;
    }

    public static string RemoveExe(string exePath, string parkingFolder)
    {
        var folder = Path.GetDirectoryName(exePath);
        var parked = Path.Combine(parkingFolder, $"{TrayApp.AppName}-{Guid.NewGuid():N}{ParkedExtension}");
        if (!PInvoke.MoveFileEx(exePath, parked, MOVE_FILE_FLAGS.MOVEFILE_REPLACE_EXISTING))
            return RemoveAtRestart(exePath, IsOwnFolder(folder) ? folder : null);

        var message = $"Deleted {Path.GetFileName(exePath)}.";
        if (IsOwnFolder(folder) && !RemoveFolderNow(folder))
            message += " Its folder was kept because it still has other files in it.";
        if (!DeleteAtRestart(parked))
            message += $" A copy was left at {parked}; you can delete it.";
        return message;
    }

    private static string RemoveAtRestart(string exePath, string? ownFolder)
    {
        var exeName = Path.GetFileName(exePath);
        var renamed = exePath + ParkedExtension;
        if (!PInvoke.MoveFileEx(exePath, renamed, MOVE_FILE_FLAGS.MOVEFILE_REPLACE_EXISTING))
            return $"You can delete {exeName} now.";

        if (!DeleteAtRestart(renamed))
            return $"You can delete {Path.GetFileName(renamed)} now.";

        if (ownFolder is not null && !DeleteAtRestart(ownFolder))
            return $"{exeName} will be deleted when you restart Windows; delete its folder afterwards.";

        return $"{exeName} will be deleted when you restart Windows.";
    }

    private static bool IsOwnFolder([NotNullWhen(true)] string? folder)
    {
        return folder is not null &&
               string.Equals(Path.GetFileName(folder), TrayApp.AppName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool RemoveFolderNow(string folder)
    {
        Environment.CurrentDirectory = Environment.SystemDirectory;
        return PInvoke.RemoveDirectory(folder);
    }

    private static bool DeleteAtRestart(string path)
    {
        return PInvoke.MoveFileEx(path, null, MOVE_FILE_FLAGS.MOVEFILE_DELAY_UNTIL_REBOOT);
    }

    private static bool StopRunningInstance()
    {
        using var instance = TrayApp.OpenRunningInstance();
        if (instance is null)
            return true;

        _ = TrayApp.SignalExit();
        return PInvoke.WaitForSingleObject(instance, ExitTimeoutMs) == WAIT_EVENT.WAIT_OBJECT_0;
    }

    private static int Fail(string text)
    {
        StandaloneNotification.Show(FailedTitle, text, NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR);
        return 1;
    }
}
