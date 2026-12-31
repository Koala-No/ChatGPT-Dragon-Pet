namespace BailongPet;

internal enum FocusState { Ready, Running, Paused, Finished }

// Deliberately contains no task name, application or window information.
internal sealed record FocusStamp(int Minutes, DateOnly Date);

// A single monotonic deadline. Display updates may be delayed by a busy UI,
// a sleeping display or a menu; none of those can add time to a session.
internal sealed class FocusSession
{
    private readonly TimeProvider time;
    private long started;
    private TimeSpan elapsed;
    internal FocusSession(TimeProvider? time = null) => this.time = time ?? TimeProvider.System;
    internal FocusState State { get; private set; }
    internal bool Active => State is FocusState.Running or FocusState.Paused;
    internal int Minutes { get; private set; } = 25;
    internal string TaskName { get; private set; } = "";
    internal int Completed { get; private set; }
    internal int TotalMinutes { get; private set; }
    internal FocusStamp? LastStamp { get; private set; }
    internal event Action? Changed;
    private TimeSpan Duration => TimeSpan.FromMinutes(Minutes);
    private TimeSpan Elapsed => State == FocusState.Running ? elapsed + time.GetElapsedTime(started) : elapsed;
    internal double Progress => Math.Clamp(Elapsed.TotalSeconds/Duration.TotalSeconds,0,1);
    // A WinForms timer can fire just before a second boundary. Align the
    // next wakeup to the deadline instead of accumulating that error.
    internal int NextTickMilliseconds
    {
        get
        {
            double remaining=(Duration-Elapsed).TotalMilliseconds;
            if (remaining<=0) return 20;
            double untilChange=remaining-(Math.Ceiling(remaining/1000)-1)*1000;
            return Math.Max(20,(int)Math.Ceiling(untilChange)+8);
        }
    }
    internal string Display
    {
        get
        {
            int seconds = Math.Max(0,(int)Math.Ceiling((Duration-Elapsed).TotalSeconds));
            return $"{seconds/60:00}:{seconds%60:00}";
        }
    }

    internal void Prepare(int minutes)
    {
        if (Active) throw new InvalidOperationException("请先结束本次专注。");
        if (minutes is < 1 or > 120) throw new ArgumentOutOfRangeException(nameof(minutes));
        Minutes = minutes;
        elapsed = TimeSpan.Zero;
        State = FocusState.Ready;
        Changed?.Invoke();
    }

    internal void Start(string name)
    {
        if (Active) throw new InvalidOperationException("已有专注计时。");
        if (name.Length > 32 || name.Any(char.IsControl))
            throw new ArgumentException("请用不超过 32 个字的一行短句。",nameof(name));
        TaskName = name.Trim();
        elapsed = TimeSpan.Zero;
        started = time.GetTimestamp();
        State = FocusState.Running;
        Changed?.Invoke();
    }

    internal void PauseOrResume()
    {
        if (State == FocusState.Running)
        {
            elapsed = Elapsed;
            if (FinishIfDue(elapsed)) return;
            State = FocusState.Paused;
        }
        else if (State == FocusState.Paused)
        {
            started = time.GetTimestamp();
            State = FocusState.Running;
        }
        else throw new InvalidOperationException("请先开始专注。");
        Changed?.Invoke();
    }

    internal void Stop()
    {
        if (!Active || FinishIfDue(Elapsed)) return;
        elapsed = TimeSpan.Zero;
        State = FocusState.Ready;
        Changed?.Invoke();
    }

    internal void Tick()
    {
        if (State == FocusState.Running) FinishIfDue(Elapsed);
    }

    private bool FinishIfDue(TimeSpan measured)
    {
        if (measured < Duration) return false;
        // A delayed callback can arrive the next day. Subtract the overrun
        // in UTC before applying the local offset at the deadline.
        var deadline = time.GetUtcNow() - (measured-Duration);
        var local = TimeZoneInfo.ConvertTime(deadline,time.LocalTimeZone);
        elapsed = Duration;
        State = FocusState.Finished;
        Completed++;
        TotalMinutes += Minutes;
        LastStamp=new FocusStamp(Minutes,DateOnly.FromDateTime(local.DateTime));
        Changed?.Invoke();
        return true;
    }
}
