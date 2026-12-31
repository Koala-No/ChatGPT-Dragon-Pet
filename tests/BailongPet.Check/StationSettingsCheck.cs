using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BailongPet;

// Run either build on a private desktop. The settings window talks to
// the real companion, frame and inbox, with an isolated profile and signals.
internal static class StationSettingsCheck
{
    [DllImport("user32.dll")] private static extern bool PrintWindow(nint hwnd,nint dc,uint flags);

    internal static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        ShellPopup.UseSystemColors();
        Control.CheckForIllegalCrossThreadCalls=true;
        Application.Idle+=Start;
        Application.Run();

        void Start(object? sender,EventArgs e)
        {
            Application.Idle-=Start;
            try { Review(folder); }
            finally { Application.ExitThread(); }
        }
    }

    private static void Check(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine("OK "+message);
    }

    private static void Wait(Func<bool> ready,string message)
    {
        var clock=Stopwatch.StartNew();
        do
        {
            Application.DoEvents();
            if (ready()) return;
            if (clock.ElapsedMilliseconds>=6000) throw new TimeoutException(message);
            Thread.Sleep(12);
        } while (true);
    }

    private static T? Window<T>() where T:Form => Application.OpenForms.OfType<T>().SingleOrDefault();

    private static void Review(string folder)
    {
        var area=Screen.PrimaryScreen!.WorkingArea;
        string path=Path.Combine(folder,"settings-"+Guid.NewGuid().ToString("N"),"settings.json");
        new Preferences
        {
            Feet=new Point(area.Left+area.Width/2,area.Top+area.Height*2/3),
            Character=Character.Bailong, Original=false, Fps=30, Follow=false, AutoTour=false, Wander=false,
            Quiet=false, HideInFullScreen=false,
            ShowCodex=false, ShowDeepSeek=false, ShowAntigravity=false, AutoUpdate=false, FollowSkin=SkinTargets.None
        }.Save(path);
        Preferences Saved() => Preferences.Load(path);
        using var recall=new EventWaitHandle(false,EventResetMode.AutoReset);
        using var exit=new EventWaitHandle(false,EventResetMode.AutoReset);
        using var configure=new EventWaitHandle(false,EventResetMode.AutoReset);
        using var tour=new EventWaitHandle(false,EventResetMode.AutoReset);
        using var skins=new EventWaitHandle(false,EventResetMode.AutoReset);
        using var pet=new Companion(recall,exit,configure,tour,skins,path);
        pet.Show();
        Wait(()=>pet.Visible,"Pet not shown");
        pet.OpenSettings();
        Wait(()=>Window<SettingsWindow>() is { Visible:true },"Settings not shown");
        var settings=Window<SettingsWindow>()!;
        Console.WriteLine($"Settings {settings.DeviceDpi} DPI {settings.ClientSize}");

        T Find<T>(string name) where T:Control => (T)settings.Controls.Find(name,true).Single();
        Panel Page(SettingsPage page)
        {
            settings.Navigate(page);
            var panel=Find<Panel>(page.ToString());
            Wait(()=>panel.Visible,"Cannot open settings page "+page);
            return panel;
        }
        void Save(string name,Form? source=null)
        {
            var form=source??settings;
            form.Refresh();
            Application.DoEvents();
            using var image=new Bitmap(form.ClientSize.Width,form.ClientSize.Height,PixelFormat.Format24bppRgb);
            using (var g=Graphics.FromImage(image))
            {
                var dc=g.GetHdc();
                try
                {
                    if (!PrintWindow(form.Handle,dc,3)) throw new InvalidOperationException("Cannot capture "+name);
                }
                finally { g.ReleaseHdc(dc); }
            }
            image.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        }
        void Click(string name)
        {
            var button=Find<Button>(name);
            if (!button.CanSelect) throw new InvalidOperationException("Unavailable button "+name);
            button.PerformClick();
            Application.DoEvents();
        }
        CheckBox Toggle(Panel panel,string label) =>
            panel.Controls.OfType<CheckBox>().Single(row=>row.AccessibleName==label);
        void Change(CheckBox row)
        {
            if (!row.CanSelect) throw new InvalidOperationException("Unavailable toggle "+row.Text);
            bool before=row.Checked;
            row.AccessibilityObject.DoDefaultAction();
            Wait(()=>row.Checked!=before,"Toggle did not change "+row.Text);
        }
        bool trial=BailongPet.Program.Preview;
        SettingsPage[] sections=trial
            ? [SettingsPage.General,SettingsPage.Play,SettingsPage.Frame,SettingsPage.Delivery,SettingsPage.About]
            : [SettingsPage.General,SettingsPage.Play,SettingsPage.Usage,SettingsPage.Updates,SettingsPage.About,
                SettingsPage.Frame,SettingsPage.Delivery];
        Check(new[]{"Usage","Updates","Startup"}.All(name=>settings.Controls.Find(name,true).Length==(trial ? 0 : 1)),
            "Providers, updates and startup only in desktop edition");
        if (!trial)
        {
            // Inspect only. Never click a startup choice or request online data.
            var starts=Find<Panel>("Startup").Controls.OfType<RadioButton>().ToArray();
            Check(starts.Length==4 && starts.All(b=>b.Enabled) && starts.Count(b=>b.Checked)==1,"Four enabled startup choices");
        }
        var rail=Find<Panel>("Navigation");
        var tabs=rail.Controls.OfType<RadioButton>().OrderBy(b=>b.TabIndex).ToArray();
        Check(tabs.Length==sections.Length && tabs.All(t=>t.CanSelect && rail.ClientRectangle.Contains(t.Bounds)) &&
            !tabs.Any(t=>tabs.Any(b=>b!=t && t.Bounds.IntersectsWith(b.Bounds))),"Non-overlapping navigation tabs");
        // Dispatch directly to this form. No synthetic input reaches other windows.
        var shortcut=typeof(SettingsWindow).GetMethod("ProcessCmdKey",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        for (int i=0;i<sections.Length;i++)
        {
            var key=Keys.Control|(Keys)((int)Keys.D1+i);
            bool handled=(bool)shortcut.Invoke(settings,[new Message(),key])!;
            Application.DoEvents();
            var panel=Find<Panel>(sections[i].ToString());
            Check(handled && panel.Visible && tabs[i].Checked &&
                panel.Controls.Cast<Control>().All(c=>!c.Visible || panel.ClientRectangle.Contains(c.Bounds)),
                "Shortcut and layout "+sections[i]);
            Save(sections[i].ToString());
        }
        Page(trial ? SettingsPage.General : SettingsPage.Frame);
        var homes=Find<Panel>("StationHome").Controls.OfType<RadioButton>().OrderBy(item=>item.TabIndex).ToArray();
        Check(homes.Length==4 && homes[0].Checked && homes.All(item=>item.CanSelect),"Four station home choices");
        foreach (var page in Enum.GetValues<StationPage>())
        {
            var choice=homes[(int)page];
            choice.PerformClick();
            Check(choice.Checked && Saved().Home==page,"Home saved for "+page);
        }
        Click("Station");
        Wait(()=>Window<StationWindow>()?.Controls.Find("RepliesTools",true).Single().Visible==true,"Home did not open replies");
        Window<StationWindow>()!.Close();
        Wait(()=>Window<StationWindow>()==null,"Station did not close");
        homes[0].PerformClick();
        Page(SettingsPage.General);
        foreach (var profile in CharacterProfile.All)
        {
            pet.SetCharacter(profile.Id);
            Check(Saved().Character==profile.Id && Find<Control>("PhotoChoice").AccessibleDescription?.Contains(profile.Name)==true,
                "Preview follows "+profile.Name);
            Save("General-"+profile.Id);
        }
        pet.SetCharacter(Character.Bailong);
        if (trial)
        {
            var preview=Find<Panel>("General").Controls.OfType<Button>().Single(b=>b.Text==SkinSyncWindow.Caption);
            preview.PerformClick();
            Wait(()=>Window<SkinSyncWindow>() is { Visible:true },"Appearance preview not shown");
            var appearance=Window<SkinSyncWindow>()!;
            Control Choice(string name) => appearance.Controls.Find(name,true).Single();
            var adopt=(Button)Choice("ApplyDesktop");
            var picker=Find<Control>("Characters");
            Check(!adopt.Enabled && new[]{"Codex","DeepSeek","Antigravity","Doubao","ApplySync"}
                .All(name=>Choice(name) is { Visible:false, Enabled:false }),"Preview has no external skin actions");
            ((RadioButton)Choice(nameof(Character.Lanxi))).PerformClick();
            ((RadioButton)Choice("Original")).PerformClick();
            Check(adopt.Enabled && Saved() is { Character:Character.Bailong, Original:false } &&
                Choice("PreviewScene").AccessibleName?.Contains("原画比例")==true,"Appearance stays local until applied");
            Save("Appearance-preview",appearance);
            adopt.PerformClick();
            Check(!adopt.Enabled && Saved() is { Character:Character.Lanxi, Original:true, FollowSkin:SkinTargets.None } &&
                picker.AccessibleDescription?.Contains("原画比例")==true &&
                Find<Control>("PhotoChoice").AccessibleDescription?.Contains(Saved().Profile.Name)==true,
                "Applying a portrait updates the pet, settings and frame preview");
            Save("Appearance-applied",appearance);
            Save("General-applied");
            ((RadioButton)Choice(nameof(Character.Bailong))).PerformClick();
            ((RadioButton)Choice("Chibi")).PerformClick();
            adopt.PerformClick();
            Check(!adopt.Enabled && Saved() is { Character:Character.Bailong, Original:false, FollowSkin:SkinTargets.None } &&
                picker.AccessibleDescription?.Contains("Q 版")==true,"Restored original companion and proportions");
            appearance.Close();
        }

        var frame=Page(SettingsPage.Frame);
        var clock=Toggle(frame,"时钟与倒计时");
        var pin=Toggle(frame,"相框置顶");
        var effects=Toggle(frame,"画面动效");
        var close=Find<Button>("CloseFrame");
        var photo=Find<Control>("PhotoChoice");
        var train=Find<Control>("TrainChoice");
        static bool Selected(Control tile) => tile.AccessibilityObject.State.HasFlag(AccessibleStates.Checked);
        Check(!close.Enabled && !clock.Enabled && !pin.Enabled && !Selected(photo) && !Selected(train),"No frame selected initially");
        photo.AccessibilityObject.DoDefaultAction();
        Wait(()=>Window<DeskFrame>() is { Visible:true,Train:false },"Photo frame not shown");
        var view=Window<DeskFrame>()!;
        Check(Selected(photo) && !Selected(train) && close.Enabled && clock.Checked==view.Clock && pin.Checked==view.Pinned,
            "Photo selection and frame controls reflect the live frame");
        Save("Frame-photo");
        Change(clock);
        Change(pin);
        Check(!view.Clock && !view.Pinned,"Clock and pin disabled on the frame");
        train.AccessibilityObject.DoDefaultAction();
        Wait(()=>view.Train && Selected(train) && !Selected(photo),"Train choice not applied");
        Check(Window<DeskFrame>()==view && !view.Clock && !view.Pinned,"Switching view keeps frame identity and options");
        Change(clock);
        Change(pin);
        Check(view.Clock && view.Pinned,"Clock and pin restored on the train");
        if (!effects.Checked) Change(effects);
        Check(view.Animated,"Live train animates");
        Change(effects);
        Check(!view.Animated,"Animation stops from settings");
        Change(effects);
        Check(view.Animated,"Animation resumes from settings");
        Save("Frame-train");
        Click("CloseFrame");
        Wait(()=>view.IsDisposed && Window<DeskFrame>()==null,"Train did not close");
        Check(!close.Enabled && !clock.Enabled && !pin.Enabled && !Selected(train),"Frame controls reset after close");

        var mail=Page(SettingsPage.Delivery);
        var badge=Toggle(mail,"显示小云");
        var greeting=Toggle(mail,"打个招呼");
        Change(greeting);
        Check(Saved().MuteMail,"Greeting preference saved");
        Click("TrialDelivery");
        Wait(()=>Window<CloudMessenger>() is { Visible:true },"Test letter did not summon the messenger");
        Save("Delivery-new");
        Change(badge);
        Check(Saved().HideMail && Window<CloudMessenger>() is not { Visible:true },"Hiding the messenger leaves the letter unread");
        Change(badge);
        Change(greeting);
        Check(!Saved().HideMail && !Saved().MuteMail && Window<CloudMessenger>() is { Visible:true },
            "Unread indicator and greeting preference restored");
        Click("ReadInbox");
        Wait(()=>Window<StationWindow>()?.Controls.Find("Letter0",true).Single().AccessibleName?.Contains("测试信")==true,
            "Test letter missing from the real inbox");
        Check(Window<StationWindow>()!.Controls.Find("InboxTools",true).Single().Visible,"Delivery opens the real inbox");
        Window<StationWindow>()!.Close();
        // The trial letter is still in the inbox. Fill the remaining slots with
        // ordinary mail and make sure a second sample cannot evict a real one.
        var sample=Find<Button>("TrialDelivery");
        for (int i=1;i<CloudInbox.Capacity;i++)
            pet.ReceiveLetter(new CloudLetter($"mail-{i}",$"本机来信 {i}",LetterState.Done,DateTimeOffset.Now,0));
        Check(!sample.Enabled,"Trial delivery disabled at inbox capacity");
        Save("Delivery-full");
        Click("ReadInbox");
        var inbox=Window<StationWindow>()!;
        ((Button)inbox.Controls.Find("Remove0",true).Single()).PerformClick();
        Check(sample.Enabled,"Removing one letter restores trial delivery");
        inbox.Close();
        settings.Close();
        pet.Close();
        Wait(()=>pet.IsDisposed && Application.OpenForms.Count==0,"Settings left a live window");
        Check(Saved() is { Home:StationPage.Photo, FollowSkin:SkinTargets.None, AutoUpdate:false },
            "Local settings persisted with external services off");
    }
}
