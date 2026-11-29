namespace MemCleaner.Platform;

internal interface IEnvironment
{
    string? ProcessPath { get; }

    bool IsAdministrator { get; }

    string UserDomainName { get; }

    string UserName { get; }

    string TempFolder { get; }

    string GetFolderPath(Environment.SpecialFolder folder);
}
