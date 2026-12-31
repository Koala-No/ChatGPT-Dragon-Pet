using System.Runtime.InteropServices;
using System.Text;

namespace BailongPet;

// Out-of-context WinEvents are delivered to the installing UI thread. Watch
// location changes only on the foreground thread, never all moving windows.
internal sealed class FullScreenWatch : IDisposable
{
    private const uint Foreground = 0x0003, LocationChange = 0x800B;
    private readonly Func<Rectangle> display;
    private readonly Action<bool> changed;
    private readonly WinEvent callback;
    private readonly System.Windows.Forms.Timer delay = new();
    private nint focusHook, locationHook, watched;
    private uint watchedThread;
    private bool disposed, covered;
    private long restoreAfter, missingUntil;

    internal FullScreenWatch(Func<Rectangle> display, Action<bool> changed)
    {
        this.display = display;
        this.changed = changed;
        callback = WindowEvent;
        delay.Tick += (_, _) => Check();
    }

    private void WindowEvent(nint hook, uint kind, nint window, int objectId, int child, uint thread, uint time)
    {
        if (kind == Foreground || (window == watched && objectId == 0 && child == 0)) Refresh();
    }

    internal void Refresh(int milliseconds = 70)
    {
        if (disposed || (delay.Enabled && delay.Interval <= milliseconds)) return;
        delay.Interval = milliseconds;
        delay.Start();
    }

    internal bool BlocksReveal()
    {
        Check();
        // A first foreground lookup can fail briefly during Alt-Tab.
        return covered || Environment.TickCount64 < missingUntil;
    }

    internal void Check()
    {
        if (disposed) return;
        delay.Stop();
        if (focusHook == 0)
            focusHook = SetWinEventHook(Foreground, Foreground, 0, callback, 0, 0, 0);
        nint window = GetForegroundWindow();
        uint thread = GetWindowThreadProcessId(window, out uint process);
        bool external = thread != 0 && process != Environment.ProcessId;
        if (window != watched || thread != watchedThread)
        {
            Release(ref locationHook);
            watched = window;
            watchedThread = thread;
        }
        if (external && locationHook == 0)
            locationHook = SetWinEventHook(LocationChange, LocationChange, 0, callback, process, thread, 0);

        bool? next = thread == 0 ? null : external ? ReadCoverage(window, display()) : false;
        long now = Environment.TickCount64;
        // A desktop switch or resume can leave no queryable window for a
        // while. Keep the previous state, but never wait indefinitely for it.
        if (!next.HasValue)
        {
            restoreAfter = 0;
            if (missingUntil == 0) missingUntil = now + (covered ? 2000 : 300);
            if (now < missingUntil)
            {
                Refresh((int)Math.Min(missingUntil - now, covered ? 250 : 100));
                return;
            }
        }
        else missingUntil = 0;
        // Avoid revealing the pet between two full-screen windows on Alt-Tab.
        if (covered && next == false)
        {
            if (restoreAfter == 0) restoreAfter = now + 180;
            if (restoreAfter > now)
            {
                Refresh((int)(restoreAfter - now));
                return;
            }
        }
        restoreAfter = 0;
        covered = next == true;
        changed(covered);
        // Retry only a failed subscription; healthy hooks require no timer.
        if (focusHook == 0 || (external && locationHook == 0)) Refresh(1000);
    }

    internal static bool CoversWindow(nint window, Rectangle display) => ReadCoverage(window, display) == true;

    private static bool? ReadCoverage(nint window, Rectangle display)
    {
        const uint visible = 0x10000000, minimized = 0x20000000, maximized = 0x01000000, caption = 0x00C00000;
        var info = new WindowInfo { Size = (uint)Marshal.SizeOf<WindowInfo>() };
        if (!GetWindowInfo(window, ref info)) return null;
        if ((info.Style & (visible | minimized)) != visible ||
            (info.Style & (maximized | caption)) == (maximized | caption)) return false;
        // The client area excludes the title bar and invisible resize borders.
        // Comparing it to the whole monitor keeps ordinary maximized apps visible.
        var client = info.Client;
        if (!Covers(Rectangle.FromLTRB(client.Left, client.Top, client.Right, client.Bottom), display)) return false;
        var name = new StringBuilder(256);
        if (GetClassNameW(window, name, name.Capacity) <= 0) return null;
        return name.ToString() is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }

    internal static bool Covers(Rectangle client, Rectangle display) =>
        display.Width > 0 && display.Height > 0 &&
        Math.Abs((long)client.Left - display.Left) <= 1 && Math.Abs((long)client.Top - display.Top) <= 1 &&
        Math.Abs((long)client.Right - display.Right) <= 1 && Math.Abs((long)client.Bottom - display.Bottom) <= 1;

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Release(ref locationHook);
        Release(ref focusHook);
        delay.Dispose();
    }

    private static void Release(ref nint hook)
    {
        if (hook == 0) return;
        UnhookWinEvent(hook);
        hook = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { internal int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowInfo
    {
        internal uint Size;
        internal Rect Window, Client;
        internal uint Style, ExStyle, Status, BorderX, BorderY;
        internal ushort WindowType, Version;
    }

    private delegate void WinEvent(nint hook, uint kind, nint window, int objectId, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint first, uint last, nint module,
        WinEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")] private static extern bool GetWindowInfo(nint window, ref WindowInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(nint window, StringBuilder name, int count);
}
