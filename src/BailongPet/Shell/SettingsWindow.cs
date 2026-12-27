using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BailongPet;

internal sealed record PetOption(string Label, Func<bool> Read, Action Change);

internal readonly record struct FluentPalette(bool Dark, Color Background, Color Card, Color Stroke, Color Text,
    Color Muted, Color Accent, Color OnAccent, Color Hover, Color Rail)
{
    public static FluentPalette Current
    {
        get
        {
            static Color Rgb(int hex) => Color.FromArgb(hex | unchecked((int)0xff000000));
            if (SystemInformation.HighContrast) return new(false, SystemColors.Window, SystemColors.Window,
                SystemColors.WindowText, SystemColors.WindowText, SystemColors.WindowText, SystemColors.Highlight,
                SystemColors.HighlightText, SystemColors.Control, SystemColors.WindowText);
            bool dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0;
            return dark
                ? new(true, Rgb(0x202020), Rgb(0x2b2b2b), Rgb(0x393939), Rgb(0xfafafa), Rgb(0xc6c6c6),
                    Rgb(0x60cdff), Rgb(0x032131), Rgb(0x373737), Rgb(0x999999))
                : new(false, Rgb(0xf3f3f3), Rgb(0xfdfdfd), Rgb(0xe3e3e3), Rgb(0x1b1b1b), Rgb(0x606060),
                    Rgb(0x0067c0), Color.White, Rgb(0xf5f5f5), Rgb(0x858585));
        }
    }
}

internal enum SettingsPage { General, Play, Usage, Updates, About }

internal sealed partial class SettingsWindow : Form
{
    private readonly FluentPalette colors = FluentPalette.Current;
    private readonly Preferences preferences;
    private readonly UsageMonitor usage;
    private readonly ReleaseMonitor releases;
    private readonly SizePicker sizePicker;
    private readonly List<(ToggleRow row, PetOption option)> switches = [];
    private readonly List<RateButton> rates = [];
    private readonly List<RateButton> startups = [];
    private readonly List<NavigationItem> tabs = [];
    private readonly List<Panel> pages = [];
    private readonly Texture art = new("seated");
    private readonly Font titleFont = new("Microsoft YaHei UI", 19f, FontStyle.Bold);
    private readonly Font brandFont = new("Microsoft YaHei UI", 15f, FontStyle.Bold);
    private readonly Font headingFont = new("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
    private readonly Font smallFont = new("Microsoft YaHei UI", 9.25f);
    private readonly Font symbols = new("Segoe Fluent Icons", 13f);
    private readonly Label launchNote;
    private readonly ToggleRow codex, deepSeek;
    private const int NavWidth = 196, PageWidth = 596, PageHeight = 552, Gutter = 28;
    private const int CardWidth = PageWidth - 2 * Gutter, RowGap = 6, ColumnGap = 8;
    private const int OptionWidth = (CardWidth - ColumnGap * 3) / 4;
    private const int FirstRow = 104, RowHeight = 62;
    private Color NavColor => SystemInformation.HighContrast ? colors.Background :
        colors.Dark ? Color.FromArgb(27,27,29) : Color.FromArgb(235,236,240);
    private const TextFormatFlags TextFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left |
        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

    internal SettingsWindow(Icon icon, Preferences preferences, Action<int> resize, Action<int> fps,
        PetOption[] options, Action<PetOption> toggle, UsageMonitor usage, Action applyUsage,
        ReleaseMonitor releases, Action applyUpdates, Action<Gesture> react)
    {
        SuspendLayout();
        this.preferences = preferences;
        this.usage = usage;
        this.releases = releases;
        Text = "白龙娘设置";
        Icon = icon;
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

        var rail = new Panel { Name="Navigation", BackColor=NavColor,
            Bounds=new Rectangle(0,0,NavWidth,PageHeight), TabIndex=0 };
        Controls.Add(rail);
        LabelAt(rail,"白龙娘",19,42,brandFont,colors.Text,100,23);
        LabelAt(rail,VersionText,24,37,smallFont,colors.Muted,70,102);
        string[] names = ["常规","互动","额度","更新","关于"];
        string[] glyphs = ["\uE713","\uEB51","\uE9D9","\uE895","\uE946"];
        string[] titles = ["常规设置","互动与动作","额度与余额","软件更新","关于白龙娘"];
        for (int i = 0; i < names.Length; i++)
        {
            var tab = new NavigationItem(this,names[i],glyphs[i])
            {
                Bounds = new Rectangle(12,81+49*i,NavWidth-24,43), TabIndex=i
            };
            var page = new Panel { Name=((SettingsPage)i).ToString(),
                Bounds=new Rectangle(NavWidth,0,PageWidth,PageHeight), Visible=i==0, TabIndex=1 };
            Controls.Add(page);
            pages.Add(page);
            tabs.Add(tab);
            rail.Controls.Add(tab);
            LabelAt(page,titles[i],15,48,titleFont,colors.Text);
            int index = i;
            tab.CheckedChanged += (_,_) => { if (tab.Checked) Navigate((SettingsPage)index); };
        }
        rail.Controls.Add(new Mascot(this)
        {
            Bounds=new Rectangle(0,PageHeight-205,NavWidth,205),
            TabStop=false, AccessibleName="坐在花丛里的白龙娘"
        });

        var general = pages[(int)SettingsPage.General];
        Heading(general,"显示",72);
        sizePicker = new SizePicker(this,resize) { Bounds=Box(FirstRow,RowHeight), TabIndex=0 };
        general.Controls.Add(sizePicker);
        var frame = new FrameRow(this) { Name="Frames", Bounds=Box(FirstRow+RowHeight+RowGap,RowHeight), TabIndex=1, TabStop=false };
        general.Controls.Add(frame);
        foreach (int n in Preferences.Rates)
        {
            var button = new RateButton(colors,n.ToString(),colors.Card)
            {
                Bounds=new Rectangle(CardWidth-292+56*rates.Count,14,50,34), TabIndex=rates.Count,
                AccessibleName = n + " FPS"
            };
            button.Click += (_,_) => fps(n);
            frame.Controls.Add(button);
            rates.Add(button);
        }
        AddToggle(general,options[5],toggle,"\uE718","让白龙娘显示在其他窗口上方",240,RowHeight);

        Heading(general,"开机启动",329);
        var startup = Surface(general,361,123);
        startup.Name="Startup";
        string[] labels = ["关闭","登录即启","启动文件夹","延迟启动"];
        foreach (var mode in Enum.GetValues<StartupMode>())
        {
            int index = (int)mode;
            var button = new RateButton(colors,labels[index],colors.Card)
                { Bounds=new Rectangle(18+index*128,19,120,38), TabIndex=index };
            button.Click += (_,_) => SetStartup(mode);
            startup.Controls.Add(button);
            startups.Add(button);
        }
        launchNote = LabelAt(startup,"",65,42,smallFont,colors.Muted,CardWidth-36,17);

        BuildPlay(pages[(int)SettingsPage.Play],options,toggle,react);
        (codex,deepSeek) = BuildUsage(pages[(int)SettingsPage.Usage],applyUsage);
        updates = BuildUpdates(pages[(int)SettingsPage.Updates],applyUpdates);
        RefreshUpdates();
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
        var work = Screen.FromControl(this).WorkingArea;
        if (Height > work.Height-16)
        {
            Width += SystemInformation.VerticalScrollBarWidth;
            Height = work.Height-16;
            CenterToScreen();
        }
    }

    internal void RefreshValues()
    {
        sizePicker.Invalidate();
        for (int i = 0; i < rates.Count; i++) rates[i].Checked = Preferences.Rates[i] == preferences.Fps;
        foreach (var (row,option) in switches) row.Checked = option.Read();
        RefreshUsage();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg,keyData);
        Close();
        return true;
    }

