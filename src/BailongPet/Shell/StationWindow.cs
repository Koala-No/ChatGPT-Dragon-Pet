using System.Runtime.InteropServices;

namespace BailongPet;

internal sealed partial class StationWindow : Form
{
    private const int PageWidth=306, PageHeight=559;
    private FluentPalette colors { get; }
    private readonly Font brand = new("Microsoft YaHei UI",15,FontStyle.Bold);
    private readonly Font title = new("Microsoft YaHei UI",13,FontStyle.Bold);
    private readonly Font heading = new("Microsoft YaHei UI",10.5f,FontStyle.Bold);
    private readonly Font small = new("Microsoft YaHei UI",9.25f);
    private readonly Font icons = new("Segoe Fluent Icons",12);
    private readonly Font smallIcons = new("Segoe Fluent Icons",9);
    private readonly Font digits = new("Segoe UI",35,FontStyle.Bold);
    private readonly ToolTip tips = new() { InitialDelay=380,ReshowDelay=160 };
    private readonly StationPaper paper;
    private readonly Preferences preferences;
    private readonly FocusSession focus;
    private readonly CloudInbox inbox;
    private readonly Action<SkinProfile> apply;
    private readonly Action<CloudLetter> receive;
    private readonly Action travel;
    private readonly Icon stationIcon;
    private readonly Keycap mark;
    private readonly Panel header = new() { Dock=DockStyle.Top,Height=68 };
    private readonly Panel content = new() { Dock=DockStyle.Fill,AutoScroll=true,Name="Content" };
    private readonly Label nameplate;
    private readonly StationCanvas canvas;
    private readonly Keycap effects, frame, gear;
    private readonly List<Keycap> places = [];
    private readonly List<Keycap> tabs = [];
    private readonly List<Panel> panels = [];
    private StationPage current;
    private bool active;
    internal event Action? FrameRequested, TrainRequested, SceneChanged;
    private bool frameOpen,frameTrain;
    private bool ReadingMail => active && current == StationPage.Inbox && WindowState != FormWindowState.Minimized;

    internal StationWindow(StationPaper paper, Preferences preferences, FocusSession focus, CloudInbox inbox,
        Action<SkinProfile> apply, Action settings, Action<CloudLetter> receive, Action travel,
        FluentPalette? palette = null)
    {
        SuspendLayout();
        colors = palette ?? FluentPalette.Current;
        this.paper = paper;
        this.preferences = preferences;
        this.focus = focus;
        this.inbox = inbox;
        this.apply = apply;
        this.receive = receive;
        this.travel = travel;
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ShowInTaskbar = true;
        Font = new Font("Microsoft YaHei UI",10.5f);
        DoubleBuffered = true;
        ClientSize = new Size(980,650);
        Text = Program.Preview ? "白龙娘 · 云上小站（独立试用）" : "白龙娘 · 云上小站";
        Icon = stationIcon = StationScenery.LoadIcon();
        BackColor = colors.Background;
        ForeColor = colors.Text;
        header.Name="Header";
        header.TabIndex=0;
        content.TabIndex=1;
        Controls.Add(content);
        Controls.Add(header);
        paper.Album.Open(LogicalToDeviceUnits(576));
        mark=Key(header,"Cloud","",new Rectangle(22,12,48,40),() =>
        {
            if (current==StationPage.Inbox) Navigate(StationPage.Photo);
            else if (current==StationPage.Replies) letterCanvas.Fly();
            else paper.TapSky(new PointF(.252f,.379f));
        },Style.Cloud);
        mark.Picture(CloudMessenger.Sticker(128));
        nameplate=LabelAt(header,"云上小站",new Rectangle(77,11,148,42),brand);
        string[] sections = ["留影","专注","收信","回信册"];
        string[] symbols = ["\uE722","\uE916","\uE715","\uE736"];
        foreach (var page in Enum.GetValues<StationPage>())
        {
            int index=(int)page;
            var tab=Key(header,page+"Tab",sections[index],new Rectangle(250+110*index,10,102,46),
                () => Navigate(page),Style.Tab,symbols[index]);
            tips.SetToolTip(tab,$"{sections[index]}    Ctrl+{index+1}");
            tabs.Add(tab);
        }
        frame = Key(header,"Frame","桌面相框",new Rectangle(721,14,123,37),
            () =>
            {
                if (current==StationPage.Replies) TrainRequested?.Invoke();
                else FrameRequested?.Invoke();
            },Style.Choice,"\uE91B");
        ShowFrameStatus(false);
        effects = Key(header,"Effects","",new Rectangle(857,14,41,37),ToggleEffects,Style.Plain);
        gear=Key(header,"Settings","",new Rectangle(913,14,41,37),settings,
            Style.Plain,"\uE713","打开设置");
        tips.SetToolTip(gear,"打开设置    Ctrl+,");
        canvas = new StationCanvas(paper,Touch)
        {
            Bounds=new Rectangle(24,0,600,465),BackColor=colors.Background
        };
        canvas.Moved += RefreshPrint;
        canvas.ReadReply += () => Navigate(StationPage.Replies);
        canvas.AccessibleDescription="点伙伴换姿势，拖动调整位置，也可以按 Alt + 左右方向键。点空处看场景动效，点邮戳读回信。";
        content.Controls.Add(canvas);
        foreach (var scene in Enum.GetValues<StationBackdrop>())
        {
            var place = Key(content,"Place"+scene,scene.Title(),new Rectangle(21+(int)scene*153,477,147,85),
                () => Visit(scene),Style.Landscape);
            tips.SetToolTip(place,$"{scene.Title()} · 点画面空处可以{scene.Surprise()}");
            place.Picture(paper.Album.Thumbnail(scene));
            places.Add(place);
        }
        foreach (var page in Enum.GetValues<StationPage>())
        {
            var panel = new Panel
            {
                Name=page+"Tools",BackColor=colors.Background,Bounds=new Rectangle(650,0,PageWidth,PageHeight),
                TabIndex=content.Controls.Count,Visible=false
            };
            panels.Add(panel);
            content.Controls.Add(panel);
        }
        BuildPhoto(panels[(int)StationPage.Photo]);
        BuildFocus(panels[(int)StationPage.Focus]);
        BuildInbox(panels[(int)StationPage.Inbox]);
        BuildReplies(panels[(int)StationPage.Replies]);
        RefreshPrint();
        RefreshEffects();
        RefreshClock();
        RefreshLetters();
        Navigate(StationPage.Photo);
        ResumeLayout(true);
        paper.Tapped+=OnPaperTapped;
    }

