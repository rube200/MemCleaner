using System.IO;
using System.Linq;
using System.Security;

namespace MemCleaner.Setup;

internal sealed class StartupTask(
    IScheduledTasks tasks,
    IFileAccess fileAccess,
    IExeCopy exeCopy,
    IEnvironment environment)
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
        if (!tasks.TryReadCommand(TaskName, out var registeredCommand) || OtherUserReason() is not null)
            return (false, null);

        var command = CurrentCommand();
        var reason = UnsafeLocationReason(command);
        if (string.Equals(registeredCommand, command, StringComparison.OrdinalIgnoreCase))
            return (true, reason);

        if (registeredCommand is not null && ProtectedFolderOf(command) is null && IsInstalled(registeredCommand))
            return (true, $"Start with Windows starts {App.Name} from {registeredCommand}. " +
                          "Open that copy instead of this one.");

        if (reason is not null)
        {
            var current = registeredCommand is null
                ? $"Start with Windows doesn't start {App.Name}."
                : $"Start with Windows still starts {App.Name} from {registeredCommand}.";
            return (true, $"{current} {reason}");
        }

        tasks.Register(TaskName, Definition(command));
        return (true, null);
    }

    public string? OutdatedCopy()
    {
        return OtherUserReason() is null && tasks.TryReadCommand(TaskName, out var registered) &&
               registered is not null && IsInstalled(registered) && IsUpdateFor(registered)
            ? registered
            : null;
    }

    public void LockExe()
    {
        exeCopy.Lock(CurrentCommand());
    }

    public string? InstallPath()
    {
        var command = CurrentCommand();
        return ProtectedFolderOf(command) is null && OtherUserReason() is null && exeCopy.WorksAlone(command)
            ? DefaultInstallPath()
            : null;
    }

    public string? OtherCopy()
    {
        var registered = tasks.TryReadCommand(TaskName, out var command) ? command : null;
        return new[] { registered, DefaultInstallPath() }.FirstOrDefault(exe =>
            exe is not null && !exe.Equals(environment.ProcessPath, StringComparison.OrdinalIgnoreCase) &&
            exeCopy.Exists(exe));
    }

    public string? InstallAndEnable(string path)
    {
        if (!IsNewer(path))
            exeCopy.Copy(path);

        return Enable(path);
    }

    public string? Enable()
    {
        return Enable(CurrentCommand());
    }

    private string? Enable(string command)
    {
        if ((OtherUserReason() ?? UnsafeLocationReason(command)) is { } reason)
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

    private string? DefaultInstallPath()
    {
        var programFiles = environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return programFiles.Length > 0 ? Path.Combine(programFiles, App.Name, $"{App.Name}.exe") : null;
    }

    private string CurrentCommand()
    {
        return environment.ProcessPath ??
               throw new InvalidOperationException("Could not find the path of this executable.");
    }

    private string? OtherUserReason()
    {
        var loggedIn = environment.GetLoggedInUser();
        return string.Equals(loggedIn, UserId, StringComparison.OrdinalIgnoreCase)
            ? null
            : $"{App.Name} runs as {UserId}, but {loggedIn} is logged in.";
    }

    private bool IsUpdateFor(string installed)
    {
        var command = CurrentCommand();
        return ProtectedFolderOf(command) is null && exeCopy.WorksAlone(command) &&
               exeCopy.VersionOf(command) > exeCopy.VersionOf(installed);
    }

    private bool IsNewer(string installed)
    {
        return exeCopy.Exists(installed) && exeCopy.VersionOf(installed) > exeCopy.VersionOf(CurrentCommand());
    }

    private bool IsInstalled(string exe)
    {
        return exeCopy.Exists(exe) && ProtectedFolderOf(exe) is not null;
    }

    private string? ProtectedFolderOf(string command)
    {
        return ProtectedFolders.Select(environment.GetFolderPath).FirstOrDefault(folder => IsInside(command, folder));
    }

    private string? UnsafeLocationReason(string command)
    {
        if (ProtectedFolderOf(command) is not { } protectedFolder)
            return $"{App.Name} runs as administrator at logon, so copy it to Program Files first.";

        return fileAccess.FindChangeable(command, protectedFolder) is { } path
            ? $"{path} can be changed without administrator rights. " +
              $"Exit {App.Name}, delete that and copy it there again."
            : null;
    }
}
