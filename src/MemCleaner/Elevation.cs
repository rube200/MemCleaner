using System.ComponentModel;
using System.Text;

namespace MemCleaner;

internal static unsafe class Elevation
{
    private const string RunAsAdminVerb = "runas";
    private const string CouldNotRestart = "Could not restart as administrator";

    public static int RelaunchAsAdministrator(string[] arguments, string purpose)
    {
        if (Environment.ProcessPath is not { } path)
        {
            ProblemReporter.Report(CouldNotRestart, "Could not find the path of this executable.", true);
            return 1;
        }

        var error = ShellExecuteOnStaThread(path, CommandLine(arguments));
        switch (error)
        {
            case 0:
                return 0;
            case (int)WIN32_ERROR.ERROR_CANCELLED:
                ProblemReporter.Report("Not started", $"{TrayApp.AppName} needs administrator rights {purpose}.",
                    false);
                break;
            default:
                ProblemReporter.Report(CouldNotRestart, new Win32Exception(error).Message, true);
                break;
        }

        return 1;
    }

    public static string CommandLine(string[] arguments)
    {
        return string.Join(' ', Array.ConvertAll(arguments, Quote));
    }

    private static string Quote(string argument)
    {
        if (!NeedsQuotes(argument))
            return argument;

        var builder = new StringBuilder("\"");
        var backslashes = 0;
        foreach (var character in argument)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            builder.Append('\\', character == '"' ? backslashes * 2 + 1 : backslashes).Append(character);
            backslashes = 0;
        }

        return builder.Append('\\', backslashes * 2).Append('"').ToString();
    }

    private static bool NeedsQuotes(string argument)
    {
        return argument.Length == 0 || argument.AsSpan().IndexOfAny(" \t\"") >= 0;
    }

    private static int ShellExecuteOnStaThread(string path, string parameters)
    {
        var error = 0;
        var thread = new Thread(() => error = ShellExecute(path, parameters));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return error;
    }

    private static int ShellExecute(string path, string parameters)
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
