using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BailongPet;

internal static class ReleaseCheck
{
    private const string Repo = "Koala-No/ChatGPT-Dragon-Pet";

    // Exercise the real asset, not a small synthetic stand-in. No network or installation.
    public static void PackedUpdate(string folder)
    {
        var version = Version.Parse(typeof(ReleaseMonitor).Assembly.GetName().Version!.ToString(3));
        string name = $"BailongPet-{version}-win-x64.zip";
        var zip = new FileInfo(Path.Combine(folder, name));
        string hash = File.ReadAllText(zip.FullName + ".sha256").Trim().Split(' ')[0];
        ReleasePackage? Find(long length)
        {
            var record = new { name, size = length, digest = "sha256:" + hash };
            return ReleasePackage.Find(JsonSerializer.SerializeToElement(new { assets = new[] { record } }),
                "v" + version, version);
        }
        if (Find(192L * 1024 * 1024 + 1) != null) throw new InvalidOperationException("Oversized archive accepted.");
        var package = Find(zip.Length) ?? throw new InvalidDataException("Current ZIP was refused by the updater.");
        using var client = new HttpClient(new FileAsset(zip));
        var test = Directory.CreateTempSubdirectory("bailong-release-");
        try
        {
            string expanded = package.SaveAsync(client, () => test.FullName, new Progress<string>(), CancellationToken.None)
                .GetAwaiter().GetResult();
            var exe = new FileInfo(Path.Combine(expanded, "app", "BailongPet.exe"));
            if (System.Diagnostics.FileVersionInfo.GetVersionInfo(exe.FullName).ProductVersion != version.ToString())
                throw new InvalidOperationException("ZIP and product versions differ.");
            Console.WriteLine($"Updater verified {zip.Name}, {zip.Length} bytes, SHA-256 and unpacked manifest.");
        }
        finally
        {
            if (test.Parent!.FullName == Path.TrimEndingDirectorySeparator(Path.GetTempPath()) &&
                test.Name.StartsWith("bailong-release-", StringComparison.Ordinal)) test.Delete(recursive: true);
        }
    }

