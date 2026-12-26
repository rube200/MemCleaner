namespace MemCleaner.Setup;

internal interface IExeCopy
{
    bool Exists(string exe);

    Version VersionOf(string exe);

    bool WorksAlone(string exe);

    void Lock(string exe);

    void Copy(string to);
}