    private void Touch(Character id, Gesture gesture)
    {
        paper.PoseAs(id,StationActor.Seated(gesture));
        RefreshPrint();
    }

    private void Visit(StationBackdrop scene)
    {
        if (current==StationPage.Replies) { ReadReply(scene,reply.Author); return; }
        if (scene == paper.Scene) return;
        paper.Travel(scene);
        travel();
        RefreshPrint();
    }

    private void ToggleEffects()
    {
        paper.Effects = !paper.Effects;
        RefreshEffects();
        SceneChanged?.Invoke();
    }

    internal void ShowFrameStatus(bool open, bool train=false)
    {
        frameOpen=open;
        frameTrain=train;
        UpdateFrameButton();
    }

    private void UpdateFrameButton()
    {
        bool train=current==StationPage.Replies;
        string label=train ? "星轨列车" : "桌面相框";
        frame.Rename(frame.Width<LogicalToDeviceUnits(80) ? "" : label);
        frame.AccessibleName=label;
        frame.Symbol=train ? "\uE7C0" : "\uE91B";
        bool shown=frameOpen && train==frameTrain;
        frame.SelectValue(shown);
        string hint=train ? "双击车窗读信，双击车头取票 · Ctrl+T" :
            "拖动摆放，右键可换成星轨列车";
        frame.AccessibleDescription=(shown ? "已打开，点击收起。" : "在桌面显示。")+hint;
        tips.SetToolTip(frame,(shown ? "收起" : frameOpen ? "换成" : "打开")+label+" · "+hint);
    }

    internal void RefreshEffects()
    {
        effects.Symbol = paper.Effects ? "\uE769" : "\uE768";
        tips.SetToolTip(effects,effects.AccessibleName = paper.Effects ? "暂停画面动效" : "播放画面动效");
        effects.Invalidate();
        SyncMotion();
    }

    private void SyncMotion()
    {
        bool running=active && WindowState!=FormWindowState.Minimized;
        canvas.Animate(running);
        letterCanvas?.Animate(running && current==StationPage.Replies && paper.Effects);
    }

    internal void Navigate(StationPage page)
    {
        // A later --inbox request can arrive while a modal picker is open.
        if (closingAfterSave && page!=current)
        {
            closingAfterSave=false;
            quitAfterSave=null;
        }
        // Select the persistent tab before reflow, even when opening a new
        // window from the tray. Enter must never activate the previous page.
        ActiveControl=tabs[(int)page];
        bool entering=page==StationPage.Replies && current!=StationPage.Replies;
        current=page;
        content.SuspendLayout();
        content.AutoScrollPosition=Point.Empty;
        for (int i=0;i<panels.Count;i++)
        {
            tabs[i].SelectValue(i==(int)page);
            panels[i].Visible=i==(int)page;
        }
        bool mail = page == StationPage.Inbox;
        bool replies = page == StationPage.Replies;
        DescribeCloud();
        canvas.Visible = !mail && !replies;
        frame.Visible=!mail;
        UpdateFrameButton();
        effects.Visible=!mail;
        letterCanvas.Visible=replies;
        foreach (var scene in Enum.GetValues<StationBackdrop>())
        {
            var place=places[(int)scene];
            place.Visible=!mail;
            if (!replies) place.SelectValue(scene==paper.Scene);
            tips.SetToolTip(place,replies ? $"查看{scene.Title()}的回信" :
                $"{scene.Title()} · 点画面空处可以{scene.Surprise()}");
        }
        mailbox.Visible = mail;
        SyncMotion();
        if (entering) ReadReply(paper.Scene,paper.Lead);
        if (page!=StationPage.Inbox) CancelPick();
        if (page==StationPage.Focus) RefreshClock();
        if (arranged) ArrangeContent();
        content.ResumeLayout(true);
        if (mail) FindUnread();
    }

