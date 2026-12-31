using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BailongPet;

internal static class EdgeCheck
{
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
        Console.WriteLine("OK " + message);
    }

    public static void Run(string folder, string mode)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        ShellPopup.UseSystemColors();
        Directory.CreateDirectory(folder);
        if (mode == "--overlays") { WindowCheck(folder); return; }
        using var layer = new Layer();
        var monitor = new Perch(new Rectangle(0,0,1600,1000), new Rectangle(0,0,1600,955), 90);
        var size = new Size(360,390);
        var area = monitor.WorkArea;
        var start = monitor.Place(new Point(area.Right-180,area.Bottom),size,true);
        if (mode == "--balloon-movie")
        {
            var flight = new Circuit(monitor,start,Wall.Right,false,new Random(3),new Journey(Ascent.Balloon,Crossing.Boat,Landing.Dizzy));
            Movie(layer,folder,monitor,flight,start);
            return;
        }
        var path = new Circuit(monitor, start, Wall.Right, false, new Random(1));
        if (mode == "--movie") { Movie(layer, folder, monitor, path, start); return; }

        var left = monitor.Place(new Point(190, area.Bottom-6),size,true);
        var center = monitor.Place(new Point(800, area.Bottom),size,true);
        Check(left.Left == 0 && start.Right == area.Right && center.Left == 620 &&
            monitor.NearWall(800,360)==Wall.None, "corners hug their wall, center stays upright");
        var points = Enumerable.Range(0,(path.Duration+27)/28).Select(i=>path.At(i*28)).ToArray();
        var phases = points.Select(s=>s.Leg).Distinct().ToArray();
        int firstRide=Enumerable.Range(0,path.Duration).First(t=>path.At(t).Leg==Leg.Ride);
        int lastRide=Enumerable.Range(firstRide,path.Duration-firstRide).First(t=>path.At(t).Leg==Leg.Descend)-1;
        Check(path.At(firstRide).Location.Y==area.Top && path.At(lastRide).Location.Y==area.Top,
            "rope endpoints align with both walls");
        Console.WriteLine($"Lap {path.Duration} ms, slips {path.Slips}, {string.Join(' ',phases)}");
        Check(path.Slips is > 0 and <= 2 && phases.Contains(Leg.Slip) && phases.Contains(Leg.Catch)
            && phases.Contains(Leg.Ride) && phases.Contains(Leg.Descend) && phases.Contains(Leg.Walk),
            "slip, catch, climb, ride, descent and walk complete on one clock");
        Check(points.All(p=>area.Contains(new Rectangle(p.Location,size))) &&
            points.Where(p=>p.Leg==Leg.Ride).Select(p=>p.Pose.Column/2).Distinct().Count()==2 &&
            points.Last().Location.X >= start.X - 8, "both travel directions remain in bounds and return to the seat");
        using var trail = new FlowerTrail(new Random(4));
        trail.Step(area, left, false, 0);
        trail.Step(area, left, false, 10);
        Check(trail.Count == 1 && trail.Bounds.Bottom == area.Bottom, "one plant per step on the taskbar edge");
        trail.Expire(12000);
        Check(trail.Count == 0, "plants expire");

        using (var poses = new Bitmap(3*360, 3*325))
        using (var g = Graphics.FromImage(poses))
        {
            g.Clear(Color.FromArgb(79,76,102));
            var samples = new [] { Cel.Neutral.AtTaskbar(Wall.Left), Cel.Neutral.AtTaskbar(), Cel.Neutral.AtTaskbar(Wall.Right),
                new Cel(0,2).AtTaskbar(Wall.Left), Cel.Climb(Wall.Left,new ClimbCycle(74,0,0,true)), new Cel(3,2).AtTaskbar(Wall.Right),
                Cel.Walk(Wall.Right,0), Cel.Ride(Wall.Left,false), Cel.Climb(Wall.Right,new ClimbCycle(74,0,0,true,1)) };
            for(int i=0;i<samples.Length;i++)
            {
                var cel=samples[i];
                var imageSize = cel.OnEdge ? size : new Size(292,316);
                using var sprite = new Bitmap(imageSize.Width,imageSize.Height + (cel.OnEdge ? Layer.Overhang(imageSize.Width,45,cel.Side) : 0), PixelFormat.Format32bppPArgb);
                layer.Render(cel,sprite,imageSize.Height);
                int x = i%3*360, y=i/3*325;
                if (cel.OnEdge) g.FillRectangle(Brushes.MidnightBlue,x,y+280,360,45);
                var clip = g.Save();
                g.SetClip(new Rectangle(x,y,360,325));
                g.DrawImageUnscaled(sprite,x+(360-sprite.Width)/2,y+(cel.OnEdge ? 280-imageSize.Height : 4));
                g.Restore(clip);
            }
            poses.Save(Path.Combine(folder,"edge-poses.png"));
        }
        using (var stage = new Bitmap(1600,1000))
        {
            using var garden = new FlowerTrail(new Random(9));
            for(int t = 0; t < 6200; t+=240)
                garden.Step(area,new Rectangle(t/6,565,360,390),false,t);
            var zip = points.First(p=>p.Leg == Leg.Ride && Math.Abs(p.Location.X-620)<20);
            Render(layer, stage, area, size, zip, garden, 6200);
            stage.Save(Path.Combine(folder,"rope-and-flowers.png"));
        }
        WindowCheck(folder);
    }

    private static void WindowCheck(string folder)
    {
        var area=Screen.PrimaryScreen!.WorkingArea;
        using var recall = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var configure = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var tour = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var skins = new EventWaitHandle(false, EventResetMode.AutoReset);
        var file = Path.Combine(folder,"routes.json");
        new Preferences { Percent=200, Seated=true, AutoUpdate=false, Feet=new Point(area.Right-288,area.Bottom) }.Save(file);
        using var pet = new Companion(recall,quit,configure,tour,skins,file);
        pet.Show();
        Application.DoEvents();
        Rectangle before = pet.Bounds;
        pet.StartCircuit(journey:default(Journey));
        int Sample(Leg target)
        {
            var route=pet.ActiveCircuit;
            int time=Enumerable.Range(0,route.Duration/25).Select(i=>i*25).First(t=>route.At(t).Leg==target);
            return time+150;
        }
        int ride=Sample(Leg.Ride);
        pet.AdvanceCircuit(ride,ride);
        Check(pet.Location==pet.ActiveCircuit.At(ride).Location && pet.PointToScreen(Point.Empty)==pet.Location,
            "layer and native location update together");
        Check(pet.OwnedForms.OfType<Scenery>().Any(s=>s.Visible && !s.ShowInTaskbar && s.Top==area.Top), "click-through rope surface shown at the top");
        int walk=Sample(Leg.Walk);
        pet.AdvanceCircuit(walk,walk);
        pet.AdvanceCircuit(walk+700,walk+700);
        Check(pet.OwnedForms.OfType<Scenery>().Single(s=>s.Visible).Bottom == area.Bottom, "flowers sit on the taskbar and the top cord is gone");
        pet.AdvanceCircuit(pet.ActiveCircuit.Duration,40000);
        Check(pet.Bounds == before && Preferences.Load(file).Seated && !pet.ShowInTaskbar &&
            pet.OwnedForms.OfType<Scenery>().Single(s=>s.Visible).Bottom==area.Bottom,
            "lap restores original corner, releases the rope and keeps the blossoms");
        pet.StartCircuit(journey:default(Journey));
        walk=Sample(Leg.Walk);
        pet.AdvanceCircuit(walk,walk);
        pet.AdvanceCircuit(walk+700,walk+700);
        pet.StopActivity();
        Check(pet.Bounds == before && !pet.OwnedForms.OfType<Scenery>().Any(s=>s.Visible),
            "cancelled walk clears the temporary flower trail and restores the saved seat");
        pet.StartCircuit(automatic:true,journey:default(Journey));
        pet.AdvanceCircuit(Sample(Leg.Climb),48500);
        Check(pet.Left == area.Left && pet.Bottom < area.Bottom,
            "next automatic lap switches to climbing the other wall");
        pet.StopActivity();
        pet.OpenSettings();
        var settings = Application.OpenForms.OfType<SettingsWindow>().Single();
        using var shot = new Bitmap(settings.Width, settings.Height);
        settings.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
        shot.Save(Path.Combine(folder,"settings.png"));
        foreach (var tab in new[] { SettingsPage.Usage, SettingsPage.Play })
        {
            settings.Navigate(tab);
            settings.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
            var origin = settings.PointToScreen(Point.Empty) - (Size)settings.Location;
            using var client = shot.Clone(new Rectangle(origin, settings.ClientSize),PixelFormat.Format24bppRgb);
            client.Save(Path.Combine(folder,tab.ToString().ToLowerInvariant() + ".png"),ImageFormat.Png);
        }
        CheckBox Option(string text) =>
            settings.Controls["Play"]!.Controls.OfType<CheckBox>().Single(c => c.Text.Contains(text));
        var auto = Option("自动绕屏");
        pet.StartCircuit(automatic:true,journey:default(Journey));
        pet.AdvanceCircuit(Sample(Leg.Ride),50000);
        auto.AccessibilityObject.DoDefaultAction();
        Check(!auto.Checked && pet.Bounds == before && !pet.OwnedForms.OfType<Scenery>().Any(s => s.Visible),
            "disabling automatic travel stops the current automatic trip");
        auto.AccessibilityObject.DoDefaultAction();
        pet.StartCircuit(journey:default(Journey));
        var manual = pet.ActiveCircuit;
        auto.AccessibilityObject.DoDefaultAction();
        Check(!auto.Checked && pet.ActiveCircuit == manual, "manual trips stay independent of the automatic switch");
        pet.AdvanceCircuit(Sample(Leg.Ride),51000);
        pet.React(Gesture.Cuddle);
        Check(pet.Bounds == before && !pet.OwnedForms.OfType<Scenery>().Any(s => s.Visible),
            "a reaction during a ride returns to the saved seat and removes the cable");
        pet.TakeWalk();
        pet.StopActivity();
        Check(Preferences.Load(file).Seated && pet.Bottom == area.Bottom,
            "stopping a taskbar walk keeps the seat");
        var flowers = Option("开花");
        flowers.AccessibilityObject.DoDefaultAction();
        Check(!Preferences.Load(file).Flowers && !flowers.Checked, "flower switch changes and persists immediately");
        pet.StartCircuit();
        pet.AdvanceCircuit(Sample(Leg.Walk),71100);
        Check(!pet.OwnedForms.OfType<Scenery>().Any(s=>s.Visible), "disabled flower trail stays off during a walk");
        pet.StopActivity();
        pet.Location = new Point(area.Left+(area.Width-pet.Width)/2,area.Bottom-pet.Height-168);
        pet.Drop();
        var home = pet.Bounds;
        Scenery Prop() => pet.OwnedForms.OfType<Scenery>().Single(s => s.Visible);
        int smallWidth = Prop().Width;
        var props = Option("完整显示道具");
        props.AccessibilityObject.DoDefaultAction();
        Check(Prop().Width > smallWidth && Preferences.Load(file).FullProps && Prop().Bottom <= area.Bottom,
            "switching the cloud at rest changes only the accessory and saves the setting");
        pet.StartCircuit(journey:default(Journey));
        var route = pet.ActiveCircuit;
        props.AccessibilityObject.DoDefaultAction();
        pet.AdvanceCircuit(Sample(Leg.Ride),73500);
        Check(pet.ActiveCircuit == route && Prop().Left == area.Left && Prop().Right == area.Right,
            "the zipline spans the monitor even while other props stay compact");
        pet.AdvanceCircuit(route.Duration-1,76000);
        var lastCloud = Prop().Bounds;
        pet.AdvanceCircuit(route.Duration,76001);
        Check(pet.Bounds == home && Prop().Bounds == lastCloud && lastCloud.Width == smallWidth,
            "cloud stays in place through the last frame and the transition to idle");
        pet.ToggleVisible();
        Check(!pet.Visible && !pet.OwnedForms.OfType<Scenery>().Any(s=>s.Visible),
            "hiding the pet also hides the cloud");
        pet.React(Gesture.Wave);
        Check(pet.Visible && Prop().Bounds == lastCloud, "a tray action restores the cloud without a new lap");
        pet.StopActivity();
        pet.Top = area.Bottom - pet.Height;
        pet.Drop();
        Check(!pet.OwnedForms.OfType<Scenery>().Any(s=>s.Visible), "sitting on the taskbar releases the floating cloud");
        settings.Close();
        pet.Close();
    }

    internal static void Render(Layer layer, Bitmap stage, Rectangle area, Size size, TravelFrame frame, FlowerTrail trail, int now, bool compact = false)
    {
        using var g = Graphics.FromImage(stage);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(54,53,72));
        using var fill = new SolidBrush(Color.FromArgb(27,26,37));
        g.FillRectangle(fill, 0,area.Bottom,stage.Width,stage.Height-area.Bottom);
        var cel = frame.Pose;
        var pet = new Rectangle(frame.Location,size);
        int depth = cel.OnEdge ? Layer.Overhang(size.Width,stage.Height-area.Bottom,cel.Side) : 0;
        using var pixels = new Bitmap(size.Width, size.Height + depth, PixelFormat.Format32bppPArgb);
        layer.Render(cel,pixels,size.Height);
        g.DrawImageUnscaled(pixels,frame.Location);
        if(cel.Riding) Zipline.Draw(g,area,pet,layer.Handle(size,cel.Column));
        if (frame.Cloud > 0)
        {
            var strip = Cloud.Bounds(pet,area,compact);
            var state = g.Save();
            g.TranslateTransform(strip.Left,strip.Top);
            Cloud.Draw(g,strip.Size,frame.Cloud,compact);
            g.Restore(state);
        }
        if (frame.Knot is Point grip)
        {
            bool left = cel.InAir ? cel.Side == Wall.Left : pet.Left == area.Left;
            grip.Offset(layer.GripOffset(pet, left ? Wall.Left : Wall.Right));
            var balloon = Balloon.Bounds(grip,size.Width,left,frame.Seconds,compact);
            var saved = g.Save();
            g.SetClip(area);
            g.TranslateTransform(balloon.X,balloon.Y);
            Balloon.Draw(g,size.Width,left,frame.Seconds,compact);
            g.Restore(saved);
        }
        if(cel.Strolling) trail.Step(area,pet,cel.Side==Wall.Left,now);
        trail.Expire(now);
        if(trail.Count>0)
        {
            g.TranslateTransform(trail.Bounds.X,trail.Bounds.Y);
            trail.Draw(g,now);
        }
    }

    private static void Movie(Layer layer, string folder, Perch monitor, Circuit path, Rectangle start)
    {
        using var stage = new Bitmap(monitor.Bounds.Width,monitor.Bounds.Height, PixelFormat.Format32bppPArgb);
        using var trail = new FlowerTrail(new Random(14));
        var output = Path.Combine(folder,"白龙娘-绕屏一圈.mp4");
        var ffmpeg = Environment.GetEnvironmentVariable("FFMPEG_PATH") ?? throw new InvalidOperationException("Set FFMPEG_PATH to the FFmpeg executable.");
        var info = new ProcessStartInfo(ffmpeg, $"-v error -y -f rawvideo -pix_fmt bgra -s {stage.Width}x{stage.Height} -framerate 30 -i pipe:0 -an -c:v libx264 -preset veryfast -crf 16 -threads 4 -pix_fmt yuv420p -movflags +faststart \"{output}\"")
            { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true };
        using var proc = Process.Start(info)!;
        byte[] bytes = new byte[stage.Width*stage.Height*4];
        using (var input = proc.StandardInput.BaseStream)
        {
            var interaction = new Motion();
            interaction.React(Gesture.Toss,0);
            for (int i=0; i*1000/30 < path.Duration+5700; i++)
            {
                int now=i*1000/30, t=now-1350;
                var frame = t >=0 && t<path.Duration ? path.At(t) :
                    new TravelFrame(start.Location, (now switch {
                        >=400 and <510 => new Cel(0,1), >=510 and <650 => new Cel(0,2),
                        _ when t-path.Duration is >=500 and <730 or >=930 and <1140 => new Cel(3,1),
                        _ when t-path.Duration is >=730 and <930 => new Cel(3,2),
                        _ when t-path.Duration >=1550 && interaction.Busy => interaction.Step(t-path.Duration-1550).pose,
                        _ => Cel.Neutral }).AtTaskbar(Wall.Right),Leg.Land);
                if (t >= path.Duration && (i-1)*1000/30-1350 < path.Duration)
                    trail.Settle(monitor.WorkArea,start,Wall.Right,now);
                Render(layer, stage, monitor.WorkArea, start.Size, frame, trail, now);
                var data = stage.LockBits(monitor.Bounds,ImageLockMode.ReadOnly,stage.PixelFormat);
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                stage.UnlockBits(data);
                input.Write(bytes);
            }
        }
        proc.WaitForExit();
        Check(proc.ExitCode==0, "rendered lap at 30 fps");
    }
}
