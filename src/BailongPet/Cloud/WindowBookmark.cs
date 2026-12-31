using System.Runtime.InteropServices;
using System.Text;

namespace BailongPet;

// A bookmark identifies a top-level window, never its document, title or contents.
internal sealed class WindowBookmark
{
    private readonly record struct Owner(uint Process, uint Thread, string Class);
    private readonly nint window;
    private readonly Owner owner;

    private WindowBookmark(nint window, Owner owner)
    {
        this.window = window;
        this.owner = owner;
    }

    // Run on receipt of a letter or on the picker's worker. Waiting until the
    // return click to resolve the handle could bookmark an entirely new window.
    internal static WindowBookmark? Capture(nint hwnd)
    {
        if (Identify(hwnd) is not Owner target ||
            !ProcessIdToSessionId((uint)Environment.ProcessId, out uint here) ||
            !ProcessIdToSessionId(target.Process, out uint there) || here != there) return null;
        return new WindowBookmark(hwnd, target);
    }

    // Only call from an explicit user action. Respect Windows' foreground lock.
    internal bool TryReturn()
    {
        const int restore = 9;
        if (Identify(window) != owner) return false;
        if (IsIconic(window) && !ShowWindowAsync(window, restore)) return false;
        return SetForegroundWindow(window);
    }

    private static Owner? Identify(nint hwnd)
    {
        const uint root = 2, ownerWindow = 4;
        const int exStyle = -20, toolWindow = 0x80, noActivate = 0x08000000;
        const int cloaked = 14;
        if (hwnd == 0 || hwnd == GetDesktopWindow() || hwnd == GetShellWindow() ||
            GetAncestor(hwnd, root) != hwnd || GetWindow(hwnd, ownerWindow) != 0 ||
            !IsWindowVisible(hwnd) || !IsWindowEnabled(hwnd) ||
            (GetWindowLongW(hwnd, exStyle) & (toolWindow | noActivate)) != 0) return null;
        uint thread = GetWindowThreadProcessId(hwnd, out uint process);
        if (thread == 0 || process == 0 || process == Environment.ProcessId) return null;
        var buffer = new StringBuilder(256);
        if (GetClassNameW(hwnd, buffer, buffer.Capacity) <= 0) return null;
        string name = buffer.ToString();
        if (name is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or
            "MultitaskingViewFrame" or "TaskSwitcherWnd" or "XamlExplorerHostIslandWindow" or
            "Windows.UI.Core.CoreWindow" or "#32768") return null;
        if (DwmGetWindowAttribute(hwnd, cloaked, out int hidden, sizeof(int)) != 0 || hidden != 0) return null;
        return new Owner(process, thread, name);
    }

    [DllImport("user32.dll")] private static extern nint GetDesktopWindow();
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint kind);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint kind);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(nint window);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint window, int index);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(nint window, StringBuilder text, int length);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
    [DllImport("kernel32.dll")] private static extern bool ProcessIdToSessionId(uint process, out uint session);
    [DllImport("user32.dll")] internal static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
}

// Start with the picker UI in the foreground. The timer exists only for this
// selection. Disposing it silently cancels; reaching the deadline reports null.
internal sealed class WindowPick : IDisposable
{
    internal const int TimeoutSeconds = 15;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 80 };
    private readonly Func<nint> foreground;
    private readonly long deadline;
    private Action<WindowBookmark?>? completed;
    private nint candidate;
    private long? sampleAt;
    private Task<WindowBookmark?>? pending;

    internal WindowPick(Action<WindowBookmark?> onCompleted)
        : this(onCompleted, GetForegroundWindow, TimeoutSeconds * 1000) { }

    internal WindowPick(Action<WindowBookmark?> onCompleted, Func<nint> foreground, int timeoutMs)
    {
        ArgumentNullException.ThrowIfNull(onCompleted);
        ArgumentNullException.ThrowIfNull(foreground);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(timeoutMs);
        this.foreground = foreground;
        completed = onCompleted;
        deadline = Environment.TickCount64 + timeoutMs;
        candidate = foreground();
        timer.Tick += Poll;
        timer.Start();
    }

    private void Poll(object? sender, EventArgs e)
    {
        long now = Environment.TickCount64;
        if (now >= deadline) { Finish(null); return; }
        nint current = foreground();
        if (current != candidate)
        {
            candidate = current;
            sampleAt = now + 180;
            pending = null;
            return;
        }
        // Ignore brief switching overlays and never adopt a stale worker result.
        if (current != 0 && sampleAt is long due && now >= due && !WindowBookmark.IsIconic(current))
        {
            sampleAt = null;
            pending = Task.Run(() => WindowBookmark.Capture(current));
        }
        if (pending is not { IsCompleted: true } result) return;
        pending = null;
        if (result.GetAwaiter().GetResult() is { } bookmark && !WindowBookmark.IsIconic(current))
            Finish(bookmark);
    }

    private void Finish(WindowBookmark? bookmark)
    {
        var callback = completed;
        Dispose();
        callback?.Invoke(bookmark);
    }

    public void Dispose()
    {
        if (completed == null) return;
        completed = null;
        timer.Dispose();
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
}
