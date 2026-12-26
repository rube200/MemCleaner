using System.IO;
using MemCleaner.Platform.Native;

namespace MemCleaner.Tests.Platform.Native;

public sealed class SystemEnvironmentTests
{
    [Fact]
    public void ReportsThisProcessAndUser()
    {
        var environment = new SystemEnvironment();

        Assert.Equal(Environment.ProcessPath, environment.ProcessPath);
        Assert.Equal(Environment.IsPrivilegedProcess, environment.IsAdministrator);
        Assert.Equal(Environment.UserDomainName, environment.UserDomainName);
        Assert.Equal(Environment.UserName, environment.UserName);
        Assert.Equal(Path.GetTempPath(), environment.TempFolder);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
    }

    [Fact]
    public void GetLoggedInUser_ReturnsDomainAndUser()
    {
        Assert.Equal(2, new SystemEnvironment().GetLoggedInUser().Split('\\').Length);
    }
}
