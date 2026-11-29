namespace MemCleaner.Platform;

internal interface IBackgroundMode
{
    bool Enter();

    void RunCurrentThreadAtFullSpeed();
}
