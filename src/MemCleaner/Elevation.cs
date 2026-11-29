using System.ComponentModel;
using System.Text;
using MemCleaner.Reporting;

namespace MemCleaner;

internal static class Elevation
{
    private const string CouldNotRestart = "Could not restart as administrator";

    public static int RelaunchAsAdministrator(string[] arguments, string purpose)
    {
        if (Environment.ProcessPath is not { } path)
        {
            ProblemReporter.Report(CouldNotRestart, "Could not find the path of this executable.", true);
            return 1;
        }

        var error = ShellRunAs.Start(path, CommandLine(arguments));
        switch (error)
        {
            case 0:
                return 0;
            case (int)WIN32_ERROR.ERROR_CANCELLED:
                ProblemReporter.Report("Not started", $"{App.Name} needs administrator rights {purpose}.",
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
}
