using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BailongPet;

// A monotonic deadline for each frame avoids integer-millisecond rounding at 90/120 Hz.
// Win32 only carries a wake-up message. Painting always stays on the form thread.
internal sealed class FramePacer : IDisposable
{
    internal const int MessageId = 0x8000 + 210;
    private readonly AutoResetEvent change = new(false);
    private readonly Deadline deadline = new();
    private readonly Thread thread;
    private readonly WaitHandle[] events;
    private int rate, queued;
    private nint window;
    private volatile bool stopping;

    private sealed class Deadline : WaitHandle
    {
        internal Deadline()
        {
            SafeWaitHandle = CreateWaitableTimerExW(0, null, 2, 0x100002);
            if (SafeWaitHandle.IsInvalid) throw new Win32Exception();
        }
    }

    public FramePacer(int fps, params EventWaitHandle[] commands)
    {
        rate = fps;
        events = [change, deadline, ..commands];
        thread = new Thread(Run) { IsBackground = true, Name = "白龙娘动画时钟" };
    }

    public int Rate
    {
        get => Volatile.Read(ref rate);
        set { if (Interlocked.Exchange(ref rate, value) != value) change.Set(); }
    }

    public void Start(nint handle) { window = handle; thread.Start(); }
    public void Acknowledge() => Volatile.Write(ref queued,0);
    public void Stop()
    {
        stopping = true;
        change.Set();
        if (thread.IsAlive) thread.Join();
    }
    public void Dispose()
    {
        Stop();
        deadline.Dispose();
        change.Dispose();
    }

    private void Run()
    {
        long origin = Stopwatch.GetTimestamp();
        long index = 1;
        while (!stopping)
        {
            int fps = Volatile.Read(ref rate);
            if (fps > 0)
            {
                long now = Stopwatch.GetTimestamp();
                long due = origin + index * Stopwatch.Frequency / fps;
                long ticks = -Math.Max(1, (due-now) * TimeSpan.TicksPerSecond / Stopwatch.Frequency);
                if (!SetWaitableTimer(deadline.SafeWaitHandle, ref ticks, 0, 0, 0, false)) throw new Win32Exception();
            }
            int signal = WaitHandle.WaitAny(events);
            if (signal == 0)
            {
                origin = Stopwatch.GetTimestamp();
                index = 1;
                continue;
            }
            if (signal >= 2)
            {
                if (!PostMessageW(window,MessageId,signal-1,0) && !stopping) throw new Win32Exception();
                continue;
            }
            if (fps == 0) continue;
            if (Interlocked.Exchange(ref queued,1) == 0 && !PostMessageW(window,MessageId,0,0) && !stopping)
                throw new Win32Exception();
            index = Math.Max(index+1, (Stopwatch.GetTimestamp() - origin)*fps/Stopwatch.Frequency+1);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(nint attributes, string? name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period, nint callback, nint arg, bool resume);
    [DllImport("user32.dll", SetLastError = true, ExactSpelling = true)]
    private static extern bool PostMessageW(nint hwnd, int msg, nint w, nint l);
}