    private sealed class FileAsset(FileInfo file) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri?.Host != "github.com" || request.RequestUri.Segments[^1] != file.Name)
                throw new InvalidDataException("Unexpected asset request.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(file.OpenRead()) });
        }
    }

    public static void Run()
    {
        var previous = SynchronizationContext.Current;
        using var ui = new Ui();
        var test = Directory.CreateTempSubdirectory("bailong-notices-");
        SynchronizationContext.SetSynchronizationContext(ui);
        try
        {
            var history = Path.Combine(test.FullName, "notices.txt");
            Verify(ui, history);
            VerifyDownloads(ui, test.FullName, history);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            test.Delete(recursive: true);
        }
        Console.WriteLine("GitHub release, schedule, notification and cancellation checks passed with simulated HTTP.");
    }

    private static void Verify(Ui ui, string history)
    {
        var clock = new Clock();
        var stub = new GitHub();
        using var client = new HttpClient(stub);
        using var monitor = new ReleaseMonitor(client, clock, new Version(1, 5, 0, 0), history,
            () => throw new InvalidOperationException("Unrequested download."));
        int alerts = 0, changes = 0;
        monitor.Changed += () =>
        {
            if (SynchronizationContext.Current != ui) throw new InvalidOperationException("Release update outside UI.");
            changes++;
        };
        monitor.Available += () =>
        {
            if (SynchronizationContext.Current != ui || monitor.ReleasePage == null || monitor.NewVersion == null)
                throw new InvalidOperationException("Incomplete release notification.");
            alerts++;
        };

        void Expect(string? version, string message)
        {
            if (monitor.NewVersion != version || (monitor.ReleasePage == null) != (version == null) ||
                !monitor.Status.Contains(message))
                throw new InvalidOperationException($"Expected {version} / {message}, saw {monitor.Status}.");
        }

        void Read(string body, string message)
        {
            stub.Respond = _ => Reply(body);
            monitor.CheckNow();
            ui.Drain();
            Expect(null, message);
        }

        monitor.Configure(false);
        if (stub.Count != 0 || clock.Next != null || monitor.LastChecked != null || monitor.Checking)
            throw new InvalidOperationException("Automatic work while off.");
        Read(Tag("v1.5"), "最新");
        Read(Tag("V1.5.0"), "最新");
        Read(Tag("1.4.99"), "高于");
        Read(Tag("v2.0.0-rc1"), "标签");
        Read(Tag("v2.0/../x"), "标签");
        Read("""{"tag_name":"v3.0","draft":true,"prerelease":false}""", "正式版");
        Read("""{"tag_name":"v3.0","draft":false,"prerelease":true}""", "正式版");
        Read("""{"tag_name":"v3.0"}""", "正式版");
        Read("{", "格式");
        int manualStart = stub.Count;
        var manual = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        stub.Respond = _ => manual.Task;
        monitor.CheckNow();
        monitor.CheckNow();
        if (!monitor.Checking) throw new InvalidOperationException("Missing check state.");
        clock.Now += TimeSpan.FromSeconds(2);
        manual.SetResult(new(HttpStatusCode.OK) { Content = new StringContent(Tag("v1.10")) });
        ui.Drain();
        Expect("1.10.0", "发现");
        if (monitor.Checking || monitor.LastChecked != clock.Now || alerts != 0 || stub.Count != manualStart + 1 ||
            monitor.ReleasePage?.AbsoluteUri != $"https://github.com/{Repo}/releases/tag/v1.10")
            throw new InvalidOperationException("Manual check, request coalescing or untrusted URL.");

        stub.Respond = _ => Reply(Tag("v1.10"));
        monitor.Configure(true);
        var first = clock.Next;
        monitor.Configure(true);
        if (first == null || first != clock.Next || stub.Count != manualStart + 1)
            throw new InvalidOperationException("Rescheduled.");
        clock.Fire(TimeSpan.FromSeconds(30));
        ui.Drain(1);
        Expect("1.10.0", "发现");
        stub.Respond = _ => Reply(Tag("1.10.0"));
        clock.Fire(TimeSpan.FromHours(12));
        ui.Drain(1);
        if (alerts != 1) throw new InvalidOperationException("Repeated release notification.");
        stub.Respond = _ => Reply(Tag("v1.10.1"));
        clock.Fire(TimeSpan.FromHours(12));
        ui.Drain(1);
        if (alerts != 2) throw new InvalidOperationException("New patch notification.");

        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource<CancellationToken>();
        stub.Respond = token => { started.SetResult(token); return pending.Task; };
        clock.Fire(TimeSpan.FromHours(12));
        var oldToken = started.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        var last = monitor.LastChecked;
        monitor.Configure(false);
        if (!oldToken.IsCancellationRequested || clock.Next != null || monitor.Checking)
            throw new InvalidOperationException("Retired schedule.");
        pending.SetResult(new(HttpStatusCode.OK) { Content = new StringContent(Tag("v9.9.9")) });
        ui.Drain();
        if (alerts != 2 || monitor.LastChecked != last || monitor.NewVersion != null)
            throw new InvalidOperationException("Stale release after disabling automatic checks.");

        stub.Respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        monitor.CheckNow();
        ui.Drain();
        Expect(null, "暂无公开正式版");
        stub.Respond = _ => throw new HttpRequestException("private");
        monitor.CheckNow();
        ui.Drain();
        Expect(null, "网络");
        stub.Respond = _ => throw new TaskCanceledException();
        monitor.CheckNow();
        ui.Drain();
        Expect(null, "超时");
        stub.Respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Headers = { RetryAfter = new(TimeSpan.FromMinutes(2)) }
        });
        monitor.CheckNow();
        ui.Drain();
        Expect(null, "受限");
        int before = stub.Count;
        monitor.CheckNow();
        ui.Drain();
        if (stub.Count != before) throw new InvalidOperationException("Ignored Retry-After.");
        clock.Now += TimeSpan.FromMinutes(2);
        Read(Tag("v1.5.0"), "最新");
        monitor.Configure(true);
        int final = changes;
        monitor.Dispose();
        ui.Drain();
        if (changes != final || clock.Next != null) throw new InvalidOperationException("Work after disposal.");

        stub.Respond = _ => Reply(Tag("1.10.1"));
        using var next = new ReleaseMonitor(client, clock, new Version(1, 5, 0, 0), history,
            () => throw new InvalidOperationException("Unrequested download."));
        next.Available += () => throw new InvalidOperationException("Repeated notification after restart.");
        next.Configure(true);
        clock.Fire(TimeSpan.FromSeconds(30));
        ui.Drain(1);
        if (next.NewVersion != "1.10.1") throw new InvalidOperationException("Release missing after restart.");
        next.Dispose();
        ui.Drain();
    }

    private static string Tag(string tag) =>
        $$"""{"tag_name":"{{tag}}","draft":false,"prerelease":false,"html_url":"https://example.org/","body":"ignore"}""";

    private static Task<HttpResponseMessage> Reply(string body) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });

    private static void VerifyDownloads(Ui ui, string directory, string history)
    {
        var stub = new AssetServer();
        using var client = new HttpClient(stub);
        using var monitor = new ReleaseMonitor(client, new Clock(), new(1, 5, 0), history, () => directory);
        monitor.Changed += () =>
        {
            if (SynchronizationContext.Current != ui) throw new InvalidOperationException("Progress outside UI.");
        };
        void Check(bool expected)
        {
            monitor.CheckNow();
            ui.Drain();
            if (monitor.CanDownload != expected || monitor.NewVersion != "1.6.0")
                throw new InvalidOperationException("Download eligibility.");
        }
        void Reject(string status, CancellationToken cancel = default)
        {
            if (ui.Complete(monitor.DownloadAsync(cancel)) != null || !monitor.Status.Contains(status) ||
                !monitor.CanDownload || Directory.GetDirectories(directory).Length != 0)
                throw new InvalidOperationException($"Download rejection: {monitor.Status}.");
        }

        stub.Bytes = Archive();
        stub.Digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(stub.Bytes));
        monitor.Configure(false);
        stub.Name = "BailongPet-1.6.0-arm64.zip";
        Check(false);
        stub.Name = AssetServer.Name64;
        stub.Digest = "sha256:invalid";
        Check(false);
        stub.Digest = "sha256:" + new string('0', 64);
        Check(true);
        stub.Redirect = "https://release-assets.githubusercontent.com.example.org/package";
        Reject("下载失败");
        stub.Redirect = AssetServer.Asset;
        Reject("校验失败");
        foreach (var issue in new[] { "path", "manifest" })
        {
            stub.Bytes = Archive(issue);
            stub.Digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(stub.Bytes));
            Check(true);
            Reject("校验失败");
        }

        stub.Bytes = Archive();
        stub.Digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(stub.Bytes));
        Check(true);
        using var cancel = new CancellationTokenSource();
        stub.OnTransfer = cancel.Cancel;
        Reject("取消", cancel.Token);
        stub.OnTransfer = null;
        var transfer = monitor.DownloadAsync(CancellationToken.None);
        if (!monitor.Downloading) throw new InvalidOperationException("Missing download state.");
        monitor.CancelDownload();
        if (ui.Complete(transfer) != null || !monitor.Status.Contains("取消") || monitor.Downloading)
            throw new InvalidOperationException("Download cancellation from settings.");
        string path = ui.Complete(monitor.DownloadAsync(CancellationToken.None)) ??
            throw new InvalidOperationException(monitor.Status);
        if (Path.GetDirectoryName(path) != directory || !File.Exists(Path.Combine(path, "安装.cmd")) ||
            File.ReadAllText(Path.Combine(path, "app", "BailongPet.exe")) != "sample" ||
            !monitor.Status.Contains("下载完成")) throw new InvalidOperationException("Verified package extraction.");
    }

    private static byte[] Archive(string issue = "")
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            byte[] data = "sample"u8.ToArray();
            void Add(string name, byte[] bytes)
            {
                using var entry = archive.CreateEntry(name).Open();
                entry.Write(bytes);
            }
            Add("安装.cmd", data);
            Add("Install.ps1", data);
            string[] payload = ["BailongPet.exe", "bailong_pixels.dll", "libwebp-LICENSE.txt", "LICENSE",
                "THIRD-PARTY-NOTICES.md", "libwebp-sys-LICENSE.txt", "portrait-8k.png", "Uninstall.ps1"];
            foreach (var name in payload) Add("app/" + name, data);
            string hash = issue == "manifest" ? new string('0', 64) : Convert.ToHexStringLower(SHA256.HashData(data));
            Add("app/SHA256SUMS", Encoding.UTF8.GetBytes(string.Join("\n", payload.Select(n => $"{hash}  {n}"))));
            if (issue == "path") Add("../unexpected", data);
        }
        return stream.ToArray();
    }

    private sealed class AssetServer : HttpMessageHandler
    {
        internal const string Name64 = "BailongPet-1.6.0-win-x64.zip";
        internal const string Asset = "https://release-assets.githubusercontent.com/package";
        internal string Name = Name64, Digest = "", Redirect = Asset;
        internal byte[] Bytes = [];
        internal Action? OnTransfer;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.Method != HttpMethod.Get || request.Headers.Authorization != null ||
                SynchronizationContext.Current is Ui) throw new InvalidOperationException("Unsafe package request.");
            switch (request.RequestUri!.AbsoluteUri)
            {
                case $"https://api.github.com/repos/{Repo}/releases/latest":
                    var asset = new { name = Name, digest = Digest, size = Bytes.Length, browser_download_url = "https://example.org" };
                    return Reply(JsonSerializer.Serialize(new { tag_name = "v1.6", draft = false, prerelease = false,
                        assets = new[] { asset } }));
                case $"https://github.com/{Repo}/releases/download/v1.6/{Name64}":
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found)
                        { Headers = { Location = new Uri(Redirect) } });
                case Asset:
                    OnTransfer?.Invoke();
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Bytes) });
                default: throw new InvalidOperationException("Unexpected download target.");
            }
        }
    }

    private sealed class GitHub : HttpMessageHandler
    {
        internal int Count;
        internal Func<CancellationToken, Task<HttpResponseMessage>> Respond = _ => throw new InvalidOperationException("Unexpected HTTP.");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsoluteUri != $"https://api.github.com/repos/{Repo}/releases/latest" ||
                request.Method != HttpMethod.Get || request.Headers.Authorization != null ||
                request.Headers.UserAgent.ToString() != "BailongPet/1.5.0" || SynchronizationContext.Current is Ui)
                throw new InvalidOperationException("Release endpoint, authentication or UI blocking.");
            Count++;
            return Respond(cancellationToken);
        }
    }

    private sealed class Clock : TimeProvider
    {
        internal DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        internal Alarm? Next;
        public override DateTimeOffset GetUtcNow() => Now;
        public override ITimer CreateTimer(TimerCallback action, object? state, TimeSpan due, TimeSpan period)
        {
            if (Next != null || period != Timeout.InfiniteTimeSpan) throw new InvalidOperationException("Unexpected timer.");
            return Next = new Alarm(this, due, () => action(state));
        }

        internal void Fire(TimeSpan expected)
        {
            if (Next?.Due != expected) throw new InvalidOperationException($"Expected a delay of {expected}.");
            Now += expected;
            Next.Invoke();
        }

        internal sealed class Alarm(Clock clock, TimeSpan due, Action invoke) : ITimer
        {
            internal TimeSpan Due => due;
            internal void Invoke() { Dispose(); invoke(); }
            public void Dispose() { if (clock.Next == this) clock.Next = null; }
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
            public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
        }
    }

    private sealed class Ui : SynchronizationContext, IDisposable
    {
        private readonly BlockingCollection<Action> queue = new();
        private int active;
        public override void Post(SendOrPostCallback d, object? state) => queue.Add(() => d(state));
        public override void OperationStarted() => active++;
        public override void OperationCompleted() => active--;
        internal string? Complete(Task<string?> task)
        {
            while (!task.IsCompleted)
            {
                if (!queue.TryTake(out var work, 5000)) throw new TimeoutException("Download stalled.");
                work();
            }
            Drain();
            return task.GetAwaiter().GetResult();
        }
        internal void Drain(int scheduled = 0)
        {
            while (active > scheduled || queue.Count > 0)
            {
                if (!queue.TryTake(out var work, 5000)) throw new TimeoutException("Release check stalled.");
                work();
            }
        }
        public void Dispose() => queue.Dispose();
    }
}
