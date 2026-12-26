using System.Runtime.InteropServices;
using System.Threading;
using Windows.Win32;
using Windows.Win32.System.Threading;
using MemCleaner.Platform.Native;

namespace MemCleaner.Tests.Platform.Native;

public sealed unsafe partial class BackgroundModeTests
{
    private const uint NormalMemoryPriority = 5;

    [Fact]
    public void Enter_LowersTheMemoryPriorityOfThisProcess()
    {
        try
        {
            Assert.True(new BackgroundMode().Enter());

            MEMORY_PRIORITY_INFORMATION memory;
            Assert.True(GetProcessInformation(PInvoke.GetCurrentProcess(),
                PROCESS_INFORMATION_CLASS.ProcessMemoryPriority, &memory, (uint)sizeof(MEMORY_PRIORITY_INFORMATION)));
            Assert.Equal(MEMORY_PRIORITY.MEMORY_PRIORITY_LOW, memory.MemoryPriority);
        }
        finally
        {
            Restore();
        }
    }

    [Fact]
    public void RunCurrentThreadAtFullSpeed_TurnsOffThrottling()
    {
        THREAD_POWER_THROTTLING_STATE throttling = default;
        var read = false;
        var thread = new Thread(() =>
        {
            new BackgroundMode().RunCurrentThreadAtFullSpeed();
            var state = new THREAD_POWER_THROTTLING_STATE
            {
                Version = PInvoke.THREAD_POWER_THROTTLING_CURRENT_VERSION
            };
            read = GetThreadInformation(PInvoke.GetCurrentThread(), THREAD_INFORMATION_CLASS.ThreadPowerThrottling,
                &state, (uint)sizeof(THREAD_POWER_THROTTLING_STATE));
            throttling = state;
        });
        thread.Start();
        thread.Join();

        Assert.True(read);
        Assert.Equal(PInvoke.THREAD_POWER_THROTTLING_EXECUTION_SPEED, throttling.ControlMask);
        Assert.Equal(0u, throttling.StateMask);
    }

    private static void Restore()
    {
        var throttling = new PROCESS_POWER_THROTTLING_STATE
        {
            Version = PInvoke.PROCESS_POWER_THROTTLING_CURRENT_VERSION
        };
        var memory = new MEMORY_PRIORITY_INFORMATION { MemoryPriority = (MEMORY_PRIORITY)NormalMemoryPriority };
        Assert.True(PInvoke.SetProcessInformation(PInvoke.GetCurrentProcess(),
            PROCESS_INFORMATION_CLASS.ProcessPowerThrottling, &throttling,
            (uint)sizeof(PROCESS_POWER_THROTTLING_STATE)));
        Assert.True(PInvoke.SetProcessInformation(PInvoke.GetCurrentProcess(),
            PROCESS_INFORMATION_CLASS.ProcessMemoryPriority, &memory, (uint)sizeof(MEMORY_PRIORITY_INFORMATION)));
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessInformation(nint process, PROCESS_INFORMATION_CLASS kind, void* information,
        uint size);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetThreadInformation(nint thread, THREAD_INFORMATION_CLASS kind, void* information,
        uint size);
}
