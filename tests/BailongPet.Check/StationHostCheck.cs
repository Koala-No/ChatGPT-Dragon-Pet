using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using BailongPet;

// Run on an isolated Windows desktop. The pet keeps a real one-minute
// deadline while the station editor is closed.
internal static class StationHostCheck
{
    [DllImport("user32.dll")] private static extern bool PrintWindow(nint window,nint dc,uint flags);

    private static void Check(bool ok,string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        Console.WriteLine("OK " + name);
    }

    private static void Wait(Func<bool> ready,string name,int milliseconds=6000)
    {
        var elapsed=Stopwatch.StartNew();
        do
        {
            Application.DoEvents();
            if (ready()) return;
            if (elapsed.ElapsedMilliseconds >= milliseconds) throw new TimeoutException(name);
            Thread.Sleep(12);
        } while (true);
    }

    private static T? Window<T>() where T : Form => Application.OpenForms.OfType<T>().SingleOrDefault();

    private static void Save(Form form,string path)
    {
        form.Refresh();
        Application.DoEvents();
        using var image=new Bitmap(form.ClientSize.Width,form.ClientSize.Height,PixelFormat.Format24bppRgb);
        using (var graphics=Graphics.FromImage(image))
        {
            var dc=graphics.GetHdc();
            try
            {
                if (!PrintWindow(form.Handle,dc,3)) throw new InvalidOperationException("Cannot print the test window.");
            }
            finally { graphics.ReleaseHdc(dc); }
        }
        image.Save(path,ImageFormat.Png);
    }

    internal static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        ShellPopup.UseSystemColors();
        Control.CheckForIllegalCrossThreadCalls=true;
        Application.Idle+=ExerciseHost;
        Application.Run();

