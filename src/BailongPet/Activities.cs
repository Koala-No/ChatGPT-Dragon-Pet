namespace BailongPet;

internal sealed partial class Companion
{
    private enum Finish { Completed, Stop, Replace, Drag }
    private readonly ActivitySchedule schedule = new(Random.Shared);
    private bool automaticActivity;
    private bool Active => circuit != null || motion.Busy;

    private void BeginActivity(bool automatic)
    {
        if (Active) EndActivity(Finish.Replace);
        if (!Visible) Show();
        automaticActivity = automatic;
        if (!automatic) schedule.Interact(clock.ElapsedMilliseconds);
    }

    internal void StopActivity() => EndActivity(Finish.Stop);

    private void EndActivity(Finish reason, bool completedWalk = false)
    {
        long now = clock.ElapsedMilliseconds;
        bool trip = circuit != null;
        bool walk = completedWalk || motion.Walking;
        bool detached = reason == Finish.Drag;
        bool completed = reason == Finish.Completed;
        motion.Stop();
        layer.ReleaseAction();
        if (trip)
        {
            circuitClock.Reset();
            circuit = null;
            schedule.Reset(now);
        }
        else if (completed && automaticActivity) schedule.BlinkLater(now);
        else schedule.Interact(now);

        automaticActivity = false;
        if (!completed && (trip || walk || detached)) ClearFlowers();
        if (detached)
        {
            cord.ResetSurface();
            prefs.Seated = false;
            corner = Wall.None;
            return;
        }

        cel = Cel.Neutral;
        if (trip || walk)
        {
            PlaceAt(trip ? prefs.Feet!.Value : Feet);
            if (completed || walk) Remember();
            if (completed) Bloom(now);
        }
        else if (Visible && reason != Finish.Replace)
        {
            layer.Draw(this, Pose);
            UpdateBadge();
        }
        if (Visible) timer.Rate = IdleRate;
    }

    private int IdleRate => Math.Min(prefs.Fps,
        garden.Count > 0 ? 24 : prefs.Quiet || focus.Active ? 0 : prefs.Follow ? 12 : 3);

    private bool TryAutomatic(long now)
    {
        switch (schedule.Next(now, prefs))
        {
            case Automatic.Tour:
                StartCircuit(automatic: true);
                break;
            case Automatic.Walk:
                Play(Random.Shared.Next(2) == 0 ? Act.Right : Act.Left, automatic: true);
                break;
            case Automatic.Expression:
                BeginActivity(true);
                PaintCel(schedule.Idle.Start(motion, now, prefs.Seated, Left));
                timer.Rate = Math.Min(prefs.Fps, 30);
                break;
            case Automatic.Blink:
                Play(Act.Idle, automatic: true);
                break;
            case Automatic.None:
                return false;
        }
        return true;
    }
}
