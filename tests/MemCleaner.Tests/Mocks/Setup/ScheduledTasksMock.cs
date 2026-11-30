using System.Linq;
using System.Xml.Linq;
using MemCleaner.Setup;

namespace MemCleaner.Tests.Mocks.Setup;

internal sealed class ScheduledTasksMock : IScheduledTasks
{
    public Dictionary<string, string?> Commands { get; } = [];

    public int Registrations { get; private set; }

    public Exception? Fails { get; set; }

    public bool TryReadCommand(string name, out string? command)
    {
        ThrowIfFailing();
        return Commands.TryGetValue(name, out command);
    }

    public void Register(string name, string definitionXml)
    {
        ThrowIfFailing();
        Registrations++;
        Commands[name] = XDocument.Parse(definitionXml).Descendants().Single(e => e.Name.LocalName == "Command").Value;
    }

    public bool Delete(string name)
    {
        ThrowIfFailing();
        return Commands.Remove(name);
    }

    private void ThrowIfFailing()
    {
        if (Fails is not null)
            throw Fails;
    }
}
