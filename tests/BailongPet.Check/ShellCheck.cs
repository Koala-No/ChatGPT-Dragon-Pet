using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BailongPet;

internal static class ShellCheck
{
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint hwnd, int index);
    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(Point position);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent,nint after,string name,nint title);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out RECT box);
    [DllImport("user32.dll")] private static extern bool EndMenu();
    [DllImport("user32.dll")] private static extern bool PrintWindow(nint hwnd,nint dc,uint flags);
    private struct RECT { public int left,top,right,bottom; }

    private static void Popup(Companion pet, string folder)
    {
        using var monitor = new System.Windows.Forms.Timer { Interval=320 };
        bool captured = false;
        monitor.Tick += (_,_) =>
        {
            monitor.Stop();
            try
            {
                nint popup = 0;
                while ((popup=FindWindowEx(0,popup,"#32768",0))!=0)
                {
                    GetWindowThreadProcessId(popup,out uint pid);
                    if (pid != Environment.ProcessId) continue;
                    GetWindowRect(popup,out var area);
                    using var bitmap = new Bitmap(area.right-area.left,area.bottom-area.top,PixelFormat.Format24bppRgb);
                    using (var graphics=Graphics.FromImage(bitmap))
                    {
                        var dc=graphics.GetHdc();
                        captured=PrintWindow(popup,dc,2);
                        graphics.ReleaseHdc(dc);
                    }
                    bitmap.Save(Path.Combine(folder,"menu-print.png"),ImageFormat.Png);
                    using (var g=Graphics.FromImage(bitmap)) g.CopyFromScreen(area.left,area.top,0,0,bitmap.Size);
                    bitmap.Save(Path.Combine(folder,"menu.png"),ImageFormat.Png);
                    break;
                }
            }
            finally { EndMenu(); }
        };
        monitor.Start();
        pet.ShowMenu(new Point(pet.Left,pet.Top));
        Expect(captured,"USER32 menu created on the pet thread");
    }

    private static void Expect(bool value, string name)
    {
        if (!value) throw new InvalidOperationException(name);
        Console.WriteLine("OK " + name);
    }

    public static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        ShellPopup.UseSystemColors();
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "check-profile.json");
        using var recall = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var configure = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var tour = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var skins = new EventWaitHandle(false, EventResetMode.AutoReset);
        var screen = Screen.PrimaryScreen!;
        var area = screen.WorkingArea;
        int x = area.Right - area.Width / 4;
        new Preferences { Percent = 200, Quiet = false, Wander = true, AutoUpdate = false, Feet = new Point(x, area.Bottom - 120) }.Save(path);
        using (var pet = new Companion(recall, quit, configure, tour, skins, path))
        {
            pet.Show();
            Application.DoEvents();
            var perch = Perch.On(screen, pet.DeviceDpi);
            Console.WriteLine($"Display {screen.Bounds}, work {area}, dpi={pet.DeviceDpi}, sprite={pet.Size}");
            int petFlags = GetWindowLong(pet.Handle, -20);
            Expect(!pet.ShowInTaskbar && (petFlags & 0xC0080) == 0x80080, "pet is a layered tool window");
            Expect(perch.Available && !perch.Catches(pet.Bounds.Location) &&
                !new Perch(screen.Bounds, screen.Bounds, pet.DeviceDpi).Catches(new Point(x,screen.Bounds.Bottom)),
                "only a reserved lower edge catches the pet");
            pet.Top = area.Bottom - pet.Height - 8;
            pet.Drop();
            var saved = Preferences.Load(path);
            var hem = pet.OwnedForms.OfType<Hem>().Single();
            Expect(saved.Seated && saved.Feet == new Point(x,area.Bottom) && pet.Bottom == area.Bottom,
                "drop near the taskbar seats and saves the pet");
            int flags = GetWindowLong(hem.Handle,-20);
            Expect(hem.Visible && hem.Top == pet.Bottom && hem.Bottom <= screen.Bounds.Bottom &&
                (flags & 0x080C00A0) == 0x080800A0 && !hem.ShowInTaskbar, "hem aligned, no activation, no taskbar button");
            Expect(WindowFromPoint(new Point(x - pet.Width / 25, hem.Top + hem.Height / 2)) != hem.Handle,
                "shoe area passes mouse input through");
            Popup(pet,folder);
            pet.OpenSettings();
            var settings = Application.OpenForms.OfType<SettingsWindow>().Single();
            Expect(!LayerPosition.IsPinned(pet), "opening settings lowers the pet before activation");
            // Keep unrelated desktop windows outside the exported sample.
            settings.TopMost = true;
            using(var shown=new System.Windows.Forms.Timer { Interval=300 })
            {
                shown.Tick+=(_,_)=>shown.Stop();
                shown.Start();
                while(shown.Enabled) { Application.DoEvents(); Thread.Yield(); }
            }
            Expect(settings.Visible && settings.ShowInTaskbar && settings.Owner == null &&
                (GetWindowLong(settings.Handle,-20) & 0x80) == 0, "settings has an independent taskbar entry");
            using (var preview = new Bitmap(settings.Width, settings.Height))
            {
                settings.DrawToBitmap(preview, new Rectangle(Point.Empty, settings.Size));
                preview.Save(Path.Combine(folder,"settings-print.png"),ImageFormat.Png);
                using var actual=new Bitmap(settings.Width-22,settings.Height-12,PixelFormat.Format24bppRgb);
                using (var g=Graphics.FromImage(actual)) g.CopyFromScreen(settings.Left+11,settings.Top+1,0,0,actual.Size);
                actual.Save(Path.Combine(folder,"settings.png"),ImageFormat.Png);
            }
            var rates=settings.Controls.Find("Frames",true).Single().Controls.OfType<RadioButton>().ToArray();
            Expect(rates.Select(r=>int.Parse(r.Text)).SequenceEqual(Preferences.Rates) &&
                rates.Single(r=>r.Checked).Text=="60","all frame rate settings and default value");
            rates[^1].PerformClick();
            Expect(Preferences.Load(path).Fps==120 && rates[^1].Checked,"rate changes persist");
            var options = settings.Controls.Find("Startup",true).Single().Controls.OfType<RadioButton>().ToArray();
            Expect(options.Length == 4 && options.Count(i=>i.Checked)==1, "four startup choices with a single selection");
            foreach (var tab in new[] { SettingsPage.Play, SettingsPage.Usage, SettingsPage.Updates, SettingsPage.About })
            {
                pet.OpenSettings(tab);
                settings.Refresh();
                Application.DoEvents();
                var page = settings.Controls[tab.ToString()]!;
                Expect(page.Visible && page.Controls.Cast<Control>().All(c=>page.ClientRectangle.Contains(c.Bounds)),
                    $"{tab} visible with controls in bounds");
                using var shot = new Bitmap(settings.ClientSize.Width,settings.ClientSize.Height,PixelFormat.Format24bppRgb);
                using (var g=Graphics.FromImage(shot))
                {
                    var offset=settings.PointToScreen(Point.Empty);
                    g.CopyFromScreen(offset.X,offset.Y,0,0,shot.Size);
                }
                shot.Save(Path.Combine(folder,tab.ToString().ToLowerInvariant()+".png"),ImageFormat.Png);
                if (tab == SettingsPage.Updates)
                    Expect(page.Controls.Find("Repository",true).Length == 0 &&
                        page.Controls.OfType<Panel>().Single().Controls.OfType<Button>().Any(b => b.Text == "检查更新" && b.Visible),
                        "manual release check is ready without configuration");
            }
            Expect(!saved.ShowCodex && !saved.ShowDeepSeek && !pet.OwnedForms.OfType<UsageBadge>().Any(),
                "optional usage providers and desktop bubble start inactive");
            settings.WindowState = FormWindowState.Minimized;
            pet.OpenSettings();
            Expect(Application.OpenForms.OfType<SettingsWindow>().Single() == settings &&
                settings.WindowState == FormWindowState.Normal, "opening settings again restores the same window");
            settings.Close();
            Expect(settings.IsDisposed && pet.Visible && LayerPosition.IsPinned(pet) && hem.Visible &&
                !Application.OpenForms.OfType<Form>().Any(f => f.Visible && f.ShowInTaskbar), "closing settings leaves only tool windows");
            pet.Close();
        }
        using var restored = new Companion(recall, quit, configure, tour, skins, path);
        restored.Show();
        Application.DoEvents();
        Expect(restored.OwnedForms.OfType<Hem>().Single().Visible && restored.Bottom == area.Bottom,
            "restart restores the saved perch");
        restored.Top -= 140;
        restored.Drop();
        Expect(!Preferences.Load(path).Seated && restored.Bottom == area.Bottom - 140 &&
            !restored.OwnedForms.OfType<Hem>().Single().Visible, "dragging up restores standing");
        var size = restored.Size;
        restored.Close();
        Preview(folder, size, screen.Bounds.Bottom - area.Bottom);
    }

    private static void Preview(string folder, Size size, int depth)
    {
        using var layer = new Layer();
        using var pose = new Bitmap(size.Width, size.Height + Layer.Overhang(size.Width,depth), PixelFormat.Format32bppPArgb);
        Cel[] frames = [Cel.Neutral, new(0,1), new(0,2), new(3,1), new(3,2), Cel.Look(5)];
        int w = size.Width * 2 / 3, h = size.Height * 3 / 4 + depth;
        using var board = new Bitmap(w * 3, h * 2);
        using var g = Graphics.FromImage(board);
        using var bar = new SolidBrush(Color.FromArgb(30,28,38));
        g.Clear(Color.FromArgb(74,69,91));
        for (int i = 0; i < frames.Length; i++)
        {
            layer.Render(frames[i].AtTaskbar(), pose, size.Height);
            int x = (i%3)*w, y = (i/3+1)*h-depth;
            g.FillRectangle(bar,x,y,w,depth);
            g.DrawImageUnscaled(pose,x-(pose.Width-w)/2,y-size.Height);
            if (i==0) pose.Save(Path.Combine(folder,"sit.png"),ImageFormat.Png);
        }
        board.Save(Path.Combine(folder,"seated-frames.png"),ImageFormat.Png);
    }
}
