using BailongPet;
using System.Drawing.Imaging;

internal static partial class StationCheck
{
    internal static void Replies(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Control.CheckForIllegalCrossThreadCalls=true;
        Application.Idle+=Start;
        Application.Run();
        void Start(object? sender,EventArgs args)
        {
            Application.Idle-=Start;
            try { ExerciseReplies(folder); }
            finally { Application.ExitThread(); }
        }
    }

    private static void ExerciseReplies(string folder)
    {
        var prefs=new Preferences { AutoUpdate=false };
        string settings=Path.Combine(folder,"prefs-"+Guid.NewGuid().ToString("N"),"settings.json");
        using var paper=new StationPaper(prefs) { Effects=false };
        var inbox=new CloudInbox();
        using var window=new StationWindow(paper,prefs,new FocusSession(),inbox,_=>{},()=>{},inbox.Receive,
            ()=>{},FluentPalette.Theme(true));
        window.ReplyBookChanged+=()=>prefs.Save(settings);
        window.Show();
        Application.DoEvents();
        T Item<T>(string key) where T:Control=>(T)window.Controls.Find(key,true).Single();
        void Click(string name)
        {
            var button=Item<Button>(name);
            if (!button.Visible || !button.Enabled) throw new InvalidOperationException("Not available: "+name);
            button.PerformClick();
            Application.DoEvents();
        }
        void Shot(string name)=>Snapshot(window,Path.Combine(folder,name+".png"));
        void Write(Postcard front,StationReply letter,PrintKind kind,string path)
        {
            var job=window.PrintTo(front,path,kind,false,letter);
            var elapsed=System.Diagnostics.Stopwatch.StartNew();
            while (!job.IsCompleted && elapsed.ElapsedMilliseconds<25000)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
            Check(job.IsCompletedSuccessfully,"saved "+kind);
            using var file=new Bitmap(path);
            Check(file.Width==1600 && file.Height==(kind==PrintKind.Sheet ? 2480 : 1240),"image dimensions "+kind);
            try
            {
                PostcardFormat.Read(path);
                throw new InvalidOperationException("The keepsake included editor metadata.");
            }
            catch (InvalidDataException) { }
            if (kind!=PrintKind.Sheet) return;
            Check(Math.Abs(file.HorizontalResolution-300)<.1 && Math.Abs(file.VerticalResolution-300)<.1,
                "print resolution 300 DPI on both axes");
            using var back=ReplyPaper.Draw(letter,front.Date);
            using var photo=front.Render();
            for (int y=35;y<1240;y+=43)
            for (int x=11;x<1600;x+=37)
            {
                if (file.GetPixel(x,y+1240)!=photo.GetPixel(x,y) ||
                    file.GetPixel(1599-x,1239-y)!=back.GetPixel(x,y))
                    throw new InvalidOperationException($"Incorrect fold at {x}, {y}");
            }
            Check(true,"top half inverted and bottom half upright without scaling");
        }
        string caption="明天的车票，给你留在窗边。";
        Item<TextBox>("Caption").Text=caption;
        Click("FaceWink");
        var canvas=Item<StationCanvas>("Postcard");
        var editor=canvas.CaptureCard();
        long revision=paper.Revision;
        nint point=(int)(canvas.Width*.91f) | (int)(canvas.Height*.92f)<<16;
        SendMessageW(canvas.Handle,0x201,1,point);
        SendMessageW(canvas.Handle,0x202,0,point);
        Application.DoEvents();
        var surface=Item<ReplyCanvas>("Letter");
        Check(surface.Visible && !surface.FaceUp && surface.AccessibleName!.Contains("星眠"),"postmark opens author's reply");
        Shot("letter");
        Click("TurnLetter");
        Check(surface.FaceUp && surface.AccessibleDescription==caption,"turn to the user's photo");
        Shot("front");
        Click("TurnLetter");
        Check(!File.Exists(settings),"reading without bookmarking stores no preferences");
        var ids=new HashSet<int>();
        foreach (var letter in StationReply.All)
        {
            Check(ids.Add(letter.Id) && letter.Id==4*(int)letter.Place+(int)letter.Author,"stable number "+letter.Id);
            var lines=ReplyPaper.Wrap(letter.Text);
            if (lines.Length>4 || lines.Any(line=>line.Length>23 || "，。！？」".Contains(line[0])) ||
                string.Concat(lines)!=letter.Text) throw new InvalidDataException("Line wrapping: "+letter.Title);
            Click("Place"+letter.Place);
            Click("Writer"+letter.Author);
            Check(surface.AccessibleDescription==letter.Text,"reading "+letter.Title);
            var cover=letter.Front(editor);
            _=PostcardFormat.Describe(cover);
            Check(letter.Fits(cover) && (!letter.Fits(editor) ? cover.Message==letter.FrontLine :
                ReferenceEquals(cover,editor)),"correct photo choice");
            using var back=ReplyPaper.Draw(letter,cover.Date);
            back.Save(Path.Combine(folder,$"note-{letter.Id:00}.png"),ImageFormat.Png);
            Click("Favorite");
            if (letter.Id==4) Shot("starred");
            Click("TurnLetter");
            Check(surface.FaceUp && surface.AccessibleDescription==cover.Message,"turned "+letter.Title);
            surface.Refresh();
        }
        Check(ids.Count==16 && Preferences.Load(settings).ReplyMask==ushort.MaxValue,"all sixteen stars survive restart");
        Click("StarredBefore");
        Click("Starred0");
        Check(surface.AccessibleDescription==StationReply.All[12].Text,"paged shelf reopens a favorite");
        Click("Favorite");
        var restored=Preferences.Load(settings);
        Check(!restored.HasReply(12) && restored.HasReply(13),"removing a favorite only clears one bit");
        window.ReadReply(StationReply.Ticket);
        Click("Favorite");
        var ticketState=Preferences.Load(settings);
        Check(ticketState.TicketKept && ticketState.ReplyMask==restored.ReplyMask,"ticket bookmark independent of the book");
        Click("PlaceWinter");
        Click("Starred0");
        Check(surface.AccessibleDescription==StationReply.Ticket.Text,"reopen the saved ticket");
        Shot("ticket");
        Click("TurnLetter");
        Check(surface.AccessibleDescription==StationReply.Ticket.FrontLine && StationReply.Ticket.Front(editor).Actors.Length==4,
            "midnight photo has four friends and its own caption");
        Shot("midnight");
        Click("Favorite");
        Check(!Preferences.Load(settings).TicketKept,"return the ticket");
        string saved=File.ReadAllText(settings);
        Check(!saved.Contains("明天的车票") && !saved.Contains("星眠") && !saved.Contains("note-"),"no drafts in settings");
        var first=StationReply.All[0];
        Click("PlaceObservatory");
        Click("WriterBailong");
        Write(editor,first,PrintKind.Reply,Path.Combine(folder,"星眠的信.png"));
        Write(editor,first,PrintKind.Sheet,Path.Combine(folder,"星海折页.png"));
        Click("PhotoTab");
        Check(paper.Revision==revision && paper.Caption==caption && paper.Portraits().SequenceEqual(editor.Actors),
            "reading, paging, saving and starring keep the draft");
        window.Close();
    }
}
