namespace BailongPet;

internal enum Automatic { None, Tour, Walk, Expression, Blink }

internal sealed class ActivitySchedule(Random random)
{
    internal IdleRepertoire Idle { get; } = new(random);
    private long blinkAt, walkAt, tourAt;

    internal void Reset(long now)
    {
        tourAt = now + random.Next(95_000, 160_000);
        walkAt = now + random.Next(36_000, 76_000);
        Idle.Rest(now);
        BlinkLater(now);
    }

    internal void BlinkLater(long now) => blinkAt = now + random.Next(2500, 5800);

    // Manual play gets a quiet interval, without postponing the next trip indefinitely.
    internal void Interact(long now)
    {
        tourAt = Math.Max(tourAt, now + 12_000);
        walkAt = Math.Max(walkAt, now + 8_000);
        Idle.Rest(now);
        BlinkLater(now);
    }

    internal Automatic Next(long now, Preferences prefs)
    {
        if (prefs.Quiet) return Automatic.None;
        if (prefs.AutoTour && now >= tourAt) return Automatic.Tour;
        if (prefs.Wander && now >= walkAt)
        {
            walkAt = now + random.Next(36_000, 76_000);
            Interact(now);
            return Automatic.Walk;
        }
        if (now >= Idle.NextAt) return Automatic.Expression;
        return now >= blinkAt ? Automatic.Blink : Automatic.None;
    }
}
