namespace MemCleaner.Platform.Native;

internal static class WindowMessages
{
    public const uint TrayIconCallback = PInvoke.WM_APP + 1;

    public const uint CleanDone = PInvoke.WM_APP + 2;

    public const uint RemoteClean = PInvoke.WM_APP + 3;
    public const uint RemoteExit = PInvoke.WM_APP + 4;
}
