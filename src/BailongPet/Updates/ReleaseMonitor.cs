using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace BailongPet;

internal sealed class ReleaseMonitor : IDisposable
{
    internal const string Repository = "Koala-No/ChatGPT-Dragon-Pet";
    private static readonly HttpClient GitHub = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(12),
        MaxResponseContentBufferSize = 1024 * 1024
    };

    private sealed record Report(string Status, Version? Version = null, Uri? Page = null,
        DateTimeOffset RetryAt = default, ReleasePackage? Package = null);
    private enum Notice { Known, First, SessionOnly }
    private readonly HttpClient client;
    private readonly TimeProvider clock;
    private readonly Version current;
    private readonly string history;
    private readonly Func<string> downloads;
    private readonly HashSet<string> announced = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource lifetime = new();
    private CancellationTokenSource? transfer;
    private bool enabled, checking, notify, disposed;
    private Report report = new("已关闭自动检查");
    private DateTimeOffset retryAt;

    internal ReleaseMonitor() : this(GitHub, TimeProvider.System, typeof(ReleaseMonitor).Assembly.GetName().Version!,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BailongPet", "release-notices.txt"), ReleasePackage.Downloads) { }

    internal ReleaseMonitor(HttpClient client, TimeProvider clock, Version installed, string history,
        Func<string> downloads)
    {
        this.client = client;
        this.clock = clock;
        this.history = history;
        this.downloads = downloads;
        current = new(installed.Major, installed.Minor, installed.Build);
    }

    internal string Status => report.Status;
    internal DateTimeOffset? LastChecked { get; private set; }
    internal bool Checking => checking;
    internal Uri? ReleasePage => report.Page;
    internal string? NewVersion => report.Version?.ToString();
    internal bool CanDownload => !disposed && report.Package != null;
    internal event Action? Changed;
    internal event Action? Available;

    internal void Configure(bool enabled)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (this.enabled == enabled) return;

        lifetime.Cancel();
        lifetime.Dispose();
        lifetime = new();
        transfer = null;
        checking = false;
        this.enabled = enabled;
        report = new(enabled ? "等待自动检查" : "已关闭自动检查");
        if (enabled) Schedule(lifetime.Token);
        Changed?.Invoke();
    }

    // The UI context owns the schedule and all published state. A changed configuration
    // retires its token, including any completed response still queued on this context.
    private async void Schedule(CancellationToken token)
    {
        var delay = TimeSpan.FromSeconds(30);
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(delay, clock, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            if (token.IsCancellationRequested) return;
            Check(automatic: true);
            delay = TimeSpan.FromHours(12);
        }
    }

    internal void CheckNow()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Check(automatic: false);
    }

    private async void Check(bool automatic)
    {
        if (transfer != null) return;
        if (checking)
        {
            if (!automatic) notify = false;
            return;
        }
        if (clock.GetUtcNow() < retryAt)
        {
            report = Limited(retryAt);
            Changed?.Invoke();
            return;
        }

        var token = lifetime.Token;
        checking = true;
        notify = automatic;
        report = new("正在检查更新…");
        Changed?.Invoke();

        var result = await Task.Run(() => Fetch(token));
        if (token.IsCancellationRequested) return;
        LastChecked = clock.GetLocalNow();
        var notice = Notice.Known;
        string key = $"{Repository}/{result.Version}";
        if (notify && result.Version != null && Available != null && !announced.Contains(key))
        {
            notice = await Task.Run(() => RecordNotice(key, token));
            if (token.IsCancellationRequested) return;
            announced.Add(key);
            if (notice == Notice.SessionOnly)
                result = result with { Status = $"{result.Status} · 提醒记录仅保留到退出" };
        }
        checking = false;
        report = result;
        retryAt = result.RetryAt;
        Changed?.Invoke();
        if (notice != Notice.Known && notify && !token.IsCancellationRequested) Available?.Invoke();
    }

    private Notice RecordNotice(string key, CancellationToken token)
    {
        try
        {
            if (File.Exists(history) && File.ReadLines(history).Contains(key, StringComparer.OrdinalIgnoreCase))
                return Notice.Known;
            if (token.IsCancellationRequested) return Notice.Known;
            Directory.CreateDirectory(Path.GetDirectoryName(history)!);
            File.AppendAllText(history, key + Environment.NewLine);
            return Notice.First;
        }
        catch (IOException)
        {
            return Notice.SessionOnly;
        }
        catch (UnauthorizedAccessException)
        {
            return Notice.SessionOnly;
        }
    }

    private static Report Limited(DateTimeOffset until) =>
        new($"GitHub 请求受限，请在 {until.ToLocalTime():HH:mm:ss} 后重试", RetryAt: until);

    private Report RateLimit(HttpResponseMessage response)
    {
        var now = clock.GetUtcNow();
        var retry = response.Headers.RetryAfter;
        var until = retry?.Date ?? now.Add(retry?.Delta ?? TimeSpan.FromMinutes(1));
        if (response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.Contains("0") &&
            response.Headers.TryGetValues("X-RateLimit-Reset", out var reset) &&
            long.TryParse(reset.First(), out long seconds) && seconds > until.ToUnixTimeSeconds() &&
            seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds())
            until = DateTimeOffset.FromUnixTimeSeconds(seconds);
        return Limited(until);
    }

    private async Task<Report> Fetch(CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://api.github.com/repos/{Repository}/releases/latest");
        request.Headers.UserAgent.ParseAdd($"BailongPet/{current}");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version", "2026-03-10");
        try
        {
            using var response = await client.SendAsync(request, token);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new("暂无公开正式版");
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                return RateLimit(response);
            if (response.StatusCode != HttpStatusCode.OK)
                return new($"GitHub 暂时无法访问（{(int)response.StatusCode}）");

            var data = await response.Content.ReadAsByteArrayAsync(token);
            return Parse(data);
        }
        catch (OperationCanceledException)
        {
            return new(token.IsCancellationRequested ? "检查已取消" : "检查超时，请稍后重试");
        }
        catch (HttpRequestException)
        {
            return new("无法连接 GitHub，请检查网络");
        }
        catch (JsonException)
        {
            return new("GitHub 返回的版本信息格式有误");
        }
    }

    private Report Parse(byte[] data)
    {
        using var json = JsonDocument.Parse(data, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var release = json.RootElement;
        if (release.ValueKind != JsonValueKind.Object ||
            !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
            !release.TryGetProperty("prerelease", out var preview) || preview.ValueKind != JsonValueKind.False ||
            !release.TryGetProperty("tag_name", out var name) || name.ValueKind != JsonValueKind.String)
            return new("暂无可识别的正式版");

        string tag = name.GetString()!;
        string number = tag.StartsWith('v') || tag.StartsWith('V') ? tag[1..] : tag;
        if (!Version.TryParse(number, out var version) || version.Revision >= 0 || version.ToString() != number)
            return new("正式版标签应为 v主版本.次版本.修订号");
        if (version.Build < 0) version = new(version.Major, version.Minor, 0);
        if (version < current) return new($"当前版本 v{current} 高于公开版 v{version}");
        if (version == current) return new($"已是最新版本 v{current}");
        var page = new Uri($"https://github.com/{Repository}/releases/tag/{tag}");
        return new($"发现新版本 v{version}", version, page, Package: ReleasePackage.Find(release, tag, version));
    }

    internal bool Downloading => transfer != null;
    internal void CancelDownload() => transfer?.Cancel();

    internal async Task<string?> DownloadAsync(CancellationToken cancel)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (transfer != null || report.Package is not { } package)
            throw new InvalidOperationException("当前没有可开始的下载。");

        var session = lifetime.Token;
        using var request = CancellationTokenSource.CreateLinkedTokenSource(session, cancel);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(request.Token);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        transfer = request;
        void Update(string status)
        {
            if (session.IsCancellationRequested || transfer != request) return;
            report = report with { Status = status };
            Changed?.Invoke();
        }

        Update("正在下载更新…");
        var progress = new Progress<string>(Update);
        try
        {
            var folder = await Task.Run(() => package.SaveAsync(client, downloads, progress, timeout.Token));
            if (session.IsCancellationRequested) return null;
            Update("下载完成，请双击「安装.cmd」升级");
            return folder;
        }
        catch (OperationCanceledException)
        {
            Update(request.IsCancellationRequested ? "已取消下载，可重新下载" : "下载超时，请重试");
        }
        catch (HttpRequestException)
        {
            Update("下载失败，请检查网络后重试");
        }
        catch (InvalidDataException)
        {
            Update("安装包校验失败，请重新下载");
        }
        catch (IOException)
        {
            Update("保存失败，请检查下载目录和剩余空间");
        }
        catch (UnauthorizedAccessException)
        {
            Update("请检查下载目录的写入权限后重试");
        }
        finally
        {
            if (transfer == request)
            {
                transfer = null;
                Changed?.Invoke();
            }
        }
        return null;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        lifetime.Cancel();
        lifetime.Dispose();
        Changed = null;
        Available = null;
    }
}
