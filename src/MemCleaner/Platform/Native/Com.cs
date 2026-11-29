using Windows.Win32.System.Com;

namespace MemCleaner.Platform.Native;

internal sealed class Com : ICom
{
    public HRESULT Initialize()
    {
        return PInvoke.CoInitializeEx(COINIT.COINIT_MULTITHREADED);
    }
}
