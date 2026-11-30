namespace MemCleaner.Tray.Native;

internal sealed class IconFactory : IIconFactory
{
    public HICON Create(int? percent, HWND owner)
    {
        return IconRenderer.Create(percent, owner);
    }

    public void Destroy(HICON icon)
    {
        _ = PInvoke.DestroyIcon(icon);
    }

    public void Release()
    {
        IconRenderer.Release();
    }
}
