using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using BailongPet;

internal static class ActivityCheck
{
    public static void Run(string mode,string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Directory.CreateDirectory(folder);
        if (mode=="--pace")
        {
            using var clock = new ClockProbe();
            clock.Run();
            return;
        }
        using var layer = new Layer();
        if (mode=="--profile") { Bench(layer); return; }
        ReactionsAt(layer,folder);
        Bloom(layer,folder);
    }

    private sealed class ClockProbe : NativeWindow, IDisposable
    {
        private readonly AutoResetEvent resume = new(false);
        private readonly FramePacer pacer;
        private readonly Stopwatch clock = new();
        private readonly ApplicationContext context = new();
        private int index,frames;
        private bool paused;
        public ClockProbe()
        {
            CreateHandle(new CreateParams { Parent = -3 });
            pacer = new FramePacer(Preferences.Rates[0], resume);
        }
        public void Run()
        {
            clock.Start();
            pacer.Start(Handle);
            Application.Run(context);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg != FramePacer.MessageId) { base.WndProc(ref m); return; }
            if (m.WParam == 1)
            {
                if (frames>1) throw new InvalidOperationException("idle timer still active");
                Console.WriteLine($"Hidden window: {frames} queued frames, wake signal received.");
                context.ExitThread();
                return;
            }
            pacer.Acknowledge();
            frames++;
            double seconds=clock.Elapsed.TotalSeconds;
            if (paused || seconds < 1.03) return;
            var target=Preferences.Rates[index];
            Console.WriteLine($"{target}: {frames/seconds:F2} messages/s");
            if (Math.Abs(frames/seconds - target)>target*.09) throw new InvalidOperationException("Timer cadence");
            frames=0;
            if (++index == Preferences.Rates.Length)
            {
                paused=true;
                pacer.Rate=0;
                _ = Task.Delay(320).ContinueWith(_=>resume.Set());
            }
            else pacer.Rate=Preferences.Rates[index];
            clock.Restart();
        }
        public void Dispose()
        {
            pacer.Dispose();
            resume.Dispose();
            context.Dispose();
            DestroyHandle();
        }
    }

    private static void Bench(Layer layer)
    {
        using var sprite = new Bitmap(576,624,PixelFormat.Format32bppPArgb);
        int count=ClimbCycle.Steps(904,624);
        Cel Sample(int t,bool down)
        {
            var (_,cycle)=ClimbCycle.Sample(down?0:904,down?904:0,624,(t%120)/120d*2/count);
            return Cel.Climb(down?Wall.Left:Wall.Right,cycle);
        }
        var timer=Stopwatch.StartNew();
        void Measure(string name,int n,Func<int,Cel> pose)
        {
            var times = new double[n];
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<n;i++)
            {
                var cel=pose(i);
                timer.Restart();
                layer.Render(cel,sprite);
                times[i]=timer.Elapsed.TotalMilliseconds;
            }
            long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
            var cold=times[0];
            Array.Sort(times,1,n-1);
            Console.WriteLine($"{name}: cold {cold:F1} ms, warm mean {times.Skip(1).Average():F2}, p95 {times[(int)(n*.95)]:F2} ms, {allocated/n} managed B/frame");
        }
        Measure("climbing",120,t=>Sample(t,false));
        Measure("descending",48,t=>Sample(t*2,true));
        Measure("walking",12,t=>Cel.Walk(Wall.Right,t%4));
        Measure("reaction",12,t=>Cel.Expression((Gesture)(t%4)));
        Measure("eye tracking",16,Cel.Look);
        var area = new Rectangle(0,0,2560,1528);
        var pet = new Rectangle(980,904,576,624);
        using var flowers = new FlowerTrail(new Random(1));
        flowers.Settle(area,pet,Wall.None,0);
        using var strip = new Bitmap(2560,132,PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(strip);
        graphics.SmoothingMode=SmoothingMode.AntiAlias;
        void Decor(string name, Action<int> draw)
        {
            int n=36;
            long start=GC.GetAllocatedBytesForCurrentThread();
            timer.Restart();
            for(int i=0;i<n;i++)
            {
                graphics.Clear(Color.Transparent);
                draw(i);
            }
            Console.WriteLine($"{name}: {timer.Elapsed.TotalMilliseconds/n:F2} ms, {(GC.GetAllocatedBytesForCurrentThread()-start)/n} managed B/frame");
        }
        Decor("garden",i=>flowers.Draw(graphics,2000+i*40));
        Decor("zipline",i=>Zipline.Draw(graphics,area,new Rectangle(60*i,20,576,624)));
        Console.WriteLine($"Private {Process.GetCurrentProcess().PrivateMemorySize64/1e6:F1} MB");
        using var screen=new ClimbProbe();
        screen.Run();
    }

    private sealed class ClimbProbe : PetSurface
    {
        private readonly Layer layer=new();
        private readonly FramePacer pacer=new(120);
        private readonly Stopwatch clock=new();
        private int frames;
        public void Run()
        {
            Bounds=new Rectangle(SystemInformation.VirtualScreen.Left-640,0,576,624);
            Show();
            PaintClimb(0);
            clock.Start();
            pacer.Start(Handle);
            Application.Run();
            pacer.Dispose();
            layer.Dispose();
        }
        private void PaintClimb(double elapsed)
        {
            var (y,cycle)=ClimbCycle.Sample(904,0,624,elapsed/5000);
            layer.Draw(this,Cel.Climb(Wall.Right,cycle),destination:new Point(Left,y));
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg!=FramePacer.MessageId) { base.WndProc(ref m); return; }
            pacer.Acknowledge();
            double t=clock.Elapsed.TotalMilliseconds;
            if(t>=2050)
            {
                pacer.Stop();
                Console.WriteLine($"120 FPS climb at 576x624 (offscreen layered window): {frames*1000/t:F1} presents/s");
                Application.ExitThread();
                return;
            }
            PaintClimb(t);
            frames++;
        }
    }

    private static void ReactionsAt(Layer layer,string folder)
    {
        var baseSize=new Size(576,624);
        void Hit(Cel pose, int x, int y, Gesture gesture)
        {
            var found = Reactions.Hit(new Point(x,y),baseSize,pose,72);
            if (found!=gesture) throw new InvalidOperationException($"{pose} at {x},{y}: {found} instead of {gesture}");
        }
        var front=Cel.Neutral;
        Hit(front,193,125,Gesture.Horn);
        Hit(front,293,177,Gesture.Pat);
        Hit(front,247,270,Gesture.Wink);
        Hit(front,365,213,Gesture.Ear);
        Hit(front,325,297,Gesture.Pout);
        Hit(front,382,323,Gesture.Toss);
        Hit(front,255,343,Gesture.Wave);
        Hit(front,431,423,Gesture.Wings);
        Hit(front,407,512,Gesture.Tail);
        Hit(front,315,499,Gesture.Yawn);
        Hit(front,261,586,Gesture.Stretch);
        Hit(front.AtTaskbar(),385,449,Gesture.Toss);
        Hit(front.AtTaskbar(Wall.Right),324,411,Gesture.Toss);
        Hit(front.AtTaskbar(Wall.Left),252,411,Gesture.Toss);
        Hit(Cel.Walk(Wall.Left,0),145,341,Gesture.Toss);
        Hit(Cel.Walk(Wall.Right,0),431,341,Gesture.Toss);
        Hit(Cel.Ride(Wall.Left,false),447,171,Gesture.Toss);
        Hit(Cel.Climb(Wall.Left,new ClimbCycle(50,0,0,true)),280,171,Gesture.Toss);
        Hit(Cel.Climb(Wall.Right,new ClimbCycle(50,0,0,true)),296,171,Gesture.Toss);
        if (Reactions.Hit(new Point(385,436),baseSize,front.AtTaskbar(),24)!=Gesture.Toss)
            throw new InvalidOperationException("thin taskbar hit zone");
        Console.WriteLine("Touch map from on-screen coordinates, including both corners, OK");
        var motion = new Motion();
        motion.React(Gesture.Toss,0);
        if(motion.Step(80).pose!=Cel.Expression(Gesture.Toss) || motion.Step(500).pose!=Cel.Expression(Gesture.Cuddle)
            || motion.Step(1900).pose!=Cel.Neutral || motion.Busy) throw new InvalidOperationException("Reaction timeline");
        using var board = new Bitmap(4*240,4*260);
        using var g = Graphics.FromImage(board);
        g.Clear(Color.FromArgb(55,53,70));
        for(int i=0;i<16;i++)
        {
            var frame = Cel.Expression((Gesture)i);
            if (i>=4) frame=frame.AtTaskbar(i<8 ? Wall.None : i<12 ? Wall.Left : Wall.Right);
            int depth = frame.OnEdge ? Layer.Overhang(240,30,frame.Side) : 0;
            using var sprite = new Bitmap(240,260+depth,PixelFormat.Format32bppPArgb);
            layer.Render(frame,sprite,260);
            int x=i%4*240, y=i/4*260;
            if (frame.OnEdge) g.FillRectangle(Brushes.Black,x,y+230,240,30);
            g.DrawImageUnscaled(sprite,x,y-(frame.OnEdge?30:0));
        }
        board.Save(Path.Combine(folder,"动作差分.png"),ImageFormat.Png);
    }

    private static void Bloom(Layer layer,string folder)
    {
        using var stage = new Bitmap(1240,380);
        using var g = Graphics.FromImage(stage);
        g.Clear(Color.FromArgb(55,53,70));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var area=new Rectangle(0,0,1240,340);
        g.FillRectangle(Brushes.Black,0,340,1240,40);
        using var bed=new FlowerTrail(new Random(98));
        foreach (var wall in new [] { Wall.Left, Wall.None, Wall.Right })
        {
            int x = wall switch { Wall.Left=>0, Wall.None=>440, _=>880 };
            var pet = new Rectangle(x,-50,360,390);
            using var sprite=new Bitmap(360,390+Layer.Overhang(360,40,wall),PixelFormat.Format32bppPArgb);
            layer.Render(Cel.Neutral.AtTaskbar(wall),sprite,390);
            g.DrawImageUnscaled(sprite,pet.Location);
            bed.Settle(area,pet,wall,0);
        }
        int count=bed.Count;
        bed.Expire(19_500);
        if (count<24 || bed.Count!=count) throw new InvalidOperationException("Short bloom");
        g.TranslateTransform(0,bed.Bounds.Top);
        bed.Draw(g,19_500);
        stage.Save(Path.Combine(folder,"坐下开花.png"),ImageFormat.Png);
        bed.Expire(22_000);
        if (bed.Count!=0) throw new InvalidOperationException("Bloom lifetime");
        Console.WriteLine($"{count} plants held at 19.5 seconds and cleared by 22 seconds.");
    }
}
