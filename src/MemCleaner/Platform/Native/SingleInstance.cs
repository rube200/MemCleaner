namespace MemCleaner.Platform.Native;

internal sealed class SingleInstance(string mutexName) : ISingleInstance
{
    public IDisposable? TryClaim()
    {
        var mutex = new Mutex(true, mutexName, out var isFirst);
        if (isFirst)
            return mutex;

        mutex.Dispose();
        return null;
    }
}
