using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;

namespace MemCleaner.Setup.Native;

internal sealed class AdminFileAccess : IFileAccess
{
    private const FileSystemRights Change =
        FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.WriteExtendedAttributes |
        FileSystemRights.WriteAttributes | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles |
        FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership |
        (FileSystemRights)GENERIC_ACCESS_RIGHTS.GENERIC_ALL | (FileSystemRights)GENERIC_ACCESS_RIGHTS.GENERIC_WRITE;

    private static readonly SecurityIdentifier TrustedInstaller =
        new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");

    public string? FindChangeable(string file, string topFolder)
    {
        var info = new FileInfo(file);
        if (!OnlyAdminsCanChange(info.GetAccessControl()))
            return info.FullName;

        var top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(topFolder));
        for (var folder = info.Directory;
             folder is not null && !folder.FullName.Equals(top, StringComparison.OrdinalIgnoreCase);
             folder = folder.Parent)
            if (!OnlyAdminsCanChange(folder.GetAccessControl()))
                return folder.FullName;

        return null;
    }

    public static DirectorySecurity AdminOnlyFolder()
    {
        var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var security = new DirectorySecurity();
        security.SetOwner(administrators);
        security.SetAccessRuleProtection(true, false);
        Allow(administrators, FileSystemRights.FullControl);
        Allow(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl);
        Allow(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute);
        return security;

        void Allow(SecurityIdentifier account, FileSystemRights rights)
        {
            security.AddAccessRule(new FileSystemAccessRule(account, rights,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
                AccessControlType.Allow));
        }
    }

    public static bool OnlyAdminsCanChange(FileSystemSecurity security)
    {
        return IsAdmin(security.GetOwner(typeof(SecurityIdentifier))) &&
               security.GetAccessRules(true, true, typeof(SecurityIdentifier))
                   .Cast<FileSystemAccessRule>()
                   .All(rule => rule.AccessControlType == AccessControlType.Deny ||
                                rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly) ||
                                (rule.FileSystemRights & Change) == 0 || IsAdmin(rule.IdentityReference));
    }

    private static bool IsAdmin(IdentityReference? identity)
    {
        return identity is SecurityIdentifier sid &&
               (sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) ||
                sid.IsWellKnown(WellKnownSidType.LocalSystemSid) || sid == TrustedInstaller);
    }
}
