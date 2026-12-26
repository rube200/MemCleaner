using System.ComponentModel;
using PInvoke = Windows.Wdk.PInvoke;
using SystemInformationClass = Windows.Wdk.System.SystemInformation.SYSTEM_INFORMATION_CLASS;

namespace MemCleaner.Platform.Native;

internal static class ProcessPath
{
    private const int SystemProcessIdInformation = 88;
    private const int MaxLength = 1024;
    private const string DeviceRoot = @"\\?\GLOBALROOT";

    public static unsafe string? Of(uint processId)
    {
        var buffer = stackalloc char[MaxLength];
        var information = new ProcessIdInformation
        {
            ProcessId = processId,
            ImageName = new UNICODE_STRING { MaximumLength = MaxLength * sizeof(char), Buffer = buffer }
        };
        var status = PInvoke.NtQuerySystemInformation((SystemInformationClass)SystemProcessIdInformation,
            &information, (uint)sizeof(ProcessIdInformation), null);
        if (status == NTSTATUS.STATUS_SUCCESS)
            return DeviceRoot + new string(buffer, 0, information.ImageName.Length / sizeof(char));

        var error = (int)Windows.Win32.PInvoke.RtlNtStatusToDosError(status);
        return error == (int)WIN32_ERROR.ERROR_INVALID_PARAMETER ? null : throw new Win32Exception(error);
    }

    private struct ProcessIdInformation
    {
        // ReSharper disable once NotAccessedField.Local
        public nuint ProcessId;
        public UNICODE_STRING ImageName;
    }
}
