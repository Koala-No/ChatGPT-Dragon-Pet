namespace BailongPet;

internal enum Act { Idle, Right, Left, Wave, Jump, Sad, Wait, Think, Inspect }

internal readonly record struct Cel(int Row, int Column, Wall Side = Wall.None, ClimbCycle Cycle = default)
{
    public static Cel Neutral => new(0, 6);
    public static Cel Look(int direction) => new(9 + direction / 8, direction % 8);
    public static Cel Climb(Wall wall, ClimbCycle cycle) => new(12, 0, wall, cycle);
    public static Cel Ride(Wall direction, bool smile) => new(13, (direction == Wall.Left ? 2 : 0) + (smile ? 1 : 0));
    public static Cel Walk(Wall direction, int frame) => new(14, frame, direction);
    public bool Climbing => Row == 12;
    public bool Riding => Row == 13;
    public bool Strolling => Row == 14;
    public static Cel Air(Wall wall, int frame) => new(17, frame, wall);
    public bool Compact { get; init; }
    public float Grounding { get; init; }
    public static Cel Boat(Wall direction, int frame, bool compact = false) =>
        new(18, frame, direction) { Compact = compact };
    public static Cel Mount(Wall direction, int frame) => new(19, frame, direction);
    public static Cel Landing(Wall wall, int expression) => new(16, 16 + expression, wall);
    public bool InAir => Row == 17;
    public bool Boating => Row == 18;
    public bool Mounted => Row == 19;

    public static Cel Expression(Gesture pose) => new(15, (int)pose);
    public bool Reacting => Row is 15 or 16;
    public bool OnEdge => Row is 11 or 16;
    public Cel AtTaskbar(Wall side = Wall.None) => Row switch
    {
        (int)Act.Idle => new(11, Column switch { 1 or 3 => 1, 2 => 2, _ => 0 }, side),
        (int)Act.Wave => new(11, Column switch { 0 => 0, 2 => 4, _ => 3 }, side),
        9 or 10 => new(11, 5 + (Row - 9) * 8 + Column, side),
        15 => new(16, Column, side),
        _ => this
    };
}

internal sealed class Motion
{
    private static readonly int[][] Durations =
    [
        [280,110,110,140,140,320],
        [120,120,120,120,120,120,120,120],
        [120,120,120,120,120,120,120,120],
        [140,140,140,280],
        [140,140,140,140,280],
        [140,140,140,140,140,140,140,240],
        [150,150,150,150,150,260],
        [120,120,120,120,120,220],
        [150,150,150,150,150,280]
    ];

    private static readonly int[] Lengths = Array.ConvertAll(Durations, frames => frames.Sum());
    private Act? action;
    private Beat[]? beats;
    private long started;
    private int? gaze;
    private long turned;
    private int travel;
    private int origin;
    public bool Walking => action is Act.Right or Act.Left;
    public bool Busy => action.HasValue || beats != null;

    public void Stop()
    {
        action = null;
        beats = null;
        gaze = null;
    }

    public Cel React(Gesture gesture, long now)
    {
        Stop();
        started = now;
        beats = Reactions.All[(int)gesture].Beats;
        return beats[0].Pose;
    }

    public void Play(Act act, long now, int left, int distance = 0)
    {
        Stop();
        action = act;
        started = now;
        origin = left;
        travel = distance;
    }

    public (Cel pose, int x) Step(long now)
    {
        if (beats != null)
        {
            long time = now - started;
            foreach (var beat in beats)
            {
                if (time < beat.Ms) return (beat.Pose,origin);
                time -= beat.Ms;
            }
            Stop();
            return (Cel.Neutral, origin);
        }
        int row = (int)action!.Value;
        var sequence = Durations[row];
        int duration = Lengths[row];
        int elapsed = (int)Math.Min(now - started, duration);
        int x = origin + (int)Math.Round(travel * (double)elapsed / duration);
        if (elapsed >= duration)
        {
            Stop();
            return (Cel.Neutral, x);
        }
        int col = 0;
        while (elapsed >= sequence[col]) elapsed -= sequence[col++];
        return (new Cel(row, col), x);
    }

    public static int Direction(int dx, int dy)
        => (int)Math.Round(Math.Atan2(dx, -dy) * (8.0 / Math.PI)) & 15;

    public Cel Track(int direction, long now)
    {
        if (gaze is null) { gaze = direction; turned = now; }
        if (now - turned >= 58 && gaze != direction)
        {
            int delta = (direction - gaze.Value + 16) % 16;
            gaze = (gaze.Value + (delta <= 8 ? 1 : -1)) & 15;
            turned = now;
        }
        return Cel.Look(gaze.Value);
    }
}
