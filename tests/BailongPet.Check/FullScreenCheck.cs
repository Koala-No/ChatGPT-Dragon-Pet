using BailongPet;

internal static class FullScreenCheck
{
    // An empty layered window has no visible pixels or input surface.
    private sealed class Outline : PassThroughSurface;

    internal static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var left = new Rectangle(-1920, 80, 1920, 1080);
        var main = new Rectangle(0, 0, 1920, 1080);
        if (!FullScreenWatch.Covers(left, left) || FullScreenWatch.Covers(main, left) ||
            FullScreenWatch.Covers(new Rectangle(-1920, 80, 1920, 1032), left) ||
            FullScreenWatch.Covers(new Rectangle(0, 2, 1920, 1078), main))
            throw new InvalidOperationException("全屏判断必须比较同一显示器的完整边界。");

        var screen = Screen.PrimaryScreen!;
        using (var probe = new Outline { Bounds = screen.Bounds })
        {
            probe.Show();
            if (!FullScreenWatch.CoversWindow(probe.Handle, screen.Bounds))
                throw new InvalidOperationException("未识别无边框全屏窗口。");
            probe.Height -= 48;
            if (FullScreenWatch.CoversWindow(probe.Handle, screen.Bounds))
                throw new InvalidOperationException("普通工作区窗口误判为全屏。");
            probe.Bounds = screen.Bounds;
            probe.Hide();
            if (FullScreenWatch.CoversWindow(probe.Handle, screen.Bounds))
                throw new InvalidOperationException("已隐藏的窗口不应继续触发避让。");
        }

        // Inject coverage transitions without changing the user's active window.
        string path = Path.Combine(folder, Path.GetRandomFileName(), "settings.json");
        var area = screen.WorkingArea;
        var feet = new Point(area.Left + area.Width / 2, area.Bottom);
        new Preferences
        {
            AutoUpdate = false, HideInFullScreen = false, Quiet = true, AutoTour = false,
            Feet = feet, Seated = true, Xiaoyun = new StickerPrefs { Enabled = true, Pinned = false }
        }.Save(path);
        using var show = new AutoResetEvent(false);
        using var exit = new AutoResetEvent(false);
        using var settings = new AutoResetEvent(false);
        using var tour = new AutoResetEvent(false);
        using var skins = new AutoResetEvent(false);
        using var pet = new Companion(show, exit, settings, tour, skins, path);
        pet.Show();
        Application.DoEvents();
        var home = pet.Bounds;
        var sticker = Application.OpenForms.OfType<StickerWindow>().Single();
        pet.StartCircuit(journey: new Journey(Ascent.Balloon, Crossing.Zipline, Landing.Safe));
        pet.AdvanceCircuit(pet.ActiveCircuit.Duration / 2, 0);
        pet.ApplyFullScreen(true);
        pet.ApplyFullScreen(true);
        // The hidden frame may never have had a HWND or raised FormClosed.
        pet.ToggleDeskFrame();
        pet.ToggleDeskFrame();
        pet.ReceiveLetter(new CloudLetter("a", "插画导出", LetterState.Done, DateTimeOffset.Now, 0));
        pet.ReceiveLetter(new CloudLetter("b", "检查更新", LetterState.Failed, DateTimeOffset.Now, 0));
        if (pet.Visible || !pet.FullScreenPaused || sticker.Visible || pet.OwnedForms.Any(w => w.Visible))
            throw new InvalidOperationException("全屏时桌宠、贴纸和附层应一并收起。");
        pet.ApplyFullScreen(false);
        pet.ApplyFullScreen(false);
        if (Application.OpenForms.OfType<DeskFrame>().Any())
            throw new InvalidOperationException("全屏中关闭的相框不应随桌宠恢复。");
        if (!pet.Visible || pet.FullScreenPaused || !sticker.Visible || pet.Bounds != home)
            throw new InvalidOperationException("退出全屏时未正确恢复位置或贴纸。");
        var messenger = pet.OwnedForms.OfType<CloudMessenger>().Single();
        if (!messenger.Visible || messenger.AccessibleName?.Contains('2') != true)
            throw new InvalidOperationException("全屏期间两封来信应在返回后合并显示。");

        pet.ToggleVisible();
        pet.ApplyFullScreen(true);
        pet.ApplyFullScreen(false);
        if (pet.Visible || sticker.Visible || messenger.Visible)
            throw new InvalidOperationException("进入全屏前已手动隐藏，不应自动唤回。");
        pet.ToggleVisible();
        pet.ApplyFullScreen(true);
        pet.ToggleVisible();
        pet.ApplyFullScreen(false);
        if (pet.Visible || sticker.Visible || pet.FullScreenPaused)
            throw new InvalidOperationException("全屏期间选择手动隐藏后不应再自动唤回。");
        pet.Close();
        var saved = Preferences.Load(path);
        if (saved.Feet != feet || !saved.Xiaoyun.Enabled || saved.HideInFullScreen)
            throw new InvalidOperationException("避让过程中改变了原位置或用户偏好。");
        Console.WriteLine("Full screen: monitor boundaries, borderless window, tour, overlays, mail, restoration and manual hiding passed.");
    }
}
