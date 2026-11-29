using Windows.Win32.System.Threading;

namespace MemCleaner.Platform.Native;

internal sealed class BackgroundMode : IBackgroundMode
{
    public bool Enter()
    {
        return SetProcessInformation(PROCESS_INFORMATION_CLASS.ProcessPowerThrottling,
            new PROCESS_POWER_THROTTLING_STATE
            {
                Version = PInvoke.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                ControlMask = PInvoke.PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                StateMask = PInvoke.PROCESS_POWER_THROTTLING_EXECUTION_SPEED
            }) & SetProcessInformation(PROCESS_INFORMATION_CLASS.ProcessMemoryPriority,
            new MEMORY_PRIORITY_INFORMATION { MemoryPriority = MEMORY_PRIORITY.MEMORY_PRIORITY_LOW });
    }

    public unsafe void RunCurrentThreadAtFullSpeed()
    {
        var throttling = new THREAD_POWER_THROTTLING_STATE
        {
            Version = PInvoke.THREAD_POWER_THROTTLING_CURRENT_VERSION,
            ControlMask = PInvoke.THREAD_POWER_THROTTLING_EXECUTION_SPEED
        };
        _ = PInvoke.SetThreadInformation(PInvoke.GetCurrentThread(), THREAD_INFORMATION_CLASS.ThreadPowerThrottling,
            &throttling, (uint)sizeof(THREAD_POWER_THROTTLING_STATE));
    }

    private static unsafe bool SetProcessInformation<T>(PROCESS_INFORMATION_CLASS kind, T value) where T : unmanaged
    {
        return PInvoke.SetProcessInformation(PInvoke.GetCurrentProcess(), kind, &value, (uint)sizeof(T));
    }
}
