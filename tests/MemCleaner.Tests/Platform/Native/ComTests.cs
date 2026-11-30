using System.Threading;
using Windows.Win32.Foundation;
using MemCleaner.Platform.Native;

namespace MemCleaner.Tests.Platform.Native;

public sealed class ComTests
{
    [Fact]
    public void Initialize_OnAWorkerThread_Succeeds()
    {
        HRESULT result = default;
        var thread = new Thread(() => result = new Com().Initialize());
        thread.Start();
        thread.Join();

        Assert.True(result.Succeeded);
    }
}
