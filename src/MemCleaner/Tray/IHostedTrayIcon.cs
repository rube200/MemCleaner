namespace MemCleaner.Tray;

internal interface IHostedTrayIcon
{
    bool ModernCallbacks { get; }

    void Attach(HWND owner);

    void InvalidatePicture();

    void ExplorerRestarted();

    void Close();
}
