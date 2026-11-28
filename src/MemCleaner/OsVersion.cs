using System.Runtime.Versioning;

namespace MemCleaner;

internal static class OsVersion
{
    [SupportedOSPlatformGuard("windows10.0.14393")]
    public static bool IsSupported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393);
}
