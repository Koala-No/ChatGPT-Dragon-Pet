using System.Diagnostics;

namespace BailongPet;

// A view onto the same composition, never a second actor model. The little
// reactions in this view expire without changing the user's postcard.
internal sealed class DeskFrame : PetSurface
{
    private readonly StationPaper paper;
    private readonly FocusSession focus;
    private readonly Action open, effectsChanged;
    private readonly DeskFrameArt art;
    private readonly Action<StationReply>? read;
    private RailCarArt? trainArt;
    private double sparkleAt=double.NegativeInfinity;
    internal bool Train { get; private set; }
    internal bool Clock => clock;
    internal bool Pinned => pinned;
    internal event Action? ViewChanged;
    private readonly DibSurface surface = new();
    private readonly System.Windows.Forms.Timer frames = new();
    private readonly Stopwatch watch = new();
    private FullScreenWatch? fullScreen;
    private StationActor[] actors;
    private Point? grip;
    private bool dragged, pinned = true, clock = true;
    private bool ready, requested, concealed, quiet;
    private int photoDip=300, trainDip=520;
    private int WidthDip => Train ? trainDip : photoDip;
    private (Character actor,Gesture gesture)? reaction;
    private long reset;
    private SkyTouch? wish;
    private string? lastTime;
    internal bool Animated => watch.IsRunning;

    internal DeskFrame(StationPaper paper, FocusSession focus, Rectangle area, Action open, Action effectsChanged,
        Action<StationReply>? read=null, bool train=false)
    {
        this.paper = paper;
        art = new DeskFrameArt(paper.Album);
        this.focus = focus;
        this.open = open;
        this.effectsChanged = effectsChanged;
        this.read=read;
        actors = paper.Portraits();
        Train=train;
        DescribeView();
        Cursor = Cursors.Hand;
        Location = new Point(area.Left+12,area.Top+12);
        frames.Tick += (_,_) => PaintTime();
        focus.Changed += SyncMotion;
        paper.Tapped += OnTap;
        if (paper.LastTap is PointF p) wish=new SkyTouch(p.X,p.Y,-.9);
    }

    private void DescribeView()
    {
        Text=AccessibleName=Train ? "云上小站 · 四季星轨号" : "云上小站 · 桌面相框";
        AccessibleDescription=Train ? "点伙伴打招呼，双击车窗读信，点车头放星星，双击车头取票。拖动摆放，滚轮缩放，右键切换相框。" :
            "拖动摆放，滚轮缩放，双击打开小站，右键调整相框或关闭。";
    }

    internal void SwitchView(bool train)
    {
        if (Train==train) return;
        Capture=false;
        Train=train;
        DescribeView();
        reaction=null;
        sparkleAt=double.NegativeInfinity;
        trainArt?.Dispose();
        trainArt=null;
        FitToScreen();
        SyncMotion();
        ViewChanged?.Invoke();
    }

    internal void Pin(bool value)
    {
        if (pinned==value) return;
        pinned=value;
        if (Visible) LayerPosition.Sync(this,pinned);
        ViewChanged?.Invoke();
    }

    internal void ShowClock(bool value)
    {
        if (clock==value) return;
        clock=value;
        SyncMotion();
        ViewChanged?.Invoke();
    }

    private void OnTap(PointF? point)
    {
        wish=point is PointF p ? new SkyTouch(p.X,p.Y,watch.Elapsed.TotalSeconds-(watch.IsRunning ? 0 : .9)) : null;
        PaintTime(true);
    }

    internal void Sync(bool show, bool quiet, bool protect)
    {
        requested = show;
        this.quiet = quiet;
        if (show && protect)
        {
            fullScreen ??= new FullScreenWatch(() => Screen.FromRectangle(Bounds).Bounds,covered =>
            {
                if (Capture) { fullScreen?.Refresh(150); return; }
                if (concealed == covered) return;
                concealed = covered;
                SyncVisibility();
            });
            fullScreen.Check();
        }
        else
        {
            fullScreen?.Dispose();
            fullScreen = null;
            // Keep the last known coverage until a new foreground is available.
            if (!protect) concealed = false;
        }
        SyncVisibility();
    }

    private void SyncVisibility()
    {
        bool visible = requested && !concealed;
        if (visible != Visible)
        {
            if (visible) Show();
            else Hide();
        }
        if (visible) LayerPosition.Sync(this,pinned);
        SyncMotion();
    }

    internal void RefreshScene()
    {
        actors = paper.Portraits();
        reaction = null;
        SyncMotion();
    }

    private void SyncMotion()
    {
        frames.Stop();
        watch.Stop();
        if (!Visible || !ready) return;
        bool play = paper.Effects && !quiet && !(Train && focus.State==FocusState.Paused);
        if (!play) sparkleAt=double.NegativeInfinity;
        if (play) watch.Start();
        frames.Interval = play ? 83 : 1000;
        frames.Enabled = play || (clock && !focus.Active) || reaction.HasValue;
        PaintTime(true);
    }

    internal void RefreshClock()
    {
        if (clock && !watch.IsRunning) PaintTime();
    }

