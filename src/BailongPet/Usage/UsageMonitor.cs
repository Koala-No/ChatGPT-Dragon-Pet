using System.ComponentModel;
using System.Security;

namespace BailongPet;

internal sealed class UsageMonitor : IDisposable
{
    private static readonly UsageReading Off = new("", "已关闭");
    private static readonly UsageReading Checking = new("", "正在检查运行状态…");
    private readonly Feed codexFeed, deepSeekFeed, antigravityFeed;
    private readonly TimeProvider clock;
    private System.Windows.Forms.Timer? timer;
    private bool disposed;

    public UsageReading Codex => codexFeed.Reading;
    public UsageReading DeepSeek => deepSeekFeed.Reading;
    public UsageReading Antigravity => antigravityFeed.Reading;
    public event Action? Changed;

    public UsageMonitor() : this(Harnesses.Track(Harnesses.Codex), Harnesses.Track(Harnesses.DeepSeek),
        Harnesses.Track(Harnesses.Antigravity), TimeProvider.System) { }

    internal UsageMonitor(Func<CancellationToken, Harness?> codex, Func<CancellationToken, Harness?> deepSeek,
        Func<CancellationToken, Harness?> antigravity, TimeProvider clock)
    {
        this.clock = clock;
        codexFeed = new(this, codex, "等待启动 Codex");
        deepSeekFeed = new(this, deepSeek, "等待启动 DeepSeek Harness");
        antigravityFeed = new(this, antigravity, "等待启动 Antigravity 或 agy", manual: true);
    }

    public bool Configure(bool codex, bool deepSeek, bool antigravity)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        bool first = codexFeed.SetEnabled(codex);
        bool second = deepSeekFeed.SetEnabled(deepSeek);
        bool third = antigravityFeed.SetEnabled(antigravity);
        if (!first && !second && !third) return false;
        if (!codex && !deepSeek && !antigravity)
        {
            timer?.Dispose();
            timer = null;
        }
        else if (timer is null)
        {
            timer = new() { Interval = 15_000 };
            timer.Tick += (_, _) => Poll(false);
            timer.Start();
        }
        Changed?.Invoke();
        if (first) codexFeed.Poll(false);
        if (second) deepSeekFeed.Poll(false);
        if (third) antigravityFeed.Poll(false);
        return true;
    }

    public void Refresh() => Poll(true);

    internal void Poll(bool force)
    {
        codexFeed.Poll(force);
        deepSeekFeed.Poll(force);
        antigravityFeed.Poll(force);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Changed = null;
        timer?.Dispose();
        timer = null;
        codexFeed.SetEnabled(false);
        deepSeekFeed.SetEnabled(false);
        antigravityFeed.SetEnabled(false);
    }

    // All mutable state belongs to the UI thread. A feed keeps its slot until the old
    // provider exits, even if the user switches it off and back on during a request.
    private sealed class Feed(UsageMonitor owner, Func<CancellationToken, Harness?> find, string waiting,
        bool manual = false)
    {
        private bool enabled;
        private CancellationTokenSource? active;
        private Task? stopping;
        private int? process;
        private long lastRead;
        private bool refreshRequested;

        public UsageReading Reading { get; private set; } = Off;

        public bool SetEnabled(bool value)
        {
            if (value == enabled) return false;
            enabled = value;
            Reading = value ? Checking : Off;
            process = null;
            refreshRequested = false;
            if (!value && active != null) stopping ??= active.CancelAsync();
            return true;
        }

        public async void Poll(bool force)
        {
            if (!enabled) return;
            if (active != null)
            {
                refreshRequested |= force;
                return;
            }

            using var request = new CancellationTokenSource(TimeSpan.FromSeconds(manual ? 50 : 15), owner.clock);
            active = request;
            try
            {
                var work = InspectAsync(force, request.Token);
                var deadline = Task.Delay(Timeout.Infinite, request.Token);
                bool expired = await Task.WhenAny(work, deadline) != work;
                if (expired && stopping == null) Publish(TimeoutReading());
                // Keep the slot until the provider finishes cleanup, even after a timeout.
                var reading = await work;
                if (!expired && stopping == null && reading != null) Publish(reading);
            }
            finally
            {
                bool restart = stopping != null;
                if (stopping != null) await stopping;
                stopping = null;
                active = null;
                refreshRequested = false;
                if (enabled && restart) Poll(true);
            }
        }

        private async Task<UsageReading?> InspectAsync(bool force, CancellationToken token)
        {
            try
            {
                var app = await Task.Run(() => find(token), token);
                token.ThrowIfCancellationRequested();
                if (app == null) return Waiting();
                // Track app exits on the timer. The heavier credits CLI runs once per
                // app session and again only when the user asks for a fresh reading.
                if (!force && !refreshRequested && process == app.Id &&
                    (manual || owner.clock.GetElapsedTime(lastRead) < TimeSpan.FromMinutes(3))) return null;

                process = app.Id;
                lastRead = owner.clock.GetTimestamp();
                var reading = await Task.Run(async () =>
                {
                    var value = await app.Read(token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    return find(token)?.Id == app.Id ? value : null;
                }, token);
                token.ThrowIfCancellationRequested();
                return reading == null ? Waiting() : Stamped(reading);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return TimeoutReading();
            }
            catch (Win32Exception)
            {
                return Stamped(new("", "请检查应用的运行状态和访问权限"));
            }
            catch (UnauthorizedAccessException)
            {
                return Stamped(new("", "请检查应用的访问权限"));
            }
            catch (SecurityException)
            {
                return Stamped(new("", "请检查当前用户的访问权限"));
            }
            catch (IOException)
            {
                return Stamped(new("", "连接中断，请稍后刷新"));
            }
        }

        private UsageReading Waiting()
        {
            process = null;
            return new("", waiting);
        }

        private UsageReading TimeoutReading() => Stamped(new("", "查询超时，请稍后刷新"));

        private UsageReading Stamped(UsageReading reading) =>
            reading with { Detail = $"{reading.Detail} · 查询于 {owner.clock.GetLocalNow():HH:mm:ss}" };

        private void Publish(UsageReading value)
        {
            if (Reading == value) return;
            Reading = value;
            owner.Changed?.Invoke();
        }
    }
}
