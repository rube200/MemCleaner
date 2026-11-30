using MemCleaner.Reporting.Native;

namespace MemCleaner.Tests.Reporting.Native;

public sealed class EventLogWriterTests
{
    [Fact]
    public void RegisterSource_WithoutAdministratorRights_SaysWhyItCannot()
    {
        Assert.SkipWhen(Environment.IsPrivilegedProcess,
            "As administrator this would write the real Event Log source.");

        var problem = new EventLogWriter().RegisterSource();

        Assert.NotNull(problem);
        Assert.Contains(@"EventLog\Application\MemCleaner", problem);
    }
}
