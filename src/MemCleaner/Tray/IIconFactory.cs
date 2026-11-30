namespace MemCleaner.Tray;

internal interface IIconFactory
{
    HICON Create(int? percent, HWND owner);

    void Destroy(HICON icon);

    void Release();
}
