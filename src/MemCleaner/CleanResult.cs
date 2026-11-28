using System.Collections.Generic;

namespace MemCleaner;

internal sealed record CleanResult(
    MemoryStatus? Before,
    MemoryStatus? After,
    IReadOnlyList<string> Failures,
    TimeSpan Duration)
{
    public ulong? TotalFreed => Readings is var (before, after)
        ? FreeGain(before, after) ?? InUseDrop(before, after)
        : null;

    public string Title
    {
        get
        {
            var duration = $"in {Duration.TotalSeconds:0.0} s";
            if (TotalFreed is not { } freed)
                return $"{(Complete ? "Cleaned" : "Partly cleaned")} {duration}";

            var prefix = Complete ? "Freed" : "Partly cleaned: freed";
            return $"{prefix} {Memory.FormatBytes(freed)} {duration}";
        }
    }

    public string Summary
    {
        get
        {
            var summary = Readings is var (before, after)
                ? Usage(before, after)
                : "Memory use could not be read.";
            return Complete ? summary : $"{summary}\nFailed: {string.Join(", ", Failures)}";
        }
    }

    private bool Complete => Failures.Count == 0;

    private (MemoryStatus Before, MemoryStatus After)? Readings =>
        Before is { } before && After is { } after ? (before, after) : null;

    private static string Usage(MemoryStatus before, MemoryStatus after)
    {
        var usage = $"RAM {before.UsedPercent}% → {after.UsedPercent}%";
        if (FreeGain(before, after) is not { } freed)
            return usage;

        var fromApps = Math.Min(InUseDrop(before, after), freed);
        return $"{usage}\nFrom apps {Memory.FormatBytes(fromApps)} · " +
               $"From file cache {Memory.FormatBytes(freed - fromApps)}";
    }

    private static ulong InUseDrop(MemoryStatus before, MemoryStatus after)
    {
        return before.InUse > after.InUse ? before.InUse - after.InUse : 0;
    }

    private static ulong? FreeGain(MemoryStatus before, MemoryStatus after)
    {
        if (before.Free is not { } freeBefore || after.Free is not { } freeAfter)
            return null;

        return freeAfter > freeBefore ? freeAfter - freeBefore : 0;
    }
}
