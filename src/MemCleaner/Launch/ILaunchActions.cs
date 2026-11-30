namespace MemCleaner.Launch;

internal interface ILaunchActions
{
    int Uninstall();

    int RelaunchAsAdministrator(string[] args, string purpose);

    int RunTray();

    int SignalStartingInstance();
}
