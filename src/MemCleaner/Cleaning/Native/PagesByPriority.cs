using System.Runtime.CompilerServices;

namespace MemCleaner.Cleaning.Native;

[InlineArray(8)]
internal struct PagesByPriority
{
    private nuint _element;
}