    private void PaintTime(bool force=false)
    {
        if (!ready || !Visible) return;
        var time = clock ? focus.Active ? focus.Display : DateTime.Now.ToString("HH:mm") : null;
        bool react = reaction.HasValue;
        if (!force && !watch.IsRunning && !react && lastTime == time) return;
        lastTime = time;
        double seconds = watch.Elapsed.TotalSeconds;
        Span<StationActor> cast = stackalloc StationActor[Train ? 4 : actors.Length];
        if (Train) RailCarArt.Board(cast,paper.Original);
        else actors.CopyTo(cast);
        if (watch.IsRunning) StationActor.Blink(cast,seconds);
        if (reaction is { } hit)
        {
            if (Environment.TickCount64 < reset)
            {
                for (int i=0; i<cast.Length; i++)
                    if (cast[i].Id == hit.actor)
                        cast[i] = cast[i] with { Expression=Cel.Expression(StationActor.Seated(hit.gesture)) };
            }
            else
            {
                reaction = null;
                if ((!clock || focus.Active) && !watch.IsRunning) frames.Stop();
            }
        }
        var pixels=surface.Prepare(ClientSize);
        if (Train)
        {
            trainArt??=new RailCarArt();
            trainArt.Draw(pixels,cast,seconds,watch.IsRunning,time,focus.Active ? (float)focus.Progress : -1,
                focus.State==FocusState.Paused,seconds-sparkleAt);
        }
        else art.Draw(pixels,paper.Scene,cast,seconds,true,time,
            focus.Active ? focus.Progress : null,focus.State==FocusState.Paused,wish);
        surface.Present(Handle,Location,ClientSize,Point.Empty);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ready = true;
        FitToScreen();
    }

    internal void FitToScreen()
    {
        if (!ready || IsDisposed || grip.HasValue) return;
        var area = Screen.FromRectangle(Bounds).WorkingArea;
        int maxWidth=Train ? area.Height*1500/760 : area.Height*4/3;
        int width = Math.Min(Math.Min(area.Width,maxWidth),LogicalToDeviceUnits(WidthDip));
        Size = Train ? RailCarArt.SizeFor(width) : DeskFrameArt.SizeFor(width);
        Location = Clamp(Location,area,Size);
        PaintTime(true);
        fullScreen?.Refresh();
    }

    private static Point Clamp(Point p,Rectangle area,Size size) =>
        new(Math.Clamp(p.X,area.Left,Math.Max(area.Left,area.Right-size.Width)),
            Math.Clamp(p.Y,area.Top,Math.Max(area.Top,area.Bottom-size.Height)));

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (ready) BeginInvoke(FitToScreen);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21 && MouseButtons == MouseButtons.Left)
        {
            m.Result = 3; // MA_NOACTIVATE on a drag or while petting.
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        grip = e.Location;
        dragged = e.Clicks > 1;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (grip is not Point offset) return;
        if (!dragged && Math.Abs(e.X-offset.X)+Math.Abs(e.Y-offset.Y) < LogicalToDeviceUnits(4)) return;
        dragged = true;
        var point = PointToScreen(e.Location);
        Location = Clamp(point-(Size)offset,Screen.FromPoint(point).WorkingArea,Size);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture || !grip.HasValue || Disposing) return;
        grip = null;
        if (dragged) FitToScreen();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || dragged) return;
        if ((Train ? trainArt?.Touch(e.Location) : art.Touch(e.Location)) is not { } hit)
        {
            if (Train)
            {
                if (watch.IsRunning && trainArt?.Cabin(e.Location)==true)
                {
                    sparkleAt=watch.Elapsed.TotalSeconds;
                    PaintTime(true);
                }
            }
            else if (art.Sky(e.Location) is { } target) paper.TapSky(target);
            return;
        }
        reset = Environment.TickCount64 + 1350;
        reaction = hit;
        SyncMotion();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button!=MouseButtons.Left) return;
        if (Train && read!=null && trainArt?.LetterAt(e.Location) is { } letter) read(letter);
        else if (Train && read!=null && trainArt?.Cabin(e.Location)==true) read(StationReply.Ticket);
        else open();
    }

    private void ResizeFrame(int width)
    {
        if (Train) trainDip=Math.Clamp(width,320,840);
        else photoDip=Math.Clamp(width,180,540);
        FitToScreen();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Delta != 0) ResizeFrame(WidthDip + Math.Sign(e.Delta)*(Train ? 40 : 30));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) Capture = false;
        if (e.Button != MouseButtons.Right || grip.HasValue) return;
        using var menu = new ShellPopup(DeviceDpi);
        menu.Add(menu.Root,Train ? "回到云上小站" : "回到云上小站\t双击",open);
        if (Train && read!=null) menu.Add(menu.Root,"留给你的车票",()=>read(StationReply.Ticket));
        menu.Separator(menu.Root);
        menu.Add(menu.Root,Train ? "换成明信片" : "换成四季星轨号",()=>SwitchView(!Train));
        menu.Add(menu.Root,"显示时钟和专注倒计时",() => ShowClock(!clock),clock);
        menu.Add(menu.Root,"播放画面动效",() =>
        {
            paper.Effects = !paper.Effects;
            effectsChanged();
            SyncMotion();
        },paper.Effects);
        menu.Add(menu.Root,"窗口置顶",() => Pin(!pinned),pinned);
        if (!Train && wish!=null && !watch.IsRunning)
            menu.Add(menu.Root,"清除画面点缀",() => paper.TapSky(null));
        menu.Separator(menu.Root);
        foreach (var (size,label) in new[] { (Train ? 360 : 210,"小号"),(Train ? 520 : 300,"中号"),(Train ? 720 : 420,"大号") })
            menu.Add(menu.Root,label,() => ResizeFrame(size),WidthDip==size);
        menu.Separator(menu.Root);
        menu.Add(menu.Root,"收起相框",Close);
        menu.Track(Handle,PointToScreen(e.Location))?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            focus.Changed -= SyncMotion;
            paper.Tapped -= OnTap;
            fullScreen?.Dispose();
            frames.Dispose();
            art.Dispose();
            trainArt?.Dispose();
            surface.Dispose();
        }
        base.Dispose(disposing);
    }
}
