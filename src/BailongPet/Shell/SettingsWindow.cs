using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BailongPet;

internal sealed record PetOption(string Label, Func<bool> Read, Action Change);

internal readonly record struct FluentPalette(bool Dark, Color Background, Color Card, Color Stroke, Color Text,
    Color Muted, Color Accent, Color OnAccent, Color Hover, Color Rail)
{
    private static Color Rgb(int hex) => Color.FromArgb(hex | unchecked((int)0xff000000));

    internal static FluentPalette Current
    {
        get
        {
            if (SystemInformation.HighContrast) return new(false, SystemColors.Window, SystemColors.Window,
                SystemColors.WindowText, SystemColors.WindowText, SystemColors.WindowText, SystemColors.Highlight,
                SystemColors.HighlightText, SystemColors.Control, SystemColors.WindowText);
            bool dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0;
            return Theme(dark);
        }
    }

    internal static FluentPalette Theme(bool dark) => dark
        ? new(true, Rgb(0x171929), Rgb(0x22253b), Rgb(0x383c55), Rgb(0xf6f5ff), Rgb(0xb8bdd5),
            Rgb(0xbfb2ff), Rgb(0x211842), Rgb(0x323650), Rgb(0x737795))
        : new(false, Rgb(0xf6f6fc), Color.White, Rgb(0xdfe1f0), Rgb(0x282643), Rgb(0x666581),
            Rgb(0x6553b3), Color.White, Rgb(0xebe9f9), Rgb(0x8885a0));

    internal FluentPalette ForCharacter(Character id)
    {
        if (SystemInformation.HighContrast) return this;
        var ink = id switch
        {
            Character.Bailong => Dark ? 0xc5b5ff : 0x6049ab,
            Character.Lanxi => Dark ? 0x7be1da : 0x006866,
            Character.Liuguang => Dark ? 0xffbc88 : 0x934416,
            Character.Douya => Dark ? 0xffafcf : 0x983864,
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        return this with { Accent=Rgb(ink),OnAccent=Dark ? Rgb(0x171529) : Color.White };
    }

    internal Color Navigation => SystemInformation.HighContrast ? Background : Dark ? Rgb(0x111324) : Rgb(0xeeeffa);
    internal Color Selection
    {
        get
        {
            if (SystemInformation.HighContrast) return Accent;
            int weight=Dark ? 21 : 12;
            int Blend(byte a,byte b) => (a*weight+b*(100-weight))/100;
            return Color.FromArgb(Blend(Accent.R,Navigation.R),Blend(Accent.G,Navigation.G),Blend(Accent.B,Navigation.B));
        }
    }
    internal Color SelectionText => SystemInformation.HighContrast ? OnAccent : Accent;
}

internal enum SettingsPage { General, Play, Usage, Updates, About, Frame, Delivery }

internal sealed partial class SettingsWindow : Form
{
    private FluentPalette colors { get; set; }
    private readonly FluentPalette theme = FluentPalette.Current;
    private readonly Preferences preferences;
    private readonly StationAccess? local;
    private readonly SettingsPage[] pageOrder;
    private readonly UsageMonitor usage;
    private readonly ReleaseMonitor releases;
    private readonly SizePicker sizePicker;
    private readonly FrameRow frame;
    private readonly List<(ToggleRow row, PetOption option)> switches = [];
    private readonly List<SettingsSegment> rates = [];
    private readonly List<SettingsSegment> startups = [], homes = [];
    private readonly List<Control> playModes = [], reactions = [];
    private readonly CharacterPicker picker;
    private readonly List<NavigationItem> tabs = [];
    private readonly List<Panel> pages = [];
    private readonly Label brand, version;
    private readonly NavigationRail rail;
    private bool compact;
    private readonly StationButton station;
    private readonly Font titleFont = new("Microsoft YaHei UI", 18f, FontStyle.Bold);
    private readonly Font brandFont = new("Microsoft YaHei UI", 15f, FontStyle.Bold);
    private readonly Font headingFont = new("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
    private readonly Font smallFont = new("Microsoft YaHei UI", 9.25f);
    private readonly ToolTip hints = new() { InitialDelay=380, ReshowDelay=160 };
    private readonly Label launchNote;
    private readonly ToggleRow? codex, deepSeek, antigravity;
    private const int NavWidth = 248, TopBar = 64, PageWidth = 596, PageHeight = 552, Gutter = 28;
    private const int CardWidth = PageWidth - 2 * Gutter, ColumnGap = 8;
    private const int FirstRow = 100, RowHeight = 64;
    private const TextFormatFlags TextFlags = SettingsChrome.Caption;

    internal SettingsWindow(Icon icon, Preferences preferences, Action<int> resize, Action<int> fps,
        PetOption[] options, Action<PetOption> toggle, UsageMonitor usage, Action applyUsage,
        ReleaseMonitor releases, Action applyUpdates, Action<Gesture> react, Action<Character> selectCharacter,
        Action<bool> setOriginal, Action showSkinSync, Action<StickerId> toggleSticker, Action? openStation = null,
        StationAccess? local = null)
    {
        SuspendLayout();
        this.preferences = preferences;
        colors=theme.ForCharacter(preferences.Character);
        this.local=local;
        bool trial=Program.Preview && local!=null;
        // Keep Ctrl+1 through Ctrl+5 stable in both editions. The desktop
        // edition appends its two station pages after the existing shortcuts.
        pageOrder=trial ? [SettingsPage.General,SettingsPage.Play,SettingsPage.Frame,SettingsPage.Delivery,SettingsPage.About] :
            local==null ? [SettingsPage.General,SettingsPage.Play,SettingsPage.Usage,SettingsPage.Updates,SettingsPage.About] :
            Enum.GetValues<SettingsPage>();
        this.usage = usage;
        this.releases = releases;
        ShowInTaskbar = true;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Microsoft YaHei UI",10.5f);
        BackColor = colors.Background;
        ForeColor = colors.Text;
        DoubleBuffered = true;
        AutoScroll = true;
        ClientSize = new Size(NavWidth+PageWidth,PageHeight);

        rail = new NavigationRail(this) { Name="Navigation", BackColor=colors.Navigation,
            Bounds=new Rectangle(0,0,NavWidth,PageHeight), TabIndex=0 };
        Controls.Add(rail);
        brand = LabelAt(rail,"",7,40,brandFont,colors.Text,83,60);
        version = LabelAt(rail,Program.Preview ? "独立试用版" : VersionText,9,36,smallFont,colors.Muted,82,NavWidth-102);
        version.TextAlign=ContentAlignment.MiddleRight;
        for (int i = 0; i < pageOrder.Length; i++)
        {
            var section=pageOrder[i];
            var (name,title,glyph,chapter)=section switch
            {
                SettingsPage.General => ("常规","常规设置",SettingsMark.Sliders,0),
                SettingsPage.Play => ("互动","互动与动作",SettingsMark.Paw,1),
                SettingsPage.Usage => ("额度","额度与余额",SettingsMark.Quota,-1),
                SettingsPage.Updates => ("更新","软件更新",SettingsMark.Refresh,3),
                SettingsPage.About => ("关于","关于桌宠",SettingsMark.Info,4),
                SettingsPage.Frame => ("相框","桌面相框",SettingsMark.Paint,2),
                SettingsPage.Delivery => ("收信","小云捎信",SettingsMark.Chat,3),
                _ => throw new ArgumentOutOfRangeException(nameof(section))
            };
            var tab = new NavigationItem(this,name,glyph)
            {
                TabIndex=i, AccessibleDescription=$"{title}，Ctrl+{i+1}"
            };
            hints.SetToolTip(tab,$"{title}    Ctrl+{i+1}");
            var page = new Panel { Name=section.ToString(),
                Bounds=new Rectangle(NavWidth,0,PageWidth,PageHeight), Visible=i==0, TabIndex=1 };
            Controls.Add(page);
            pages.Add(page);
            tabs.Add(tab);
            rail.Controls.Add(tab);
            LabelAt(page,title,14,44,titleFont,colors.Text,150).Anchor=AnchorStyles.Top | AnchorStyles.Left;
            if (chapter>=0)
                page.Controls.Add(new SettingSky { Name="Sky",Chapter=chapter,Hero=preferences.Character,
                    BackColor=colors.Background,ForeColor=colors.Accent,Bounds=new Rectangle(190,12,200,48) });
            tab.CheckedChanged += (_,_) => { if (tab.Checked) Navigate(section); };
        }
        picker = new CharacterPicker(this)
        {
            Name="Characters", AccessibleName="切换角色", AccessibleRole=AccessibleRole.ButtonDropDown,
            TabIndex=tabs.Count,
            FlatStyle=FlatStyle.Flat, BackColor=colors.Navigation, Cursor=Cursors.Hand
        };
        picker.Click += (_,_) =>
        {
            using var menu = new ShellPopup(DeviceDpi);
            menu.AddCharacters(menu.Root,preferences,selectCharacter,setOriginal);
            menu.AddStickers(menu.Root,preferences,toggleSticker);
            menu.Separator(menu.Root);
            menu.Add(menu.Root,SkinSyncWindow.Caption+"…",showSkinSync,glyph:"\uE895");
            var position = picker.PointToScreen(new Point(0,picker.Height + LogicalToDeviceUnits(3)));
            menu.Track(Handle,position)?.Invoke();
        };
        hints.SetToolTip(picker,"切换角色、比例或贴纸");
        rail.Controls.Add(picker);
        station = new StationButton(this)
        {
            Name="Station", Text=openStation == null ? "切换角色" : "云上小站",
            Cursor=Cursors.Hand, TabIndex=tabs.Count+1,
            FlatStyle=FlatStyle.Flat, BackColor=colors.Navigation
        };
        station.Click += (_,_) => (openStation ?? picker.PerformClick)();
        hints.SetToolTip(station,station.Text+"    Ctrl+Enter");
        rail.Controls.Add(station);
        RefreshCharacter(icon);

        var general = pages[(int)SettingsPage.General];
        AddAction(general,new Rectangle(PageWidth-Gutter-108,18,108,36),SkinSyncWindow.Caption,showSkinSync)
            .Anchor = SettingsChrome.AlignRight;
        Heading(general,"桌面显示",66);
        sizePicker = new SizePicker(this,resize) { Bounds=Box(FirstRow,RowHeight), TabIndex=general.Controls.Count,
            Anchor=SettingsChrome.Stretch };
        general.Controls.Add(sizePicker);
        frame = new FrameRow(this) { Name="Frames", BackColor=colors.Card, Bounds=Box(FirstRow+RowHeight,RowHeight),
            TabIndex=general.Controls.Count, TabStop=false, Anchor=SettingsChrome.Stretch };
        general.Controls.Add(frame);
        foreach (int n in Preferences.Rates)
        {
            var button = new SettingsSegment(colors,n.ToString(),colors.Background)
            {
                Top=17, Height=30, TabIndex=rates.Count,
                AccessibleName = n + " FPS"
            };
            button.Click += (_,_) => fps(n);
            frame.Controls.Add(button);
            rates.Add(button);
        }
        bool hasFullScreen = options.Length > 8;
        AddToggle(general,options[5],toggle,SettingsMark.Pin,"让桌宠显示在其他窗口上方",FirstRow+2*RowHeight,
            part:hasFullScreen ? RowPart.Middle : RowPart.Last);
        if (hasFullScreen)
            AddToggle(general,options[8],toggle,SettingsMark.FullScreen,"游戏或演示占满这块屏幕时，桌宠会暂时收起",
                FirstRow+3*RowHeight,part:RowPart.Last);

        int startupTop = FirstRow+(hasFullScreen ? 4 : 3)*RowHeight+48;
        Heading(general,trial ? "打开小站时" : "开机启动",startupTop-34);
        launchNote=BuildLaunchOptions(general,startupTop,trial);

        BuildPlay(pages[(int)SettingsPage.Play],options,toggle,react);
        if (local!=null)
        {
            BuildFramePage(pages[Array.IndexOf(pageOrder,SettingsPage.Frame)],local);
            BuildDeliveryPage(pages[Array.IndexOf(pageOrder,SettingsPage.Delivery)],local);
        }
        if (!trial)
        {
            (codex,deepSeek,antigravity) = BuildUsage(pages[2],applyUsage);
            updates = BuildUpdates(pages[3],applyUpdates);
            RefreshUpdates();
        }
        BuildAbout(pages[(int)SettingsPage.About]);
        tabs[0].Checked = true;
        RefreshValues();
        SetStartup(null);
        ResumeLayout(true);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int key, in int value, int bytes);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
            Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle,20,colors.Dark ? 1 : 0,sizeof(int)));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ArrangeNavigation(center:true);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (Visible) BeginInvoke(() => { if (!IsDisposed) ArrangeNavigation(center:false); });
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        station.RefreshPreview();
        RefreshLocal();
    }

    internal void RefreshCharacter(Icon icon)
    {
        Icon = icon;
        var palette=theme.ForCharacter(preferences.Character);
        if (palette!=colors)
        {
            colors=palette;
            Recolor(this);
            RefreshUpdates();
            Invalidate(true);
        }
        brand.Text = preferences.Profile.Title;
        Text = brand.Text + "设置";
        picker.Text = preferences.Original ? preferences.DesktopSkin.Name : preferences.Profile.Caption;
        picker.AccessibleDescription = $"{preferences.Profile.Caption}，{(preferences.Original ? "原画比例" : "Q 版")}";
        station.AccessibleName = station.Text;
        station.RefreshPreview();
        RefreshLocal();
    }

    private void Recolor(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            switch (child)
            {
                case SettingSky sky: sky.Hero=preferences.Character; sky.ForeColor=colors.Accent; break;
                case SettingsButton button: button.Recolor(colors); break;
                case SettingsSegment segment: segment.Recolor(colors); break;
            }
            if (child.HasChildren) Recolor(child);
        }
    }

    internal void RefreshValues()
    {
        sizePicker.RefreshValue();
        station.RefreshPreview();
        for (int i = 0; i < rates.Count; i++) rates[i].Checked = Preferences.Rates[i] == preferences.Fps;
        foreach (var (row,option) in switches) row.Checked = option.Read();
        RefreshUsage();
        RefreshLocal();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        if (keyData == (Keys.Control | Keys.Enter)) { station.PerformClick(); return true; }
        int index = (int)(keyData & Keys.KeyCode)-(int)Keys.D1;
        if ((keyData & Keys.Modifiers) == Keys.Control && index >= 0 && index < tabs.Count)
        {
            Navigate(pageOrder[index]);
            tabs[index].Focus();
            return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    private void Card(Control row, Graphics g, SettingsMark glyph, string title, string note = "", bool hover = false,
        bool highlight = false, RowPart part = RowPart.Single)
    {
        SettingsChrome.Surface(row,g,colors,hover && row.Enabled ? colors.Hover : colors.Card,part,radius:17);
        int P(int n) => row.LogicalToDeviceUnits(n);
        int x=P(52), width=row.Width-P(127), size=P(22);
        var ink = !row.Enabled ? colors.Muted : SystemInformation.HighContrast ? colors.Text : colors.Accent;
        if (!SystemInformation.HighContrast)
        {
            using var tint = new SolidBrush(Color.FromArgb(colors.Dark ? 26 : 21,ink));
            g.FillEllipse(tint,P(11),(row.Height-P(33))/2,P(33),P(33));
        }
        SettingsArt.Draw(g,glyph,ink,P(17),(row.Height-size)/2,size);
        int top = (row.Height - P(note.Length > 0 ? 44 : 23))/2;
        TextRenderer.DrawText(g,title,Font,new Rectangle(x,top,width,P(23)),
            !row.Enabled ? colors.Muted : highlight ? colors.Accent : colors.Text,TextFlags | TextFormatFlags.EndEllipsis);
        if (note.Length>0)
            TextRenderer.DrawText(g,note,smallFont,new Rectangle(x,top+P(23),width,P(21)),colors.Muted,
                TextFlags | TextFormatFlags.EndEllipsis);
        if (row.Focused && ShowFocusCues) SettingsChrome.Focus(row,g,colors.Accent);
    }

    private sealed class FrameRow(SettingsWindow page) : Panel
    {
        internal int SegmentLeft => Math.Max(LogicalToDeviceUnits(166),Width-LogicalToDeviceUnits(300));

        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            page.Card(this,e.Graphics,SettingsMark.Frames,"动画帧率 (FPS)",part:RowPart.Middle);
            SettingsChrome.SegmentRail(this,e.Graphics,new Rectangle(SegmentLeft,P(13),Width-SegmentLeft-P(18),P(38)),
                page.colors,page.colors.Background);
        }
    }

    private sealed class SizePicker : Control
    {
        private readonly SettingsWindow page;
        private readonly Action<int> resize;
        private bool dragging;
        private int StartX => Math.Max(LogicalToDeviceUnits(136),Width-LogicalToDeviceUnits(288));
        private int EndX => Width - LogicalToDeviceUnits(82);
        private int HandleRadius => LogicalToDeviceUnits(14);
        private int Value => page.preferences.Percent;
        private bool OverTrack(Point p) => p.X >= StartX-HandleRadius && p.X <= EndX+HandleRadius &&
            Math.Abs(p.Y-Height/2) <= HandleRadius;
        internal SizePicker(SettingsWindow page, Action<int> resize)
        {
            this.page = page;
            this.resize = resize;
            TabStop = true;
            AccessibleRole = AccessibleRole.Slider;
            AccessibleName = "桌宠大小";
            DoubleBuffered = true;
        }
        internal void RefreshValue()
        {
            AccessibleDescription = $"{Value}%，使用方向键调节，范围 60% 至 200%";
            Invalidate();
        }
        private void Pick(int x)
        {
            int value = 60 + 10 * (int)Math.Round(14d*(x-StartX)/(EndX-StartX));
            resize(Math.Clamp(value,60,200));
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            // WinForms also captures a press on the label or percentage.
            if (e.Button != MouseButtons.Left || !OverTrack(e.Location)) return;
            Focus();
            Capture = true;
            dragging = true;
            Pick(e.X);
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging && Capture && e.Button == MouseButtons.Left) Pick(e.X);
            Cursor = dragging || OverTrack(e.Location) ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !dragging) return;
            dragging = false;
            Capture = false;
            Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && dragging) { dragging = false; Invalidate(); }
        }
        protected override bool IsInputKey(Keys key) =>
            key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(key);
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int target = e.KeyCode switch
            {
                Keys.Left or Keys.Down => Value-10, Keys.Right or Keys.Up => Value+10,
                Keys.Home => 60, Keys.End => 200, _ => Value
            };
            if (target != Value) { e.Handled = true; resize(Math.Clamp(target,60,200)); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var c = page.colors;
            page.Card(this,g,SettingsMark.Size,"桌宠大小",part:RowPart.First);
            int P(int n) => LogicalToDeviceUnits(n);
            int y = Height/2;
            int x = StartX + (EndX-StartX)*(Value-60)/140;
            using var rail = new Pen(c.Rail,P(3)) { StartCap=LineCap.Round, EndCap=LineCap.Round };
            using var fill = new Pen(c.Accent,P(4)) { StartCap=LineCap.Round, EndCap=LineCap.Round };
            g.DrawLine(rail,StartX,y,EndX,y);
            g.DrawLine(fill,StartX,y,x,y);
            SettingsArt.SizeStar(g,c,x,y,DeviceDpi/96f,dragging);
            TextRenderer.DrawText(g,Value+"%",Font,new Rectangle(Width-P(70),0,P(52),Height),c.Text,
                TextFlags | TextFormatFlags.Right);
        }
    }

    private sealed class ToggleRow(SettingsWindow page, SettingsMark glyph, string note, RowPart part) : CheckBox
    {
        private bool hover;
        private string summary = "", detail = "";

        internal void Describe(string value,string description)
        {
            if (summary == value && detail == description) return;
            summary = value;
            detail = description;
            AccessibleDescription = summary.Length > 0 ? summary + " " + detail : detail.Length > 0 ? detail : note;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var g = e.Graphics;
            var c = page.colors;
            page.Card(this,g,glyph,summary.Length > 0 ? summary : Text,detail.Length > 0 ? detail : note,
                hover,summary.Length > 0,part);
            SettingsArt.Toggle(g,c,Width-P(18),Height/2,DeviceDpi/96f,Checked,Enabled,hover);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            courier?.Image?.Dispose();
            hints.Dispose();
            titleFont.Dispose();
            brandFont.Dispose();
            smallFont.Dispose();
            headingFont.Dispose();
            Font.Dispose();
        }
        base.Dispose(disposing);
    }
}
