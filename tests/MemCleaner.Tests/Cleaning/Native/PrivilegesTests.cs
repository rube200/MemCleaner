using MemCleaner.Cleaning.Native;

namespace MemCleaner.Tests.Cleaning.Native;

public sealed class PrivilegesTests
{
    private const string EveryoneHasIt = "SeChangeNotifyPrivilege";

    [Fact]
    public void Enable_WithNothingToEnable_Succeeds()
    {
        Assert.True(new Privileges().Enable());
    }

    [Fact]
    public void Enable_PrivilegeEveryAccountHas_Succeeds()
    {
        Assert.True(new Privileges().Enable(EveryoneHasIt));
    }

    [Fact]
    public void Enable_UnknownPrivilege_Fails()
    {
        Assert.False(new Privileges().Enable("SeNoSuchPrivilege"));
    }

    [Fact]
    public void Enable_FailsWhenAnyOneFails()
    {
        Assert.False(new Privileges().Enable(EveryoneHasIt, "SeNoSuchPrivilege"));
    }
}
