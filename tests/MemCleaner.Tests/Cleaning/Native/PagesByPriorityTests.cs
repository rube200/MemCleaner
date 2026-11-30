using System.Runtime.CompilerServices;
using MemCleaner.Cleaning.Native;

namespace MemCleaner.Tests.Cleaning.Native;

public sealed class PagesByPriorityTests
{
    private const int Priorities = 8;

    [Fact]
    public void Size_HoldsOneCountPerPriority()
    {
        Assert.Equal(Priorities * IntPtr.Size, Unsafe.SizeOf<PagesByPriority>());
    }
}
