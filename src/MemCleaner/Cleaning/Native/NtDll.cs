namespace MemCleaner.Cleaning.Native;

internal static unsafe partial class NtDll
{
    public const int SystemMemoryListInformation = 80;
    public const int SystemCombinePhysicalMemoryInformation = 130;
    public const int SystemRegistryReconciliationInformation = 155;

    public const int MemoryEmptyWorkingSets = 2;
    public const int MemoryFlushModifiedList = 3;
    public const int MemoryPurgeStandbyList = 4;

    [LibraryImport("ntdll.dll")]
    public static partial int NtSetSystemInformation(int systemInformationClass, void* systemInformation,
        uint systemInformationLength);
}
