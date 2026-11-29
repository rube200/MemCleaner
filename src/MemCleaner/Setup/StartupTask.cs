using System.IO;
using System.Linq;
using System.Security;

namespace MemCleaner.Setup;

internal sealed class StartupTask(IScheduledTasks tasks, IEnvironment environment)
{
    private const string DefinitionResource = "StartupTask.xml";
    private const string UserIdPlaceholder = "{UserId}";
    private const string CommandPlaceholder = "{Command}";

    private static readonly Environment.SpecialFolder[] ProtectedFolders =
        [Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86];

    private string TaskName => $"{App.Name} ({environment.UserDomainName}-{environment.UserName})";

    private string UserId => $@"{environment.UserDomainName}\{environment.UserName}";

    public (bool Enabled, string? Warning) SyncAtStartup()
    {
        if (!tasks.TryReadCommand(TaskName, out var registeredCommand))
            return (false, null);

        var command = CurrentCommand();
        if (string.Equals(registeredCommand, command, StringComparison.OrdinalIgnoreCase))
            return (true, null);

        if (UnsafeLocationReason(command) is { } reason)
        {
            var current = registeredCommand is null
                ? $"Start with Windows doesn't start {App.Name}."
                : $"Start with Windows still starts {App.Name} from {registeredCommand}.";
            return (true, $"{current} {reason}");
        }

        tasks.Register(TaskName, Definition(command));
        return (true, null);
    }

    public string? Enable()
    {
        var command = CurrentCommand();
        if (UnsafeLocationReason(command) is { } reason)
            return reason;

        tasks.Register(TaskName, Definition(command));
        return null;
    }

    public bool Disable()
    {
        return tasks.Delete(TaskName);
    }

    public string Definition(string command)
    {
        using var stream = typeof(StartupTask).Assembly.GetManifestResourceStream(DefinitionResource)
                           ?? throw new InvalidOperationException($"{DefinitionResource} is missing from the build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd()
            .Replace(UserIdPlaceholder, SecurityElement.Escape(UserId))
            .Replace(CommandPlaceholder, SecurityElement.Escape(command));
    }

    public static bool IsInside(string path, string folder)
    {
        if (folder.Length == 0)
            return false;

        var root = Path.GetFullPath(folder);
        if (!Path.EndsInDirectorySeparator(root))
            root += Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private string CurrentCommand()
    {
        return environment.ProcessPath ??
               throw new InvalidOperationException("Could not find the path of this executable.");
    }

    private string? UnsafeLocationReason(string command)
    {
        return ProtectedFolders.Any(folder => IsInside(command, environment.GetFolderPath(folder)))
            ? null
            : $"It runs as administrator at logon, so move {App.Name} to Program Files first.";
    }
}
