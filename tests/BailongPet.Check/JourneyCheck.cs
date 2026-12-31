using BailongPet;
using System.Drawing.Imaging;

internal static class JourneyCheck
{
    private sealed class Draws(int ascent, int crossing, double descent, int choices = 2) : Random
    {
        private int toss;
        public override int Next(int maxValue) => (maxValue, toss++) switch
        {
            (2, 0) => ascent,
            (_, 1) when maxValue == choices => crossing,
            _ => throw new InvalidOperationException("Unexpected ascent or crossing draw.")
        };
        public override double NextDouble() => descent;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static void CheckNaturalRoutes(Rectangle area, Size size)
    {
        var flight = Journey.Choose(new Draws(0, 1, .31999), true, Character.Bailong);
        var climb = Journey.Choose(new Draws(1, 0, .32), true, Character.Douya);
        var airborne = Journey.Choose(new Draws(0, 0, .32, 3), true, Character.Lanxi);
        var safe = Journey.Choose(new Draws(0, 1, .31999, 3), false, Character.Liuguang);
        if (flight != new Journey(Ascent.Balloon, Crossing.Zipline, Landing.Bump)
            || climb != new Journey(Ascent.Climb, Crossing.Boat, Landing.Safe)
            || airborne != new Journey(Ascent.Balloon, Crossing.Boat, Landing.Safe)
            || safe != (flight with { Outcome = Landing.Safe }))
            throw new InvalidOperationException("Ascent, crossing, fall threshold or opt-out.");

        static bool Includes(Circuit route, Leg leg) =>
            Enumerable.Range(0, (route.Duration + 29) / 30).Any(i => route.At(i * 30).Leg == leg);
        var desktop = new Perch(area, area, 96);
        var standing = desktop.Place(new Point(area.Right - 258, area.Bottom - 12), size, false);
        var lap = new Circuit(desktop, standing, Wall.Right, false, new Random(4), flight);
        if (!Includes(lap, Leg.Float) || !Includes(lap, Leg.Ride) || !Includes(lap, Leg.Fall)
            || lap.At(lap.Duration - 1).Location != standing.Location)
            throw new InvalidOperationException("Standing lap must return to its starting height without a taskbar.");

        var corner = new Rectangle(area.Location, size);
        var natural = new Circuit(desktop, corner, Wall.Left, false, new Random(4), climb);
        var dropped = new Circuit(desktop, corner, Wall.Left, true, new Random(4), climb);
        var lift = Enumerable.Range(0, natural.Duration).Select(t => natural.At(t))
            .Where(f => f.Leg == Leg.Return).ToArray();
        if (lift[0].Cloud != 0 || lift[180].Cloud is <= 0 or >= 1 ||
            lift[180].Location != lift[0].Location || lift[^1].Cloud != 1 ||
            lift.Any(f => f.Pose.Row == (int)Act.Jump || (f.Location.Y < lift[0].Location.Y && f.Cloud < 1)) ||
            natural.At(0).Cloud != 1 || Includes(dropped, Leg.Return))
            throw new InvalidOperationException("Cloud must form at the floor, support the whole ride and remain under the feet.");
        if (!Includes(natural, Leg.Climb) || !Includes(natural, Leg.Boat) || !Includes(natural, Leg.Descend)
            || natural.Fell || natural.At(natural.Duration - 1).Location != corner.Location
            || dropped.At(0).Leg != Leg.Boat)
            throw new InvalidOperationException("Only a top-edge drop starts at the crossing.");
    }

