using System.ComponentModel;
using System.Diagnostics;

namespace BailongPet;

internal sealed partial class Companion : PetSurface
{
    private readonly Preferences prefs;
    private readonly string settingsPath;
    private readonly Motion motion = new();
    private readonly Layer layer;
    private readonly NotifyIcon tray;
    private readonly Icon? stationBadge=Program.Preview ? StationScenery.LoadIcon() : null;
    private Action? openNotice;
    private readonly ReleaseMonitor releases = new();
    private readonly FramePacer timer;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private SettingsWindow? settings;
    private bool menuOpen;
    private Icon portrait;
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
    private long lastMove;
    private double ScaleFactor => DeviceDpi / 96d * prefs.Percent / 100d;
    private int Px(double dip) => (int)Math.Round(ScaleFactor * dip);
    private Point Feet => new(Left + Width / 2, Bottom);
    private Perch CurrentScreen => Perch.On(Screen.FromRectangle(Bounds), DeviceDpi);
    private Cel Pose => circuit == null && prefs.Seated ? cel.AtTaskbar(corner) : cel;

    public Companion(EventWaitHandle recall, EventWaitHandle exit, EventWaitHandle configure,
        EventWaitHandle tour, EventWaitHandle skins, string settingsPath, params EventWaitHandle[] extraSignals)
    {
        this.settingsPath = settingsPath;
        prefs = Preferences.Load(settingsPath);
        paper = new StationPaper(prefs);
        if (Program.Preview)
        {
            prefs.AutoUpdate = prefs.ShowCodex = prefs.ShowDeepSeek = prefs.ShowAntigravity = false;
            prefs.FollowSkin = SkinTargets.None;
        }
        layer = new Layer(prefs.Character, prefs.Original);
        AccessibleDescription = "轻触不同部位互动，双击跳跃，拖到任务栏上沿坐下，滚轮调节大小，右键打开菜单。";
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.StandardDoubleClick | ControlStyles.StandardClick, true);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
        portrait = prefs.DesktopSkin.LoadIcon();
        tray = new NotifyIcon();
        ApplyProfile();
        tray.Visible = true;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ToggleVisible(); };
        tray.MouseUp += (_, e) => { if (e.Button == MouseButtons.Right) ShowMenu(System.Windows.Forms.Cursor.Position); };
        tray.BalloonTipClicked += (_,_) => openNotice?.Invoke();
        releases.Changed += () => settings?.RefreshUpdates();
        releases.Available += () => Notify($"{prefs.Profile.Title} v{releases.NewVersion} 可更新",
            "点击查看新版本和下载选项。", ToolTipIcon.Info, () => OpenSettings(SettingsPage.Updates));
        timer = new FramePacer(prefs.Fps, [recall, exit, configure, tour, skins, ..extraSignals]);
        usage.Changed += OnUsageChanged;
        ConnectStation();
    }

    private void Notify(string title, string message, ToolTipIcon icon, Action open)
    {
        openNotice = open;
        tray.ShowBalloonTip(9000,title,message,icon);
    }

    private void ApplyProfile()
    {
        Text = prefs.Profile.Title;
        AccessibleName = Text + "桌宠";
        Icon = portrait;
        tray.Icon = stationBadge ?? portrait;
        string version=Program.Preview ? "云上小站 · 独立试用" : prefs.Profile.Title;
        tray.Text = $"{prefs.DesktopSkin.Name} · {version} · 单击显示或隐藏，右键打开菜单";
        settings?.RefreshCharacter(portrait);
        if (paper.FollowDesktop(prefs))
        {
            station?.RefreshPrint();
            if (station==null) deskFrame?.RefreshScene();
        }
        else station?.RefreshDesktop();
    }

    internal void SetCharacter(Character character) =>
        ChangeDesktop(CharacterProfile.All[(int)character].SkinFor(prefs.Original));

    private void SetOriginal(bool original) => ChangeDesktop(prefs.Profile.SkinFor(original));

    private void ChangeDesktop(SkinProfile profile)
    {
        if (prefs.Skin == profile) return;
        SelectSkin(profile);
        SyncSkin();
    }

    private void SelectSkin(SkinProfile profile)
    {
        prefs.SkinSource = profile.Source;
        if (profile.Character is not Character character || profile == prefs.DesktopSkin)
        {
            Remember();
            return;
        }
        if (press.HasValue) Capture = false;
        previousTouch = null;
        layer.SetCharacter(character, profile.Original);
        prefs.Character = character;
        prefs.Original = profile.Original;
        using var previous = portrait;
        portrait = profile.LoadIcon();
        ApplyProfile();
        StopActivity();
        Remember();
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
        if (keyData == (Keys.Control | Keys.Enter)) { OpenStation(); return true; }
        if (keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right)
        {
            StopActivity();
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
            SupportAtRest(area);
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
        StopActivity();
        var screen = CurrentScreen;
        if (!screen.Available) return;
        if (!Visible) Show();
        prefs.Seated = !prefs.Seated;
        ClearFlowers();
        PlaceAt(Feet, screen);
        Bloom(clock.ElapsedMilliseconds);
        Remember();
        schedule.Reset(clock.ElapsedMilliseconds);
    }

    internal void Drop(bool allowTour = true)
    {
        RefreshFullScreen();
        dragging = false;
        var screen = CurrentScreen;
        prefs.Seated = screen.Catches(Feet);
        cel = Cel.Neutral;
        PlaceAt(Feet, screen);
        Bloom(clock.ElapsedMilliseconds);
        Remember();
        schedule.Reset(clock.ElapsedMilliseconds);
        if (allowTour && !prefs.Seated && prefs.AutoTour && !prefs.Quiet && !focus.Active &&
            (screen.NearWall(Feet.X, Width) != Wall.None || Top <= screen.WorkArea.Top + DeviceDpi / 4))
        {
            StartCircuit(fromDrop: true);
            return;
        }
        if (allowTour && !prefs.Quiet) Play(Act.Idle, automatic:true);
        else timer.Rate = IdleRate;
    }

    private async void OpenPortrait(Character current, bool original)
    {
        void Retry(string reason)
        {
            if (IsDisposed) return;
            Notify($"{CharacterProfile.All[(int)current].SkinFor(original).Name} · 8K 立绘", reason + " 点击重试。",
                ToolTipIcon.Warning, () => OpenPortrait(current, original));
        }
        try
        {
            string file = await Task.Run(() => Layer.PortraitPath(current, original));
            if (!IsDisposed) Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }
        catch (UnauthorizedAccessException) { Retry("请允许桌宠写入本地数据目录。"); }
        catch (IOException ex) { Retry("保存立绘时出错。" + ex.Message); }
        catch (Win32Exception ex) { Retry("Windows 打开图片时出错。" + ex.Message); }
    }

    private void ResizePet(int percent)
    {
        if (percent == prefs.Percent) return;
        StopActivity();
        prefs.Percent = percent;
        ClearFlowers();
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
        if (placed) BeginInvoke(AdjustToDisplay);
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
                case 5: ShowSkinSync(); break;
                case 6: ShowSticker(StickerId.Xiaoyun); break;
                case 7: ShowSticker(StickerId.Xiaoxing); break;
                case 8: OpenStation(); break;
                case 9: OpenStation(StationPage.Inbox); break;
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
            BeginInvoke(AdjustToDisplay);
    }

    private void AdjustToDisplay()
    {
        RefreshFullScreen();
        if (!IsDisposed)
        {
            RepositionStickers();
            deskFrame?.FitToScreen();
        }
        if (dragging || IsDisposed) return;
        StopActivity();
        ClearFlowers();
        PlaceAt(Feet, CurrentScreen);
        Remember();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        schedule.Reset(clock.ElapsedMilliseconds);
        ConfigureFullScreen();
        if (Visible)
        {
            if (prefs.Quiet) { layer.Draw(this, Pose, true); timer.Rate = IdleRate; }
            else Play(Act.Wave);
            ConfigureUsage();
        }
        timer.Start(Handle);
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
            FullScreenPaused = false;
            LayerPosition.Sync(this, PinPet);
        }
        if (placed && !Disposing)
        {
            SyncStickerVisibility();
            SyncDeskFrame();
        }
        if (placed && Visible)
        {
            schedule.Reset(clock.ElapsedMilliseconds);
            timer.Rate = IdleRate;
            SupportAtRest(CurrentScreen.WorkArea);
            ConfigureUsage();
            RefreshFullScreen();
        }
    }

    private void Summon()
    {
        if (DeferReveal()) return;
        StopActivity();
        if (!Visible) Show();
        PlaceAt(Feet);
        LayerPosition.Raise(this, PinPet);
        Play(Act.Wave);
    }

    internal void ToggleVisible()
    {
        if (!Visible && !FullScreenPaused) { Summon(); return; }
        DisposeFullScreen();
        if (FullScreenPaused) { FullScreenPaused = false; return; }
        HidePet();
    }

    private void HidePet()
    {
        Hide();
        StopActivity();
        ClearFlowers();
        cord.ResetSurface();
        layer.HideHem();
        badge?.Hide();
        HideStationIndicators();
        if (settings == null) usage.Configure(false, false, false);
        timer.Rate = 0;
        layer.ReleaseAnimation();
    }

    private void PaintCel(Cel frame)
    {
        cel = frame;
        layer.Draw(this, Pose);
    }

    private void Play(Act act, bool automatic = false)
    {
        BeginActivity(automatic);
        int dx = 0;
        if (act is Act.Left or Act.Right)
        {
            ClearFlowers();
            var screen = CurrentScreen;
            var area = screen.WorkArea;
            prefs.Seated = screen.Catches(Feet);
            if (prefs.Seated) Top = area.Bottom - Height;
            SupportAtRest(area);
            int dir = act == Act.Left ? -1 : 1;
            dx = Math.Clamp(Left + dir * Px(156), area.Left, area.Right - Width) - Left;
            if (Math.Abs(dx) < Px(28))
            {
                act = dir == 1 ? Act.Left : Act.Right;
                dx = Math.Clamp(Left - dir * Px(156), area.Left, area.Right - Width) - Left;
            }
        }
        motion.Play(act, clock.ElapsedMilliseconds, Left, dx);
        PaintCel(motion.Walking && prefs.Seated ? GroundPose(new Cel((int)act, 0)) : new Cel((int)act, 0));
        UpdateBadge();
        timer.Rate = motion.Walking ? prefs.Fps : Math.Min(prefs.Fps, 30);
    }

    internal void React(Gesture gesture)
    {
        if (gesture == Gesture.Wave) { Play(Act.Wave); return; }
        BeginActivity(false);
        long now = clock.ElapsedMilliseconds;
        timer.Rate = Math.Min(prefs.Fps, 30);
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
        if (motion.Busy)
        {
            bool walking = motion.Walking;
            var (frame, x) = motion.Step(now);
            if (walking && Left != x)
            {
                Left = x;
                if (cord.Visible) cord.Left = x + (Width - cord.Width) / 2;
            }
            if (!motion.Busy) EndActivity(Finish.Completed, completedWalk: walking);
            else if (walking && prefs.Seated)
            {
                var ground = GroundPose(frame);
                PaintCel(ground);
                if (prefs.Flowers) garden.Step(CurrentScreen.WorkArea, Bounds, ground.Side == Wall.Left, now);
            }
            else PaintCel(frame);
            return;
        }
        if (!focus.Active && TryAutomatic(now)) return;
        if (focus.Active || prefs.Quiet || !prefs.Follow)
        {
            Rest();
            return;
        }
        var mouse = System.Windows.Forms.Cursor.Position;
        if (mouse != lastCursor) { lastCursor = mouse; lastMove = now; }
        if (now - lastMove >= 2200)
        {
            Rest();
            return;
        }
        var eyes = Reactions.Eyes(prefs.Character,ClientSize,Pose,layer.Depth,prefs.Original);
        int dx = mouse.X - Left - eyes.X;
        int dy = mouse.Y - Top - eyes.Y;
        double distance = Math.Sqrt((double)dx * dx + (double)dy * dy);
        if (distance > Px(18) && distance < Px(580))
        {
            timer.Rate = Math.Min(prefs.Fps,30);
            PaintCel(motion.Track(Motion.Direction(dx, dy), now));
        }
        else Rest();
    }

    private void Rest()
    {
        if (cel != Cel.Neutral)
        {
            motion.Stop();
            PaintCel(Cel.Neutral);
        }
        timer.Rate = IdleRate;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        touched = Reactions.Hit(e.Location, ClientSize, Pose, layer.Depth, prefs.Character, prefs.Original);
        held = false;
        pressStarted = clock.ElapsedMilliseconds;
        timer.Rate = 15;
        circuitClock.Stop();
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
            EndActivity(Finish.Drag);
            timer.Rate = 0;
            dragging = true;
            badge?.Hide();
            HideStationIndicators();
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
            if (dragging) Drop(allowTour: false);
            else if (circuit != null)
            {
                circuitClock.Start();
                timer.Rate = prefs.Fps;
            }
            else StopActivity();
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
        if (e.CloseReason==CloseReason.UserClosing && station?.CloseWhenPrinted(ResumeExit)==true)
        {
            e.Cancel=true;
            base.OnFormClosing(e);
            return;
        }
        timer.Stop();
        circuitClock.Stop();
        station?.Close();
        settings?.Close();
        skinWindow?.Close();
        tray.Visible = false;
        if (placed) Remember();
        base.OnFormClosing(e);

        void ResumeExit()
        {
            if (!IsDisposed && IsHandleCreated && !Disposing) BeginInvoke(Close);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            DisposeFullScreen();
            DisposeStation();
            timer.Dispose();
            releases.Dispose();
            usage.Dispose();
            DisposeStickers();
            badge?.Dispose();
            cord.Dispose();
            meadow.Dispose();
            garden.Dispose();
            tray.Dispose();
            stationBadge?.Dispose();
            portrait.Dispose();
            layer.Dispose();
        }
        base.Dispose(disposing);
    }
}
