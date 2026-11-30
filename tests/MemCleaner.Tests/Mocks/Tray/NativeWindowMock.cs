using System.Threading;
using System.Threading.Tasks;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using MemCleaner.Tray;

namespace MemCleaner.Tests.Mocks.Tray;

internal sealed class NativeWindowMock : INativeWindow
{
    public const uint TaskbarCreated = 0xC123;

    private static readonly HWND CreatedHandle = (HWND)(nint)0x1234;
    private static readonly TimeSpan PostTimeout = TimeSpan.FromSeconds(10);

    private readonly List<uint> _posted = [];
    private readonly Lock _postedLock = new();

    private Func<uint, WPARAM, LPARAM, bool>? _onMessage;
    private TaskCompletionSource _postSignal = NewSignal();

    public int? RegisterError { get; set; }

    public int? CreateError { get; set; }

    public List<string> RegisteredMessages { get; } = [];

    public Dictionary<uint, int> AllowErrors { get; } = [];

    public List<uint> AllowedMessages { get; } = [];

    public bool HotkeyTaken { get; set; }

    public (int Id, HOT_KEY_MODIFIERS Modifiers, uint Key)? Hotkey { get; private set; }

    public List<int> UnregisteredHotkeys { get; } = [];

    public int? TimerError { get; set; }

    public List<(nuint Id, uint IntervalMs, uint ToleranceMs)> StartedTimers { get; } = [];

    public List<nuint> StoppedTimers { get; } = [];

    public bool SessionNotificationsRefused { get; set; }

    public int SessionUnregistrations { get; private set; }

    public Action? WhileRunning { get; set; }

    public bool LoopRan { get; private set; }

    public MenuCommand MenuChoice { get; set; }

    public (int X, int Y, bool Cleaning, bool StartWithWindows)? MenuShown { get; private set; }

    public int? PostError { get; set; }

    public IReadOnlyList<uint> Posted
    {
        get
        {
            lock (_postedLock)
            {
                return [.. _posted];
            }
        }
    }

    public int? DestroyError { get; set; }

    public int Destroys { get; private set; }

    public (int X, int Y)? Cursor { get; set; }

    public int Quits { get; private set; }

    public HWND Handle { get; private set; }

    public bool Exists { get; set; } = true;

    public int? RegisterClass(Func<uint, WPARAM, LPARAM, bool> onMessage)
    {
        _onMessage = onMessage;
        return RegisterError;
    }

    public int? Create()
    {
        if (CreateError is null)
            Handle = CreatedHandle;
        return CreateError;
    }

    public uint RegisterMessage(string name)
    {
        RegisteredMessages.Add(name);
        return TaskbarCreated;
    }

    public int? AllowMessage(uint message)
    {
        AllowedMessages.Add(message);
        return AllowErrors.TryGetValue(message, out var error) ? error : null;
    }

    public bool RegisterHotkey(int id, HOT_KEY_MODIFIERS modifiers, uint key)
    {
        Hotkey = (id, modifiers, key);
        return !HotkeyTaken;
    }

    public void UnregisterHotkey(int id)
    {
        UnregisteredHotkeys.Add(id);
    }

    public int? StartTimer(nuint id, uint intervalMs, uint toleranceMs)
    {
        StartedTimers.Add((id, intervalMs, toleranceMs));
        return TimerError;
    }

    public void StopTimer(nuint id)
    {
        StoppedTimers.Add(id);
    }

    public bool RegisterSessionNotifications()
    {
        return !SessionNotificationsRefused;
    }

    public void UnregisterSessionNotifications()
    {
        SessionUnregistrations++;
    }

    public void RunMessageLoop()
    {
        LoopRan = true;
        WhileRunning?.Invoke();
    }

    public MenuCommand ShowMenu(int x, int y, bool cleaning, bool startWithWindows)
    {
        MenuShown = (x, y, cleaning, startWithWindows);
        return MenuChoice;
    }

    public int? Post(uint message)
    {
        lock (_postedLock)
        {
            _posted.Add(message);
        }

        _postSignal.TrySetResult();
        return PostError;
    }

    public int? Destroy()
    {
        Destroys++;
        if (DestroyError is null && _onMessage is { } onMessage)
            Assert.True(onMessage(PInvoke.WM_DESTROY, 0, 0));
        return DestroyError;
    }

    public (int X, int Y)? CursorPosition()
    {
        return Cursor;
    }

    public void Quit()
    {
        Quits++;
    }

    public bool Send(uint message, nuint wParam = 0, uint lParam = 0)
    {
        var onMessage = _onMessage ?? throw new InvalidOperationException("Create the window before sending to it.");
        return onMessage(message, wParam, (nint)lParam);
    }

    public void WaitForPost()
    {
        Assert.True(_postSignal.Task.Wait(PostTimeout, TestContext.Current.CancellationToken),
            "Nothing was posted in time.");
        _postSignal = NewSignal();
    }

    private static TaskCompletionSource NewSignal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
