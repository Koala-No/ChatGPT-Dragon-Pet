using System.Collections.Concurrent;
using System.Diagnostics;
using BailongPet;

internal static class UsageMonitorCheck
{
    public static void Run()
    {
        CheckLocations();
        var saved = SynchronizationContext.Current;
        using var ui = new Ui();
        SynchronizationContext.SetSynchronizationContext(ui);
        try
        {
            CheckSchedule(ui);
            CheckCancellation(ui);
            CheckAntigravity(ui);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(saved);
        }
        Console.WriteLine("Usage scheduling, lifecycle, thread affinity and executable locations OK.");
    }

    private static void CheckLocations()
    {
        int searches = 0;
        var track = Harnesses.Track(_ =>
        {
            searches++;
            return new Harness(Environment.ProcessId, Environment.ProcessPath!, _ => throw new InvalidOperationException());
        });
        if (track(default) != track(default) || searches != 1)
            throw new InvalidOperationException("Repeated a process scan for the same running executable.");
        var apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        const string package = "OpenAI.Codex_1.2.3.4_x64__2p2nqsd0c76g0";
        var main = Path.Combine(apps, package, @"app\ChatGPT.exe");
        var cli = Path.Combine(apps, package, @"app\resources\codex.exe");
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var standalone = Path.Combine(local, @"Programs\OpenAI\Codex\bin\codex.exe");
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var release = Path.Combine(home, @".codex\packages\standalone\releases\1.2.3-x86_64-pc-windows-msvc\bin\codex.exe");
        var npm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"npm\node_modules\@openai\codex\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc\bin\codex.exe");
        if (Harnesses.StoreExecutable(main) != cli || Harnesses.StoreExecutable(cli) != cli ||
            Harnesses.StoreExecutable(main.Replace("2p2nqsd0c76g0", "other")) != null ||
            Harnesses.StoreExecutable(main.Replace("WindowsApps", "WindowsApps-copy")) != null ||
            Harnesses.StoreExecutable(cli.Replace("resources", @"resources\..\tools")) != null ||
            !Harnesses.IsCliInstallation(release) || !Harnesses.IsCliInstallation(npm) ||
            !Harnesses.IsCliInstallation(standalone) || Harnesses.IsCliInstallation("codex.exe") ||
            Harnesses.IsCliInstallation(Path.Combine(local, @"Temp\codex.exe")) ||
            Harnesses.IsCliInstallation(standalone.Replace("bin", @"bin\..\fake")))
            throw new InvalidOperationException("Codex executable location policy.");
    }

    private static void CheckSchedule(Ui ui)
    {
        var clock = new Clock();
        int probes = 0, reads = 0, events = 0;
        bool running = false;
        Harness? Find(CancellationToken cancel)
        {
            if (ui.IsCurrent) throw new InvalidOperationException("Process lookup ran on UI thread.");
            Interlocked.Increment(ref probes);
            return running ? new Harness(11, "sample.exe", token =>
            {
                if (ui.IsCurrent) throw new InvalidOperationException("Query ran on UI thread.");
                return Task.FromResult(new UsageReading($"sample {Interlocked.Increment(ref reads)}", "ok"));
            }) : null;
        }

        using var monitor = new UsageMonitor(Find, Disabled, Disabled, clock);
        monitor.Changed += () =>
        {
            if (!ui.IsCurrent) throw new InvalidOperationException("Change outside UI thread.");
            events++;
        };
        monitor.Configure(false, false, false);
        monitor.Refresh();
        ui.Drain();
        if (events != 0 || probes != 0 || clock.Latest != null || monitor.Codex.Summary != "")
            throw new InvalidOperationException("Unexpected work while disabled.");
        monitor.Configure(true, false, false);
        ui.Drain();
        if (reads != 0 || monitor.Codex.Summary != "" || !monitor.Codex.Detail.Contains("等待"))
            throw new InvalidOperationException("Query before application launch.");
        running = true;
        monitor.Poll(false);
        ui.Drain();
        if (monitor.Codex.Summary != "sample 1" || !monitor.Codex.Detail.Contains("12:00:00"))
            throw new InvalidOperationException("Initial reading or timestamp.");
        clock.Elapsed = TimeSpan.FromSeconds(165);
        monitor.Poll(false);
        ui.Drain();
        if (reads != 1) throw new InvalidOperationException("Process check refreshed too early.");
        clock.Elapsed = TimeSpan.FromMinutes(3);
        monitor.Poll(false);
        ui.Drain();
        monitor.Refresh();
        ui.Drain();
        if (monitor.Codex.Summary != "sample 3") throw new InvalidOperationException("Scheduled or manual query.");
        running = false;
        monitor.Poll(false);
        ui.Drain();
        if (monitor.Codex.Summary != "" || reads != 3) throw new InvalidOperationException("Stale reading on exit.");
    }

    private static void CheckCancellation(Ui ui)
    {
        var clock = new Clock();
        var blocked = new TaskCompletionSource<UsageReading>(TaskCreationOptions.RunContinuationsAsynchronously);
        int count = 0;
        bool running = true;
        Harness? Find(CancellationToken cancel) => running ? new(20, "sample.exe", token => Interlocked.Increment(ref count) switch
        {
            1 => blocked.Task,
            2 => Task.FromResult(new UsageReading("current", "ok")),
            3 => blocked.Task,
            4 => Task.FromResult(new UsageReading("recovered", "ok")),
            5 => throw new IOException("private message"),
            _ => blocked.Task
        }) : null;

        using var monitor = new UsageMonitor(Disabled, Find, Disabled, clock);
        int events = 0;
        monitor.Changed += () =>
        {
            if (monitor.DeepSeek.Summary == "old") throw new InvalidOperationException("Published stale result.");
            events++;
        };
        monitor.Configure(false, true, false);
        ui.Until(() => Volatile.Read(ref count) == 1);
        monitor.Refresh();
        monitor.Configure(false, false, false);
        monitor.Configure(false, true, false);
        if (count != 1 || monitor.DeepSeek.Summary != "") throw new InvalidOperationException("Overlapping query.");
        blocked.SetResult(new("old", "ignored"));
        ui.Drain();
        if (count != 2 || monitor.DeepSeek.Summary != "current")
            throw new InvalidOperationException("Re-enable while previous query was active.");

        blocked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        monitor.Refresh();
        ui.Until(() => Volatile.Read(ref count) == 3);
        clock.Latest!.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        ui.Until(() => monitor.DeepSeek.Detail.Contains("超时"));
        if (monitor.DeepSeek.Summary != "") throw new InvalidOperationException("Stale reading after timeout.");
        blocked.SetResult(new("old", "ignored"));
        ui.Drain();
        monitor.Poll(false);
        ui.Drain();
        if (count != 3) throw new InvalidOperationException("Too many queries after timeout.");
        monitor.Refresh();
        ui.Drain();
        if (monitor.DeepSeek.Summary != "recovered") throw new InvalidOperationException("Manual retry.");
        monitor.Refresh();
        ui.Drain();
        if (monitor.DeepSeek.Summary != "" || monitor.DeepSeek.Detail.Contains("private message"))
            throw new InvalidOperationException("Stale value or private error text after I/O failure.");

        blocked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        monitor.Refresh();
        ui.Until(() => Volatile.Read(ref count) == 6);
        running = false;
        blocked.SetResult(new("old", "ignored"));
        ui.Drain();
        if (!monitor.DeepSeek.Detail.Contains("等待")) throw new InvalidOperationException("Exit during query.");
        running = true;
        blocked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        monitor.Refresh();
        ui.Until(() => Volatile.Read(ref count) == 7);
        int before = events;
        monitor.Dispose();
        blocked.SetResult(new("old", "ignored"));
        ui.Drain();
        if (events != before || monitor.DeepSeek.Summary != "") throw new InvalidOperationException("Update after disposal.");
    }

    private static Harness? Disabled(CancellationToken _) => throw new InvalidOperationException("Disabled feed queried.");

    private static void CheckAntigravity(Ui ui)
    {
        var clock = new Clock();
        int reads = 0;
        bool running = true;
        var first = new TaskCompletionSource<UsageReading>(TaskCreationOptions.RunContinuationsAsynchronously);
        Harness? Find(CancellationToken _) => running ? new(37, "agy.exe", token =>
        {
            if (ui.IsCurrent) throw new InvalidOperationException("CLI on UI thread.");
            return Interlocked.Increment(ref reads) == 1 ? first.Task : Task.FromResult(new UsageReading("fresh","ok"));
        }) : null;
        using var monitor = new UsageMonitor(Disabled, Disabled, Find, clock);
        monitor.Configure(false, false, true);
        ui.Until(() => Volatile.Read(ref reads)==1);
        if (monitor.Antigravity.Detail.Length == 0) throw new InvalidOperationException("No immediate state.");
        first.SetResult(new("balance","ok"));
        ui.Drain();
        clock.Elapsed = TimeSpan.FromHours(2);
        monitor.Poll(false);
        ui.Drain();
        if (reads != 1 || monitor.Antigravity.Summary != "balance")
            throw new InvalidOperationException("Automatic timer re-launched the credits CLI.");
        monitor.Refresh();
        ui.Drain();
        if (reads != 2 || monitor.Antigravity.Summary != "fresh") throw new InvalidOperationException("Stale credits.");
        running = false;
        monitor.Poll(false);
        ui.Drain();
        if (monitor.Antigravity.Summary.Length > 0) throw new InvalidOperationException("Credits shown after exit.");
        monitor.Configure(false,false,false);
    }

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Elapsed { get; set; }
        public ITimer? Latest { get; private set; }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Elapsed.Ticks;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero) + Elapsed;
        public override ITimer CreateTimer(TimerCallback action, object? state, TimeSpan due, TimeSpan period)
        {
            if (due != TimeSpan.FromSeconds(15) && due != TimeSpan.FromSeconds(50)) throw new InvalidOperationException("Query timeout.");
            return Latest = base.CreateTimer(action, state, due, period);
        }
    }

    private sealed class Ui : SynchronizationContext, IDisposable
    {
        private readonly int thread = Environment.CurrentManagedThreadId;
        private readonly BlockingCollection<Action> work = new();
        private int outstanding;
        public bool IsCurrent => thread == Environment.CurrentManagedThreadId;
        public override void Post(SendOrPostCallback action, object? state) => work.Add(() => action(state));
        public override void OperationStarted() => outstanding++;
        public override void OperationCompleted() => outstanding--;
        public void Drain() => Until(() => outstanding == 0 && work.Count == 0);
        public void Until(Func<bool> done)
        {
            var elapsed = Stopwatch.StartNew();
            while (!done())
            {
                if (elapsed.Elapsed > TimeSpan.FromSeconds(5)) throw new TimeoutException("Simulated UI stalled.");
                if (work.TryTake(out var action, 10)) action();
            }
        }
        public void Dispose() => work.Dispose();
    }
}
