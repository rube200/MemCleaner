using System.Threading.Tasks;
using MemCleaner.Tray;

namespace MemCleaner.Tests.Mocks.Tray;

internal sealed class TrayWindowMock : ITrayWindow
{
    private static readonly TimeSpan CleanTimeout = TimeSpan.FromSeconds(10);

    private TaskCompletionSource _cleanDone = NewCleanDone();
    private ITrayWindowListener? _listener;

    public string? CreateProblem { get; set; }

    public List<string> StartWarnings { get; } = [];

    public MenuCommand MenuChoice { get; set; }

    public (int X, int Y, bool Cleaning, bool StartWithWindows)? MenuShown { get; private set; }

    public bool LoopRan { get; private set; }

    public int Closes { get; private set; }

    private ITrayWindowListener Listener =>
        _listener ?? throw new InvalidOperationException("Create the window before using it.");

    public string? RegisteredHotkey { get; set; } = "Ctrl+Alt+M";

    public string? Create(ITrayWindowListener listener)
    {
        _listener = listener;
        return CreateProblem;
    }

    public List<string> Start()
    {
        return StartWarnings;
    }

    public void RunMessageLoop()
    {
        LoopRan = true;
    }

    public MenuCommand ShowMenu(int x, int y, bool cleaning, bool startWithWindows)
    {
        MenuShown = (x, y, cleaning, startWithWindows);
        return MenuChoice;
    }

    public bool PostCleanDone()
    {
        return _cleanDone.TrySetResult();
    }

    public void Close()
    {
        Closes++;
    }

    public void Clean()
    {
        Listener.OnCleanRequested();
    }

    public void RemoteClean()
    {
        Listener.OnRemoteCleanRequested();
    }

    public void WaitForCleanDone()
    {
        Assert.True(_cleanDone.Task.Wait(CleanTimeout, TestContext.Current.CancellationToken),
            "The clean didn't finish in time.");
        _cleanDone = NewCleanDone();
    }

    public void FinishClean()
    {
        WaitForCleanDone();
        SendCleanDone();
    }

    public void SendCleanDone()
    {
        Listener.OnCleanFinished();
    }

    public void Refresh()
    {
        Listener.OnRefreshRequested();
    }

    public void OpenMenu(int x = 10, int y = 20)
    {
        Listener.OnMenuRequested(x, y);
    }

    private static TaskCompletionSource NewCleanDone()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