    private void Card(Control row, Graphics g, string glyph, string title, string note = "", bool hover = false,
        string detail = "", bool highlight = false)
    {
        PaintSurface(row,g,hover);
        int P(int n) => row.LogicalToDeviceUnits(n);
        int x=P(52), width=row.Width-P(127);
        TextRenderer.DrawText(g,glyph,symbols,new Rectangle(P(16),0,P(24),row.Height),colors.Text,
            TextFlags | TextFormatFlags.HorizontalCenter);
        int lines = (note.Length>0 ? 1 : 0) + (detail.Length>0 ? 1 : 0);
        int top = (row.Height - P(23+lines*21))/2;
        TextRenderer.DrawText(g,title,Font,new Rectangle(x,top,width,P(23)),colors.Text,TextFlags);
        if (note.Length>0)
            TextRenderer.DrawText(g,note,smallFont,new Rectangle(x,top+P(23),width,P(21)),
                highlight ? colors.Accent : colors.Muted,TextFlags | TextFormatFlags.EndEllipsis);
        if (detail.Length>0)
            TextRenderer.DrawText(g,detail,smallFont,new Rectangle(x,top+P(44),width,P(21)),colors.Muted,
                TextFlags | TextFormatFlags.EndEllipsis);
        if (row.Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(row.ClientRectangle,-4,-4),colors.Text,colors.Card);
    }

    private sealed class FrameRow(SettingsWindow page) : Panel
    {
        protected override void OnPaint(PaintEventArgs e) => page.Card(this,e.Graphics,"\uE9D9","动画帧率 (FPS)");
    }

