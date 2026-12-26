using System.ComponentModel;
using System.IO;
using Windows.Win32.System.RemoteDesktop;

namespace MemCleaner.Platform.Native;

internal sealed class SystemEnvironment : IEnvironment
{
    public string? ProcessPath => Environment.ProcessPath;

    public bool IsAdministrator => Environment.IsPrivilegedProcess;

    public string UserDomainName => Environment.UserDomainName;

    public string UserName => Environment.UserName;

    public string TempFolder => Path.GetTempPath();

    public string GetLoggedInUser()
    {
        return $@"{ReadSession(WTS_INFO_CLASS.WTSDomainName)}\{ReadSession(WTS_INFO_CLASS.WTSUserName)}";
    }

    public string GetFolderPath(Environment.SpecialFolder folder)
    {
        return Environment.GetFolderPath(folder);
    }

    private static unsafe string ReadSession(WTS_INFO_CLASS info)
    {
        PWSTR text;
        uint size;
        if (!PInvoke.WTSQuerySessionInformation(HANDLE.Null, PInvoke.WTS_CURRENT_SESSION, info, &text, &size))
            throw new Win32Exception(Marshal.GetLastPInvokeError());

        try
        {
            return text.ToString();
        }
        finally
        {
            PInvoke.WTSFreeMemory(text.Value);
        }
    }
}
