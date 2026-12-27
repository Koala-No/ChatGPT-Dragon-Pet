using System.Diagnostics;

namespace BailongPet;

internal sealed partial class Companion : PetSurface
{
    private readonly Preferences prefs;
    private readonly string settingsPath;
    private readonly Motion motion = new();
    private readonly IdleRepertoire idle = new(Random.Shared);
    private readonly Layer layer = new();
    private readonly NotifyIcon tray;
    private readonly ReleaseMonitor releases = new();
    private readonly FramePacer timer;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private SettingsWindow? settings;
    private bool menuOpen;
    private readonly Stream iconSource = Layer.Asset("Pet.ico");
    private readonly Icon portrait;
    private Cel cel = Cel.Neutral;
    private Wall corner;
    private Point lastCursor = System.Windows.Forms.Cursor.Position;
    private Point? press;
    private Point grab;
    private Gesture touched;
    private Gesture? previousTouch;
    private long pressStarted, lastTap;
    private bool held;
    private const int HoldTime = 620;
    private bool dragging, secondClick, placed;
    private long nextBlink, nextWalk, lastMove;
    private double ScaleFactor => DeviceDpi / 96d * prefs.Percent / 100d;
    private int Px(double dip) => (int)Math.Round(ScaleFactor * dip);
    private Point Feet => new(Left + Width / 2, Bottom);
    private Perch CurrentScreen => Perch.On(Screen.FromRectangle(Bounds), DeviceDpi);
    private Cel Pose => circuit == null && prefs.Seated ? cel.AtTaskbar(corner) : cel;

