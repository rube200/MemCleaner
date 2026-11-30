using System.ComponentModel;
using System.Text;
using MemCleaner.Reporting;

namespace MemCleaner.Launch;

internal sealed class Elevation(IShellRunAs runAs, IEnvironment environment, ProblemReporter reporter)
{
    private const string CouldNotRestart = "Could not restart as administrator";

    public int RelaunchAsAdministrator(string[] arguments, string purpose)
    {
        if (environment.ProcessPath is not { } path)
        {
            reporter.Report(CouldNotRestart, "Could not find the path of this executable.", Severity.Error);
            return 1;
        }

        var error = runAs.Start(path, CommandLine(arguments));
        switch (error)
        {
            case 0:
                return 0;
            case (int)WIN32_ERROR.ERROR_CANCELLED:
                reporter.Report("Not started", $"{App.Name} needs administrator rights {purpose}.", Severity.Warning);
                break;
            default:
                reporter.Report(CouldNotRestart, new Win32Exception(error).Message, Severity.Error);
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
