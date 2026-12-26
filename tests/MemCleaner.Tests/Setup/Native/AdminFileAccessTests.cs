using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using MemCleaner.Setup.Native;

namespace MemCleaner.Tests.Setup.Native;

public sealed class AdminFileAccessTests : IDisposable
{
    private const string NeedsAdministrator =
        "Only an administrator can create files that other programs can't change.";

    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier Users = new(WellKnownSidType.BuiltinUsersSid, null);

    private readonly AdminFileAccess _access = new();
    private readonly string _exe;
    private readonly string _folder;
    private readonly string _root = Directory.CreateTempSubdirectory("MemCleaner test ").FullName;

    public AdminFileAccessTests()
    {
        _folder = Directory.CreateDirectory(Path.Combine(_root, "app")).FullName;
        _exe = Path.Combine(_folder, "app.exe");
        File.WriteAllText(_exe, "");
    }

    public void Dispose()
    {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void FindChangeable_WindowsFile_FindsNothing()
    {
        var file = Path.Combine(Environment.SystemDirectory, "ntdll.dll");

        Assert.Null(_access.FindChangeable(file, Environment.GetFolderPath(Environment.SpecialFolder.Windows)));
    }

    [Fact]
    public void FindChangeable_FileTheUserCanChange_ReturnsTheFile()
    {
        var file = new FileInfo(_exe);
        var security = file.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.Modify, AccessControlType.Allow));
        file.SetAccessControl(security);

        Assert.Equal(_exe, _access.FindChangeable(_exe, _root));
    }

    [Fact]
    public void FindChangeable_MissingFile_Throws()
    {
        Assert.Throws<FileNotFoundException>(() =>
            _access.FindChangeable(Path.Combine(_folder, "missing.exe"), _root));
    }

    [Fact]
    public void FindChangeable_OnlyAdministratorsCanChange_FindsNothing()
    {
        Assert.SkipUnless(Environment.IsPrivilegedProcess, NeedsAdministrator);
        Protect(FileSystemRights.ReadAndExecute, FileSystemRights.ReadAndExecute);

        Assert.Null(_access.FindChangeable(_exe, _root));
        Assert.Null(_access.FindChangeable(_exe, _root + Path.DirectorySeparatorChar));
    }

    [Theory]
    [InlineData(FileSystemRights.WriteData)]
    [InlineData(FileSystemRights.Delete)]
    [InlineData(FileSystemRights.ChangePermissions)]
    [InlineData(FileSystemRights.TakeOwnership)]
    public void FindChangeable_UsersHaveOneChangeRightOnTheFile_ReturnsTheFile(FileSystemRights rights)
    {
        Assert.SkipUnless(Environment.IsPrivilegedProcess, NeedsAdministrator);
        Protect(rights, FileSystemRights.ReadAndExecute);

        Assert.Equal(_exe, _access.FindChangeable(_exe, _root));
    }

    [Fact]
    public void FindChangeable_UsersCanReplaceFilesInTheFolder_ReturnsTheFolder()
    {
        Assert.SkipUnless(Environment.IsPrivilegedProcess, NeedsAdministrator);
        Protect(FileSystemRights.ReadAndExecute, FileSystemRights.DeleteSubdirectoriesAndFiles);

        Assert.Equal(_folder, _access.FindChangeable(_exe, _root));
    }

    [Theory]
    [InlineData(FileSystemRights.ReadAndExecute, true)]
    [InlineData(FileSystemRights.WriteData, false)]
    public void AdminOnlyFolder_OnlyAdministratorsCanChange(FileSystemRights users, bool expected)
    {
        var security = AdminFileAccess.AdminOnlyFolder();
        security.AddAccessRule(new FileSystemAccessRule(Users, users, AccessControlType.Allow));

        Assert.True(security.AreAccessRulesProtected);
        Assert.Equal(expected, AdminFileAccess.OnlyAdminsCanChange(security));
    }

    private void Protect(FileSystemRights usersOnFile, FileSystemRights usersOnFolder)
    {
        new FileInfo(_exe).SetAccessControl(AdminOnly(new FileSecurity(), usersOnFile));
        new DirectoryInfo(_folder).SetAccessControl(AdminOnly(new DirectorySecurity(), usersOnFolder));
    }

    private static T AdminOnly<T>(T security, FileSystemRights users) where T : FileSystemSecurity
    {
        security.SetOwner(Administrators);
        security.SetAccessRuleProtection(true, false);
        security.AddAccessRule(new FileSystemAccessRule(Administrators, FileSystemRights.FullControl,
            AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(Users, users, AccessControlType.Allow));
        return security;
    }
}
