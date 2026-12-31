using BailongPet;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

internal static class CharacterCheck
{
    // Inspect the settings window's own Win32 menu and dismiss it without sending desktop input.
    private sealed class CharacterMenu : NativeWindow
    {
        [DllImport("user32.dll")] private static extern bool EndMenu();
        [DllImport("user32.dll")] private static extern uint GetMenuState(nint menu,uint item,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        private static extern int GetMenuString(nint menu,uint item,StringBuilder text,int count,uint flags);

        private readonly List<(string label, bool active)> items = [];

        protected override void WndProc(ref Message m)
        {
            const int WM_INITMENUPOPUP = 0x117;
            if (m.Msg == WM_INITMENUPOPUP)
            {
                const uint byPosition = 0x400;
                var text = new StringBuilder(72);
                for (uint i = 0; i < CharacterProfile.All.Length + 3; i++)
                {
                    if (i == CharacterProfile.All.Length) continue;
                    GetMenuString(m.WParam,i,text,text.Capacity,byPosition);
                    items.Add((text.ToString(),(GetMenuState(m.WParam,i,byPosition) & 8) != 0));
                }
            }
            base.WndProc(ref m);
        }

        internal void Inspect(SettingsWindow settings, Button picker)
        {
            AssignHandle(settings.Handle);
            using var dismiss = new System.Windows.Forms.Timer { Interval = 160 };
            dismiss.Tick += (_,_) => EndMenu();
            dismiss.Start();
            try { picker.PerformClick(); }
            finally { ReleaseHandle(); }
            if (!items.SequenceEqual(CharacterProfile.All.Select(p => (p.Caption,p.Id == Character.Lanxi))
                .Append(("Q 版",true)).Append(("原画比例",false))))
                throw new InvalidOperationException("原生菜单的角色名或当前勾选错误。");
            Console.WriteLine("角色菜单 " + string.Join(" / ",items.Select(i => (i.active ? "√ " : "") + i.label)));
        }
    }

    public static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        ShellPopup.UseSystemColors();
        string file = Path.Combine(folder,"character-settings.json");
        var screen = Screen.PrimaryScreen!;
        var area = screen.WorkingArea;
        var feet = new Point(area.Left + area.Width/2,area.Bottom);
        bool seated = screen.Bounds.Bottom > area.Bottom;
        var size = new Size(288,312);
        void Touch(Character id, float x, float y, Gesture gesture)
        {
            var rect = CompanionArt.Bounds(Cel.Neutral,size,0,id);
            var point = Point.Round(new PointF(rect.Left + rect.Width*x, rect.Top + rect.Height*y));
            if (Reactions.Hit(point,size,Cel.Neutral,0,id) != gesture)
                throw new InvalidOperationException($"{id} 触摸区域错位：{Reactions.Title(gesture,id)}");
        }
        Touch(Character.Lanxi,.09f,.40f,Gesture.Wings);
        Touch(Character.Lanxi,.91f,.59f,Gesture.Tail);
        Touch(Character.Liuguang,.27f,.12f,Gesture.Wings);
        Touch(Character.Liuguang,.70f,.23f,Gesture.Horn);
        Touch(Character.Douya,.19f,.48f,Gesture.Cuddle);
        Touch(Character.Douya,.77f,.39f,Gesture.Toss);
        File.WriteAllBytes(file,JsonSerializer.SerializeToUtf8Bytes(new
        {
            Feet = feet, Seated = seated, Percent = 110, Fps = 90, Quiet = true, AutoUpdate = false
        }));
        using var recall = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var configure = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var tour = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var skins = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var pet = new Companion(recall,quit,configure,tour,skins,file);
        pet.Show();
        pet.OpenSettings(SettingsPage.Play);
        Application.DoEvents();
        var home = pet.Bounds;
        var settings = Application.OpenForms.OfType<SettingsWindow>().Single();
        var picker = (Button)settings.Controls.Find("Characters",true).Single();
        if (pet.Text != "白龙娘" || picker.Text != "星眠 · 白龙娘" || Preferences.Load(file).Original ||
            !picker.Parent!.ClientRectangle.Contains(picker.Bounds))
            throw new InvalidOperationException("默认角色或设置按钮的位置错误。");

        void Check(Character id, string name, string title)
        {
            Application.DoEvents();
            var saved = Preferences.Load(file);
            if (saved.Character != id || saved.FollowSkin != SkinTargets.None || saved.Feet != feet || saved.Seated != seated ||
                saved.Percent != 110 || saved.Fps != 90 || !saved.Quiet || saved.AutoUpdate)
                throw new InvalidOperationException($"切换到{name}时覆盖了桌宠偏好。");
            if (pet.Bounds != home || pet.Text != title || pet.OwnedForms.OfType<Scenery>().Any(s => s.Visible) ||
                settings.Text != title + "设置" || !settings.Controls["Play"]!.Visible ||
                picker.Text != $"{name} · {title}" || pet.Icon!.Handle != settings.Icon!.Handle)
                throw new InvalidOperationException($"切换到{name}后设置、动作和桌宠没有同步。");
            using var screenshot = new Bitmap(settings.Width,settings.Height);
            settings.DrawToBitmap(screenshot,new Rectangle(Point.Empty,screenshot.Size));
            screenshot.Save(Path.Combine(folder,id + ".png"),ImageFormat.Png);
            Console.WriteLine($"{name} · {title} saved at {home}, {saved.Fps} FPS");
        }

        pet.StartCircuit(journey:default(Journey));
        var path = pet.ActiveCircuit;
        int ride = Enumerable.Range(0,path.Duration/50).Select(i => 50*i).First(t => path.At(t).Leg == Leg.Ride);
        pet.AdvanceCircuit(ride,ride);
        pet.SetCharacter(Character.Lanxi);
        Check(Character.Lanxi,"澜汐","小鲸娘");
        new CharacterMenu().Inspect(settings,picker);
        skins.Set();
        if (!SpinWait.SpinUntil(() =>
        {
            Application.DoEvents();
            return Application.OpenForms.OfType<SkinSyncWindow>().Any();
        }, 2000)) throw new TimeoutException("皮肤快捷方式未打开面板。");
        var sync = Application.OpenForms.OfType<SkinSyncWindow>().Single();
        if (LayerPosition.IsPinned(pet)) throw new InvalidOperationException("同步面板激活时桌宠仍在最前。");
        pet.React(Gesture.Tail);
        pet.SetCharacter(Character.Liuguang);
        Check(Character.Liuguang,"琉光","小猫娘");
        if (sync.Controls.OfType<RadioButton>().Single(b => b.Checked).Name != "Liuguang")
            throw new InvalidOperationException("同步面板未跟随桌宠更换角色。");
        sync.Close();
        pet.OpenSettings();
        if (LayerPosition.IsPinned(pet)) throw new InvalidOperationException("回到设置页面时桌宠仍在最前。");
        pet.SetCharacter(Character.Douya);
        Check(Character.Douya,"豆芽","豆包");
        pet.ToggleVisible();
        pet.SetCharacter(Character.Bailong);
        if (pet.Visible) throw new InvalidOperationException("已隐藏的桌宠切换角色时应继续留在托盘。");
        Check(Character.Bailong,"星眠","白龙娘");
        settings.Close();
        pet.Close();
    }
}
