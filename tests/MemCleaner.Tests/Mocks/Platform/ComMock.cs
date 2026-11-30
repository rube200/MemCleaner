using Windows.Win32.Foundation;
using MemCleaner.Platform;

namespace MemCleaner.Tests.Mocks.Platform;

internal sealed class ComMock : ICom
{
    public HRESULT Result { get; set; }

    public HRESULT Initialize()
    {
        return Result;
    }
}
