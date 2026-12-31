using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace BailongPet;

internal sealed class SkinSyncWindow : Form
{
    internal static string Caption => Program.Preview ? "预览外观" : "同步皮肤";
    private const int MarginX = 28, Content = 548, PageHeight = 530;
    private static readonly Size LayoutSize = new(Content + 2*MarginX,PageHeight);
    private readonly FluentPalette theme=FluentPalette.Current;
    private FluentPalette colors { get; set; }
    private readonly SettingSky sky;
    private readonly Font title = new("Microsoft YaHei UI",18f,FontStyle.Bold);
    private readonly Font heading = new("Microsoft YaHei UI",10.5f,FontStyle.Bold);
    private readonly Font caption = new("Microsoft YaHei UI",9.25f);
    private readonly List<Portrait> portraits = [];
    private readonly List<AppChoice> applications = [];
    private readonly List<(Label label,int space)> labels = [];
    private readonly Proportions proportions;
    private readonly SettingsButton save;
    private readonly SettingsButton? adopt;
    private readonly PreviewPane? preview;
    private readonly Preferences preferences;
    private readonly Label description, status;
    private Icon? selectedIcon;
    private int revision;

    internal SkinSyncWindow(Preferences current, Func<SkinProfile,SkinTargets,Task<string>> apply,
        Action<SkinProfile>? useDesktop = null)
    {
        preferences = current;
        colors=theme.ForCharacter(current.Character);
        SuspendLayout();
        Text = Caption;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Microsoft YaHei UI",10.5f);
        BackColor = colors.Background;
        ForeColor = colors.Text;
        DoubleBuffered = AutoScroll = true;
        ClientSize = LayoutSize;

        Label LabelAt(string text,Font font,Color color,int y,int height,int width = Content)
        {
            var label = new Label
            {
                Text=text, Font=font, ForeColor=color, TextAlign=ContentAlignment.MiddleLeft,
                Bounds=new Rectangle(MarginX,y,width,height), UseMnemonic=false
            };
            Controls.Add(label);
            if (font!=title) labels.Add((label,Content-width));
            return label;
        }

        LabelAt(Program.Preview ? Caption : "选择外观",title,colors.Text,14,44,125);
        sky=new SettingSky { Name="Sky",Chapter=1,Hero=current.Character,ForeColor=colors.Accent,
            BackColor=colors.Background,Bounds=new Rectangle(156,12,200,48) };
        Controls.Add(sky);
        proportions = new Proportions(this,current.Original)
        {
            Name="Proportions", AccessibleName="角色比例", AccessibleRole=AccessibleRole.Grouping,
            Bounds=new Rectangle(MarginX+Content-188,17,188,38), TabIndex=0
        };
        Controls.Add(proportions);
        description = LabelAt("",caption,colors.Muted,58,22);
        description.Name = "SyncDescription";

        var choices = CharacterProfile.All.Select(p => p.SkinFor(current.Original));
        foreach (var profile in choices)
        {
            var button = new Portrait(this,profile)
            {
                Top=94, Height=130,
                TabIndex=portraits.Count+1
            };
            portraits.Add(button);
            Controls.Add(button);
        }

        LabelAt("同步到",heading,colors.Text,240,25).Visible = !Program.Preview;
        AppChoice AddApp(SkinTargets id,string label)
        {
            int index = applications.Count;
            var option = new AppChoice(this,id,index < 2 ? RowPart.First : RowPart.Last)
            {
                Text=label, AccessibleName=label, Name=id.ToString(),
                Visible=!Program.Preview, Enabled=!Program.Preview, Checked=!Program.Preview && current.FollowSkin.HasFlag(id),
                Cursor=Cursors.Hand, TabIndex=portraits.Count+index+1, FlatStyle=FlatStyle.Flat,
                Top=272+56*(index/2), Height=56
            };
            applications.Add(option);
            Controls.Add(option);
            return option;
        }
        AddApp(SkinTargets.Codex,"Codex");
        AddApp(SkinTargets.DeepSeek,"DeepSeek Harness");
        var antigravity = AddApp(SkinTargets.Antigravity,"Antigravity");
        var doubao = AddApp(SkinTargets.Doubao,"豆包");
        var guidance = LabelAt("",caption,colors.Muted,394,24);
        guidance.Visible = !Program.Preview;
        void ShowGuidance() => guidance.Text = antigravity.Checked
            ? "首次联动 Antigravity，请在「设置 → 外观 → 预设」中选择「跟随桌宠」。"
            : "请先安装配套皮肤。要停止同步，请取消全部勾选，再点「应用同步」。";
        ShowGuidance();
        antigravity.CheckedChanged += (_,_) => ShowGuidance();
        var hint = LabelAt("豆包请从「豆包 · 伙伴皮肤」启动，首次使用需登录。",caption,colors.Muted,418,24);
        hint.Name = "DoubaoHint";
        hint.Visible = doubao.Checked;
        doubao.CheckedChanged += (_,_) => hint.Visible = !Program.Preview && doubao.Checked;

        status = LabelAt("",caption,colors.Muted,459,50,Content-141);
        status.Name = "SyncStatus";
        status.AutoEllipsis = true;
        save = new SettingsButton(colors,"应用同步",primary:true)
        {
            Name="ApplySync", Enabled=!Program.Preview, Visible=!Program.Preview,
            Bounds=new Rectangle(MarginX+Content-124,464,124,40), TabIndex=portraits.Count+applications.Count+1
        };
        Controls.Add(save);
        if (Program.Preview)
        {
            preview = new PreviewPane(this)
            {
                Bounds=new Rectangle(MarginX,244,Content,186), Name="PreviewScene"
            };
            Controls.Add(preview);
            if (useDesktop != null)
            {
                adopt = new SettingsButton(colors,"设为桌宠",primary:true)
                {
                    Name="ApplyDesktop", Bounds=save.Bounds, TabIndex=portraits.Count+1
                };
                adopt.Click += (_,_) =>
                {
                    var selection = portraits.Single(b => b.Checked).Profile;
                    if (selection.Character == null || selection == preferences.DesktopSkin) return;
                    useDesktop(selection);
                    DescribeSelection();
                };
                Controls.Add(adopt);
            }
        }
        else AcceptButton = save;
        save.Click += async (_,_) =>
        {
            if (Program.Preview) return;
            var profile = portraits.Single(b => b.Checked).Profile;
            var targets = SkinTargets.None;
            foreach (var app in applications)
                if (app.Checked) targets |= app.Id;
            int request = ++revision;
            status.Text = "正在应用…";
            string result = await apply(profile,targets);
            if (!IsDisposed && revision == request) status.Text = result;
        };
        foreach (var portrait in portraits)
            portrait.CheckedChanged += (_,_) =>
            {
                if (portrait.Checked) ShowSelection(portrait);
            };
        foreach (var app in applications)
            app.CheckedChanged += (_,_) => DescribeSelection();
        UpdateSelection(current);
        ResumeLayout(true);
    }

