namespace MemCleaner.Platform;

internal interface IRunningInstance
{
    string? ExePath();

    bool SignalClean();

    bool Stop(uint timeoutMs);
}
