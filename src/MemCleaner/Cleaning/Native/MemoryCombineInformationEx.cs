namespace MemCleaner.Cleaning.Native;

// Win32: MEMORY_COMBINE_INFORMATION_EX
[StructLayout(LayoutKind.Sequential)]
internal readonly struct MemoryCombineInformationEx
{
    private readonly nint _handle;
    private readonly nuint _pagesCombined;
    private readonly uint _flags;
}