    internal void UpdateSelection(Preferences current)
    {
        proportions.SelectOriginal(current.Original);
        var choice = portraits.Single(b => b.Profile == current.Skin);
        if (!choice.Checked) choice.Checked = true;
        else if (Program.Preview) DescribeSelection();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (Program.Preview) DescribeSelection();
    }

    private void PreviewProportions(bool original)
    {
        foreach (var portrait in portraits)
            if (portrait.Profile.Character is Character id)
                portrait.ChangeProfile(CharacterProfile.All[(int)id].SkinFor(original));
        ShowSelection(portraits.Single(p => p.Checked));
    }

    private void ShowSelection(Portrait portrait)
    {
        var hero=portrait.Profile.Character ?? preferences.Character;
        colors=theme.ForCharacter(hero);
        sky.Hero=hero;
        sky.ForeColor=colors.Accent;
        sky.Visible=portrait.Profile.Character!=null;
        foreach (var button in proportions.Controls.OfType<SettingsSegment>()) button.Recolor(colors);
        save.Recolor(colors);
        adopt?.Recolor(colors);
        Invalidate(true);
        var previous = selectedIcon;
        Icon = selectedIcon = portrait.Profile.LoadIcon();
        previous?.Dispose();
        DescribeSelection();
    }

    private void DescribeSelection()
    {
        revision++;
        var choice = portraits.Single(b => b.Checked);
        var profile = choice.Profile;
        if (preview != null)
        {
            bool available = profile.Character.HasValue, selected = profile == preferences.DesktopSkin;
            proportions.Enabled = available;
            proportions.Visible = available;
            description.Text = !available ? $"「{profile.Name}」只提供应用皮肤，不区分比例，保留当前桌宠。"
                : adopt == null ? "在这里试试不同角色和比例。" : "选好角色和比例，点「设为桌宠」后才会更换桌面上的伙伴。";
            preview.ShowProfile(profile,preferences.Scene);
            status.Text = $"当前桌宠　{preferences.Profile.Name} · {(preferences.Original ? "原画比例" : "Q 版")}";
            if (adopt != null)
            {
                adopt.Text = !available ? "仅应用皮肤" : selected ? "当前桌宠" : "设为桌宠";
                adopt.AccessibleName = available ? $"{adopt.Text}，{choice.AccessibleName}" : choice.AccessibleName;
                adopt.Enabled = available && !selected;
            }
            return;
        }
        int count = applications.Count(a => a.Checked);
        description.Text = !profile.Character.HasValue
            ? $"「{profile.Name}」只提供应用皮肤，保留当前桌宠。"
            : "切换桌宠时，让勾选的应用一起换肤。";
        status.Text = count > 0 ? $"将「{profile.Name}」同步到 {count} 个应用"
            : profile.Character.HasValue ? $"仅使用「{profile.Name}」桌宠，关闭皮肤同步"
            : "勾选要换肤的应用，或直接关闭同步";
    }

    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg,keyData);
        Close();
        return true;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd,int key,in int value,int bytes);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
            Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle,20,colors.Dark ? 1 : 0,sizeof(int)));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ArrangeChoices(center:true);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (Visible) BeginInvoke(() => { if (!IsDisposed) ArrangeChoices(center:false); });
    }

    private void ArrangeChoices(bool center)
    {
        int P(int n) => LogicalToDeviceUnits(n);
        AutoScrollPosition = Point.Empty;
        SuspendLayout();
        SettingsChrome.Fit(this,LayoutSize,center,minimumWidth:SettingsChrome.MinimumPageWidth);
        int left = P(MarginX), right = AutoScrollMinSize.Width-left;
        proportions.Left = right-proportions.Width;
        sky.SetBounds(P(156),P(10),Math.Min(P(200),proportions.Left-P(164)),P(48));
        save.Left = right-save.Width;
        if (adopt != null) adopt.Left = right-adopt.Width;
        if (preview != null) preview.Width = right-left;
        foreach (var (label,space) in labels) label.Width = right-left-P(space);
        SettingsChrome.Columns(portraits,left,right,P(12));
        SettingsChrome.Columns(applications,left,right,P(12),columns:2);
        ResumeLayout(true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int x = LogicalToDeviceUnits(MarginX)+AutoScrollPosition.X;
        int y = LogicalToDeviceUnits(450)+AutoScrollPosition.Y;
        using var line = new Pen(colors.Stroke);
        e.Graphics.DrawLine(line,x,y,save.Right,y);
    }

    private sealed class PreviewPane : Control
    {
        private readonly SkinSyncWindow page;
        private readonly StationScene renderer = new();
        private (SkinProfile Profile,StationBackdrop Scene) selection;
        private Bitmap? image;
        private string name="", detail="", note="";

        internal PreviewPane(SkinSyncWindow page)
        {
            this.page = page;
            DoubleBuffered = true;
            TabStop = false;
            AccessibleRole = AccessibleRole.Graphic;
        }

        internal void ShowProfile(SkinProfile profile,StationBackdrop scene)
        {
            if (selection == (profile,scene)) return;
            selection = (profile,scene);
            image?.Dispose();
            image = null;
            if (profile.Character is Character id)
            {
                name = CharacterProfile.All[(int)id].Caption;
                detail = $"{(profile.Original ? "原画比例" : "Q 版")} · {scene.Title()}";
                note = "试用版只更换桌宠，\n不会更改应用皮肤。";
            }
            else
            {
                name = profile.Name;
                detail = "仅应用皮肤";
                note = "试用版可预览图标。\n正式版可同步应用皮肤。";
            }
            AccessibleName = $"{name}，{detail}。{note}";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var (profile,scene) = selection;
            var c = page.colors;
            var g = e.Graphics;
            g.Clear(c.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int width = Math.Min(Height*3/2,Width-P(204)), height = (width*2+1)/3;
            var area = new Rectangle(0,(Height-height)/2,width,height);
            var radius = new Size(P(22),P(22));
            if (profile.Character is Character id)
            {
                if (image?.Width != width)
                {
                    using var previous = image;
                    image = new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using var frame = Graphics.FromImage(image);
                    renderer.Draw(frame,Point.Empty,width,scene,[new(id,profile.Original,Cel.Neutral)],0,false);
                }
                using var picture = new TextureBrush(image,WrapMode.Clamp);
                picture.TranslateTransform(area.X,area.Y);
                g.FillRoundedRectangle(picture,area,radius);
            }
            else
            {
                using var fill = new SolidBrush(c.Card);
                g.FillRoundedRectangle(fill,area,radius);
                if (image == null)
                {
                    using var stream = Layer.Asset(profile.IconFile);
                    using var icon = new Icon(stream,256,256);
                    image = icon.ToBitmap();
                }
                int size = height-P(14);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(image,new Rectangle((width-size)/2,(Height-size)/2,size,size));
            }
            int left = width+P(24), span = Width-left;
            TextRenderer.DrawText(g,name,page.heading,new Rectangle(left,P(28),span,P(29)),c.Text,SettingsChrome.Caption);
            TextRenderer.DrawText(g,detail,page.caption,new Rectangle(left,P(59),span,P(24)),
                SystemInformation.HighContrast ? c.Text : c.Accent,SettingsChrome.Caption);
            TextRenderer.DrawText(g,note,page.caption,new Rectangle(left,P(104),span,P(60)),c.Muted,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                image?.Dispose();
                renderer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Keep the appearance and character radio groups independent. Arrow keys
    // should change one dimension at a time and preserve the current preview.
    private sealed class Proportions : Panel
    {
        private readonly SkinSyncWindow page;
        private readonly RadioButton chibi, full;

        internal Proportions(SkinSyncWindow page, bool original)
        {
            this.page = page;
            DoubleBuffered = true;
            chibi = new SettingsSegment(page.colors,"Q 版",page.colors.Card)
                { Name="Chibi", Bounds=new Rectangle(4,4,84,30) };
            full = new SettingsSegment(page.colors,"原画比例",page.colors.Card)
                { Name="Original", Bounds=new Rectangle(88,4,96,30) };
            Controls.AddRange([chibi,full]);
            SelectOriginal(original);
            full.CheckedChanged += (_,_) => page.PreviewProportions(full.Checked);
        }

        internal void SelectOriginal(bool value) => (value ? full : chibi).Checked = true;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var c = page.colors;
            g.Clear(c.Background);
            var rect = Rectangle.Inflate(ClientRectangle,-1,-1);
            SettingsChrome.SegmentRail(this,g,rect,c,c.Card);
        }
    }

    private sealed class Portrait : RadioButton
    {
        private readonly SkinSyncWindow page;
        private Bitmap avatar;
        internal SkinProfile Profile { get; private set; }

        internal Portrait(SkinSyncWindow page,SkinProfile profile)
        {
            this.page = page;
            Profile = profile;
            Name = profile.Character?.ToString() ?? profile.Source.ToString();
            Text = profile.Character is Character id ? CharacterProfile.All[(int)id].Name : profile.Name;
            avatar = LoadAvatar(profile);
            Cursor = Cursors.Hand;
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            DoubleBuffered = true;
        }

        internal void ChangeProfile(SkinProfile profile)
        {
            using var old = avatar;
            avatar = LoadAvatar(profile);
            Profile = profile;
            Invalidate();
        }

        private Bitmap LoadAvatar(SkinProfile profile)
        {
            AccessibleName = profile.Character is Character id
                ? $"{CharacterProfile.All[(int)id].Caption}，{(profile.Original ? "原画比例" : "Q 版")}"
                : $"{profile.Name}，仅应用皮肤";
            if (profile.Original)
            {
                using var source = Layer.Asset($"{profile.Character}Preview.png");
                using var art = new Bitmap(source);
                return art.Clone(new Rectangle(Point.Empty,art.Size),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            }
            using var stream = Layer.Asset(profile.IconFile);
            using var icon = new Icon(stream,128,128);
            return icon.ToBitmap();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var g = e.Graphics;
            var c = page.colors;
            var surface = Checked ? c.Selection : SettingsChrome.Hovered(this) ? c.Hover : c.Card;
            SettingsChrome.Surface(this,g,c,surface,selected:Checked);
            if (!SystemInformation.HighContrast)
            {
                var tone=Profile.Character is Character hero ? c.ForCharacter(hero).Accent : Color.FromArgb(239,181,70);
                using var moon = new SolidBrush(Color.FromArgb(c.Dark ? 40 : 30,tone));
                int d = Math.Min(P(74),Width-P(12));
                g.FillEllipse(moon,(Width-d)/2,P(52)-d/2,d,d);
            }
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (Profile.Original)
            {
                float scale = Math.Min(P(90)/(float)avatar.Height,(Width-P(12))/(float)avatar.Width);
                float w = avatar.Width*scale, h = avatar.Height*scale;
                g.DrawImage(avatar,new RectangleF((Width-w)/2,P(96)-h,w,h));
            }
            else
            {
                int d = Math.Min(P(82),Width-P(8)), x = (Width-d)/2, y = P(52)-d/2;
                using var outline = new GraphicsPath();
                outline.AddArc(x,y,d,d,0,180);
                outline.AddLine(x,y,x+d,y);
                outline.CloseFigure();
                var saved = g.Save();
                g.SetClip(outline);
                g.DrawImage(avatar,new Rectangle(x,y,d,d));
                g.Restore(saved);
            }
            if (Checked)
            {
                int x = Width-P(24), y = P(7), d = P(17);
                using var stamp = new SolidBrush(c.Accent);
                using var tick = new Pen(c.OnAccent,P(2))
                    { StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round };
                g.FillEllipse(stamp,x,y,d,d);
                g.DrawLines(tick,[new Point(x+P(4),y+P(9)),new Point(x+P(7),y+P(12)),new Point(x+P(13),y+P(6))]);
            }
            var ink = Checked ? c.SelectionText : c.Text;
            TextRenderer.DrawText(g,Text,page.heading,new Rectangle(0,P(96),Width,P(26)),ink,SettingsChrome.Center);
            if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,ink);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) avatar.Dispose();
            base.Dispose(disposing);
        }
    }

    private sealed class AppChoice(SkinSyncWindow page,SkinTargets id,RowPart part) : CheckBox
    {
        internal SkinTargets Id => id;

        protected override void OnPaint(PaintEventArgs e)
        {
            int P(int n) => LogicalToDeviceUnits(n);
            var g = e.Graphics;
            var c = page.colors;
            SettingsChrome.Surface(this,g,c,SettingsChrome.Hovered(this) ? c.Hover : c.Card,part);
            int d = P(19), x=P(17), y=(Height-d)/2;
            var box = new Rectangle(x,y,d,d);
            var curve = new Size(P(8),P(8));
            using var border = new Pen(Checked ? c.Accent : c.Rail,P(1));
            g.DrawRoundedRectangle(border,box,curve);
            if (Checked)
            {
                using var fill = new SolidBrush(c.Accent);
                g.FillRoundedRectangle(fill,box,curve);
                using var tick = new Pen(c.OnAccent,P(2)) { LineJoin=LineJoin.Round };
                g.DrawLines(tick,[new Point(x+P(4),y+P(10)),new Point(x+P(8),y+P(14)),new Point(x+P(15),y+P(5))]);
            }
            TextRenderer.DrawText(g,Text,Font,new Rectangle(P(49),0,Width-P(60),Height),
                Enabled ? c.Text : c.Muted,SettingsChrome.Caption);
            if (Focused && ShowFocusCues) SettingsChrome.Focus(this,g,c.Accent);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            selectedIcon?.Dispose();
            title.Dispose();
            heading.Dispose();
            caption.Dispose();
            Font.Dispose();
        }
        base.Dispose(disposing);
    }
}
