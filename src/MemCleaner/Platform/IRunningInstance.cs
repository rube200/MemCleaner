namespace MemCleaner.Platform;

internal interface IRunningInstance
{
    bool SignalClean();

    bool Stop(uint timeoutMs);
}
