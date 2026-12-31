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
    private long nextGardenFrame;
    private Leg currentLeg;

    private static Cel GroundPose(Cel frame) =>
        Cel.Walk(frame.Row == (int)Act.Left ? Wall.Left : Wall.Right, frame.Column % 4);

    private void SupportAtRest(Rectangle area)
    {
        if (!prefs.Seated && !dragging && Bottom < area.Bottom)
            cord.Support(this, area, 1, !prefs.FullProps);
        else if (cord.Visible) cord.ResetSurface();
    }

    internal void StartCircuit(bool fromDrop = false, bool automatic = false, Journey? journey = null)
    {
        BeginActivity(automatic || fromDrop);
        ClearFlowers();
        badge?.Hide();
        HideStationIndicators();
        var monitor = CurrentScreen;
        var area = monitor.WorkArea;
        var wall = Feet.X < area.Left + area.Width / 2 ? Wall.Left : Wall.Right;
        if (automatic && nextWall != Wall.None) wall = nextWall;
        nextWall = wall == Wall.Left ? Wall.Right : Wall.Left;
        // Keep the resting point stable while the temporary animation visits other edges.
        prefs.Feet = fromDrop ? new Point(Feet.X, area.Bottom) : Feet;
        if (fromDrop) prefs.Seated = monitor.Available;
        var trip = journey ?? Journey.Choose(Random.Shared, prefs.FallOnDescent, prefs.Character);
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
            EndActivity(Finish.Completed);
            PaintFlowers(clock.ElapsedMilliseconds);
            return;
        }
        bool compact = !prefs.FullProps;
        var frame = path.At((int)elapsed, compact);
        currentLeg = frame.Leg;
        cel = frame.Pose;
        layer.Draw(this, cel, destination:frame.Location);
        if (frame.Cloud > 0)
        {
            cord.Support(this, path.Area, frame.Cloud, compact);
        }
        else if (frame.Leg == Leg.Ride)
        {
            var strip = Zipline.Bounds(path.Area, Width, path.MaxRideDrop);
            cord.PaintAt(this, strip, g => Zipline.Draw(g, strip, Bounds, layer.Handle(Size, cel.Column)));
        }
        else if (frame.Knot is Point grip)
        {
            bool left = cel.InAir ? cel.Side == Wall.Left : Left == path.Area.Left;
            grip.Offset(layer.GripOffset(Bounds, left ? Wall.Left : Wall.Right));
            var strip = Balloon.Bounds(grip, Width, left, frame.Seconds,compact);
            cord.PaintAt(this, strip, g =>
            {
                var clip = path.Area;
                clip.Offset(-strip.X,-strip.Y);
                g.SetClip(clip);
                Balloon.Draw(g, Width, left, frame.Seconds, compact);
            });
        }
        else if (cord.Visible) cord.ResetSurface();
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

    private void PaintFlowers(long now)
    {
        if (garden.Count == 0 || now < nextGardenFrame) return;
        nextGardenFrame = now + 40;
        garden.Expire(now);
        if (garden.Count == 0) meadow.ResetSurface();
        else
        {
            var strip = garden.VisibleBounds;
            meadow.PaintAt(this, strip, g =>
            {
                g.TranslateTransform(garden.Bounds.Left - strip.Left, 0);
                garden.Draw(g, now);
            });
        }
    }

    private void ClearFlowers()
    {
        garden.Clear();
        nextGardenFrame = 0;
        meadow.ResetSurface();
    }
}
