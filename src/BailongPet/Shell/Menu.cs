namespace BailongPet;

internal sealed partial class Companion
{
    private PetOption[] Options() =>
    [
        new("视线跟随", () => prefs.Follow && !prefs.Quiet, () =>
        {
            prefs.Follow = prefs.Quiet || !prefs.Follow;
            prefs.Quiet = false;
        }),
        new("偶尔散步", () => prefs.Wander && !prefs.Quiet, () =>
        {
            prefs.Wander = prefs.Quiet || !prefs.Wander;
            prefs.Quiet = false;
        }),
        new("自动绕屏", () => prefs.AutoTour && !prefs.Quiet, () =>
        {
            prefs.AutoTour = prefs.Quiet || !prefs.AutoTour;
            prefs.Quiet = false;
            if (!prefs.AutoTour) StopCircuit();
        }),
        new("任务栏开花", () => prefs.Flowers, () =>
        {
            prefs.Flowers = !prefs.Flowers;
            if (!prefs.Flowers) ClearFlowers();
            else Bloom(clock.ElapsedMilliseconds);
        }),
        new("暂停自动动作", () => prefs.Quiet, () =>
        {
            prefs.Quiet = !prefs.Quiet;
            StopCircuit();
            ClearFlowers();
            motion.Stop();
            PaintCel(Cel.Neutral);
        }),
        new("总在最前", () => prefs.AlwaysOnTop, () =>
        {
            prefs.AlwaysOnTop = !prefs.AlwaysOnTop;
            SyncZOrder();
        }),
        new("偶尔摔落", () => prefs.FallOnDescent, () => prefs.FallOnDescent = !prefs.FallOnDescent)
    ];

    private void Toggle(PetOption option)
    {
        option.Change();
        if (Visible) timer.Rate = prefs.Fps;
        Remember();
        Schedule();
    }

    internal void OpenSettings() => OpenSettings(null);

    private bool editing;

    private void SyncZOrder()
    {
        bool desired = prefs.AlwaysOnTop && !editing;
        if (TopMost == desired) return;
        TopMost = desired;
        foreach (var surface in OwnedForms) surface.TopMost = desired;
        UpdateBadge();
    }

    internal void OpenSettings(SettingsPage? page)
    {
        if (settings == null)
        {
            settings = new SettingsWindow(portrait, prefs, ResizePet, SetFps, Options(), Toggle, usage, ApplyUsage,
                releases, ApplyUpdates, React);
            settings.Activated += (_,_) => { editing = true; SyncZOrder(); };
            settings.Deactivate += (_,_) => { editing = false; SyncZOrder(); };
            settings.FormClosed += (_, _) =>
            {
                settings = null;
                editing = false;
                SyncZOrder();
                if (!Visible) usage.Configure(false,false);
            };
            settings.Show();
            usage.Configure(prefs.ShowCodex,prefs.ShowDeepSeek);
        }
        if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
        if (page.HasValue) settings.Navigate(page.Value);
        settings.BringToFront();
        settings.Activate();
        editing = true;
        SyncZOrder();
    }

    private void SetFps(int fps)
    {
        if (prefs.Fps == fps) return;
        prefs.Fps = fps;
        if (Visible) timer.Rate = fps;
        Remember();
    }

    private void TakeWalk()
    {
        StopCircuit();
        var area = CurrentScreen.WorkArea;
        PlaceAt(new Point(Feet.X, area.Bottom));
        Play(Feet.X > area.Left + area.Width / 2 ? Act.Left : Act.Right);
    }

    private void ResetPosition()
    {
        StopCircuit();
        ClearFlowers();
        prefs.Seated = false;
        cel = Cel.Neutral;
        PlaceAt(DefaultFeet(Screen.PrimaryScreen!.WorkingArea));
        Remember();
        Summon();
    }

    internal void ShowMenu(Point location)
    {
        if (menuOpen) return;
        menuOpen = true;
        int rate = timer.Rate;
        timer.Rate = 0;
        circuitClock.Stop();
        clock.Stop();
        Action? picked;
        try
        {
            using var menu = new ShellPopup(DeviceDpi);
            var root = menu.Root;
            if (CurrentScreen.Available)
                menu.Add(root, prefs.Seated ? "站起来(&S)" : "坐到任务栏上(&S)", ToggleSeat);
            menu.Add(root, "沿任务栏散步(&W)", TakeWalk);
            menu.Add(root, circuit == null ? "绕屏一圈(&R)" : "停止绕屏(&R)",
                () => { if (circuit == null) StartCircuit(); else StopCircuit(); });
            menu.Separator(root);
            menu.Add(root, "挥挥手(&H)", () => Play(Act.Wave));
            menu.Add(root, "跳一下(&J)\t双击", () => Play(Act.Jump));
            var touch = menu.Submenu(root, "互动动作(&I)");
            for (int i = 0; i < Reactions.All.Length; i++)
            {
                if (i is 4 or 8 or 12) menu.Separator(touch);
                var gesture = (Gesture)i;
                menu.Add(touch, Reactions.All[i].Title, () => React(gesture));
            }
            var gestures = menu.Submenu(root, "更多动作(&A)");
            menu.Add(gestures,"向左跑", () => Play(Act.Left));
            menu.Add(gestures,"向右跑", () => Play(Act.Right));
            menu.Add(gestures,"捧起小云", () => Play(Act.Wait));
            menu.Add(gestures,"看看小云", () => Play(Act.Inspect));
            menu.Add(gestures,"想一想", () => Play(Act.Think));
            menu.Add(gestures,"垂头丧气", () => Play(Act.Sad));
            menu.Separator(gestures);
            void Route(string label, bool balloon, bool boat) => menu.Add(gestures,label,() =>
            {
                StopCircuit();
                var selected = Journey.Choose(Random.Shared,prefs.FallOnDescent) with { Balloon=balloon, Boat=boat };
                StartCircuit(journey:selected);
            });
            Route("爬墙滑绳",false,false);
            Route("爬墙飞艇",false,true);
            Route("气球滑绳",true,false);
            Route("气球飞艇",true,true);
            menu.Add(root, "查看 8K 立绘(&P)", OpenPortrait, icon:portrait);
            menu.Separator(root);
            var scale = menu.Submenu(root, $"大小(&Z)  {prefs.Percent}%", checks: true);
            foreach (var n in new[] { 60, 80, 100, 120, 150, 180, 200 })
                menu.Add(scale, n + "%", () => ResizePet(n), n == prefs.Percent);
            var toggles = menu.Submenu(root, "快捷选项(&O)", checks: true);
            foreach (var option in Options())
                menu.Add(toggles, option.Label, () => Toggle(option), option.Read());
            menu.Add(root, "回到右下角(&B)", ResetPosition);
            menu.Separator(root);
            menu.Add(root, "设置(&T)…\tCtrl+,", OpenSettings, glyph:"\uE713");
            menu.Add(root, "关于作者(&U)", () => OpenSettings(SettingsPage.About));
            menu.Add(root, Visible ? "隐藏到托盘(&N)" : "显示白龙娘(&N)", ToggleVisible);
            menu.Add(root, "退出白龙娘(&X)", Close);
            picked = menu.Track(Handle,location);
        }
        finally
        {
            menuOpen = false;
            if (circuit != null) circuitClock.Start();
            clock.Start();
            if (Visible && timer.Rate == 0) timer.Rate = rate;
        }
        picked?.Invoke();
    }
}
