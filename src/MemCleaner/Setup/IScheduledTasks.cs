namespace MemCleaner.Setup;

internal interface IScheduledTasks
{
    bool TryReadCommand(string name, out string? command);

    void Register(string name, string definitionXml);

    bool Delete(string name);
}
