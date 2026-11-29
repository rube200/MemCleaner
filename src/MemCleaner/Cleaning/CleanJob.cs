using System.Threading.Tasks;

namespace MemCleaner.Cleaning;

internal sealed class CleanJob(Cleaner cleaner, IBackgroundMode backgroundMode)
{
    private Task<CleanResult>? _clean;

    public bool IsRunning => Volatile.Read(ref _clean) is not null;

    public bool TryStart(Func<bool> notifyDone)
    {
        var clean = new Task<CleanResult>(Clean, TaskCreationOptions.LongRunning);
        if (Interlocked.CompareExchange(ref _clean, clean, null) is not null)
            return false;

        _ = clean.ContinueWith(_ =>
        {
            if (!notifyDone())
                Interlocked.CompareExchange(ref _clean, null, clean);
        }, TaskScheduler.Default);
        clean.Start(TaskScheduler.Default);
        return true;
    }

    public (CleanResult? Result, Exception? Exception) Finish()
    {
        return Interlocked.Exchange(ref _clean, null) switch
        {
            { IsCompletedSuccessfully: true } clean => (clean.Result, null),
            { Exception: { } failure } => (null, failure.InnerException),
            _ => (null, null)
        };
    }

    private CleanResult Clean()
    {
        backgroundMode.RunCurrentThreadAtFullSpeed();
        return cleaner.Clean();
    }
}
