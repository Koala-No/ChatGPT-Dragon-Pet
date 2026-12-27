using System.Diagnostics;

namespace BailongPet;

internal sealed partial class Companion
{
    private readonly Stopwatch circuitClock = new();
    private readonly Scenery cord = new(), meadow = new();
    private readonly FlowerTrail garden = new(Random.Shared);
    private Circuit? circuit;
    internal Circuit ActiveCircuit => circuit ?? throw new InvalidOperationException("当前没有绕屏动作。");
    private Wall nextWall;
    private long nextCircuit, nextGardenFrame;
    private bool onGround;
    private Leg currentLeg;

    private static Cel GroundPose(Cel frame) =>
        Cel.Walk(frame.Row == (int)Act.Left ? Wall.Left : Wall.Right, frame.Column % 4);

    internal void StartCircuit(bool fromDrop = false, bool automatic = false, Journey? journey = null)
    {
        ClearFlowers();
        if (!Visible) Show();
        motion.Stop();
        badge?.Hide();
        var monitor = CurrentScreen;
        var area = monitor.WorkArea;
        var wall = Feet.X < area.Left + area.Width / 2 ? Wall.Left : Wall.Right;
        if (automatic && nextWall != Wall.None) wall = nextWall;
        nextWall = wall == Wall.Left ? Wall.Right : Wall.Left;
        // Keep the resting point stable while the temporary animation visits other edges.
        prefs.Feet = fromDrop ? new Point(Feet.X, area.Bottom) : Feet;
        if (fromDrop) prefs.Seated = monitor.Available;
        var trip = journey ?? Journey.Choose(Random.Shared, prefs.FallOnDescent);
        circuit = new Circuit(monitor, Bounds, wall, fromDrop, Random.Shared, trip);
        if (fromDrop) Remember();
        circuitClock.Restart();
        timer.Rate = prefs.Fps;
        AdvanceCircuit(0, clock.ElapsedMilliseconds);
    }

    internal void AdvanceCircuit(long elapsed, long now)
    {
        var path = ActiveCircuit;
        if (elapsed >= path.Duration)
        {
            StopCircuit();
            Remember();
            Bloom(now);
            PaintFlowers(now);
            return;
        }
        var frame = path.At((int)elapsed);
        currentLeg = frame.Leg;
        cel = frame.Pose;
        layer.Draw(this, cel, destination:frame.Location);
        if (frame.Leg == Leg.Ride)
        {
            cord.PaintAt(this, Zipline.Bounds(path.Area, Size), g => Zipline.Draw(g, path.Area, Bounds));
        }
        else if (frame.Knot is Point grip)
        {
            bool left = cel.InAir ? cel.Side == Wall.Left : Left == path.Area.Left;
            var strip = Balloon.Bounds(grip, Width, left, frame.Seconds);
            cord.PaintAt(this, strip, g =>
            {
                var clip = path.Area;
                clip.Offset(-strip.X,-strip.Y);
                g.SetClip(clip);
                Balloon.Draw(g, Width, left, frame.Seconds);
            });
        }
        else if (cord.Visible) cord.Hide();
        if (frame.Leg == Leg.Walk && prefs.Flowers && path.Taskbar)
            garden.Step(path.Area, Bounds, frame.Pose.Side == Wall.Left, now);
        PaintFlowers(now);
    }

    private void Bloom(long now)
    {
        if (!prefs.Flowers || !prefs.Seated || !Visible || circuit != null) return;
        garden.Settle(CurrentScreen.WorkArea, Bounds, corner, now);
        nextGardenFrame = now;
        timer.Rate = Math.Min(prefs.Fps,24);
    }

    internal void StopCircuit(bool draggingAway = false)
    {
        if (circuit == null) return;
        circuitClock.Reset();
        circuit = null;
        if (cord.Visible) cord.Hide();
        layer.ReleaseSheet();
        timer.Rate = Math.Min(30,prefs.Fps);
        if (draggingAway) prefs.Seated = false;
        else
        {
            cel = Cel.Neutral;
            PlaceAt(prefs.Feet!.Value);
        }
        Schedule();
    }

    private void PaintFlowers(long now)
    {
        if (garden.Count == 0 || now < nextGardenFrame) return;
        nextGardenFrame = now + 33;
        garden.Expire(now);
        if (garden.Count == 0) meadow.Hide();
        else meadow.PaintAt(this, garden.Bounds, g => garden.Draw(g, now));
    }

    private void ClearFlowers()
    {
        garden.Clear();
        nextGardenFrame = 0;
        if (meadow.Visible) meadow.Hide();
    }
}
