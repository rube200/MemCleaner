using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace MemCleaner.Tray;

internal interface INativeWindow
{
    HWND Handle { get; }

    bool Exists { get; }

    int? RegisterClass(Func<uint, WPARAM, LPARAM, bool> onMessage);

    int? Create();

    uint RegisterMessage(string name);

    int? AllowMessage(uint message);

    bool RegisterHotkey(int id, HOT_KEY_MODIFIERS modifiers, uint key);

    void UnregisterHotkey(int id);

    int? StartTimer(nuint id, uint intervalMs, uint toleranceMs);

    void StopTimer(nuint id);

    bool RegisterSessionNotifications();

    void UnregisterSessionNotifications();

    void RunMessageLoop();

    MenuCommand ShowMenu(int x, int y, bool cleaning, bool startWithWindows);

    int? Post(uint message);

    int? Destroy();

    (int X, int Y)? CursorPosition();

    void Quit();
}