    private static void CheckDrops()
    {
        // The smallest pet can be released almost a fifth of its height below the roof.
        // Exercise a non-zero desktop origin as well as both ends of the size slider.
        var area = new Rectangle(-1920, 80, 1920, 1080);
        foreach (var (dpi, size) in new[] { (96, new Size(115, 125)), (96, new Size(192, 208)), (144, new Size(576, 624)) })
        {
            var screen = new Perch(area, area, dpi);
            var release = new Rectangle(area.X + (area.Width - size.Width) / 2, area.Top + dpi / 4, size.Width, size.Height);
            var trip = new Journey(Ascent.Balloon, Crossing.Zipline, Landing.Safe);
            var zip = new Circuit(screen, release, Wall.Left, true, new Random(1), trip);
            var start = zip.At(0);
            if (start.Leg != Leg.Ride || start.Location != release.Location)
                throw new InvalidOperationException($"Top drop moved the first frame: {release.Location} -> {start.Location}.");
            var strip = Zipline.Bounds(area, size.Width, zip.MaxRideDrop);
            using var cable = new Bitmap(strip.Width, strip.Height + size.Height);
            using var painter = Graphics.FromImage(cable);
            painter.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            painter.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            for (int ms = 0; zip.At(ms).Leg == Leg.Ride; ms += 37)
            {
                var frame = zip.At(ms);
                if (frame != zip.At(ms, compact: true) || !area.Contains(new Rectangle(frame.Location, size)))
                    throw new InvalidOperationException("Zipline geometry changed with prop mode or left the work area.");
                Zipline.Draw(painter, strip, new Rectangle(frame.Location, size));
            }
            if (strip.Left != area.Left || strip.Right != area.Right || strip.Top != area.Top)
                throw new InvalidOperationException("The zipline does not span the entire screen.");
            for (int x = 0; x < strip.Width; x++)
                if (cable.GetPixel(x, strip.Height - 1).A != 0)
                    throw new InvalidOperationException($"Clipped zipline at {size} x={x}.");

            var wall = new Rectangle(area.Right - size.Width - dpi / 3, area.Top + (area.Height - size.Height) / 2, size.Width, size.Height);
            var caught = new Circuit(screen, wall, Wall.Right, true, new Random(1), trip);
            if (caught.At(0).Location != wall.Location || caught.At(0).Leg != Leg.Catch ||
                caught.At(180).Leg != Leg.Climb || !caught.At(180).Pose.Climbing)
                throw new InvalidOperationException("A side drop must hold the wall instead of waiting for a balloon in midair.");
        }
    }

    private static void CheckMounts(Perch screen, Size size)
    {
        var home = screen.Place(new Point(610, 690), size, false);
        foreach (var (character, mount, wall, ascent) in new[]
        {
            (Character.Lanxi, Crossing.Whale, Wall.Left, Leg.Float),
            (Character.Liuguang, Crossing.Prism, Wall.Right, Leg.Climb)
        })
        {
            var trip = Journey.Choose(new Draws(ascent == Leg.Float ? 0 : 1, 2, .32, 3), true, character);
            if (trip.Crossing != mount) throw new InvalidOperationException($"{character} 专属坐骑选择错误。");
            var normal = new Circuit(screen, home, wall, false, new Random(4), trip);
            int board = Enumerable.Range(0, normal.Duration).First(t => normal.At(t).Leg == Leg.Mount);
            if (normal.At(board - 1).Leg != ascent || normal.At(board).Location != normal.At(board - 1).Location)
                throw new InvalidOperationException($"{character} 在屏幕上沿登上坐骑时跳变。");

            var direct = new Circuit(screen, home, wall, false, new Random(4), trip with { Ascent = Ascent.Mount });
            var target = wall == Wall.Left ? Wall.Right : Wall.Left;
            if (direct.At(0).Location != home.Location || direct.At(direct.Duration - 1).Location != home.Location)
                throw new InvalidOperationException($"{character} 骑乘起飞或归位位置错误。");
            int descent = Enumerable.Range(0, direct.Duration).First(t => direct.At(t).Leg == Leg.Descend);
            for (int t = 0; t < descent; t += 17)
            {
                var frame = direct.At(t);
                if (frame.Pose != Cel.Mount(target, t / 80 % 12) || frame != direct.At(t, compact: true) ||
                    !screen.WorkArea.Contains(new Rectangle(frame.Location, size)))
                    throw new InvalidOperationException($"{character} 坐骑方向、相位或边界错误。");
            }
            if (direct.At(descent - 1).Location != direct.At(descent).Location)
                throw new InvalidOperationException($"{character} 骑乘结束时跳变。");
        }
    }