    public Companion(EventWaitHandle recall, EventWaitHandle exit, EventWaitHandle configure, EventWaitHandle tour, string settingsPath)
    {
        this.settingsPath = settingsPath;
        prefs = Preferences.Load(settingsPath);
        Text = "白龙娘";
        AccessibleName = "白龙娘桌宠";
        AccessibleDescription = "轻触不同部位互动，双击跳跃，拖到任务栏上沿坐下，滚轮调节大小，右键打开菜单。";
        TopMost = prefs.AlwaysOnTop;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.StandardDoubleClick | ControlStyles.StandardClick, true);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
        portrait = new Icon(iconSource, 32, 32);
        Icon = portrait;
        tray = new NotifyIcon
        {
            Icon = portrait, Text = "白龙娘 · 单击显示或隐藏，右键打开菜单",
            Visible = true
        };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ToggleVisible(); };
        tray.MouseUp += (_, e) => { if (e.Button == MouseButtons.Right) ShowMenu(System.Windows.Forms.Cursor.Position); };
        tray.BalloonTipClicked += (_,_) => OpenSettings(SettingsPage.Updates);
        releases.Changed += () => settings?.RefreshUpdates();
        releases.Available += () => tray.ShowBalloonTip(10000, $"白龙娘 v{releases.NewVersion} 可更新",
            "点击查看新版本和下载选项。", ToolTipIcon.Info);
        timer = new FramePacer(prefs.Fps,recall,exit,configure,tour);
        usage.Changed += OnUsageChanged;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Apps or (Keys.Shift | Keys.F10))
        {
            ShowMenu(PointToScreen(new Point(Width / 2, Height / 2)));
            return true;
        }
        if (keyData == Keys.Space) { Play(Act.Jump); return true; }
        if (keyData == (Keys.Control | Keys.Oemcomma)) { OpenSettings(); return true; }
        if (keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right)
        {
            StopCircuit();
            motion.Stop();
            int x = keyData == Keys.Left ? -1 : keyData == Keys.Right ? 1 : 0;
            int y = keyData == Keys.Up ? -1 : keyData == Keys.Down ? 1 : 0;
            int step = prefs.Seated && corner != Wall.None ? DeviceDpi / 3 + Px(12) : Px(12);
            var target = new Point(Feet.X + step * x, Feet.Y + Px(12 * y));
            var screen = CurrentScreen;
            if (y != 0) prefs.Seated = y > 0 && screen.Catches(target);
            cel = Cel.Neutral;
            ClearFlowers();
            PlaceAt(target, screen);
            Remember();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var area = Screen.PrimaryScreen!.WorkingArea;
        Point home = prefs.Feet ?? DefaultFeet(area);
        Location = new Point(home.X - Width / 2, home.Y - Height);
        PlaceAt(home);
        placed = true;
    }

    private Point DefaultFeet(Rectangle area) => new(
        area.Right - Math.Min(area.Width / 3, (int)Math.Round(258 * DeviceDpi / 96d)),
        area.Bottom - (int)Math.Round(12 * DeviceDpi / 96d));

    private void PlaceAt(Point feet, Perch? monitor = null)
    {
        var screen = monitor ?? Perch.On(Screen.FromPoint(new Point(feet.X, feet.Y - 1)), DeviceDpi);
        var area = screen.WorkArea;
        prefs.Seated &= screen.Available;
        double scale = Math.Min(ScaleFactor, Math.Min(area.Width / 192d, area.Height / 208d));
        var size = new Size((int)Math.Round(192 * scale), (int)Math.Round(208 * scale));
        Bounds = screen.Place(feet, size, prefs.Seated);
        corner = prefs.Seated ? screen.NearWall(Feet.X, Width) : Wall.None;
        if (placed && Visible)
        {
            layer.Draw(this, Pose, true);
            UpdateBadge();
        }
    }

    private void Remember()
    {
        if (circuit == null) prefs.Feet = Feet;
        prefs.Save(settingsPath);
        settings?.RefreshValues();
    }

    private void ToggleSeat()
    {
        StopCircuit();
        var screen = CurrentScreen;
        if (!screen.Available) return;
        if (!Visible) Show();
        motion.Stop();
        cel = Cel.Neutral;
        prefs.Seated = !prefs.Seated;
        ClearFlowers();
        PlaceAt(Feet, screen);
        Bloom(clock.ElapsedMilliseconds);
        Remember();
        Schedule();
    }

    internal void Drop()
    {
        dragging = false;
        var screen = CurrentScreen;
        prefs.Seated = screen.Catches(Feet);
        cel = Cel.Neutral;
        PlaceAt(Feet, screen);
        Bloom(clock.ElapsedMilliseconds);
        Remember();
        Schedule();
        if (!prefs.Seated && prefs.AutoTour && !prefs.Quiet &&
            (screen.NearWall(Feet.X, Width) != Wall.None || Top <= screen.WorkArea.Top + DeviceDpi / 4))
        {
            StartCircuit(fromDrop: true);
            return;
        }
        if (!prefs.Quiet) Play(Act.Idle);
    }

    private static void OpenPortrait()
    {
        string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BailongPet", "白龙娘-8K.png");
        Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
    }

    private void ResizePet(int percent)
    {
        if (percent == prefs.Percent) return;
        StopCircuit();
        prefs.Percent = percent;
        ClearFlowers();
        motion.Stop();
        cel = Cel.Neutral;
        var screen = CurrentScreen;
        int x = (prefs.Seated ? corner : Wall.None) switch
        {
            Wall.Left => screen.WorkArea.Left,
            Wall.Right => screen.WorkArea.Right,
            _ => Feet.X
        };
        PlaceAt(new Point(x, Feet.Y), screen);
        Bloom(clock.ElapsedMilliseconds);
        Remember();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (placed) BeginInvoke(() => { if (!dragging) { StopCircuit(); PlaceAt(Feet, CurrentScreen); } });
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == FramePacer.MessageId)
        {
            switch (m.WParam)
            {
                case 0: timer.Acknowledge(); Tick(); break;
                case 1: Summon(); break;
                case 2: Close(); break;
                case 3: OpenSettings(); break;
                case 4: if (circuit == null) StartCircuit(); break;
            }
            return;
        }
        const int MouseActivate = 0x21, DisplayChange = 0x7e, SettingChange = 0x1a;
        if (m.Msg == MouseActivate && MouseButtons == MouseButtons.Left)
        {
            m.Result = 3; // MA_NOACTIVATE keeps the current document focused.
            return;
        }
        base.WndProc(ref m);
        if (placed && (m.Msg == DisplayChange || (m.Msg == SettingChange && m.WParam == 47)))
            BeginInvoke(() => { StopCircuit(); ClearFlowers(); motion.Stop(); cel = Cel.Neutral; PlaceAt(Feet, CurrentScreen); Remember(); });
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Schedule();
        if (prefs.Quiet) layer.Draw(this, Pose, true);
        else Play(Act.Wave);
        timer.Start(Handle);
        usage.Configure(prefs.ShowCodex, prefs.ShowDeepSeek);
        releases.Configure(prefs.AutoUpdate);
    }

    private void ApplyUpdates()
    {
        releases.Configure(prefs.AutoUpdate);
        Remember();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (placed && Visible)
        {
            timer.Rate = prefs.Fps;
            usage.Configure(prefs.ShowCodex, prefs.ShowDeepSeek);
        }
    }

    private void Summon()
    {
        StopCircuit();
        if (!Visible) Show();
        PlaceAt(Feet);
        BringToFront();
        Play(Act.Wave);
    }

    private void ToggleVisible()
    {
        if (!Visible) { Summon(); return; }
        StopCircuit();
        ClearFlowers();
        motion.Stop();
        layer.HideHem();
        badge?.Hide();
        if (settings == null) usage.Configure(false, false);
        Hide();
        timer.Rate = 0;
        layer.ReleaseAnimation();
    }

    private void Schedule()
    {
        long now = clock.ElapsedMilliseconds;
        nextBlink = now + Random.Shared.Next(2500, 5800);
        idle.Rest(now);
        nextWalk = now + Random.Shared.Next(36000, 76000);
        nextCircuit = now + Random.Shared.Next(95000, 160000);
    }

    private void PaintCel(Cel frame)
    {
        cel = frame;
        layer.Draw(this, Pose);
    }

    private void Play(Act act)
    {
        StopCircuit();
        if (!Visible) Show();
        int dx = 0;
        if (act is Act.Left or Act.Right)
        {
            ClearFlowers();
            prefs.Seated = false;
            var screen = CurrentScreen;
            var area = screen.WorkArea;
            onGround = screen.Catches(Feet);
            if (onGround) Top = area.Bottom - Height;
            int dir = act == Act.Left ? -1 : 1;
            dx = Math.Clamp(Left + dir * Px(156), area.Left, area.Right - Width) - Left;
            if (Math.Abs(dx) < Px(28))
            {
                act = dir == 1 ? Act.Left : Act.Right;
                dx = Math.Clamp(Left - dir * Px(156), area.Left, area.Right - Width) - Left;
            }
        }
        motion.Play(act, clock.ElapsedMilliseconds, Left, dx);
        PaintCel(motion.Walking && onGround ? GroundPose(new Cel((int)act, 0)) : new Cel((int)act, 0));
        UpdateBadge();
        timer.Rate = prefs.Fps;
    }

    internal void React(Gesture gesture)
    {
        if (gesture == Gesture.Wave) { Play(Act.Wave); return; }
        StopCircuit();
        if (!Visible) Show();
        long now = clock.ElapsedMilliseconds;
        idle.Rest(now);
        timer.Rate = prefs.Fps;
        PaintCel(motion.React(gesture,now));
        UpdateBadge();
    }

    private void Tick()
    {
        if (!Visible || menuOpen) return;
        long now = clock.ElapsedMilliseconds;
        if (press.HasValue)
        {
            if (!dragging && !held && circuit == null && now - pressStarted >= HoldTime)
            {
                held = true;
                var response = Reactions.Respond(touched,true,false);
                PaintCel(Cel.Expression(response == Gesture.Nap ? Gesture.Pat :
                    response == Gesture.Wave ? Gesture.HighFive : response));
                timer.Rate = 0;
            }
            return;
        }
        if (circuit != null)
        {
            AdvanceCircuit(circuitClock.ElapsedMilliseconds, now);
            return;
        }
        PaintFlowers(now);
        var mouse = System.Windows.Forms.Cursor.Position;
        if (mouse != lastCursor) { lastCursor = mouse; lastMove = now; }

        if (motion.Busy)
        {
            bool walking = motion.Walking;
            var (frame, x) = motion.Step(now);
            if (walking && Left != x) Left = x;
            if (walking && onGround && motion.Busy)
            {
                var ground = GroundPose(frame);
                PaintCel(ground);
                if (prefs.Flowers) garden.Step(CurrentScreen.WorkArea, Bounds, ground.Side == Wall.Left, now);
            }
            else if (walking && onGround)
            {
                prefs.Seated = true;
                cel = Cel.Neutral;
                PlaceAt(Feet);
                Bloom(now);
            }
            else PaintCel(frame);
            if (!motion.Busy)
            {
                if (walking) Remember();
                UpdateBadge();
                nextBlink = now + Random.Shared.Next(2600, 6100);
                timer.Rate = Math.Min(prefs.Fps,30);
            }
            return;
        }
        if (prefs.Quiet)
        {
            PaintCel(Cel.Neutral);
            timer.Rate = garden.Count > 0 ? Math.Min(24,prefs.Fps) : 0;
            return;
        }
        if (prefs.AutoTour && now >= nextCircuit)
        {
            StartCircuit(automatic: true);
            return;
        }
        if (prefs.Wander && now >= nextWalk)
        {
            nextWalk = now + Random.Shared.Next(36000, 76000);
            Play(Random.Shared.Next(2) == 0 ? Act.Right : Act.Left);
            return;
        }
        if (now >= idle.NextAt)
        {
            timer.Rate = prefs.Fps;
            PaintCel(idle.Start(motion, now, prefs.Seated, Left));
            UpdateBadge();
            return;
        }
        if (now >= nextBlink) { Play(Act.Idle); return; }

        int center = prefs.Seated ? corner switch { Wall.Left => 26, Wall.Right => 74, _ => 50 } : 50;
        int dx = mouse.X - (Left + Width * center / 100);
        int dy = mouse.Y - (prefs.Seated && corner == Wall.None
            ? Bottom - (int)Math.Round(680 * Layer.SeatScale(Width,layer.Depth))
            : Top + Height * (prefs.Seated ? 60 : 43) / 100);
        double distance = Math.Sqrt((double)dx * dx + (double)dy * dy);
        if (prefs.Follow && now - lastMove < 2200 && distance > Px(18) && distance < Px(580))
        {
            timer.Rate = Math.Min(prefs.Fps,30);
            PaintCel(motion.Track(Motion.Direction(dx, dy), now));
        }
        else
        {
            motion.Stop();
            PaintCel(Cel.Neutral);
            timer.Rate = Math.Min(prefs.Fps, garden.Count > 0 ? 24 : prefs.Follow ? 15 : 3);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        touched = Reactions.Hit(e.Location, ClientSize, Pose,layer.Depth);
        held = false;
        pressStarted = clock.ElapsedMilliseconds;
        timer.Rate = 15;
        circuitClock.Stop();
        motion.Stop();
        press = PointToScreen(e.Location);
        grab = e.Location;
        secondClick = e.Clicks >= 2;
        dragging = false;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (press is not Point start) return;
        Point p = PointToScreen(e.Location);
        if (!dragging && Math.Abs(start.X - p.X) < SystemInformation.DragSize.Width &&
            Math.Abs(start.Y - p.Y) < SystemInformation.DragSize.Height) return;
        if (!dragging)
        {
            StopCircuit(draggingAway: true);
            ClearFlowers();
            dragging = true;
            badge?.Hide();
            Cursor = Cursors.SizeAll;
            PaintCel(new Cel((int)Act.Wait, 3));
        }
        Location = new Point(p.X - grab.X, p.Y - grab.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right)
        {
            ShowMenu(PointToScreen(e.Location));
            return;
        }
        if (e.Button != MouseButtons.Left || press is null) return;
        press = null;
        Capture = false;
        Cursor = Cursors.Hand;
        if (dragging)
        {
            previousTouch = null;
            Drop();
        }
        else if (circuit is { Fell: true } && currentLeg is Leg.Land or Leg.Recover)
        {
            circuit.Comfort((int)circuitClock.ElapsedMilliseconds);
            circuitClock.Start();
            timer.Rate = prefs.Fps;
        }
        else
        {
            long now = clock.ElapsedMilliseconds;
            bool longPress = held || now-pressStarted >= HoldTime;
            bool again = previousTouch == touched && now-lastTap < 2100;
            previousTouch = longPress || secondClick ? null : touched;
            lastTap = now;
            if (secondClick && !longPress) Play(Act.Jump);
            else React(Reactions.Respond(touched,longPress,again));
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && press.HasValue)
        {
            press = null;
            Cursor = Cursors.Hand;
            if (dragging) Drop();
            else
            {
                if (circuit != null) circuitClock.Start();
                else PaintCel(Cel.Neutral);
                timer.Rate = prefs.Fps;
                UpdateBadge();
            }
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (press is null && e.Delta != 0)
            ResizePet(Math.Clamp(prefs.Percent + Math.Sign(e.Delta) * 10, 60, 200));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        timer.Stop();
        circuitClock.Stop();
        settings?.Close();
        tray.Visible = false;
        if (placed) Remember();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            timer.Dispose();
            releases.Dispose();
            usage.Dispose();
            badge?.Dispose();
            cord.Dispose();
            meadow.Dispose();
            garden.Dispose();
            tray.Dispose();
            portrait.Dispose();
            iconSource.Dispose();
            layer.Dispose();
        }
        base.Dispose(disposing);
    }
}
