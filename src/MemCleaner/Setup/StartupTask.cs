using System.IO;
using System.Linq;
using System.Security;
using MemCleaner.Setup.Native;

namespace MemCleaner.Setup;

internal static class StartupTask
{
    private const string DefinitionResource = "StartupTask.xml";
    private const string UserIdPlaceholder = "{UserId}";
    private const string CommandPlaceholder = "{Command}";

    private static readonly string
        TaskName = $"{App.Name} ({Environment.UserDomainName}-{Environment.UserName})";

    private static readonly Environment.SpecialFolder[] ProtectedFolders =
        [Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86];

    private static string UserId => $@"{Environment.UserDomainName}\{Environment.UserName}";

    public static (bool Enabled, string? Warning) CheckAtStartup()
    {
        using var folder = TaskFolder.OpenRoot(TaskName);
        if (!folder.TryReadCommand(out var registeredCommand))
            return (false, null);

        var command = CurrentCommand();
        if (registeredCommand is null || string.Equals(registeredCommand, command, StringComparison.OrdinalIgnoreCase))
            return (true, null);

        if (UnsafeLocationReason(command) is { } reason)
            return (true, $"Start with Windows still starts {App.Name} from {registeredCommand}. {reason}");

        folder.Register(Definition(command));
        return (true, null);
    }

    public static string? Enable()
    {
        var command = CurrentCommand();
        if (UnsafeLocationReason(command) is { } reason)
            return reason;

        using var folder = TaskFolder.OpenRoot(TaskName);
        folder.Register(Definition(command));
        return null;
    }

    public static bool Disable()
    {
        using var folder = TaskFolder.OpenRoot(TaskName);
        return folder.Delete();
    }

    private static string Definition(string command)
    {
        using var stream = typeof(StartupTask).Assembly.GetManifestResourceStream(DefinitionResource)
                           ?? throw new InvalidOperationException($"{DefinitionResource} is missing from the build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd()
            .Replace(UserIdPlaceholder, SecurityElement.Escape(UserId))
            .Replace(CommandPlaceholder, SecurityElement.Escape(command));
    }

    private static string CurrentCommand()
    {
        return Environment.ProcessPath ??
               throw new InvalidOperationException("Could not find the path of this executable.");
    }

    private static string? UnsafeLocationReason(string command)
    {
        var path = Path.GetFullPath(command);
        return ProtectedFolders.Select(folder => Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(folder)) +
                                                 Path.DirectorySeparatorChar).Any(root =>
            root.Length > 1 && path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            ? null
            : $"It runs as administrator at logon, so move {App.Name} to Program Files first.";
    }
}
