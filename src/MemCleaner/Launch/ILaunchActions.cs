namespace MemCleaner.Launch;

internal interface ILaunchActions
{
    int Uninstall();

    int RelaunchAsAdministrator(string[] args, string purpose);

    void ReportUnknownVersion(string problem);

    bool CloseOlderVersion();

    int RunTray();

    int SignalStartingInstance();
}
