using System.Runtime.CompilerServices;
using MemCleaner.Cleaning.Native;

namespace MemCleaner.Tests.Cleaning.Native;

public sealed class MemoryListInformationTests
{
    private const int Fields = 22;

    [Fact]
    public void Size_MatchesTheWindowsStruct()
    {
        Assert.Equal(Fields * IntPtr.Size, Unsafe.SizeOf<MemoryListInformation>());
    }

    [Fact]
    public void ReadFields_SitWhereWindowsPutsThem()
    {
        var info = default(MemoryListInformation);

        Assert.Equal(0, Offset(info, info.ZeroPageCount));
        Assert.Equal(IntPtr.Size, Offset(info, info.FreePageCount));
        Assert.Equal(2 * IntPtr.Size, Offset(info, info.ModifiedPageCount));
        Assert.Equal(5 * IntPtr.Size, Offset(info, info.PageCountByPriority));
    }

    private static nint Offset<T>(in MemoryListInformation info, in T field)
    {
        return Unsafe.ByteOffset(ref Unsafe.As<MemoryListInformation, byte>(ref Unsafe.AsRef(in info)),
            ref Unsafe.As<T, byte>(ref Unsafe.AsRef(in field)));
    }
}
