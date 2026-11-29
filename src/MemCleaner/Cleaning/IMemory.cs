namespace MemCleaner.Cleaning;

internal interface IMemory
{
    MemoryStatus? GetStatus();

    string? EmptyWorkingSets();

    string? FlushSystemFileCache();

    string? FlushModifiedList();

    string? PurgeStandbyList();

    string? CombinePages();

    string? FlushRegistryCache();
}
