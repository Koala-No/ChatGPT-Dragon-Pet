namespace BailongPet;

internal enum Leg { Approach, Walk, Climb, Slip, Catch, Reach, Float, Ride, Boat, Descend, LoseGrip, Fall, Land, Recover, Return }
internal enum Landing { Safe, Bump, Tears, Dizzy }
internal readonly record struct Journey(bool Balloon, bool Boat, Landing Outcome)
{
    internal static Journey Choose(Random random, bool mayFall)
    {
        bool balloon = random.Next(2) == 0;
        bool boat = random.Next(2) == 0;
        var outcome = random.NextDouble() < .32 ? (Landing)random.Next(1,4) : Landing.Safe;
        return new Journey(balloon, boat, mayFall ? outcome : Landing.Safe);
    }
}

internal readonly record struct TravelFrame(Point Location, Cel Pose, Leg Leg, Point? Knot = null, float Seconds = 0);

// Build a finite path once. Sampling is independent of render rate and menu pauses.
internal sealed class Circuit
{
    private readonly record struct Part(Leg Leg, Point From, Point To, Wall Wall, int Start, int Duration);
    private readonly List<Part> parts = [];
    private readonly Size size;
    public Rectangle Area { get; }
    public bool Taskbar { get; }
    public int Duration { get; private set; }
    public int Slips { get; private set; }
    private readonly Landing outcome;
    internal bool Fell => outcome != Landing.Safe;
    private int comfortAt = int.MaxValue;
    public void Comfort(int now) => comfortAt = now;

    public Circuit(Perch monitor, Rectangle pet, Wall startWall, bool fromDrop, Random random, Journey trip = default)
    {
        Area = monitor.WorkArea;
        Taskbar = monitor.Available;
        size = pet.Size;
        int left = Area.Left, right = Area.Right - size.Width;
        int roof = Area.Top, floor = Area.Bottom - size.Height;
        int start = startWall == Wall.Left ? left : right;
        int end = startWall == Wall.Left ? right : left;
        var opposite = startWall == Wall.Left ? Wall.Right : Wall.Left;
        var cursor = pet.Location;
        int home = cursor.X;
        double dpi = monitor.Dpi / 96d;
        int Time(int pixels, int speed, int min, int max) =>
            Math.Clamp((int)Math.Round(1000 * Math.Abs(pixels) / (dpi * speed)), min, max);

        void Add(Leg leg, int x, int y, int duration, Wall wall)
        {
            Point target = new(x, y);
            parts.Add(new Part(leg, cursor, target, wall, Duration, duration));
            Duration += duration;
            cursor = target;
        }
        void Walk(int x)
        {
            if (cursor.X != x)
                Add(Leg.Walk, x, floor, Time(x - cursor.X, 179, 260, 12500), x < cursor.X ? Wall.Left : Wall.Right);
        }
        void Climb(int y)
        {
            if (cursor.Y != y) Add(Leg.Climb, start, y, ClimbCycle.Steps(cursor.Y - y, size.Height) * 380, startWall);
        }
        void SlipAt(double progress)
        {
            int y = floor - (int)((floor - roof) * progress);
            Climb(y);
            int drop = Math.Min(y + (int)((floor - roof) * (.11 + random.NextDouble() * .105)), floor);
            Add(Leg.Slip, start, drop, Time(drop - y, 340, 310, 610), startWall);
            Add(Leg.Catch, start, drop, 320, startWall);
            Slips++;
        }

        // Only a drag onto an edge joins a lap already in progress.
        bool fromTop = fromDrop && pet.Top <= roof + monitor.Dpi / 4;
        if (!fromTop)
        {
            if (fromDrop && Math.Abs(cursor.X - start) <= monitor.Dpi / 3 && floor - cursor.Y > monitor.Dpi / 4)
            {
                Add(Leg.Catch, start, cursor.Y, 180, startWall);
            }
            else
            {
                if (cursor.Y != floor) Add(Leg.Approach, home, floor, Time(floor - cursor.Y, 700, 260, 960), startWall);
                Walk(start);
            }
            if (trip.Balloon && cursor.Y > roof)
            {
                Add(Leg.Reach, start, cursor.Y, 1850, startWall);
                Add(Leg.Float, start, roof, Time(cursor.Y-roof, 173, 1600, 6900), startWall);
            }
            else
            {
                if (floor - roof > monitor.Dpi && cursor.Y > roof + (floor - roof) * .68 && random.NextDouble() < .68)
                {
                    SlipAt(.33 + random.NextDouble() * .16);
                    if (random.NextDouble() < .2) SlipAt(.73);
                }
                Climb(roof);
            }
        }
        if (trip.Boat)
            Add(Leg.Boat, end, roof, Time(end-cursor.X, 308, 1850, 8400), opposite);
        else
        {
            int crossing = Time(right - left, 487, 1700, 5500);
            Add(Leg.Ride, end, roof, fromTop ? Time(end - home, 487, 900, crossing) : crossing, opposite);
            Add(Leg.Ride, start, roof, crossing, startWall);
            Add(Leg.Ride, end, roof, crossing, opposite);
        }
        outcome = floor - roof >= monitor.Dpi ? trip.Outcome : Landing.Safe;
        int release = outcome == Landing.Safe ? floor : roof + (int)((floor-roof) * (.28 + random.NextDouble()*.34));
        Add(Leg.Descend, end, release, ClimbCycle.Steps(roof - release, size.Height) * 318, opposite);
        if (outcome == Landing.Safe) Add(Leg.Land, end, floor, 430, opposite);
        else
        {
            Add(Leg.LoseGrip, end, release, 235, opposite);
            int flight = (int)(1000 * Math.Sqrt(2 * (floor - release) / (2450 * dpi)));
            Add(Leg.Fall, end, floor, Math.Max(365,flight), opposite);
            Add(Leg.Land, end, floor, 410, opposite);
            Add(Leg.Recover, end, floor, outcome == Landing.Bump ? 850 : 2950, opposite);
        }
        Walk(home);
        if (!fromDrop && cursor.Y != pet.Top)
            Add(Leg.Return, home, pet.Top, Time(floor - pet.Top, 700, 260, 960), startWall);
    }

