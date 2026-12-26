using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using MemCleaner.Platform.Native;

namespace MemCleaner.Tests.Mocks.Platform;

internal static partial class HiddenDesktop
{
    private const uint GenericAll = 0x10000000;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static readonly nint Desktop =
        CreateDesktopW($"MemCleaner test {Guid.NewGuid():N}", 0, 0, 0, GenericAll, 0);

    private static readonly HINSTANCE ClassOwner = new(NativeLibrary.Load("kernel32.dll"));
    private static readonly ushort Class = RegisterClass();

    public static void Run(Action action)
    {
        Assert.True(Desktop != 0, "Could not create the invisible desktop.");

        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (!SetThreadDesktop(Desktop))
                    throw new Win32Exception(Marshal.GetLastPInvokeError());

                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        })
        {
            IsBackground = true
        };
        thread.Start();

        Assert.True(thread.Join(Timeout), "The test on the invisible desktop didn't finish in time.");
        Assert.Null(failure);
    }

    public static unsafe void WithTrayWindow(Action<HWND> action)
    {
        Assert.NotEqual(0, Class);
        HWND window;
        fixed (char* className = RunningInstance.WindowClass)
        {
            window = PInvoke.CreateWindowEx(0, className, null, 0, 0, 0, 0, 0, default, default, ClassOwner, null);
        }

        Assert.False(window.IsNull);
        try
        {
            action(window);
        }
        finally
        {
            Assert.True(PInvoke.DestroyWindow(window));
        }
    }

    private static unsafe ushort RegisterClass()
    {
        fixed (char* className = RunningInstance.WindowClass)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = (delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT>)
                    NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"),
                hInstance = ClassOwner,
                lpszClassName = className
            };
            return PInvoke.RegisterClassEx(in windowClass);
        }
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateDesktopW(string name, nint device, nint mode, uint flags, uint access,
        nint security);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetThreadDesktop(nint desktop);
}
