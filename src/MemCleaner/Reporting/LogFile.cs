using System.Globalization;
using System.IO;

namespace MemCleaner.Reporting;

internal sealed class LogFile(string folder) : ILogFile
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
                Directory.CreateDirectory(folder);

                var path = Path.Combine(folder, FileName);
                var file = new FileInfo(path);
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
        var root = environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root.Length > 0 ? root : environment.TempFolder, App.Name);
    }
}