    public TravelFrame At(int time)
    {
        if (time < 0 || time >= Duration) throw new ArgumentOutOfRangeException(nameof(time));
        int index = 0;
        while (time >= parts[index].Start + parts[index].Duration) index++;
        var part = parts[index];
        int elapsed = time - part.Start;
        double progress = (double)elapsed / part.Duration;
        if (part.Leg is Leg.Climb or Leg.Descend)
        {
            var (top, cycle) = ClimbCycle.Sample(part.From.Y, part.To.Y, size.Height, progress);
            return new TravelFrame(new Point(part.From.X, top), Cel.Climb(part.Wall, cycle), part.Leg);
        }
        double t = part.Leg switch
        {
            Leg.Approach or Leg.Slip or Leg.Fall => progress * progress,
            Leg.Return => 1 - (1 - progress) * (1 - progress),
            Leg.Ride or Leg.Boat or Leg.Float or Leg.Reach => (1 - Math.Cos(Math.PI * progress)) / 2,
            _ => progress
        };
        int x = part.From.X + (int)Math.Round((part.To.X - part.From.X) * t);
        int y = part.From.Y + (int)Math.Round((part.To.Y - part.From.Y) * t);
        if (part.Leg is Leg.Reach or Leg.Float)
        {
            int inward = part.Wall == Wall.Left ? 1 : -1;
            int range = Area.Width - size.Width;
            double sweep = Math.Sin(Math.PI * progress);
            bool waiting = part.Leg == Leg.Reach;
            if (!waiting)
            {
                double drift = size.Width * (.088 + .06 * Math.Sin(progress * Math.PI * 3)) * sweep;
                x += inward * Math.Min(range, (int)Math.Round(drift));
            }
            var grip = Layer.AirGrip(new Rectangle(x,y,size.Width,size.Height), part.Wall);
            if (waiting)
            {
                int span = Math.Min(range, (int)(Area.Width * .64));
                grip.Offset(inward * (int)Math.Round((1-t)*span),
                    (int)Math.Round(-size.Height * ((1-t)*.28 + .065 * Math.Sin(progress * Math.PI * 4))));
            }
            var floating = waiting && elapsed < part.Duration-280 ? Cel.Look(inward > 0 ? 2 : 14)
                : Cel.Air(part.Wall, !waiting && elapsed % 1550 is > 465 and < 1070 ? 1 : 0);
            return new(new Point(x,y),floating,part.Leg,grip,time/1000f);
        }
        if (part.Leg == Leg.Boat)
        {
            double bob = .5 - .5 * Math.Cos(progress * Math.PI * 8);
            y += Math.Min(Area.Height - size.Height, (int)Math.Round(bob * size.Height * .045));
            return new(new Point(x,y),Cel.Boat(part.Wall,elapsed/37%12),part.Leg);
        }
        if (part.Leg == Leg.LoseGrip)
        {
            var descent = parts[index-1];
            var stance = ClimbCycle.Sample(descent.From.Y, descent.To.Y, size.Height, 1).cycle;
            return new(new Point(x,y), Cel.Climb(part.Wall,stance with { Panic = (float)progress }),part.Leg);
        }
        if (part.Leg == Leg.Fall)
        {
            int inward = part.Wall == Wall.Left ? 1 : -1;
            int arc = (int)Math.Round(size.Width * .081 * Math.Sin(Math.PI*progress));
            x += inward * Math.Min(Area.Width-size.Width,arc);
            return new(new Point(x,y),Cel.Air(part.Wall, progress < .64 ? 2 : 3),part.Leg);
        }
        if (part.Leg == Leg.Recover)
        {
            var rest = time >= comfortAt
                ? Cel.Expression(time - comfortAt < 920 ? Gesture.Cuddle : Gesture.Pat).AtTaskbar(part.Wall)
                : progress > .78 || outcome == Landing.Bump ? Cel.Landing(part.Wall,3)
                : outcome == Landing.Tears ? Cel.Landing(part.Wall,elapsed % 640 < 535 ? 1 : 0)
                : Cel.Landing(part.Wall,2);
            return new(new Point(x,y),rest,part.Leg);
        }
        if (part.Leg == Leg.Ride)
        {
            int travel = Area.Width - size.Width;
            double u = travel == 0 ? 0 : (double)(x - Area.Left) / travel;
            double sag = Math.Min(size.Height * .081, Area.Height-size.Height);
            y += (int)Math.Round(sag * 4 * u * (1 - u));
        }
        if (part.Leg is Leg.Slip or Leg.Catch)
        {
            bool sliding = part.Leg == Leg.Slip;
            var climb = parts[index + (sliding ? -1 : 1)];
            var stance = ClimbCycle.Sample(climb.From.Y, climb.To.Y, size.Height, sliding ? 1 : 0).cycle;
            float panic = sliding ? Math.Min(1, (float)progress * 2.3f) : index == 0 ? 0 : 1 - (float)progress;
            return new TravelFrame(new Point(x,y), Cel.Climb(part.Wall, stance with { Panic = panic }), part.Leg);
        }
        Cel pose = part.Leg switch
        {
            Leg.Approach => new((int)Act.Jump, progress < .75 ? 2 : 3),
            Leg.Return => new((int)Act.Jump, progress < .25 ? 1 : 2),
            Leg.Walk => Cel.Walk(part.Wall, elapsed / 148 % 4),
            Leg.Ride => Cel.Ride(part.Wall, elapsed % 1270 is >= 720 and < 1060),
            Leg.Land when outcome != Landing.Safe => Cel.Landing(part.Wall,0),
            Leg.Land => Cel.Neutral.AtTaskbar(part.Wall),
            _ => throw new InvalidOperationException()
        };
        return new TravelFrame(new Point(x, y), pose, part.Leg);
    }

}
