using MemCleaner.Platform;

namespace MemCleaner.Tests.Mocks.Platform;

internal sealed class BackgroundModeMock : IBackgroundMode
{
    public bool EnterSucceeds { get; set; } = true;

    public List<int> FullSpeedThreads { get; } = [];

    public bool Enter()
    {
        return EnterSucceeds;
    }

    public void RunCurrentThreadAtFullSpeed()
    {
        FullSpeedThreads.Add(Environment.CurrentManagedThreadId);
    }
}
