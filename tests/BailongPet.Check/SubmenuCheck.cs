using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BailongPet;

internal static class SubmenuCheck
{
    [DllImport("user32.dll")] private static extern int GetMenuItemCount(nint menu);
    [DllImport("user32.dll")] private static extern uint GetMenuState(nint menu, uint item, uint flags);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    private static extern int GetMenuString(nint menu, uint item, System.Text.StringBuilder buffer, int size, uint flags);

    public static void Stickers(string folder)
    {
        StartupCheck.StickerCommands();
        string data = Path.Combine(folder, Path.GetRandomFileName(), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(data)!);
        File.WriteAllText(data, """{"Fps":120,"Original":true,"Naiwa":{"Folded":true},"Nailoong":{"Pinned":false},"SkinSource":"Nailoong"}""");
        var prefs = Preferences.Load(data);
        if (!prefs.Xiaoyun.Folded || prefs.Xiaoxing.Pinned || prefs.SkinSource != SkinSource.FollowCharacter ||
            prefs.Skin != prefs.DesktopSkin) throw new InvalidOperationException("旧版贴纸与皮肤设置迁移失败。");
        prefs.Xiaoxing.Pinned = true;
        if (prefs.Xiaoyun.Enabled || prefs.Xiaoxing.Enabled) throw new InvalidOperationException("升级不应自行打开贴纸。");
        prefs.Character = Character.Lanxi;
        prefs.Xiaoyun.Enabled = true;
        prefs.Xiaoyun.Folded = true;
        prefs.Xiaoyun.Pinned = false;
        prefs.Xiaoyun.Feet = new Point(-245, 816);
        prefs.Save(data);
        prefs = Preferences.Load(data);
        if (prefs.Xiaoyun is not { Enabled: true, Pinned: false, Folded: true, Feet: { X: -245, Y: 816 } } ||
            prefs.Xiaoxing.Enabled || !prefs.Xiaoxing.Pinned || prefs.Fps != 120)
            throw new InvalidOperationException("贴纸设置未独立保存。");
        using var menu = new ShellPopup(96);
        var character = menu.Submenu(menu.Root, "切换角色", checks: true);
        menu.AddCharacters(character, prefs, _ => throw new InvalidOperationException(), _ => throw new InvalidOperationException());
        int baseCount = GetMenuItemCount(character);
        menu.AddStickers(character, prefs, _ => throw new InvalidOperationException());
        if (GetMenuItemCount(character) != baseCount + 3) throw new InvalidOperationException("贴纸或分隔线数量错误。");
        string Label(int offset)
        {
            var text = new System.Text.StringBuilder(32);
            GetMenuString(character, (uint)(baseCount + offset), text, text.Capacity, 0x400);
            return text.ToString();
        }
        bool Checked(int offset) => (GetMenuState(character, (uint)(baseCount + offset), 0x400) & 8) != 0;
        if (Label(0) != "" || Label(1) != "小云贴纸" || Label(2) != "小星贴纸" || !Checked(1) || Checked(2) ||
            prefs.Character != Character.Lanxi || !prefs.Original)
            throw new InvalidOperationException("贴纸入口顺序或原角色选择发生变化。");

        var area = new Rectangle(-1920, -100, 1920, 1000);
        var screen = new Perch(area, area, 144);
        using var surface = new DibSurface();
        var cloud = StickerWindow.Draw(StickerId.Xiaoyun, new(), screen, StickerWindow.InitialFeet(StickerId.Xiaoyun, area), surface);
        if (surface.Crown is not (>= 0 and <= 2)) throw new InvalidOperationException("小云顶部透明留白过大。");
        var star = StickerWindow.Draw(StickerId.Xiaoxing, new() { SizeDip = 288 }, screen,
            StickerWindow.InitialFeet(StickerId.Xiaoxing, area), surface);
        var folded = StickerWindow.Draw(StickerId.Xiaoyun, new() { SizeDip = 128, Folded = true }, screen,
            new Point(area.Left, area.Bottom + 64), surface);
        if (cloud.IntersectsWith(star) || Math.Max(cloud.Width, cloud.Height) != 294 || Math.Max(star.Width, star.Height) != 432 || Math.Max(folded.Width, folded.Height) != 192 ||
            !area.Contains(cloud) || !area.Contains(star) || folded.Left != area.Left || folded.Bottom != area.Bottom ||
            surface.Crown is not (>= 0 and <= 2))
            throw new InvalidOperationException($"贴纸尺寸、透明裁切或工作区错误。{cloud} {star} {folded}");
        Console.WriteLine($"Menu checks, legacy preferences, independent layers and negative display passed. {cloud.Size} {star.Size} {folded.Size}");
    }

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
