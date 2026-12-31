using System.ComponentModel;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace BailongPet;

// USER32 owns sizing, keyboard navigation, focus, accelerators and submenus.
internal sealed class ShellPopup(int dpi) : IDisposable
{
    internal nint Root { get; } = NewMenu();
    private readonly List<Action> commands = [];
    private readonly List<DibSurface> icons = [];

    public static void UseSystemColors()
    {
#pragma warning disable WFO5001
        Application.SetColorMode(SystemColorMode.System);
#pragma warning restore WFO5001
        if (OperatingSystem.IsWindowsVersionAtLeast(10,0,22000) && !SystemInformation.HighContrast)
        {
            SetPreferredAppMode(FluentPalette.Current.Dark ? 2 : 1);
            FlushMenuThemes();
        }
    }

    private static nint NewMenu()
    {
        nint handle = CreatePopupMenu();
        return handle != 0 ? handle : throw new Win32Exception();
    }

    public void Add(nint menu, string label, Action action, bool check = false, Icon? icon = null, string? glyph = null)
    {
        commands.Add(action);
        if (!AppendMenuW(menu,check ? 8u : 0u,commands.Count,label)) throw new Win32Exception();
        if (icon == null && glyph == null) return;
        int px = dpi / 6;
        var surface = new DibSurface();
        icons.Add(surface);
        using (var g = Graphics.FromImage(surface.Prepare(new Size(px,px))))
        {
            g.Clear(Color.Transparent);
            if (icon != null) g.DrawIcon(icon,new Rectangle(0,0,px,px));
            else
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using var font = new Font("Segoe Fluent Icons", px * .88f, GraphicsUnit.Pixel);
                using var brush = new SolidBrush(FluentPalette.Current.Text);
                using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(glyph,font,brush,new RectangleF(0,0,px,px),format);
            }
        }
        var item = new Item { Size = (uint)Marshal.SizeOf<Item>(), Mask = 0x80, Bitmap = surface.MenuBitmap() };
        if (!SetMenuItemInfoW(menu,(uint)commands.Count,false,ref item)) throw new Win32Exception();
    }

    public void AddCharacters(nint menu, Preferences prefs, Action<Character> select, Action<bool> setOriginal)
    {
        foreach (var profile in CharacterProfile.All)
            Add(menu, profile.Caption, () => select(profile.Id), profile.Id == prefs.Character);
        Separator(menu);
        Add(menu, "Q 版", () => setOriginal(false), !prefs.Original);
        Add(menu, "原画比例", () => setOriginal(true), prefs.Original);
    }

    public void AddStickers(nint menu, Preferences prefs, Action<StickerId> toggle)
    {
        Separator(menu);
        Add(menu, "小云贴纸", () => toggle(StickerId.Xiaoyun), prefs.Xiaoyun.Enabled);
        Add(menu, "小星贴纸", () => toggle(StickerId.Xiaoxing), prefs.Xiaoxing.Enabled);
    }

    public nint Submenu(nint parent, string label, bool checks = false)
    {
        nint child = NewMenu();
        if (!AppendMenuW(parent, 0x10, child, label))
        {
            var error = new Win32Exception();
            DestroyMenu(child);
            throw error;
        }
        if (!checks)
        {
            const uint MIM_STYLE = 0x10, MNS_NOCHECK = 0x80000000;
            var info = new MenuInfo { Size = (uint)Marshal.SizeOf<MenuInfo>(), Mask = MIM_STYLE, Style = MNS_NOCHECK };
            if (!SetMenuInfo(child, in info)) throw new Win32Exception();
        }
        return child;
    }

    public void Separator(nint parent)
    {
        if (!AppendMenuW(parent,0x800,0,null)) throw new Win32Exception();
    }

    public Action? Track(nint window, Point p)
    {
        SetForegroundWindow(window);
        uint id = TrackPopupMenuEx(Root,0x100 | 0x02 | 0x10000,p.X,p.Y,window,0);
        // A null message releases the tray menu's foreground ownership on dismissal.
        PostMessageW(window,0,0,0);
        return id == 0 ? null : commands[(int)id-1];
    }

    public void Dispose()
    {
        DestroyMenu(Root);
        foreach (var icon in icons) icon.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MenuInfo
    {
        public uint Size, Mask, Style, MaxHeight;
        public nint Background;
        public uint ContextHelpId;
        public nuint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Item
    {
        public uint Size, Mask, Type, State, Id;
        public nint Submenu, Checked, Unchecked, Data, Label;
        public uint Count;
        public nint Bitmap;
    }

    [DllImport("user32.dll",SetLastError=true)] private static extern nint CreatePopupMenu();
    [DllImport("user32.dll",SetLastError=true)] private static extern bool SetMenuInfo(nint menu, in MenuInfo info);
    [DllImport("uxtheme.dll",EntryPoint="#135")] private static extern int SetPreferredAppMode(int mode);
    [DllImport("uxtheme.dll",EntryPoint="#136")] private static extern void FlushMenuThemes();
    [DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern bool AppendMenuW(nint menu, uint flags, nint id, string? label);
    [DllImport("user32.dll",SetLastError=true,ExactSpelling=true)]
    private static extern bool SetMenuItemInfoW(nint menu, uint id, bool byPosition, ref Item info);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint owner, nint parameter);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll",ExactSpelling=true)] private static extern bool PostMessageW(nint hwnd,uint msg,nint w,nint l);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(nint menu);
}
