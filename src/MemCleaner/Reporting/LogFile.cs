using System.Globalization;
using System.IO;
using MemCleaner.Setup.Native;

namespace MemCleaner.Reporting;

internal sealed class LogFile(string folder, bool adminOnly) : ILogFile
{
    private const string FileName = "error.log";
    private const string OldFileName = "error.old.log";
    private const long MaxBytes = 1 << 20;
    private const string TimestampFormat = "yyyy-MM-dd HH:mm:ss";
    private const string LineSeparator = " | ";

    private readonly Lock _lock = new();

    public string Name => FileName;

    public string? Append(string text, Severity severity)
    {
        try
        {
            lock (_lock)
            {
                if (PrepareFolder() is { } problem)
                    return problem;

                var path = Path.Combine(folder, FileName);
                var file = new FileInfo(path);
                if (file.LinkTarget is not null)
                    return $"{path} is a link.";

                if (file is { Exists: true, Length: > MaxBytes })
                    File.Move(path, Path.Combine(folder, OldFileName), true);

                var timestamp = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
                var level = severity == Severity.Error ? "ERROR" : "WARN ";
                File.AppendAllText(path,
                    $"{timestamp} {level} {text.ReplaceLineEndings(LineSeparator)}{Environment.NewLine}");
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    public static string DefaultFolder(IEnvironment environment)
    {
        var root = environment.GetFolderPath(environment.IsAdministrator
            ? Environment.SpecialFolder.CommonApplicationData
            : Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root.Length > 0 ? root : environment.TempFolder, App.Name);
    }

    private string? PrepareFolder()
    {
        var directory = new DirectoryInfo(folder);
        if (adminOnly)
            directory.Create(AdminFileAccess.AdminOnlyFolder());
        else
            directory.Create();

        directory.Refresh();
        if (directory.LinkTarget is not null)
            return $"{folder} is a link.";

        return adminOnly && !AdminFileAccess.OnlyAdminsCanChange(directory.GetAccessControl())
            ? $"{folder} can be changed without administrator rights."
            : null;
    }
}
