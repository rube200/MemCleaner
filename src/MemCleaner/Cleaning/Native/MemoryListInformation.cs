namespace MemCleaner.Cleaning.Native;

// Win32: SYSTEM_MEMORY_LIST_INFORMATION
[StructLayout(LayoutKind.Sequential)]
internal readonly struct MemoryListInformation
{
    public readonly nuint ZeroPageCount;
    public readonly nuint FreePageCount;
    public readonly nuint ModifiedPageCount;
    private readonly nuint _modifiedNoWritePageCount;
    private readonly nuint _badPageCount;
    public readonly PagesByPriority PageCountByPriority;
    private readonly PagesByPriority _repurposedPagesByPriority;
    private readonly nuint _modifiedPageCountPageFile;
}
