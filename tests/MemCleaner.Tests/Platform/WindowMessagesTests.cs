using System.Linq;
using System.Reflection;
using Windows.Win32;
using MemCleaner.Platform;

namespace MemCleaner.Tests.Platform;

public sealed class WindowMessagesTests
{
    private const uint LastAppMessage = 0xBFFF;

    private static readonly uint[] Messages =
    [
        .. typeof(WindowMessages)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (uint)field.GetRawConstantValue()!)
    ];

    [Fact]
    public void AreAllDifferent()
    {
        Assert.NotEmpty(Messages);
        Assert.Equal(Messages.Length, Messages.Distinct().Count());
    }

    [Fact]
    public void AreInTheRangeLeftForApps()
    {
        Assert.All(Messages, message => Assert.InRange(message, PInvoke.WM_APP, LastAppMessage));
    }
}