    public static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var area = new Rectangle(0,0,1280,800);
        var screen = new Perch(new Rectangle(0,0,1280,840),area,96);
        var size = new Size(252,273);
        CheckNaturalRoutes(area, size);
        CheckDrops();
        CheckMounts(screen, size);
        var start = screen.Place(new Point(area.Right-126,area.Bottom),size,true);
        var path = new Circuit(screen,start,Wall.Right,false,new Random(3),new Journey(Ascent.Balloon,Crossing.Boat,Landing.Tears));
        var second = new Circuit(screen,new Rectangle(0,start.Y,size.Width,size.Height),Wall.Left,false,
            new Random(2),new Journey(Ascent.Climb,Crossing.Boat,Landing.Dizzy));
        static int First(Circuit route,Leg leg) => Enumerable.Range(0,route.Duration).First(t => route.At(t).Leg==leg);
        var selected = new List<(TravelFrame frame, int time)>();
        void Pick(Circuit route,Leg leg,int ms)
        {
            int t=First(route,leg)+ms;
            var frame=route.At(t);
            if (frame.Leg!=leg) throw new InvalidOperationException($"Missing leg {leg}");
            selected.Add((frame,t));
        }
        int lifted=First(path,Leg.Float);
        int cross=First(path,Leg.Boat);
        int drop=First(path,Leg.Fall);
        int contact=First(path,Leg.Land);
        int crying=First(path,Leg.Recover)+140;
        if (path.At(lifted-1).Knot != path.At(lifted).Knot || path.At(cross).Knot.HasValue ||
            path.At(lifted-1850).Knot!.Value.X > start.Left - area.Width*.25)
            throw new InvalidOperationException("Distant arrival, hand grip and release");
        var check=Enumerable.Range(0,path.Duration/19).Select(t=>path.At(t*19)).ToArray();
        if (!check.All(f=>area.Contains(new Rectangle(f.Location,size))) ||
            check.Where(f=>f.Leg==Leg.Float).Any(f=>f.Knot!=Layer.AirGrip(new Rectangle(f.Location,size),Wall.Right)) ||
            path.At(drop+(contact-drop)/2).Location.Y > (path.At(drop).Location.Y+path.At(contact).Location.Y)/2 ||
            path.At(path.Duration-1).Location != start.Location || path.At(crying).Pose != Cel.Landing(Wall.Left,1))
            throw new InvalidOperationException("Flight, accelerating fall, reaction or home");
        Pick(path,Leg.Float,170);
        Pick(path,Leg.Boat,1600);
        Pick(path,Leg.LoseGrip,226);
        Pick(path,Leg.Fall,140);
        Pick(path,Leg.Land,60);
        Pick(path,Leg.Recover,140);
        Pick(second,Leg.Recover,310);
        path.Comfort(crying);
        Pick(path,Leg.Recover,400);
        if (selected[^1].frame.Pose!=Cel.Expression(Gesture.Cuddle).AtTaskbar(Wall.Left) ||
            selected[^2].frame.Pose!=Cel.Landing(Wall.Right,2)) throw new InvalidOperationException("Comfort or dizzy");
        if (Reactions.Respond(Gesture.Pat,true,false)!=Gesture.Nap ||
            Reactions.Respond(Gesture.Wave,false,true)!=Gesture.HighFive)
            throw new InvalidOperationException("Touch mapping");
        using var layer=new Layer();
        using var strip=new Bitmap(4*300,2*418);
        using var gallery=Graphics.FromImage(strip);
        using var stage=new Bitmap(1280,840,PixelFormat.Format32bppPArgb);
        using var garden=new FlowerTrail(new Random(7));
        gallery.Clear(Color.FromArgb(54,53,72));
        for(int i=0;i<selected.Count;i++)
        {
            var (frame,at)=selected[i];
            EdgeCheck.Render(layer,stage,area,size,frame,garden,at);
            int x=Math.Clamp(frame.Location.X-24,0,stage.Width-300);
            int y=Math.Clamp(frame.Location.Y-(i==0 ? 124 : 80),0,stage.Height-418);
            gallery.DrawImage(stage,new Rectangle(i%4*300,i/4*418,300,418),new Rectangle(x,y,300,418),GraphicsUnit.Pixel);
        }
        strip.Save(Path.Combine(folder,"journey.png"),ImageFormat.Png);
        var home = screen.Place(new Point(630,480),size,false);
        var cloudRide = new Circuit(screen,home,Wall.Left,false,new Random(3));
        var returnAt = First(cloudRide,Leg.Return);
        using var styles = new Bitmap(4*340,2*358);
        using var canvas = Graphics.FromImage(styles);
        for (int i = 0; i < 8; i++)
        {
            var route = i % 4 is 1 or 2 ? path : cloudRide;
            int at = (i % 4) switch
            {
                0 => (returnAt + cloudRide.Duration) / 2,
                1 => lifted + 240,
                2 => cross + 1600,
                _ => First(cloudRide,Leg.Ride) + 900
            };
            bool small = i < 4;
            var frame = route.At(at,small);
            EdgeCheck.Render(layer,stage,area,size,frame,garden,at,small);
            int x = Math.Clamp(frame.Location.X - 44,0,stage.Width - 340);
            int y = Math.Clamp(frame.Location.Y - (i%4==1 ? 80 : 28), 0, stage.Height - 358);
            canvas.DrawImage(stage,new Rectangle(i%4*340,i/4*358,340,358),new Rectangle(x,y,340,358),GraphicsUnit.Pixel);
        }
        styles.Save(Path.Combine(folder,"props.png"),ImageFormat.Png);
        Console.WriteLine($"Distant balloon, grip, crossing, fall, tears, dizziness, comfort and return OK. Lap {path.Duration} ms.");
    }
}
