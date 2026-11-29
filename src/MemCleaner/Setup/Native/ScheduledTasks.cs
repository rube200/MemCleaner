namespace MemCleaner.Setup.Native;

internal sealed class ScheduledTasks : IScheduledTasks
{
    public bool TryReadCommand(string name, out string? command)
    {
        using var folder = TaskFolder.OpenRoot(name);
        return folder.TryReadCommand(out command);
    }

    public void Register(string name, string definitionXml)
    {
        using var folder = TaskFolder.OpenRoot(name);
        folder.Register(definitionXml);
    }

    public bool Delete(string name)
    {
        using var folder = TaskFolder.OpenRoot(name);
        return folder.Delete();
    }
}