        void ExerciseHost(object? sender, EventArgs args)
        {
            Application.Idle-=ExerciseHost;
            try { Review(folder); }
            finally { Application.ExitThread(); }
        }
    }

    private static void Review(string folder)
    {
        string channel="host-"+Guid.NewGuid().ToString("N");
        string profile=Path.Combine(folder,channel,"settings.json");
        var area=Screen.PrimaryScreen!.WorkingArea;
        Console.WriteLine("Initial work area "+area);
        new Preferences
        {
            Character=Character.Lanxi, Original=true, Scene=StationBackdrop.Seaside,
            Feet=new Point(area.Left+area.Width/2,area.Top+area.Height*2/3),
            Percent=110, Fps=30, ShowCodex=false, ShowDeepSeek=false, ShowAntigravity=false, ShowBadge=false,
            AutoUpdate=false, HideInFullScreen=false, Quiet=false, Follow=false, AutoTour=false,
            Wander=false, Flowers=false, AlwaysOnTop=true, FollowSkin=SkinTargets.None
        }.Save(profile);
        byte[] baseline=File.ReadAllBytes(profile);
        EventWaitHandle Signal(string name) => new(false,EventResetMode.AutoReset,@"Local\BailongPet.Check."+channel+"."+name);
        using var recall=Signal("Show");
        using var exit=Signal("Quit");
        using var configure=Signal("Settings");
        using var tour=Signal("Tour");
        using var skins=Signal("Skins");
        using var xiaoyun=Signal("Xiaoyun");
        using var xiaoxing=Signal("Xiaoxing");
        using var station=Signal("Station");
        using var inbox=Signal("Inbox");

        Companion Launch()
        {
            var pet=new Companion(recall,exit,configure,tour,skins,profile,xiaoyun,xiaoxing,station,inbox);
            pet.Shown+=(_,_)=>pet.ListenForLetters(channel);
            pet.Show();
            Wait(()=>pet.Visible,"desktop pet did not appear");
            Console.WriteLine("Pet bounds "+pet.Bounds);
            pet.LocationChanged+=(_,_)=>Console.WriteLine("Pet moved to "+pet.Bounds+" on "+Screen.PrimaryScreen!.WorkingArea);
            return pet;
        }
        void Send(string status,string title,string id)
        {
            var receipt=Task.Run(()=>CloudPipe.Send(["--notify",status,title,"--id",id],channel));
            Wait(()=>receipt.IsCompleted,"pipe did not acknowledge "+id);
            if (receipt.GetAwaiter().GetResult()!=0) throw new InvalidDataException("Rejected "+id);
        }
        StationWindow Editor() => Window<StationWindow>() ?? throw new InvalidOperationException("Missing station");
        T Find<T>(string name) where T:Control => (T)Editor().Controls.Find(name,true).Single();
        void Open(EventWaitHandle command,string target)
        {
            command.Set();
            Wait(()=>Window<StationWindow>() is { Visible:true } && Find<Control>(target).Visible,
                "missing page "+target);
        }
        void Click(string name)
        {
            var key=Find<Button>(name);
            if (!key.Visible || !key.Enabled) throw new InvalidOperationException("Cannot click "+name);
            key.PerformClick();
            Application.DoEvents();
        }
        void CloseEditor()
        {
            var instance=Editor();
            instance.Close();
            Wait(()=>instance.IsDisposed && Window<StationWindow>()==null,"station survived close");
        }
        string Subject(int i) => Find<Control>("Letter"+i).AccessibleName ?? "";
        bool Visible<T>() where T:Form => Window<T>() is { Visible:true };
        void Quit(Companion pet)
        {
            exit.Set();
            Wait(()=>pet.IsDisposed,"quit signal ignored",25000);
            Check(Application.OpenForms.Count==0,"all editor, indicator, frame and pet windows released");
            if (!File.ReadAllBytes(profile).SequenceEqual(baseline))
            {
                File.WriteAllBytes(profile+".initial",baseline);
                throw new InvalidOperationException("Preferences changed on exit. Compare "+profile+" with its .initial copy.");
            }
            Console.WriteLine("OK temporary activity left desktop preferences unchanged");
        }

        const string task="读完最后两页";
        using (var pet=Launch())
        {
            var home=pet.Bounds;
            Open(station,"PhotoTools");
            Check(!LayerPosition.IsPinned(pet) && !Visible<UsageBadge>(),"editor above pet, quota overlays inactive");
            Click("Frame");
            Wait(Visible<DeskFrame>,"desk frame did not open");
            var frame=Window<DeskFrame>()!;
            var frameHome=frame.Bounds;
            Click("FocusTab");
            Click("Minutes15");
            for (int i=0;i<14;i++) Click("Less");
            Check(!Find<Button>("Less").Enabled && Find<Control>("Dial").AccessibleName?.Contains("01:00")==true,
                "one-minute focus selected using the controls");
            Find<TextBox>("FocusName").Text=task;
            var elapsed=Stopwatch.StartNew();
            Click("StartFocus");
            Wait(Visible<FocusRibbon>,"no countdown above the pet");
            var ribbon=Window<FocusRibbon>()!;
            Click("StartFocus");
            elapsed.Stop();
            Check(ribbon.AccessibleName?.Contains("暂停")==true && Find<TextBox>("FocusName").ReadOnly,
                "pause reaches ribbon and locks task name");
            CloseEditor();
            Check(frame.Visible && ribbon.Visible && LayerPosition.IsPinned(pet),"editor close keeps the frame and countdown");
            Open(station,"FocusTools");
            Check(Find<Button>("StartFocus").Text=="继续专注" && Find<TextBox>("FocusName").Text==task,
                "reopening station restores paused task");
            elapsed.Start();
            Click("StartFocus");
            CloseEditor();
            Send("done","校验图集","images");
            Send("done","校验图集","images");
            Send("done","本地构建","build");
            Send("failed","本地构建","build");
            Send("question","要继续训练吗？","train");
            for (int n=1;n<=4;n++) Send("done","导出场景 "+n,"export-"+n);
            Check(!Visible<CloudMessenger>() && ribbon.Visible && !Visible<StationWindow>(),
                "no early greeting for a burst of notifications");

            pet.ToggleVisible();
            Check(!pet.Visible && !frame.Visible && !ribbon.Visible && !Visible<CloudMessenger>(),
                "hiding the pet conceals all station overlays");
            recall.Set();
            Wait(()=>pet.Visible && frame.Visible && ribbon.Visible,"recall did not restore frame or focus");
            Check(pet.Bounds==home && frame.Bounds==frameHome,"recall preserves placement");
            string? previous=ribbon.AccessibleName;
            Wait(()=>ribbon.AccessibleName!=previous,"clock stopped with the station closed");
            Console.WriteLine("Countdown with no editor: "+ribbon.AccessibleName);
            Wait(()=>
            {
                if (Visible<StationWindow>() || !frame.Visible || !pet.Visible)
                    throw new InvalidOperationException("A letter changed window visibility");
                if (!Visible<CloudMessenger>()) return false;
                if (ribbon.Visible) throw new InvalidOperationException("Mail appeared before the timer finished");
                return true;
            },"real focus timer failed to deliver the accumulated mail",75000);
            elapsed.Stop();
            Console.WriteLine($"Time in focus: {elapsed.Elapsed.TotalSeconds:F2}s");
            var cloud=Window<CloudMessenger>()!;
            Check(elapsed.Elapsed>=TimeSpan.FromMinutes(1) && cloud.Owner==pet && cloud.AccessibleName?.Contains("8 封")==true &&
                cloud.AccessibleName.Contains("等你回答"),"one cloud for seven distinct tasks and one completed session");
            Open(inbox,"InboxTools");
            Wait(()=>Find<Button>("FindUnread").Text.Contains("3 封") && cloud.Visible &&
                cloud.AccessibleName?.Contains("3 封")==true,"opening the first page should only read five letters");
            Check(Subject(0).Contains("等你回答，要继续训练吗？") && Subject(1).Contains("出错了，本地构建") &&
                Subject(2).Contains("已完成，"+task+" · 1 分钟"),"priority, replacement by id and completion receipt");
            Save(Editor(),Path.Combine(folder,"host-first-page.png"));
            Click("FindUnread");
            Check(!cloud.Visible && !Find<Button>("FindUnread").Visible && !Find<Button>("Next").Enabled &&
                Find<Button>("Previous").Enabled && Subject(2).Contains("校验图集"),
                "jumping to unread page clears the badge and preserves oldest letter");
            Save(Editor(),Path.Combine(folder,"host-last-page.png"));
            Click("Previous");
            Click("Return2");
            var stamped=Find<StationCanvas>("Postcard").CaptureCard();
            Check(stamped.Memory?.Minutes==1 && !stamped.Message.Contains(task),
                "real completion letter stamps one minute without including task details");
            Click("InboxTab");
            Click("Next");
            Click("ClearDone");
            Check(Find<Control>("Letter1").Visible && !Find<Control>("Letter2").Visible &&
                !Find<Button>("Next").Visible && Subject(1).Contains("本地构建"),
                "clearing all done items from the last page retains the two pending tasks");
            Click("FocusTab");
            Check(Find<Button>("StartFocus").Text=="再来一次" &&
                Find<Control>("FocusTools").Controls.OfType<Label>().Any(x=>x.Text.Contains("已完成 1 次") && x.Text.Contains("1 分")),
                "session finishes exactly once");
            Save(Editor(),Path.Combine(folder,"host-finished.png"));
            CloseEditor();
            Send("failed","本地构建","build");
            Send("done","训练已结束","train");
            Wait(()=>cloud.Visible && cloud.AccessibleName?.Contains("1 封")==true,
                "only a changed task should be unread again");
            Open(inbox,"InboxTools");
            Wait(()=>!cloud.Visible,"active mailbox did not mark replacement as read");
            Check(Subject(0).Contains("本地构建") && Subject(1).Contains("训练已结束"),
                "resolved question moves below errors");
            Find<TextBox>("Note").Text="回到第三章";
            CloseEditor();
            Open(inbox,"InboxTools");
            Check(Find<TextBox>("Note").Text=="回到第三章","reopening the editor preserves the current note");
            Click("PhotoTab");
            var editor=Editor();
            string output=Path.Combine(folder,"one-minute.png");
            var job=editor.PrintTo(Find<StationCanvas>("Postcard").CaptureCard(),output,PrintKind.Motion);
            Check(!job.IsCompleted && Find<Button>("Motion").Text=="取消","animated export starts asynchronously");
            pet.Close();
            Check(!pet.IsDisposed && !editor.IsDisposed,"quit while printing postpones host disposal");
            Quit(pet);
            Check(job.IsCompletedSuccessfully && PostcardFormat.Read(output).Memory?.Minutes==1,
                "a repeated exit request finishes the animated print before teardown");
            Check(frame.IsDisposed && ribbon.IsDisposed && cloud.IsDisposed,"owned surfaces disposed on exit");
        }

        using (var client=new NamedPipeClientStream(".",CloudPipe.Name(channel),PipeDirection.InOut))
        {
            try { client.Connect(150); }
            catch (TimeoutException) { /* Expected after the last listener has been disposed. */ }
            Check(!client.IsConnected,"closed listener no longer accepts letters");
        }
        using (var restored=Launch())
        {
            Open(inbox,"InboxTools");
            Check(Find<Button>("Example").Visible && Find<TextBox>("Note").Text.Length==0 &&
                !Visible<CloudMessenger>() && !Visible<DeskFrame>(),"new companion instance has no prior mail or note");
            Click("FocusTab");
            Check(Find<TextBox>("FocusName").Text.Length==0 && Find<Button>("StartFocus").Text=="开始专注",
                "task names and timers stay in memory");
            CloseEditor();
            Send("done","重启后收信","restart");
            Wait(Visible<CloudMessenger>,"listener did not reopen on same channel");
            Open(station,"PhotoTools");
            Click("FocusTab");
            Click("StartFocus");
            Wait(()=>Visible<FocusRibbon>() && !Visible<CloudMessenger>(),"new focus did not silence unread mail");
            CloseEditor();
            var running=Window<FocusRibbon>()!;
            Quit(restored);
            Check(running.IsDisposed,"quitting during an active countdown releases its ribbon");
        }
    }
}
