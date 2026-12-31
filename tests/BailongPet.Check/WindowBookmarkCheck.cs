using System.Diagnostics;
using System.Runtime.InteropServices;
using BailongPet;

internal static class WindowBookmarkCheck
{
    [DllImport("user32.dll")] private static extern nint GetDesktopWindow();
    [DllImport("user32.dll")] private static extern nint GetShellWindow();

    internal static void Run()
    {
        using var own = new Form();
        using var button = new Button { Parent = own };
        foreach (var hwnd in new nint[] { 0, -1, GetDesktopWindow(), GetShellWindow(), own.Handle, button.Handle })
            if (WindowBookmark.Capture(hwnd) != null)
                throw new InvalidOperationException("选窗接受了无效句柄、桌面或桌宠自己的窗口。");

        int calls = 0, ui = Environment.CurrentManagedThreadId;
        void TimedOut(WindowBookmark? bookmark)
        {
            if (bookmark != null || Environment.CurrentManagedThreadId != ui)
                throw new InvalidOperationException("选窗超时应在 UI 线程返回空结果。");
            calls++;
        }
        using var cancelled = new WindowPick(_ => throw new InvalidOperationException("取消选窗后仍然回调。"), () => 0, 100);
        cancelled.Dispose();
        nint foreground = own.Handle;
        var clock = Stopwatch.StartNew();
        using var waiting = new WindowPick(TimedOut, () => foreground, 600);
        foreground = button.Handle;
        while (calls == 0)
        {
            if (clock.ElapsedMilliseconds > 2500) throw new TimeoutException("选窗未能按时退出。");
            Application.DoEvents();
            Thread.Sleep(5);
        }
        waiting.Dispose();
        Application.DoEvents();
        if (calls != 1 || clock.ElapsedMilliseconds < 550)
            throw new InvalidOperationException("无效选窗重复回调或提前完成。");
        Console.WriteLine("Window bookmarks: rejected invalid targets, cancelled silently and timed out on the UI thread.");
    }
}
