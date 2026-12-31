using System.Diagnostics;
using System.Runtime.InteropServices;
using BailongPet;

internal static class StickerWindowCheck
{
    [DllImport("user32.dll")] private static extern nint GetActiveWindow();

    // Use a disposable settings file and unnamed handles, never the user's running pet.
    internal static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        string path = Path.Combine(folder, Path.GetRandomFileName(), "settings.json");
        new Preferences
        {
            Character = Character.Lanxi, Original = true, Fps = 120, AutoTour = false,
            Quiet = true, AutoUpdate = false, Follow = false,
            Xiaoyun = new StickerPrefs { Enabled = true, Folded = true, Pinned = false }
        }.Save(path);
        using var show = new AutoResetEvent(false);
        using var exit = new AutoResetEvent(false);
        using var settings = new AutoResetEvent(false);
        using var tour = new AutoResetEvent(false);
        using var skins = new AutoResetEvent(false);
        using var cloudSignal = new AutoResetEvent(false);
        using var starSignal = new AutoResetEvent(false);
        Companion Open()
        {
            var pet = new Companion(show, exit, settings, tour, skins, path, cloudSignal, starSignal);
            pet.Show();
            Application.DoEvents();
            return pet;
        }
        static StickerWindow[] Layers() => Application.OpenForms.OfType<StickerWindow>().ToArray();
        static void WaitFor(Func<bool> ready)
        {
            var time = Stopwatch.StartNew();
            while (!ready())
            {
                if (time.ElapsedMilliseconds > 2500) throw new TimeoutException("贴纸状态未按预期更新。");
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }
        using (var pet = Open())
        {
            var cloud = Layers().Single();
            if (!cloud.Visible || LayerPosition.IsPinned(cloud) || cloud.ShowInTaskbar || cloud.Text != "小云贴纸")
                throw new InvalidOperationException("启动时未按保存状态显示小云。");
            starSignal.Set();
            WaitFor(() => Layers().Length == 2);
            var star = Layers().Single(w => w.Text == "小星贴纸");
            if (!LayerPosition.IsPinned(star) || star.ShowInTaskbar || cloud.Bounds.IntersectsWith(star.Bounds))
                throw new InvalidOperationException("小星置顶、任务栏或落点错误。");
            pet.ToggleVisible();
            if (Layers().Any(w => w.Visible)) throw new InvalidOperationException("隐藏主角时仍有贴纸可见。");
            pet.ReceiveLetter(new CloudLetter("sticker","贴纸唤回",LetterState.Done,DateTimeOffset.Now,0));
            cloudSignal.Set();
            WaitFor(() => pet.Visible && cloud.Visible && star.Visible);
            if (Layers().Length != 2) throw new InvalidOperationException("重复打开创建了多余窗口。");
            if (!pet.OwnedForms.OfType<CloudMessenger>().Any(w => w.Visible))
                throw new InvalidOperationException("安静模式下贴纸唤回未恢复来信提示。");
            pet.OpenSettings();
            var editor = Application.OpenForms.OfType<SettingsWindow>().Single();
            if (Layers().Any(w => LayerPosition.IsPinned(w))) throw new InvalidOperationException("贴纸遮挡设置。");
            pet.ToggleVisible();
            pet.ToggleVisible();
            WaitFor(() => pet.Visible && cloud.Visible && star.Visible);
            if (GetActiveWindow() != editor.Handle) throw new InvalidOperationException("桌宠现身时抢走了设置窗口焦点。");
            pet.StopActivity();
            editor.Close();
            WaitFor(() => LayerPosition.IsPinned(star) && !LayerPosition.IsPinned(cloud));
            if (pet.OwnedForms.Any(w => w.Visible && LayerPosition.IsPinned(w) != LayerPosition.IsPinned(pet)))
                throw new InvalidOperationException("附属窗口未随桌宠恢复置顶。");
            cloud.Close();
            if (Layers().Single() != star || !star.Visible) throw new InvalidOperationException("关闭贴纸影响其他窗口。");
            pet.Close();
        }
        var saved = Preferences.Load(path);
        if (saved.Character != Character.Lanxi || !saved.Original || saved.Xiaoyun.Enabled || !saved.Xiaoyun.Folded ||
            !saved.Xiaoxing.Enabled || saved.Xiaoxing.Feet == null || saved.FollowSkin != SkinTargets.None ||
            saved.Fps != 120 || Layers().Length != 0)
            throw new InvalidOperationException("贴纸设置或原角色未恢复。");
        using (var pet = Open())
        {
            var restored = Layers().Single();
            if (restored.Text != "小星贴纸" || restored.Bottom != saved.Xiaoxing.Feet.Value.Y)
                throw new InvalidOperationException("重启后贴纸未回到上次的位置。");
            pet.Close();
        }
        Console.WriteLine("Sticker windows: startup, independent pinning, single instance, show/hide, settings, close and restore passed.");
    }
}
