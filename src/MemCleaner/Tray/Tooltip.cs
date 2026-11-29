using MemCleaner.Cleaning;

namespace MemCleaner.Tray;

internal static class Tooltip
{
    private const long MinutesPerHour = 60;
    private const long MinutesPerDay = 24 * MinutesPerHour;

    public static string Build(MemoryStatus? status, bool cleaning, (TimeSpan Ago, ulong? Freed)? lastClean,
        string? hotkey)
    {
        if (cleaning)
            return $"{App.Name} — cleaning…";

        var text = status is { } current
            ? $"RAM {current.UsedPercent}% — {ByteSize.Format(current.Used)} / {ByteSize.Format(current.Total)}"
            : $"{App.Name} — memory use unavailable";
        if (status?.Cached is { } cached)
            text += $"\nCache {ByteSize.Format(cached)}";
        if (lastClean is not { } clean)
            return text + (hotkey is null ? "\nClick to clean" : $"\nClick or {hotkey} to clean");

        var freed = clean.Freed is { } bytes ? $" (−{ByteSize.Format(bytes)})" : "";
        text += $"\nLast cleaned {TimeAgo(clean.Ago)}{freed}";

        return text + (hotkey is null ? "\nClick to clean" : $"\nClick or {hotkey} to clean");
    }

    public static string TimeAgo(TimeSpan elapsed)
    {
        var minutes = (long)elapsed.TotalMinutes;
        return minutes switch
        {
            < 1 => "just now",
            < MinutesPerHour => $"{minutes} min ago",
            < MinutesPerDay => $"{minutes / MinutesPerHour} h {minutes % MinutesPerHour} min ago",
            _ => $"{minutes / MinutesPerDay} d {minutes % MinutesPerDay / MinutesPerHour} h ago"
        };
    }
}
