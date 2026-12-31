using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BailongPet;

internal static partial class StationCheck
{
    [DllImport("user32.dll")]
    private static extern bool PrintWindow(nint window,nint dc,uint flags);

    [DllImport("user32.dll")]
    private static extern nint SendMessageW(nint window,int msg,nint flags,nint position);

    private static void Drag(StationCanvas canvas,float from,float to,float y)
    {
        canvas.Refresh();
        var picture=Postcard.Picture(canvas.Width);
        nint At(float x) => (picture.X+(int)(picture.Width*x)) | (picture.Y+(int)(picture.Height*y))<<16;
        SendMessageW(canvas.Handle,0x0201,1,At(from));
        for (int i=1;i<=5;i++)
        {
            SendMessageW(canvas.Handle,0x0200,1,At(from+(to-from)*i/5));
            canvas.Update();
        }
        SendMessageW(canvas.Handle,0x0202,0,At(to));
        Application.DoEvents();
    }

    private sealed class ManualClock : TimeProvider
    {
        private long ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => ticks;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026,12,31,23,58,59,TimeSpan.Zero).AddTicks(ticks);
        internal void Advance(TimeSpan duration) => ticks += duration.Ticks;
    }

    private static void Check(bool ok,string text)
    {
        if (!ok) throw new InvalidOperationException(text);
        Console.WriteLine("OK "+text);
    }

    internal static void Run(string folder)
    {
        foreach (var action in new Action<FocusSession>[] { s=>s.Tick(),s=>s.PauseOrResume(),s=>s.Stop() })
        {
            var clock=new ManualClock();
            var session=new FocusSession(clock);
            session.Prepare(1);
            session.Start("");
            clock.Advance(TimeSpan.FromSeconds(62));
            action(session);
            Check(session.LastStamp?.Date==new DateOnly(2026,12,31) && session.Completed==1,
                "a late callback does not move the stamp into the new year");
        }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        ShellPopup.UseSystemColors();
        Control.CheckForIllegalCrossThreadCalls=true;
        // File operations return to the window's dispatcher. A sequence of
        // DoEvents calls without a main loop loses that synchronization context.
        Application.Idle+=ReviewWindows;
        Application.Run();
        void ReviewWindows(object? sender,EventArgs args)
        {
            Application.Idle-=ReviewWindows;
            try { foreach (bool dark in new[] { true, false }) Review(folder,dark); }
            finally { Application.ExitThread(); }
        }
    }

    private static void Snapshot(StationWindow station,string path)
    {
        station.Refresh();
        Application.DoEvents();
        using var shot=new Bitmap(station.ClientSize.Width,station.ClientSize.Height,PixelFormat.Format24bppRgb);
        using var g=Graphics.FromImage(shot);
        nint dc=g.GetHdc();
        try
        {
            if (!PrintWindow(station.Handle,dc,3)) throw new InvalidOperationException("PrintWindow");
        }
        finally { g.ReleaseHdc(dc); }
        shot.Save(path,ImageFormat.Png);
    }

    internal static void Layouts(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var prefs=new Preferences { AutoUpdate=false,Scene=StationBackdrop.Maple };
        using var paper=new StationPaper(prefs);
        var inbox=new CloudInbox();
        var focus=new FocusSession();
        paper.ToggleGroup();
        for (int i=0;i<12;i++)
            inbox.Receive(new CloudLetter("job"+i,$"小云的来信 {i+1} · 这是一条用来测长度的消息",
                (LetterState)(i%3),DateTimeOffset.Now,0));
        using var station=new StationWindow(paper,prefs,focus,inbox,_=>{},() => {},
            inbox.Receive,() => {},FluentPalette.Theme(true));
        inbox.Changed+=station.RefreshLetters;
        focus.Changed+=station.RefreshClock;
        station.Show();
        Application.DoEvents();
        var content=(Panel)station.Controls.Find("Content",true).Single();
        var header=station.Controls.Find("Header",true).Single();
        foreach (var (w,h) in new[] {(1080,672),(940,610),(919,628),(908,616),(893,621),
            (790,545),(640,390),(530,320),(380,582),(1280,860)})
        {
            var area=new Rectangle(Point.Empty,station.LogicalToDeviceUnits(new Size(w,h)));
            station.FitDisplay(area,true);
            Application.DoEvents();
            Check(area.Contains(station.Bounds),$"window fits in {w}x{h} DIPs");
            foreach (var page in Enum.GetValues<StationPage>())
            {
                station.Navigate(page);
                Application.DoEvents();
                if (content.HorizontalScroll.Visible || content.AutoScrollPosition!=Point.Empty)
                    throw new InvalidOperationException($"Unexpected offset {w}x{h} {page}, {content.AutoScrollPosition} {content.ClientSize} {content.DisplayRectangle}");
                var visible=header.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
                foreach (var a in visible)
                {
                    if (!header.ClientRectangle.Contains(a.Bounds))
                        throw new InvalidOperationException($"Outside header {w}x{h}: {a.Name}");
                    foreach (var b in visible)
                        if (a!=b && a.Bounds.IntersectsWith(b.Bounds))
                            throw new InvalidOperationException($"Header overlap {w}x{h}: {a.Name} and {b.Name}");
                }
                void InView(params string[] names)
                {
                    foreach (string id in names)
                    {
                        var item=content.Controls.Find(id,true).Single();
                        var bounds=content.RectangleToClient(item.RectangleToScreen(item.ClientRectangle));
                        if (!item.Visible || !content.ClientRectangle.Contains(bounds))
                            throw new InvalidOperationException($"{w}x{h} {page}: {id} clipped at {bounds}");
                    }
                }
                void SaveButtons()
                {
                    if (page==StationPage.Photo) InView("Save","Motion","Clean");
                    if (page==StationPage.Replies) InView("SaveReply","SaveSheet");
                }
                if (page==StationPage.Focus) InView("Dial","Minutes15","Minutes60","StartFocus","StopFocus");
                if (page is StationPage.Photo or StationPage.Replies)
                {
                    InView(page==StationPage.Photo ? "Postcard" : "Letter");
                    foreach (var scene in Enum.GetValues<StationBackdrop>()) InView("Place"+scene);
                    if (w==380)
                        foreach (var profile in CharacterProfile.All)
                            InView((page==StationPage.Photo ? "Actor" : "Writer")+profile.Id);
                    if (w>=790) SaveButtons();
                }
                string name=Path.Combine(folder,$"{w}-{page}");
                Snapshot(station,name+".png");
                content.AutoScrollPosition=new Point(1024,2048);
                Application.DoEvents();
                if (w<790) SaveButtons();
                if (content.VerticalScroll.Visible) Snapshot(station,name+"-end.png");
                if (header.Top!=0) throw new InvalidOperationException("Header scrolled away");
            }
        }
        station.Navigate(StationPage.Photo);
        station.FitDisplay(new Rectangle(Point.Empty,station.LogicalToDeviceUnits(new Size(530,340))),true);
        inbox.MarkRead(0,inbox.Letters.Count);
        for (int i=0;i<5;i++) inbox.Receive(new CloudLetter("fresh"+i,$"小窗口来信 {i+1}",
            LetterState.Question,DateTimeOffset.Now,0));
        station.Navigate(StationPage.Inbox);
        Application.DoEvents();
        Check(inbox.Unread is >0 and <5 && !inbox.IsUnread("fresh4") && inbox.IsUnread("fresh0"),
            "offscreen letters remain unread on short displays");
        int before=inbox.Unread;
        var find=(Button)station.Controls.Find("FindUnread",true).Single();
        find.PerformClick();
        Application.DoEvents();
        Check(inbox.Unread<before && content.AutoScrollPosition.Y<0,"jump down to a hidden letter");
        var sheet=station.Controls.Find("Mailbox",true).Single();
        content.AutoScrollPosition=new Point(0,Math.Max(0,sheet.Height-content.ClientSize.Height));
        Application.DoEvents();
        Check(!inbox.IsUnread("fresh0"),"scrolling to the final letter marks it as read");
        station.Close();
        Console.WriteLine("OK station layouts, tabs and scrolling");
    }

    private static void Review(string folder,bool dark)
    {
        var time=new ManualClock();
        var focus=new FocusSession(time);
        var prefs=new Preferences { AutoUpdate=false };
        var inbox=new CloudInbox();
        using var paper=new StationPaper(prefs);
        void Apply(SkinProfile skin)
        {
            prefs.Character=skin.Character!.Value;
            prefs.Original=skin.Original;
        }
        using var station=new StationWindow(paper,prefs,focus,inbox,Apply,() => {},
            inbox.Receive,() => prefs.Scene=paper.Scene,FluentPalette.Theme(dark));
        focus.Changed+=station.RefreshClock;
        inbox.Changed+=station.RefreshLetters;
        station.Show();
        Application.DoEvents();
        Console.WriteLine($"DPI {station.DeviceDpi}, {station.ClientSize}");
        string suffix=dark ? "dark" : "light";

        T ControlByName<T>(string name) where T: Control => (T)station.Controls.Find(name,true).Single();

        void Click(string name)
        {
            var key=ControlByName<Button>(name);
            if (!key.Visible || !key.Enabled) throw new InvalidOperationException($"Disabled or hidden {name}");
            key.PerformClick();
            Application.DoEvents();
        }

        void Shot(string name) => Snapshot(station,Path.Combine(folder,$"{name}-{suffix}.png"));
        void LoadPrint(string path)
        {
            if (SynchronizationContext.Current is not WindowsFormsSynchronizationContext)
                throw new InvalidOperationException("Review requires the same dispatcher as the real editor");
            var load=station.LoadPhoto(path);
            var elapsed=System.Diagnostics.Stopwatch.StartNew();
            while (!load.IsCompleted && elapsed.ElapsedMilliseconds<12000)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
            Check(load.IsCompleted,"opening a print returns to the editor");
            load.GetAwaiter().GetResult();
            Application.DoEvents();
        }

        var canvas=ControlByName<StationCanvas>("Postcard");
        Shot("photo");
        if (paper.Effects) Click("Effects");
        Click("NextLine");
        Click("Undo");
        Check(ControlByName<Button>("Redo").Enabled,"undoing an inscription enables redo");
        Click("Cloud");
        Check(!ControlByName<Button>("Redo").Enabled && !paper.CanRedo,
            "tapping the sky synchronizes the visible history controls");
        Check(canvas.CaptureCard().Wish is { } tap && canvas.CaptureCard().Light>tap.At,
            "a paused scene captures a still spark");
        Shot("wish");
        paper.TapSky(null);
        Click("Effects");
        Drag(canvas,.50f,.655f,.54f);
        Check(canvas.CaptureCard().Actors[0].Offset>.14f,"drag a single sitter along the sill");
        Shot("slide");
        Drag(canvas,.655f,.50f,.54f);
        Check(canvas.CaptureCard().Actors[0].Offset==0,"single sitter snaps back to center");
        if (dark)
        {
            canvas.CaptureCard().Save(Path.Combine(folder,"星海邮局.png"),false);
            using var print=new Bitmap(Path.Combine(folder,"星海邮局.png"));
            Check(print.Size==new Size(1600,1240),"postcard print size");
        }
        Click("Group");
        Click("Cloud");
        Click("PlaceSeaside");
        Check(canvas.CaptureCard().Wish==null,"weather does not follow a scene change");
        Click("FaceWink");
        Check(paper.Cast.Count==4 && prefs.Scene==StationBackdrop.Seaside && paper.Pose==Gesture.Wink,
            "four people, independent pose, scene applied");
        Shot("group");
        Drag(canvas,.1775f,.83f,.62f);
        Check(paper.Cast[^1]==Character.Bailong && paper.Pose==Gesture.Wink,"drag reorders photo with expression intact");
        Shot("swap");
        Click("Undo");
        Check(paper.Cast[0]==Character.Bailong && paper.Pose==Gesture.Wink,"a drag is one undo step");
        Click("Redo");
        Check(paper.Cast[^1]==Character.Bailong,"redo restores all seats");
        string previous=Path.Combine(folder,"合影-"+suffix+".png");
        if (dark)
        {
            var original=canvas.CaptureCard() with { Wish=new SkyTouch(.24f,.31f,-.9) };
            original.Save(previous,false);
        }
        Drag(canvas,.8225f,.18f,.62f);
        Check(paper.Cast[0]==Character.Bailong,"drag back to first seat");
        Click("ActorLiuguang");
        Check(paper.Cast.Count==4 && paper.Lead==Character.Liuguang,"portrait changes selection without removing anyone");
        Click("GuestDouya");
        Click("GuestLanxi");
        Click("Original");
        Click("PlaceMaple");
        Click("FaceCuddle");
        Check(paper.Cast.Count==2 && !prefs.Original,"two seats, preview leaves desktop unchanged");
        Shot("pair");
        Click("Group");
        Click("ActorDouya");
        Click("PlaceWinter");
        Click("Apply");
        Check(prefs.Character==Character.Douya && prefs.Original,"explicitly adopt preview");
        Shot("original");
        var message=ControlByName<TextBox>("Caption");
        message.Text="积雪落在窗台上，像一封还没拆开的信。";
        Click("PlaceObservatory");
        Check(canvas.CaptureCard().Message==message.Text,"custom inscription survives scene changes");
        Click("NextLine");
        Check(paper.Caption==message.Text && paper.Inscription==null,"return to automatic caption");
        Click("Undo");
        Check(message.Text=="积雪落在窗台上，像一封还没拆开的信。","undo can recover the handwritten caption");
        Click("Redo");
        if (dark)
        {
            using var clean=canvas.CaptureCard().Render(true);
            Check(clean.Size==new Size(1536,1024),"borderless image at source resolution");
            string utf16="长长的寄语";
            Check(StationWindow.FirstLine("\udc01\ud802\udc02A\ud802",5)==" \ud802\udc02A",
                "caption keeps pairs intact and excludes isolated surrogates");
            message.Text=utf16;
            message.AppendText("分几次输入。");
            Click("Undo");
            Check(paper.Inscription==null,"typing a sentence is one edit");
            var editor=canvas.CaptureCard();
            LoadPrint(previous);
            var read=canvas.CaptureCard();
            Check(read.Scene==StationBackdrop.Seaside && read.Actors.Length==4 &&
                read.Actors[3].Expression==Cel.Expression(Gesture.Wink) && read.Wish.HasValue &&
                prefs is { Character:Character.Douya,Original:true },"reopen photo without changing pet");
            Shot("reopened");
            Click("Undo");
            Check(paper.Scene==editor.Scene && editor.Actors.SequenceEqual(paper.Portraits()) &&
                paper.Caption==editor.Message && prefs.Scene==editor.Scene,"undo import restores draft and selected place");
            string flat=Path.Combine(folder,"plain.png");
            clean.Save(flat,ImageFormat.Png);
            LoadPrint(flat);
            Check(paper.Caption==editor.Message && paper.CanRedo,"a plain PNG leaves draft and history intact");
            Check(StationWindow.ExampleCommand(@"D:\Koa's folder\云上小站.exe")
                .Contains(@"'D:\Koa''s folder\云上小站.exe'"),"PowerShell example quotes apostrophes");
        }

        Click("FocusTab");
        Shot("focus");
        Click("Minutes15");
        Click("More");
        Click("Less");
        ControlByName<TextBox>("FocusName").Text="把最后两页读完\t";
        Click("StartFocus");
        Check(focus.TaskName=="把最后两页读完","one-line pasted task");
        time.Advance(TimeSpan.FromMilliseconds(999));
        Check(focus.NextTickMilliseconds<=25,"early timer tick corrects itself at next boundary");
        time.Advance(TimeSpan.FromMilliseconds(400001));
        station.RefreshClock();
        Check(focus.Display=="08:19" && focus.Active,"monotonic active time");
        Shot("running");
        Click("StartFocus");
        time.Advance(TimeSpan.FromHours(1));
        Check(focus.Display=="08:19" && focus.State==FocusState.Paused,"pause holds deadline");
        Click("StartFocus");
        var pause=ControlByName<Button>("StartFocus");
        pause.Focus();
        SendMessageW(pause.Handle,0x100,(int)Keys.Space,1);
        time.Advance(TimeSpan.FromSeconds(500));
        focus.Tick();
        focus.Tick();
        SendMessageW(pause.Handle,0x101,(int)Keys.Space,1);
        Check(focus.State==FocusState.Finished,"holding the pause key across zero does not start a new session");
        Check(!focus.Active && focus.Completed==1 && focus.TotalMinutes==15,"one completion after a delayed tick");
        Shot("finished");
        string draft=paper.Caption;
        Click("StopFocus");
        var memory=canvas.CaptureCard();
        Check(memory.Memory?.Minutes==15 && memory.Message==draft &&
            !memory.Message.Contains(focus.TaskName,StringComparison.Ordinal),
            "focus stamp retains caption and excludes the task");
        Shot("stamped");
        if (dark)
        {
            string receipt=Path.Combine(folder,"十五分钟.png");
            memory.Save(receipt,false);
            LoadPrint(receipt);
            Check(paper.Stamp==memory.Memory && focus.Completed==1 && paper.FocusDraft.StartsWith("把最后两页读完"),
                "importing a stamp never credits a new focus session");
        }
        Click("Unstamp");
        Check(canvas.CaptureCard().Memory==null && paper.Caption==draft,"remove stamp without losing inscription");

        Click("InboxTab");
        Shot("empty");
        Click("Example");
        Check(inbox.Letters.Count==1,"trial letter");
        inbox.Receive(new CloudLetter("stamp","昨天的专注 · 25 分钟",LetterState.Done,DateTimeOffset.Now,0)
            { Stamp=new FocusStamp(25,new DateOnly(2026,12,30)) });
        Click("Return0");
        Check(canvas.CaptureCard().Date==new DateOnly(2026,12,30) && paper.Stamp?.Minutes==25,
            "stamp from inbox uses the completion date");
        Click("InboxTab");
        ControlByName<TextBox>("Note").Text="回到第三章，给图 7 补上单位";
        inbox.Receive(new CloudLetter("1","实验组 B · 结果导出",LetterState.Failed,DateTimeOffset.Now,0));
        inbox.Receive(new CloudLetter("2","要继续下一轮训练吗？",LetterState.Question,DateTimeOffset.Now,0));
        Shot("inbox");
        for (int i=0;i<9;i++)
            inbox.Receive(new CloudLetter("job"+i,"模拟构建 "+i,LetterState.Done,DateTimeOffset.Now,0));
        Click("Next");
        Click("ClearDone");
        Check(inbox.Letters.Count==2 && !ControlByName<Button>("Next").Visible,"bulk clear leaves pending jobs");
        Click("Remove0");
        Check(inbox.Letters.Single().Id=="1","row action rebinds by id after clear");
        Click("Pick");
        Click("Pick");
        Check(paper.Bookmark==null && paper.Note.Length>0,"selection cancellation preserves the note");
        Click("PhotoTab");
        if (dark)
        {
            string before=paper.Caption;
            string output=Path.Combine(folder,"before-edit.png");
            var job=station.PrintTo(canvas.CaptureCard(),output,PrintKind.Motion);
            bool exiting=false;
            Check(station.CloseWhenPrinted(()=>exiting=true),"request quit during print");
            message.Text="窗台上还留了一张新稿。";
            var wait=System.Diagnostics.Stopwatch.StartNew();
            while (!job.IsCompleted && wait.ElapsedMilliseconds<20000)
            {
                Application.DoEvents();
                Thread.Sleep(8);
            }
            Check(job.IsCompletedSuccessfully && !exiting && !station.IsDisposed &&
                paper.Caption==message.Text && paper.Caption!=before && PostcardFormat.Read(output).Message==before,
                "saving a prior composition leaves later changes open");
        }
        station.Close();
    }
}
