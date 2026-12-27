using BailongPet;
using System.Drawing.Imaging;

internal static class JourneyCheck
{
    private sealed class Draws(int ascent, int crossing, double descent) : Random
    {
        private int toss;
        public override int Next(int maxValue) => (maxValue, toss++) switch
        {
            (2, 0) => ascent,
            (2, 1) => crossing,
            _ => throw new InvalidOperationException("Expected two independent 50/50 choices.")
        };
        public override double NextDouble() => descent;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static void CheckNaturalRoutes(Rectangle area, Size size)
    {
        var flight = Journey.Choose(new Draws(0, 1, .31999), true);
        var climb = Journey.Choose(new Draws(1, 0, .32), true);
        var airborne = Journey.Choose(new Draws(0, 0, .32), true);
        var safe = Journey.Choose(new Draws(0, 1, .31999), false);
        if (flight != new Journey(true, false, Landing.Bump) || climb != new Journey(false, true, Landing.Safe)
            || airborne != new Journey(true, true, Landing.Safe) || safe != (flight with { Outcome = Landing.Safe }))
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
        if (!Includes(natural, Leg.Climb) || !Includes(natural, Leg.Boat) || !Includes(natural, Leg.Descend)
            || natural.Fell || natural.At(natural.Duration - 1).Location != corner.Location
            || dropped.At(0).Leg != Leg.Boat)
            throw new InvalidOperationException("Only a top-edge drop starts at the crossing.");
    }

    public static void Run(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var area = new Rectangle(0,0,1280,800);
        var screen = new Perch(new Rectangle(0,0,1280,840),area,96);
        var size = new Size(252,273);
        CheckNaturalRoutes(area, size);
        var start = screen.Place(new Point(area.Right-126,area.Bottom),size,true);
        var path = new Circuit(screen,start,Wall.Right,false,new Random(3),new Journey(true,true,Landing.Tears));
        var second = new Circuit(screen,new Rectangle(0,start.Y,size.Width,size.Height),Wall.Left,false,
            new Random(2),new Journey(false,true,Landing.Dizzy));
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
        Console.WriteLine($"Distant balloon, grip, crossing, fall, tears, dizziness, comfort and return OK. Lap {path.Duration} ms.");
    }
}