    private sealed class RateButton : RadioButton
    {
        private readonly FluentPalette colors;
        public RateButton(FluentPalette colors, string label, Color background)
        {
            this.colors = colors;
            Text = label;
            AccessibleName = label;
            Cursor = Cursors.Hand;
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            TextAlign = ContentAlignment.MiddleCenter;
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint,true);
            BackColor = background;
            DoubleBuffered = true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(1,1,Width-3,Height-3);
            bool over = ClientRectangle.Contains(PointToClient(Cursor.Position));
            using var b = new SolidBrush(Checked ? colors.Accent : over ? colors.Hover :
                BackColor == colors.Card ? colors.Background : colors.Card);
            using var outline = new Pen(Checked ? colors.Accent : colors.Stroke);
            var radius = new Size(rect.Height,rect.Height);
            g.FillRoundedRectangle(b,rect,radius);
            g.DrawRoundedRectangle(outline,rect,radius);
            TextRenderer.DrawText(g,Text,Font,rect,Checked ? colors.OnAccent : colors.Text,TextFlags | TextFormatFlags.HorizontalCenter);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(rect,-2,-2));
        }
    }

    private sealed class SizePicker : Control
    {
        private readonly SettingsWindow page;
        private readonly Action<int> resize;
        private int StartX => Width - LogicalToDeviceUnits(282);
        private int EndX => Width - LogicalToDeviceUnits(82);
        private int Value => page.preferences.Percent;
        internal SizePicker(SettingsWindow page, Action<int> resize)
        {
            this.page = page;
            this.resize = resize;
            TabStop = true;
            AccessibleRole = AccessibleRole.Slider;
            AccessibleName = "桌宠大小";
            DoubleBuffered = true;
        }
        private void Pick(int x)
        {
            int value = 60 + 10 * (int)Math.Round(14d*(x-StartX)/(EndX-StartX));
            resize(Math.Clamp(value,60,200));
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.X < StartX-14 || e.X > EndX+14) return;
            Focus();
            Capture = true;
            Pick(e.X);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (Capture && e.Button == MouseButtons.Left) Pick(e.X);
            Cursor = e.X >= StartX-14 && e.X <= EndX+14 ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseUp(MouseEventArgs e) { Capture = false; }
        protected override bool IsInputKey(Keys key) => key is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(key);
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
            page.Card(this,g,"\uE740","桌宠大小");
            int P(int n) => LogicalToDeviceUnits(n);
            int y = Height/2;
            int x = StartX + (EndX-StartX)*(Value-60)/140;
            using var rail = new Pen(c.Rail,P(4)) { StartCap=LineCap.Round, EndCap=LineCap.Round };
            using var fill = new Pen(c.Accent,P(4)) { StartCap=LineCap.Round, EndCap=LineCap.Round };
            g.DrawLine(rail,StartX,y,EndX,y);
            g.DrawLine(fill,StartX,y,x,y);
            using var button = new SolidBrush(c.Dark ? Color.FromArgb(70,70,70) : Color.White);
            using var rim = new Pen(c.Stroke);
            using var dot = new SolidBrush(c.Accent);
            int r = P(10);
            g.FillEllipse(button,x-r,y-r,2*r,2*r);
            g.DrawEllipse(rim,x-r,y-r,2*r,2*r);
            r = Capture ? P(5) : P(6);
            g.FillEllipse(dot,x-r,y-r,2*r,2*r);
            TextRenderer.DrawText(g,Value+"%",Font,new Rectangle(Width-P(70),0,P(52),Height),c.Text,
                TextFlags | TextFormatFlags.Right);
        }
    }

    private sealed class ToggleRow(SettingsWindow page, string glyph, string note) : CheckBox
    {
        private bool hover;
        private string summary = "", detail = "";
        private bool highlight;

        internal void Describe(string value,string description,bool accent)
        {
            summary = value;
            detail = description;
            highlight = accent;
            AccessibleDescription = (value.Length == 0 ? note : value) + " " + detail;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var g = e.Graphics;
            var c = page.colors;
            page.Card(this,g,glyph,Text,summary.Length == 0 ? note : summary,hover,detail,highlight);
            var track = new Rectangle(Width-P(58),(Height-P(20))/2,P(40),P(20));
            using var line = new Pen(Checked ? c.Accent : c.Muted,P(1));
            using var rail = new SolidBrush(c.Accent);
            using var knob = new SolidBrush(Checked ? c.OnAccent : c.Muted);
            var radius = new Size(track.Height,track.Height);
            if (Checked) g.FillRoundedRectangle(rail,track,radius);
            g.DrawRoundedRectangle(line,track,radius);
            int r = P(hover ? 7 : 6);
            int center = Checked ? track.Right-P(10) : track.Left+P(10);
            g.FillEllipse(knob,center-r,Height/2-r,2*r,2*r);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            art.Dispose();
            titleFont.Dispose();
            brandFont.Dispose();
            smallFont.Dispose();
            headingFont.Dispose();
            symbols.Dispose();
            Font.Dispose();
        }
        base.Dispose(disposing);
    }
}
