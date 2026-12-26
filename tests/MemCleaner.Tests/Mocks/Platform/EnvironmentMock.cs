using MemCleaner.Platform;

namespace MemCleaner.Tests.Mocks.Platform;

internal sealed class EnvironmentMock : IEnvironment
{
    public const string InstalledExe = @"C:\Program Files\MemCleaner\MemCleaner.exe";
    public const string Domain = "OFFICE";
    public const string UserId = $@"{Domain}\{User}";
    public const string StartupTaskName = $"{App.Name} ({Domain}-{User})";

    private const string ProgramFiles = @"C:\Program Files";
    private const string ProgramFilesX86 = @"C:\Program Files (x86)";
    private const string User = "alex";

    public Dictionary<Environment.SpecialFolder, string> Folders { get; } = new()
    {
        [Environment.SpecialFolder.ProgramFiles] = ProgramFiles,
        [Environment.SpecialFolder.ProgramFilesX86] = ProgramFilesX86
    };

    public string LoggedInUser { get; set; } = UserId;

    public string? ProcessPath { get; set; } = InstalledExe;

    public bool IsAdministrator { get; set; } = true;

    public string UserDomainName => Domain;

    public string UserName { get; set; } = User;

    public string TempFolder { get; init; } = @"C:\Temp";

    public string GetLoggedInUser()
    {
        return LoggedInUser;
    }

    public string GetFolderPath(Environment.SpecialFolder folder)
    {
        return Folders.GetValueOrDefault(folder, "");
    }
}
