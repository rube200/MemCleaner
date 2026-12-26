using System.ComponentModel;

namespace MemCleaner.Platform;

internal static class RunningInstanceExtensions
{
    private const uint ExitTimeoutMs = 5000;

    public static string? Close(this IRunningInstance runningInstance)
    {
        try
        {
            return runningInstance.Stop(ExitTimeoutMs)
                ? null
                : $"{App.Name} is still running. Exit it and try again.";
        }
        catch (Win32Exception ex)
        {
            return $"Could not close the running {App.Name}: {ex.Message}";
        }
    }
}
