using BailongPet;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class DeskFrameCheck
{
    [DllImport("user32.dll")] private static extern nint GetActiveWindow();
    [DllImport("user32.dll")] private static extern nint SendMessageW(nint h,int m,nint w,nint l);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint h,int index);

    private static void Check(bool condition,string note)
    {
        if (!condition) throw new InvalidOperationException(note);
        Console.WriteLine("OK "+note);
    }

    internal static void Train(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        using var art=new RailCarArt();
        Span<StationActor> cast=stackalloc StationActor[4];
        foreach (var full in new[]{false,true})
        foreach (int width in new[]{320,520,780,1260})
        {
            var size=RailCarArt.SizeFor(width);
            using var bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            RailCarArt.Board(cast,full);
            art.Draw(bitmap,cast,2.15,true,"118:59",.445f,false,.57);
            Check(bitmap.GetPixel(0,0).A==0 && bitmap.GetPixel(size.Width/2,size.Height/2).A==255,"alpha "+size);
            bitmap.Save(Path.Combine(folder,$"train-{width}-{(full ? "full" : "q")}.png"),ImageFormat.Png);
            var hit=new HashSet<Character>();
            for (int y=0;y<size.Height;y+=5)
            for (int x=0;x<size.Width;x+=5)
                if (art.Touch(new Point(x,y)) is { } point) hit.Add(point.id);
            Check(hit.Count==4,"touch four windows "+width);
            foreach (var (x,id) in new[]{(171,15),(413,5),(652,10),(891,0)})
                Check(art.LetterAt(new Point((x+26)*width/1500,310*width/1500))?.Id==id,"window to letter "+id);
        }
        using var owner=new Form();
        owner.Show();
        owner.Activate();
        var area=Screen.FromControl(owner).WorkingArea;
        using var paper=new StationPaper(new Preferences()) { Effects=true };
        var clock=new FocusSession();
        StationReply? opened=null;
        using var frame=new DeskFrame(paper,clock,area,()=>{},()=>{},letter=>opened=letter);
        frame.Sync(true,false,false);
        var photo=frame.Size;
        frame.SwitchView(true);
        Application.DoEvents();
        Check(frame.Train && frame.Animated && area.Contains(frame.Bounds),"switch to train");
        int trainWidth=frame.Width;
        foreach (var (x,id) in new[]{(171,15),(413,5),(652,10),(891,0),(1140,StationReply.Ticket.Id)})
        {
            nint p=(x+26)*frame.Width/1500 | (310*frame.Width/1500)<<16;
            SendMessageW(frame.Handle,0x201,1,p);
            SendMessageW(frame.Handle,0x202,0,p);
            SendMessageW(frame.Handle,0x203,1,p);
            SendMessageW(frame.Handle,0x202,0,p);
            Check(opened?.Id==id && !frame.Capture,"double click "+id);
        }
        clock.Start("不会出现在车上");
        clock.PauseOrResume();
        Check(!frame.Animated && frame.Clock,"frozen when paused");
        clock.PauseOrResume();
        frame.Sync(true,true,false);
        Check(!frame.Animated,"quiet train");
        frame.Sync(false,false,false);
        Check(!frame.Visible && !frame.Animated,"hidden train");
        frame.Sync(true,false,false);
        Check(frame.Visible && frame.Animated && frame.Width==trainWidth,"show again");
        frame.SwitchView(false);
        Check(frame.Size==photo && !frame.Train && GetActiveWindow()!=frame.Handle,"original size, no activation");
        frame.Close();
    }

    internal static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        using var owner = new Form { Text="Frame isolation", Size=new Size(500,320) };
        owner.Show();
        owner.Activate();
        Application.DoEvents();
        var before = GetActiveWindow();
        using var paper = new StationPaper(new Preferences()) { Effects=true };
        var focus = new FocusSession();
        int opened=0;
        var area=Screen.FromControl(owner).WorkingArea;
        using var frame = new DeskFrame(paper,focus,area,() => opened++,() => {});
        frame.Sync(true,false,false);
        Application.DoEvents();
        Check(frame.Visible && frame.Animated && area.Contains(frame.Bounds),"visible and contained");
        Check(before == GetActiveWindow() && GetActiveWindow()!=frame.Handle,"no activation");
        int style=GetWindowLongW(frame.Handle,-20);
        Check((style & 0x80088)==0x80088,"layered, tool window, topmost");
        int w=frame.Width;
        SendMessageW(frame.Handle,0x020A,120<<16,0);
        Check(frame.Width>w && area.Contains(frame.Bounds),"wheel grows frame");
        for (int i=0;i<21;i++) SendMessageW(frame.Handle,0x020A,-120<<16,0);
        Check(frame.Width==frame.LogicalToDeviceUnits(180),"minimum size");
        var old=frame.Location;
        static nint At(int x,int y) => x | (y << 16);
        SendMessageW(frame.Handle,0x0201,1,At(21,21));
        SendMessageW(frame.Handle,0x0200,1,At(119,75));
        SendMessageW(frame.Handle,0x0202,0,At(21,21));
        Check(frame.Location!=old && !frame.Capture && area.Contains(frame.Bounds),"drag and drop");
        SendMessageW(frame.Handle,0x0203,1,At(21,21));
        SendMessageW(frame.Handle,0x0202,0,At(21,21));
        Check(opened==1,"double click opens editor");
        focus.Start("模拟任务");
        frame.Sync(true,true,false);
        Check(!frame.Animated,"quiet mode");
        paper.ToggleGroup();
        paper.Travel(StationBackdrop.Winter);
        frame.RefreshScene();
        frame.Sync(false,false,true);
        Check(!frame.Visible && !frame.Animated,"hidden with companion");
        frame.Sync(true,false,true);
        Check(frame.Visible && frame.Animated && frame.Location!=old,"restore placement and timer");
        focus.PauseOrResume();
        paper.Effects=false;
        frame.RefreshScene();
        Check(!frame.Animated,"pause motion");
        frame.Close();
        focus.Stop();
        Check(frame.IsDisposed,"closed, focus detached");

        using var art=new DeskFrameArt();
        foreach (int width in new[] { 180,270,300,450,540,1080 })
        {
            var s=DeskFrameArt.SizeFor(width);
            using var shot=new Bitmap(s.Width,s.Height,PixelFormat.Format32bppPArgb);
            foreach (var t in new[] { 0d, .00001, .0002, .001, .006, .01, .099, .999, .99999, 1 })
            {
                using var status=FocusRibbon.RenderRibbon(96,"25:00",t,false);
                art.Draw(shot,paper.Scene,paper.Portraits(),0,false,"25:00",t,false);
            }
        }
        Check(true,"subpixel sweeps at focus start and finish");
        foreach (var scene in Enum.GetValues<StationBackdrop>())
        {
            paper.Travel(scene);
            bool group = scene is StationBackdrop.Seaside or StationBackdrop.Winter;
            if (group != paper.Together) paper.ToggleGroup();
            paper.Original = scene==StationBackdrop.Maple;
            using var image=new Bitmap(546,DeskFrameArt.SizeFor(546).Height,PixelFormat.Format32bppPArgb);
            string time=scene switch
            {
                StationBackdrop.Observatory => "23:46",
                StationBackdrop.Seaside => "119:23",
                _ => "08:25"
            };
            art.Draw(image,scene,paper.Portraits(),2.45,true,scene==StationBackdrop.Maple ? null : time,
                group ? .45 : null,scene==StationBackdrop.Winter);
            Check(image.GetPixel(0,0).A==0 && image.GetPixel(45,45).A==255,"alpha "+scene);
            var visible=new HashSet<Character>();
            for (int y=2;y<image.Height;y+=6)
                for (int x=2;x<image.Width;x+=6)
                    if (art.Touch(new Point(x,y)) is { } hit) visible.Add(hit.id);
            Check(visible.SetEquals(paper.Cast),"hit all characters "+scene);
            image.Save(Path.Combine(folder,$"frame-{scene}.png"),ImageFormat.Png);
        }
    }
}
