using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BailongPet;

internal static class SubmenuCheck
{
    public static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        ShellPopup.UseSystemColors();
        Directory.CreateDirectory(folder);
        using var owner = new PopupOwner();
        using var menu = new ShellPopup(owner.DeviceDpi);

        static void UnexpectedSelection() => throw new InvalidOperationException("菜单测量期间触发了命令。");

        int MeasureActions(string name, bool checks)
        {
            nint child = menu.Submenu(menu.Root, "互动动作(&I)", checks);
            for (int i = 0; i < Reactions.All.Length; i++)
            {
                if (i is 4 or 8) menu.Separator(child);
                menu.Add(child, Reactions.All[i].Title, UnexpectedSelection);
            }
            return owner.Measure(child, folder, name);
        }

        int original = MeasureActions("submenu-default", true);
        int compact = MeasureActions("submenu-actions", false);
        nint shortest = menu.Submenu(menu.Root, "短标签");
        menu.Add(shortest, "跳", UnexpectedSelection);
        int minimum = owner.Measure(shortest, folder, "submenu-short");
        nint sizes = menu.Submenu(menu.Root, "大小(&Z)", checks: true);
        foreach (int size in new[] { 60, 80, 100, 120, 150, 180, 200 })
            menu.Add(sizes, $"{size}%", UnexpectedSelection, size == 100);
        owner.Measure(sizes, folder, "submenu-sizes");
        if (compact > original || minimum > compact)
            throw new InvalidOperationException("动作菜单宽度与勾选栏或文字长度不符。");
        Console.WriteLine($"USER32 at {owner.DeviceDpi} dpi, check gutter saved {original - compact}px. " +
            $"One vs four characters: {minimum}px vs {compact}px.");
    }

    private sealed class PopupOwner : Form
    {
        private nint popup;

        protected override void WndProc(ref Message m)
        {
            const int WM_ENTERIDLE = 0x121, MSGF_MENU = 2;
            if (m.Msg == WM_ENTERIDLE && m.WParam == MSGF_MENU)
            {
                popup = m.LParam;
                m.Result = 0;
                return;
            }
            base.WndProc(ref m);
        }

        internal int Measure(nint child, string folder, string name)
        {
            const uint TPM_RETURNCMD = 0x100, TPM_NOANIMATION = 0x4000, MN_GETHMENU = 0x1e1;
            var area = Screen.PrimaryScreen!.WorkingArea;
            popup = 0;
            int width = 0;
            using var timer = new System.Windows.Forms.Timer { Interval = 100 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                try
                {
                    // Only the popup reported to this owner and bound to this HMENU is printed.
                    if (popup == 0 || GetWindowThreadProcessId(popup, out uint pid) != GetCurrentThreadId() ||
                        pid != Environment.ProcessId || SendMessageW(popup, MN_GETHMENU, 0, 0) != child)
                        throw new InvalidOperationException("未取得本次测量的子菜单窗口。");
                    if (!GetWindowRect(popup, out var box) || !GetMenuItemRect(0, child, 0, out var first))
                        throw new Win32Exception();
                    width = box.Right - box.Left;
                    using var image = new Bitmap(width, box.Bottom - box.Top, PixelFormat.Format24bppRgb);
                    using (var g = Graphics.FromImage(image))
                    {
                        nint dc = g.GetHdc();
                        try
                        {
                            if (!PrintWindow(popup, dc, 2)) throw new InvalidOperationException("菜单绘制失败。");
                        }
                        finally { g.ReleaseHdc(dc); }
                    }
                    image.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
                    Console.WriteLine($"{name} {width}x{image.Height}px, item {first.Right - first.Left}x{first.Bottom - first.Top}px");
                }
                finally { EndMenu(); }
            };
            timer.Start();
            uint command = TrackPopupMenuEx(child, TPM_RETURNCMD | TPM_NOANIMATION,
                area.Left + 32, area.Top + 32, Handle, 0);
            if (command != 0 || width == 0) throw new InvalidOperationException("子菜单测量已中断。");
            return width;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint owner, nint parameter);
    [DllImport("user32.dll")] private static extern bool EndMenu();
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint message, nint w, nint l);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetWindowRect(nint hwnd, out Rect bounds);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetMenuItemRect(nint hwnd, nint menu, uint position, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool PrintWindow(nint hwnd, nint dc, uint flags);
}
