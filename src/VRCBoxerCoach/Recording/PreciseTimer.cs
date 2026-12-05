using System.ComponentModel;
using System.Runtime.InteropServices;

namespace VRCBoxerCoach.Recording;

/// <summary>
/// Sleeps for fractions of a millisecond. Thread.Sleep can oversleep by up to 15 ms,
/// which is longer than a headset frame.
/// </summary>
internal sealed class PreciseTimer : IDisposable
{
    private const uint HighResolution = 0x2;       // CREATE_WAITABLE_TIMER_HIGH_RESOLUTION
    private const uint AllAccess = 0x1F0003;       // TIMER_ALL_ACCESS
    private const uint Infinite = 0xFFFFFFFF;

    private readonly IntPtr _handle;

    public PreciseTimer()
    {
        _handle = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, HighResolution, AllAccess);
        if (_handle == IntPtr.Zero) throw new Win32Exception();
    }

    public void Wait(double seconds)
    {
        // Negative means "from now", in units of 100 nanoseconds.
        long dueTime = -Math.Max(1, (long)(seconds * 10_000_000));
        SetWaitableTimer(_handle, ref dueTime, 0, IntPtr.Zero, IntPtr.Zero, false);
        WaitForSingleObject(_handle, Infinite);
    }

    public void Dispose() => CloseHandle(_handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, IntPtr name, uint flags, uint access);

    [DllImport("kernel32.dll")]
    private static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr routine, IntPtr argument, bool resume);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
