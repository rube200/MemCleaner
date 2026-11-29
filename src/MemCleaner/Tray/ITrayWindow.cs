using System.Collections.Generic;

namespace MemCleaner.Tray;

internal interface ITrayWindow
{
    string? RegisteredHotkey { get; }

    string? Create(ITrayWindowListener listener);

    List<string> Start();

    void RunMessageLoop();

    MenuCommand ShowMenu(int x, int y, bool cleaning, bool startWithWindows);

    bool PostCleanDone();

    void Close();
}
