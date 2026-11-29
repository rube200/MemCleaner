namespace MemCleaner.Platform.Native;

internal sealed class ShellRunAs : IShellRunAs
{
    private const string RunAsAdminVerb = "runas";

    public int Start(string path, string parameters)
    {
        var error = 0;
        var thread = new Thread(() => error = ShellExecute(path, parameters));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return error;
    }

    private static unsafe int ShellExecute(string path, string parameters)
    {
        fixed (char* verb = RunAsAdminVerb, file = path, args = parameters)
        {
            var info = new SHELLEXECUTEINFOW
            {
                cbSize = (uint)sizeof(SHELLEXECUTEINFOW),
                fMask = PInvoke.SEE_MASK_NOASYNC | PInvoke.SEE_MASK_FLAG_NO_UI,
                lpVerb = verb,
                lpFile = file,
                lpParameters = args,
                nShow = (int)SHOW_WINDOW_CMD.SW_SHOWNORMAL
            };
            return PInvoke.ShellExecuteEx(ref info) ? 0 : Marshal.GetLastPInvokeError();
        }
    }
}
