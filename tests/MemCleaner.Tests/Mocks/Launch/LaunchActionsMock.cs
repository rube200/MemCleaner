using MemCleaner.Launch;

namespace MemCleaner.Tests.Mocks.Launch;

internal sealed class LaunchActionsMock : ILaunchActions
{
    public const int UninstallResult = 11;
    public const int RelaunchResult = 12;
    public const int TrayResult = 13;
    public const int SignalResult = 14;

    public string? Ran { get; private set; }

    public (string[] Args, string Purpose)? Relaunched { get; private set; }

    public int Uninstall()
    {
        Ran = nameof(Uninstall);
        return UninstallResult;
    }

    public int RelaunchAsAdministrator(string[] args, string purpose)
    {
        Ran = nameof(RelaunchAsAdministrator);
        Relaunched = (args, purpose);
        return RelaunchResult;
    }

    public int RunTray()
    {
        Ran = nameof(RunTray);
        return TrayResult;
    }

    public int SignalStartingInstance()
    {
        Ran = nameof(SignalStartingInstance);
        return SignalResult;
    }
}