    private void DescribeCloud()
    {
        string hint=current==StationPage.Inbox ? "回到留影" : current==StationPage.Replies ?
            "让小云放一架纸飞机 · F6" : $"让小云{paper.Scene.Surprise()} · F6";
        tips.SetToolTip(mark,mark.AccessibleName=hint);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        active=true;
        SyncMotion();
        if (ReadingMail) ReadPage();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        active=false;
        SyncMotion();
        base.OnDeactivate(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (canvas != null) SyncMotion();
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
        FitDisplay(Screen.FromControl(this).WorkingArea,true);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (Visible) BeginInvoke(() =>
        {
            if (!IsDisposed) FitDisplay(Screen.FromControl(this).WorkingArea,false);
        });
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Alt | Keys.Left when current==StationPage.Photo:
            case Keys.Alt | Keys.Right when current==StationPage.Photo:
                paper.Nudge((keyData&Keys.KeyCode)==Keys.Right ? 1 : -1);
                RefreshPrint();
                return true;
            case Keys.Escape:
                if (picking != null) CancelPick();
                else Close();
                return true;
            case Keys.Control | Keys.D1: Navigate(StationPage.Photo); return true;
            case Keys.Control | Keys.D2: Navigate(StationPage.Focus); return true;
            case Keys.Control | Keys.D3: Navigate(StationPage.Inbox); return true;
            case Keys.Control | Keys.D4: Navigate(StationPage.Replies); return true;
            case Keys.Control | Keys.T: TrainRequested?.Invoke(); return true;
            case Keys.Control | Keys.Shift | Keys.T:
                Navigate(StationPage.Replies);
                ReadReply(StationReply.Ticket);
                return true;
            case Keys.Left when current==StationPage.Replies: ChangeReply(-1); return true;
            case Keys.Right when current==StationPage.Replies: ChangeReply(1); return true;
            case Keys.Control | Keys.S when current==StationPage.Replies: SaveLetter(false); return true;
            case Keys.Control | Keys.Shift | Keys.S when current==StationPage.Replies: SaveLetter(true); return true;
            case Keys.Control | Keys.Oemcomma: gear.PerformClick(); return true;
            case Keys.F6 when current!=StationPage.Inbox: mark.PerformClick(); return true;
            case Keys.Control | Keys.O when current==StationPage.Photo: OpenPhotoDialog(); return true;
            case Keys.Control | Keys.N when current==StationPage.Photo:
                paper.NewPhoto(preferences);
                RefreshPrint();
                return true;
            case Keys.Control | Keys.Z when current==StationPage.Photo: Step(false); return true;
            case Keys.Control | Keys.Y when current==StationPage.Photo:
            case Keys.Control | Keys.Shift | Keys.Z when current==StationPage.Photo: Step(true); return true;
            case Keys.Control | Keys.S when current==StationPage.Photo: SavePostcard(false); return true;
            case Keys.Control | Keys.Shift | Keys.S when current==StationPage.Photo: SavePostcard(false,true); return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    private Action? quitAfterSave;

    // Keep the UI dispatcher, tray and render assets alive while the print
    // finishes. A failed or cancelled print leaves its draft in the editor.
    internal bool CloseWhenPrinted(Action resume)
    {
        if (!saving) return false;
        CancelPick();
        closingAfterSave=true;
        quitAfterSave=resume;
        return true;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        CancelPick();
        if (!saving || e.CloseReason!=CloseReason.UserClosing) return;
        closingAfterSave=true;
        e.Cancel=true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            cancelPrint?.Cancel();
            paper.Tapped-=OnPaperTapped;
            paper.FinishWriting();
            paper.Album.Close();
            picking?.Dispose();
            restingCloud.Image?.Dispose();
            empty.Image?.Dispose();
            tips.Dispose();
            stationIcon.Dispose();
            brand.Dispose();
            title.Dispose();
            heading.Dispose();
            small.Dispose();
            icons.Dispose();
            smallIcons.Dispose();
            digits.Dispose();
            Font.Dispose();
        }
        base.Dispose(disposing);
    }
}
