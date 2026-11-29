namespace MemCleaner.Cleaning;

internal static class ByteSize
{
    private const int MegabyteShift = 20;
    private const ulong Gigabyte = 1UL << 30;

    public static string Format(ulong bytes)
    {
        return bytes >= Gigabyte
            ? $"{bytes / (double)Gigabyte:0.0} GB"
            : $"{bytes >> MegabyteShift} MB";
    }
}
