namespace MemCleaner.Cleaning;

internal interface IPrivileges
{
    bool Enable(params ReadOnlySpan<string> names);
}
