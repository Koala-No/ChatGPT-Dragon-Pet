using BailongPet;
using System.Diagnostics;
using System.Drawing.Imaging;

internal static class RenderCheck
{
    public static void Seats()
    {
        using var layer = new Layer();
        foreach (int depth in new[] { 0, 1, 20 })
        {
            using var target = new Bitmap(288, 312 + depth, PixelFormat.Format32bppPArgb);
            foreach (var cel in new[] { Cel.Neutral, new Cel(3, 2), Cel.Expression(Gesture.Pat), Cel.Look(3) })
            {
                layer.Render(cel.AtTaskbar(), target, 312);
                int first = target.Height, last = 0;
                for (int y = 0; y < target.Height; y++)
                    for (int x = 0; x < target.Width; x += 3)
                        if (target.GetPixel(x, y).A >= 128)
                        {
                            first = Math.Min(first, y);
                            last = y;
                            break;
                        }
                if (last - first < 190 || first < 1)
                    throw new InvalidOperationException($"Seated art collapsed or clipped at {depth}px overhang: {cel}.");
            }
        }
        Console.WriteLine("Seated pose, wave, reaction and gaze stay full-sized with 0/1/20 px below the seat.");
    }

    public static void Profile()
    {
        using var layer = new Layer();
        using var normal = new Bitmap(288,312,PixelFormat.Format32bppPArgb);
        using var seat = new Bitmap(288,332,PixelFormat.Format32bppPArgb);
        using var process = Process.GetCurrentProcess();
        var origin = process.TotalProcessorTime;
        long start = GC.GetAllocatedBytesForCurrentThread();
        void Batch(string name, int count, Func<int, Cel> get)
        {
            var timer = Stopwatch.StartNew();
            for (int i=0; i<count; ++i)
            {
                var pose = get(i);
                layer.Render(pose, pose.OnEdge ? seat : normal, 312);
            }
            var elapsed = timer.Elapsed.TotalMilliseconds;
            process.Refresh();
            Console.WriteLine($"{name,-11} {elapsed/count,7:F2} ms/frame  {process.PrivateMemorySize64 / 1048576d,6:F1} MiB private");
        }

        Batch("blink", 24, i => new Cel(0, i % 6));
        Batch("gaze", 32, i => Cel.Look(i%16));
        Batch("walk", 24, i => Cel.Walk(Wall.Right,i%4));
        Batch("climb", 60, i => Cel.Climb(Wall.Right,ClimbCycle.Sample(840,0,312,i/60d).cycle));
        Batch("seated", 24, i => Cel.Look(i%16).AtTaskbar());
        Batch("reaction", 16, i => Cel.Expression((Gesture)(i%4)).AtTaskbar());
        Batch("rest", 20, _ => Cel.Neutral.AtTaskbar());
        Console.WriteLine($"CPU {(process.TotalProcessorTime - origin).TotalMilliseconds:F0} ms, managed {GC.GetAllocatedBytesForCurrentThread()-start} B");
    }
}
