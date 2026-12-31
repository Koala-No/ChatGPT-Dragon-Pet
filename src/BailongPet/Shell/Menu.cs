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
            if (!prefs.Wander && automaticActivity && motion.Walking) StopActivity();
        }),
        new("自动绕屏", () => prefs.AutoTour && !prefs.Quiet, () =>
        {
            prefs.AutoTour = prefs.Quiet || !prefs.AutoTour;
            prefs.Quiet = false;
            if (!prefs.AutoTour && automaticActivity && circuit != null) StopActivity();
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
            if (prefs.Quiet)
            {
                StopActivity();
                ClearFlowers();
            }
        }),
        new("总在最前", () => prefs.AlwaysOnTop, () =>
        {
            prefs.AlwaysOnTop = !prefs.AlwaysOnTop;
            SyncZOrder();
        }),
        new("偶尔摔落", () => prefs.FallOnDescent, () => prefs.FallOnDescent = !prefs.FallOnDescent),
        new("完整显示道具", () => prefs.FullProps, () =>
        {
            prefs.FullProps = !prefs.FullProps;
            if (circuit != null) AdvanceCircuit(circuitClock.ElapsedMilliseconds, clock.ElapsedMilliseconds);
            else if (Visible) SupportAtRest(CurrentScreen.WorkArea);
        }),
        new("全屏时隐藏", () => prefs.HideInFullScreen, () =>
        {
            prefs.HideInFullScreen = !prefs.HideInFullScreen;
            ConfigureFullScreen();
        })
    ];

    private void Toggle(PetOption option)
    {
        bool wasQuiet = prefs.Quiet;
        option.Change();
        SyncDeskFrame();
        if (wasQuiet && !prefs.Quiet) schedule.Reset(clock.ElapsedMilliseconds);
        if (Visible && !Active)
        {
            if (!prefs.Follow || prefs.Quiet) Rest();
            else timer.Rate = IdleRate;
        }
        Remember();
    }

    internal void OpenSettings() => OpenSettings(null);

    private Form? editor;

    private void ShowEditor(Form window)
    {
        void FocusEditor()
        {
            editor = window;
            SyncZOrder();
        }
        void ReleaseEditor()
        {
            if (editor != window) return;
            editor = null;
            SyncZOrder();
        }

        FocusEditor();
        if (!window.Visible)
        {
            window.Activated += (_,_) => FocusEditor();
            window.Deactivate += (_,_) => ReleaseEditor();
            window.FormClosed += (_,_) => ReleaseEditor();
            window.Show();
        }
        if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
        window.BringToFront();
        window.Activate();
    }

    private bool PinPet => prefs.AlwaysOnTop && editor == null;

    private void SyncZOrder()
    {
        SyncStickerZOrder();
        if (!LayerPosition.Sync(this, PinPet)) return;
        foreach (var surface in OwnedForms) LayerPosition.Sync(surface, PinPet);
        UpdateBadge();
    }

    private void ReturnToStation()
    {
        if (station is { IsDisposed:false, Disposing:false } active) ShowEditor(active);
        else OpenStation();
    }

    internal void OpenSettings(SettingsPage? page)
    {
        if (settings == null)
        {
            settings = new SettingsWindow(portrait, prefs, ResizePet, SetFps, Options(), Toggle, usage, ApplyUsage,
                releases, ApplyUpdates, React, SetCharacter, SetOriginal, ShowSkinSync, ToggleSticker, ReturnToStation,
                StationControls());
            settings.FormClosed += (_, _) =>
            {
                settings = null;
                if (!Visible) usage.Configure(false,false,false);
            };
            ConfigureUsage();
        }
        if (page.HasValue) settings.Navigate(page.Value);
        ShowEditor(settings);
    }

    private void SetFps(int fps)
    {
        if (prefs.Fps == fps) return;
        prefs.Fps = fps;
        if (Visible) timer.Rate = circuit != null || motion.Walking ? fps :
            motion.Busy ? Math.Min(fps, 30) : IdleRate;
        Remember();
    }

    internal void TakeWalk()
    {
        StopActivity();
        var area = CurrentScreen.WorkArea;
        PlaceAt(new Point(Feet.X, area.Bottom));
        Play(Feet.X > area.Left + area.Width / 2 ? Act.Left : Act.Right);
    }

    private void ResetPosition()
    {
        StopActivity();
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
            menu.Add(root,"云上小站(&D)…\tCtrl+Enter",() => OpenStation(),glyph:"\uE753");
            menu.Add(root,"桌面相框(&K)",ToggleDeskFrame,deskFrame is { Train:false });
            menu.Add(root,"四季星轨号(&G)",()=>ToggleFrame(true),deskFrame is { Train:true });
            if (inbox.Letters.Count > 0 || paper.Bookmark != null || paper.Note.Length > 0)
                menu.Add(root,InboxMenuText,() => OpenStation(StationPage.Inbox),glyph:"\uE715");
            if (focus.Active)
                menu.Add(root,"查看专注计时(&F)",() => OpenStation(StationPage.Focus),glyph:"\uE823");
            menu.Separator(root);
            if (CurrentScreen.Available)
                menu.Add(root, prefs.Seated ? "站起来(&S)" : "坐到任务栏上(&S)", ToggleSeat);
            menu.Add(root, "沿任务栏散步(&W)", TakeWalk);
            if (circuit == null) menu.Add(root, "绕屏一圈(&R)", () => StartCircuit());
            if (Active) menu.Add(root, circuit != null ? "停止绕屏(&R)" : "停止当前动作(&C)", StopActivity);
            menu.Separator(root);
            menu.Add(root, "挥挥手(&H)", () => Play(Act.Wave));
            menu.Add(root, "跳一下(&J)\t双击", () => Play(Act.Jump));
            var touch = menu.Submenu(root, "互动动作(&I)");
            for (int i = 0; i < Reactions.All.Length; i++)
            {
                if (i is 4 or 8 or 12) menu.Separator(touch);
                var gesture = (Gesture)i;
                menu.Add(touch, Reactions.Title(gesture, prefs.Character), () => React(gesture));
            }
            var gestures = menu.Submenu(root, "更多动作(&A)");
            menu.Add(gestures,"向左跑", () => Play(Act.Left));
            menu.Add(gestures,"向右跑", () => Play(Act.Right));
            bool cloud = prefs.Character == Character.Bailong;
            menu.Add(gestures,cloud ? "捧起小云" : "等你回应", () => Play(Act.Wait));
            menu.Add(gestures,cloud ? "看看小云" : "仔细看看", () => Play(Act.Inspect));
            menu.Add(gestures,"想一想", () => Play(Act.Think));
            menu.Add(gestures,"垂头丧气", () => Play(Act.Sad));
            menu.Separator(gestures);
            void Route(string label, Ascent ascent, Crossing crossing) => menu.Add(gestures, label,
                () => StartCircuit(journey: Journey.Plan(ascent, crossing, Random.Shared, prefs.FallOnDescent)));
            if (Journey.MountFor(prefs.Character) is Crossing mount)
                Route(mount == Crossing.Whale ? "骑鲸巡游" : "乘星巡游", Ascent.Mount, mount);
            Route("爬墙滑绳", Ascent.Climb, Crossing.Zipline);
            Route("爬墙飞艇", Ascent.Climb, Crossing.Boat);
            Route("气球滑绳", Ascent.Balloon, Crossing.Zipline);
            Route("气球飞艇", Ascent.Balloon, Crossing.Boat);
            var characters = menu.Submenu(root, "切换角色(&L)", checks: true);
            menu.AddCharacters(characters, prefs, SetCharacter, SetOriginal);
            menu.AddStickers(characters, prefs, ToggleSticker);
            menu.Add(root, SkinSyncWindow.Caption+"(&Y)…", ShowSkinSync, glyph:"\uE895");
            menu.Add(root, "查看 8K 立绘(&P)", () => OpenPortrait(prefs.Character, prefs.Original), icon:portrait);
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
            menu.Add(root, Visible || FullScreenPaused ? "隐藏到托盘(&N)" : $"显示{prefs.Profile.Title}(&N)", ToggleVisible);
            menu.Add(root, $"退出{prefs.Profile.Title}(&X)", Close);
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
        RefreshFullScreen();
    }
}
