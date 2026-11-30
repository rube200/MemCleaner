namespace MemCleaner.Tests.Cleaning;

public sealed class ByteSizeTests
{
    [Theory]
    [InlineData(0UL, "0 MB")]
    [InlineData((1UL << 20) - 1, "0 MB")]
    [InlineData(512UL << 20, "512 MB")]
    [InlineData((1UL << 30) - 1, "1023 MB")]
    [InlineData(1UL << 30, "1.0 GB")]
    [InlineData(3UL << 29, "1.5 GB")]
    [InlineData(64UL << 30, "64.0 GB")]
    [InlineData(ulong.MaxValue, "17179869184.0 GB")]
    public void Format_UsesMegabytesBelowOneGigabyte(ulong bytes, string expected)
    {
        Assert.Equal(expected, ByteSize.Format(bytes));
    }
}
