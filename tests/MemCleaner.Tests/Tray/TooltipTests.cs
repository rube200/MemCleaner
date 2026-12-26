using MemCleaner.Tray;

namespace MemCleaner.Tests.Tray;

public sealed class TooltipTests
{
    private const long Minute = 60_000;
    private const long Hour = 60 * Minute;
    private const long Day = 24 * Hour;

    private static readonly MemoryStatus Status = new(16 * Gb, 8 * Gb, 50, 3 * Gb, null, null);

    [Fact]
    public void Build_WhileCleaning_SaysOnlyThat()
    {
        Assert.Equal("MemCleaner — cleaning…", Tooltip.Build(Status, true, (TimeSpan.Zero, Gb), "Ctrl+Alt+M"));
    }

    [Fact]
    public void Build_ShowsUseCacheAndHotkey()
    {
        Assert.Equal("RAM 50% — 8.0 GB / 16.0 GB\nCache 3.0 GB\nClick or Ctrl+Alt+M to clean",
            Tooltip.Build(Status, false, null, "Ctrl+Alt+M"));
    }

    [Fact]
    public void Build_WithoutHotkey_OnlyMentionsClick()
    {
        Assert.EndsWith("\nClick to clean", Tooltip.Build(Status, false, null, null));
    }

    [Fact]
    public void Build_WithoutStatus_SaysUseIsUnavailable()
    {
        Assert.Equal("MemCleaner — memory use unavailable\nClick to clean", Tooltip.Build(null, false, null, null));
    }

    [Fact]
    public void Build_WithoutCacheReading_LeavesCacheOut()
    {
        Assert.Equal("RAM 50% — 8.0 GB / 16.0 GB\nClick to clean",
            Tooltip.Build(Status with { Cached = null }, false, null, null));
    }

    [Fact]
    public void Build_AfterClean_ShowsWhenAndHowMuch()
    {
        Assert.Contains("\nLast cleaned 5 min ago (−1.5 GB)\n",
            Tooltip.Build(Status, false, (TimeSpan.FromMinutes(5), 3 * Gb / 2), null));
    }

    [Theory]
    [InlineData("Ctrl+Alt+M", "Click or Ctrl+Alt+M to clean")]
    [InlineData(null, "Click to clean")]
    public void Build_AfterClean_StillSaysHowToClean(string? hotkey, string expected)
    {
        Assert.Equal($"RAM 50% — 8.0 GB / 16.0 GB\nCache 3.0 GB\nLast cleaned just now (−1.0 GB)\n{expected}",
            Tooltip.Build(Status, false, (TimeSpan.Zero, Gb), hotkey));
    }

    [Fact]
    public void Build_AfterCleanWithUnknownFreed_ShowsOnlyWhen()
    {
        Assert.Contains("\nLast cleaned just now\n", Tooltip.Build(Status, false, (TimeSpan.Zero, null), null));
    }

    [Theory]
    [InlineData(0L, "just now")]
    [InlineData(Minute - 1, "just now")]
    [InlineData(Minute, "1 min ago")]
    [InlineData(59 * Minute, "59 min ago")]
    [InlineData(Hour, "1 h 0 min ago")]
    [InlineData(Hour + 5 * Minute, "1 h 5 min ago")]
    [InlineData(Day - Minute, "23 h 59 min ago")]
    [InlineData(Day, "1 d 0 h ago")]
    [InlineData(Day + Hour + 30 * Minute, "1 d 1 h ago")]
    [InlineData(400 * Day + 23 * Hour, "400 d 23 h ago")]
    [InlineData(-Minute, "just now")]
    public void TimeAgo_PicksTheLargestUnits(long elapsedMs, string expected)
    {
        Assert.Equal(expected, Tooltip.TimeAgo(TimeSpan.FromMilliseconds(elapsedMs)));
    }
}
