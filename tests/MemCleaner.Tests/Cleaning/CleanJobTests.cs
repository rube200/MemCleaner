using System.Threading;
using System.Threading.Tasks;

namespace MemCleaner.Tests.Cleaning;

public sealed class CleanJobTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static readonly string[] CombineFailure = ["page combining (not supported)"];
    private readonly BackgroundModeMock _backgroundMode = new();
    private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CleanJob _job;

    private readonly MemoryMock _memory = new();

    public CleanJobTests()
    {
        _job = new CleanJob(new Cleaner(_memory, new PrivilegesMock()), _backgroundMode);
    }

    [Fact]
    public async Task TryStart_CleansOnAThreadAtFullSpeed_ThenNotifies()
    {
        Assert.True(_job.TryStart(Notify));
        await WaitForNotify();

        Assert.NotEqual(Environment.CurrentManagedThreadId, Assert.Single(_backgroundMode.FullSpeedThreads));
        Assert.Equal(6, _memory.Ran.Count);
    }

    [Fact]
    public async Task TryStart_WhileRunning_DoesNotStartAgain()
    {
        Assert.True(_job.TryStart(Notify));
        await WaitForNotify();

        Assert.True(_job.IsRunning);
        Assert.False(_job.TryStart(() => true));
    }

    [Fact]
    public async Task Finish_ReturnsTheResult_AndAllowsANewClean()
    {
        _memory.Problems["CombinePages"] = "not supported";
        Assert.True(_job.TryStart(Notify));
        await WaitForNotify();

        var (result, exception) = _job.Finish();

        Assert.Null(exception);
        Assert.Equal(CombineFailure, result!.Failures);
        Assert.False(_job.IsRunning);
    }

    [Fact]
    public async Task Finish_AfterACrash_ReturnsTheException()
    {
        _memory.Throws = new InvalidOperationException("broken");
        Assert.True(_job.TryStart(Notify));
        await WaitForNotify();

        var (result, exception) = _job.Finish();

        Assert.Null(result);
        Assert.Equal("broken", exception!.Message);
    }

    [Fact]
    public async Task TryStart_WhenNobodyGetsTheResult_StopsRunning()
    {
        Assert.True(_job.TryStart(() =>
        {
            _done.SetResult();
            return false;
        }));
        await WaitForNotify();

        Assert.True(SpinWait.SpinUntil(() => !_job.IsRunning, Timeout));
    }

    [Fact]
    public async Task Finish_WhileStillCleaning_KeepsTheCleanRunning()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _memory.Gate = gate;
        Assert.True(_job.TryStart(Notify));

        Assert.Equal((null, null), _job.Finish());
        Assert.True(_job.IsRunning);
        Assert.False(_job.TryStart(() => true));

        gate.SetResult();
        await WaitForNotify();
        var (result, exception) = _job.Finish();

        Assert.NotNull(result);
        Assert.Null(exception);
        Assert.False(_job.IsRunning);
    }

    [Fact]
    public void Finish_WithoutAClean_ReturnsNothing()
    {
        Assert.Equal((null, null), _job.Finish());
        Assert.False(_job.IsRunning);
    }

    private bool Notify()
    {
        _done.SetResult();
        return true;
    }

    private Task WaitForNotify()
    {
        return _done.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
    }
}
