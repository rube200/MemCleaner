using System.Runtime.CompilerServices;
using MemCleaner.Cleaning.Native;

namespace MemCleaner.Tests.Cleaning.Native;

public sealed class MemoryCombineInformationExTests
{
    [Fact]
    public void Size_MatchesTheWindowsStruct()
    {
        Assert.Equal(3 * IntPtr.Size, Unsafe.SizeOf<MemoryCombineInformationEx>());
    }
}
