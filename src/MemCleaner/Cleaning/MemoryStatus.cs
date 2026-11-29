namespace MemCleaner.Cleaning;

internal readonly record struct MemoryStatus(
    ulong Total,
    ulong Available,
    int UsedPercent,
    ulong? Cached,
    ulong? Modified,
    ulong? Free)
{
    public ulong Used => Total - Available;

    public ulong InUse => Modified is { } modified ? Used - Math.Min(Used, modified) : Used;
}
