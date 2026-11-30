using MemCleaner.Tray;

namespace MemCleaner.Tests.Mocks.Tray;

internal sealed class TrayWindowListenerMock : ITrayWindowListener
{
    public List<string> Calls { get; } = [];

    public (int X, int Y)? MenuAt { get; private set; }

    public Exception? Throws { get; set; }

    public void OnCleanRequested()
    {
        Record(nameof(OnCleanRequested));
    }

    public void OnRemoteCleanRequested()
    {
        Record(nameof(OnRemoteCleanRequested));
    }

    public void OnRefreshRequested()
    {
        Record(nameof(OnRefreshRequested));
    }

    public void OnCleanFinished()
    {
        Record(nameof(OnCleanFinished));
    }

    public void OnMenuRequested(int x, int y)
    {
        Record(nameof(OnMenuRequested));
        MenuAt = (x, y);
    }

    private void Record(string call)
    {
        if (Throws is not null)
            throw Throws;
        Calls.Add(call);
    }
}
