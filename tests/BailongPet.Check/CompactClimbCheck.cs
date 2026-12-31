using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text.Json;
using BailongPet;

// Sample the same clock and render layer as the live tray process.
// World-space ankle drift and actual wall pixels guard against separate regressions.
internal static class CompactClimbCheck
{
    internal static void Run(string folder, bool record)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        if (record) { Preview(folder); return; }
        var size = new Size(576,624);
        using var cell = new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        var report = new List<object>();
        using var player = new Layer();
        foreach (var p in CharacterProfile.All.AsSpan(1))
        {
            player.SetCharacter(p.Id);
            foreach (var side in new[]{Wall.Left,Wall.Right})
            {
                bool up = side == Wall.Right;
                float scale = ClimbCycle.Scale(size.Height);
                int delta = 904;
                int steps = ClimbCycle.Steps(delta,size.Height);
                int from = up ? delta : 0, to = up ? 0 : delta;
                float maxSlip=0, maxSplit=0, maxReach=0;
                double ms=0;
                int count=0, minWallHits=int.MaxValue;
                for(int step=0;step<2;step++)
                {
                    var (top,start) = ClimbCycle.Sample(from,to,size.Height,(double)step/steps);
                    bool near = !start.MovingNear;
                    var toe = CompanionClimb.Support(p.Id,side,start,near,true);
                    var hand = CompanionClimb.Support(p.Id,side,start,!near,false);
                    float toeY = top + toe.Y*scale, handY = top + hand.Y*scale;
                    if (Math.Abs(start.Pitch)>34.01f) throw new InvalidOperationException("Stride too long.");
                    for(int tick=0;tick<=24;tick++)
                    {
                        var (y,current) = ClimbCycle.Sample(from,to,size.Height,(step+tick/24d)/steps);
                        var a = CompanionClimb.Support(p.Id,side,current,near,true);
                        var b = CompanionClimb.Support(p.Id,side,current,!near,false);
                        var other = CompanionClimb.Support(p.Id,side,current,!near,true);
                        maxSlip = Math.Max(maxSlip, Math.Max(Math.Abs(y+a.Y*scale-toeY),Math.Abs(y+b.Y*scale-handY)));
                        maxSplit = Math.Max(maxSplit, Math.Abs(other.Y-a.Y));
                        maxReach = Math.Max(maxReach, a.X-other.X);
                        if (maxSlip>.01f || a.X!=toe.X || b.X!=hand.X || maxSplit>54)
                            throw new InvalidOperationException($"{p.Id} {side}: slip {maxSlip}, split {maxSplit}.");
                        if(tick==24) break;
                        long t = Stopwatch.GetTimestamp();
                        player.Render(Cel.Climb(side,current),cell);
                        if (tick!=0 || step!=0) { ms+=Stopwatch.GetElapsedTime(t).TotalMilliseconds;count++; }
                        int x = up? size.Width-2 : 1;
                        int hits=0;
                        for(int row=180;row<580;row++)
                            if(cell.GetPixel(x,row).A>100) hits++;
                        minWallHits=Math.Min(minWallHits,hits);
                        if (hits<5) throw new InvalidOperationException($"{p.Id} {side}: lost contact.");
                    }
                }
                if (maxReach<42) throw new InvalidOperationException("Both shoes moved together.");
                // Exercise both ends of the slip transition, where the reach is longest.
                foreach (var panic in new[]{0f,.5f,1f})
                    player.Render(Cel.Climb(side,ClimbCycle.Sample(from,to,size.Height,1).cycle with {Panic=panic}),cell);
                report.Add(new { p.Name,side=side.ToString(),stepPx=delta/(double)steps, maxSlip,
                    splitPx=maxSplit*scale, minWallHits, meanMs=ms/count, samples=count+1 });
                Console.WriteLine($"{p.Id}/{side}: {count+1} poses, toe drift {maxSlip:F5} px, {ms/count:F2} ms/frame.");
                player.ReleaseAction();
            }
        }
        File.WriteAllText(Path.Combine(folder,"contacts.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions {WriteIndented=true}));
    }

    private static void Preview(string folder)
    {
        const int fps = 60, length = 12, lane=320;
        var characters = CharacterProfile.All;
        using var output = new Bitmap(1280,720,PixelFormat.Format32bppPArgb);
        using var paint = Graphics.FromImage(output);
        using var font = new Font("Microsoft YaHei UI",20,FontStyle.Bold,GraphicsUnit.Pixel);
        using var label = new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
        using var guide = new Pen(Color.FromArgb(100,154,171,217),2);
        using var light = new SolidBrush(Color.FromArgb(218,222,255));
        using var mark = new Pen(Color.FromArgb(93,118,165),2);
        using var bg = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0,0),new Point(0,719),
            Color.FromArgb(31,33,50),Color.FromArgb(53,56,82));
        using var tile = new Bitmap(288,312,PixelFormat.Format32bppPArgb);
        var players = characters.Select(c=>new Layer(c.Id)).ToArray();
        try
        {
            int index=0;
            foreach (var side in new[]{Wall.Right,Wall.Left})
            {
                bool up = side == Wall.Right;
                int span=(int)Math.Floor(34*ClimbCycle.Scale(tile.Height)*length);
                int stepMs=up ? ClimbCycle.UpMs : ClimbCycle.DownMs;
                int frames=(int)Math.Round(length*stepMs*fps/1000d);
                for(int i=0;i<frames;i++)
                {
                    paint.FillRectangle(bg,0,0,1280,720);
                    var (y,cycle)=ClimbCycle.Sample(up?span:0,up?0:span,tile.Height,i/(double)frames);
                    for(int j=0;j<characters.Length;j++)
                    {
                        int left=j*lane;
                        int wall=left+(up ? lane-12 : 11);
                        paint.DrawLine(guide,wall,74,wall,670);
                        for(int k=92;k<669;k+=24)
                            paint.DrawLine(mark,wall,k,wall+(up?6:-6),k);
                        paint.DrawString(characters[j].Name,font,Brushes.White,left+25,25);
                        paint.DrawString(up?"右墙上爬":"左墙下爬",label,light,left+lane-108,30);
                        players[j].Render(Cel.Climb(side,cycle),tile);
                        paint.DrawImageUnscaled(tile,left+(up ? lane-12-tile.Width : 12),y+124);
                    }
                    output.Save(Path.Combine(folder,$"wall-{index++:D4}.png"),ImageFormat.Png);
                }
            }
            Console.WriteLine($"{index} frames at {fps} fps");
        }
        finally { foreach(var player in players) player.Dispose(); }
    }
}
