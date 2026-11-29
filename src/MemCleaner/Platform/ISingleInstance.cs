namespace MemCleaner.Platform;

internal interface ISingleInstance
{
    IDisposable? TryClaim();
}
