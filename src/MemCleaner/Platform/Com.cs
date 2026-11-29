using Windows.Win32.System.Com;

namespace MemCleaner.Platform;

internal static class Com
{
    public static HRESULT Initialize()
    {
        return PInvoke.CoInitializeEx(COINIT.COINIT_MULTITHREADED);
    }
}
