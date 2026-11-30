using Microsoft.Extensions.Time.Testing;

namespace MemCleaner.Tests.Reporting;

public sealed class RepeatFilterTests
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Moment = TimeSpan.FromSeconds(1);
    private readonly RepeatFilter _filter;

    private readonly FakeTimeProvider _time = new();

    public RepeatFilterTests()
    {
        _filter = new RepeatFilter(_time);
    }

    private string Reported(string key, string message)
    {
        Assert.True(_filter.ShouldReport(key, message, out var note));
        return note;
    }

    [Fact]
    public void ShouldReport_FirstError_PassesWithoutNote()
    {
        Assert.Equal("", Reported("A", "a"));
    }

    [Fact]
    public void ShouldReport_SameErrorWhileQuiet_IsHeldBack()
    {
        Assert.Equal("", Reported("A", "a"));
        _time.Advance(Quiet - Moment);

        Assert.False(_filter.ShouldReport("A", "a", out _));
    }

    [Fact]
    public void ShouldReport_SameErrorAfterQuiet_PassesAndCountsHeldBack()
    {
        Assert.Equal("", Reported("A", "a"));
        Assert.False(_filter.ShouldReport("A", "a", out _));
        Assert.False(_filter.ShouldReport("A", "a", out _));
        _time.Advance(Quiet);

        Assert.Equal("\n(It also happened 2 more times since the last report.)", Reported("A", "a"));
    }

    [Fact]
    public void ShouldReport_DifferentError_PassesAndNamesHeldBackOne()
    {
        Assert.Equal("", Reported("A", "first"));
        Assert.False(_filter.ShouldReport("A", "first", out _));

        Assert.Equal("\n(Before this, \"first\" happened 1 more time.)", Reported("B", "second"));
    }

    [Fact]
    public void ShouldReport_DifferentErrorWithNothingHeldBack_PassesWithoutNote()
    {
        Assert.Equal("", Reported("A", "first"));

        Assert.Equal("", Reported("B", "second"));
    }

    [Fact]
    public void ShouldReport_AfterReporting_StartsCountingAgain()
    {
        Assert.Equal("", Reported("A", "a"));
        Assert.False(_filter.ShouldReport("A", "a", out _));
        _time.Advance(Quiet);
        Assert.Equal("\n(It also happened 1 more time since the last report.)", Reported("A", "a"));
        _time.Advance(Quiet);

        Assert.Equal("", Reported("A", "a"));
    }
}
