using System.ComponentModel;

namespace MemCleaner.Tray.Native;

internal static class TrayMenu
{
    private const uint MenuItemByCommand = 0;

    private const TRACK_POPUP_MENU_FLAGS MenuFlags = TRACK_POPUP_MENU_FLAGS.TPM_RIGHTBUTTON |
                                                     TRACK_POPUP_MENU_FLAGS.TPM_RETURNCMD |
                                                     TRACK_POPUP_MENU_FLAGS.TPM_NONOTIFY;

    public static MenuCommand Show(HWND owner, int x, int y, bool cleaning, bool startWithWindows)
    {
        using var menu = PInvoke.CreatePopupMenu_SafeHandle();
        if (menu.IsInvalid)
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not create the tray menu.");

        var built = PInvoke.AppendMenu(menu, cleaning ? MENU_ITEM_FLAGS.MF_GRAYED : MENU_ITEM_FLAGS.MF_STRING,
                        (nuint)MenuCommand.Clean, cleaning ? "Cleaning…" : "Clean memory") &&
                    PInvoke.SetMenuDefaultItem(menu, (uint)MenuCommand.Clean, MenuItemByCommand) &&
                    PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0) &&
                    PInvoke.AppendMenu(menu,
                        startWithWindows ? MENU_ITEM_FLAGS.MF_CHECKED : MENU_ITEM_FLAGS.MF_STRING,
                        (nuint)MenuCommand.StartWithWindows, "Start with Windows") &&
                    PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_STRING, (nuint)MenuCommand.Exit, "Exit");
        if (!built)
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not build the tray menu.");

        _ = PInvoke.SetForegroundWindow(owner);
        int command = PInvoke.TrackPopupMenuEx(menu, (uint)MenuFlags, x, y, owner);
        _ = PInvoke.PostMessage(owner, PInvoke.WM_NULL, default, default);
        return (MenuCommand)command;
    }
}
