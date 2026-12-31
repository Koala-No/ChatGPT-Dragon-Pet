using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace BailongPet;

internal static class AntigravityQuota
{
    private const string Install = "请安装最新版 Antigravity CLI，运行 agy login 后刷新";
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };
    private sealed record Reply<T>(string Status, int NumTurns, Command<T>? Command = null);
    private sealed record Command<T>(string Name, T? Data = default);
    private sealed record Credits(long? RemainingCredits = null);
    private sealed record Quotas(Group[] Groups);
    private sealed record Group(string Name, Bucket[] Buckets);
    private sealed record Bucket(string Window, bool Disabled = false, decimal? RemainingFraction = null,
        long? RemainingAmount = null);

    internal static async Task<UsageReading> ReadAsync(CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string path = Path.Combine(local, @"agy\bin\agy.exe");
        if (!File.Exists(path)) return new("", Install);

        try
        {
            using var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var cli = Harnesses.FinalPath(file);
            if (!PublisherSignature.Verify(cli, file, "Google LLC"))
                return new("", "请安装 Google 官方签名的 Antigravity CLI");
            return await QueryAsync((args, token) => RunAsync(cli, args, token), cancel).ConfigureAwait(false);
        }
        catch (Win32Exception)
        {
            return new("", "启动 Antigravity CLI 失败，请检查安装和访问权限");
        }
        catch (IOException)
        {
            return new("", "Antigravity CLI 连接中断，请稍后刷新");
        }
    }

    internal static async Task<UsageReading> QueryAsync(Func<string[], CancellationToken, Task<string?>> run,
        CancellationToken cancel)
    {
        // 仅在支持内置只读命令的官方 CLI 上查询，固定参数与当前项目和对话隔离。
        var version = await run(["--version"], cancel).ConfigureAwait(false);
        if (!Version.TryParse(version?.Trim(), out var installed) || installed < new Version(1, 5, 22))
            return new("", Install);
        try
        {
            var report = await run(["-p", "/credits", "--output-format", "json"], cancel).ConfigureAwait(false);
            if (Data<Credits>(report, "credits")?.RemainingCredits is long amount)
            {
                if (amount < 0) throw new JsonException();
                var value = amount.ToString("N0", CultureInfo.InvariantCulture);
                return new($"Antigravity  {value} AI 积分", "Google One 积分余额 · 明细见 /credits");
            }

            var usage = await run(["usage", "--json"], cancel).ConfigureAwait(false);
            return Data<Quotas>(usage, "usage") is { } quotas ? Format(quotas)
                : new("", "请在 Antigravity CLI 检查登录和网络连接");
        }
        catch (JsonException)
        {
            return new("", "请更新 Antigravity CLI 后重新查询");
        }
    }

    private static T? Data<T>(string? json, string name) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        var result = JsonSerializer.Deserialize<Reply<T>>(json, Json);
        if (result == null || result.NumTurns != 0) throw new JsonException();
        if (result.Status != "SUCCESS" || result.Command == null) return null;
        if (result.Command.Name != name) throw new JsonException();
        return result.Command.Data;
    }

    private static UsageReading Format(Quotas quotas)
    {
        var models = new List<string>();
        foreach (var group in quotas.Groups)
        {
            if (group == null) throw new JsonException();
            var name = group.Name switch
            {
                "Gemini Models" => "Gemini",
                "Claude and GPT models" => "Claude/GPT",
                _ => group.Name
            };
            var amounts = new List<string>(2);
            foreach (var (key, label) in new[] { ("5h", "5h"), ("weekly", "本周") })
            {
                var limit = Array.Find(group.Buckets, item => item is { Disabled: false } && item.Window == key);
                if (limit?.RemainingFraction is decimal fraction)
                {
                    if (fraction is < 0 or > 1) throw new JsonException();
                    var percent = fraction is > 0 and < 0.01m ? "<1" :
                        (fraction * 100).ToString("F0", CultureInfo.InvariantCulture);
                    amounts.Add($"{label} {percent}%");
                }
                else if (limit?.RemainingAmount is long remaining)
                {
                    if (remaining < 0) throw new JsonException();
                    amounts.Add($"{label} {remaining} 次");
                }
            }
            if (amounts.Count > 0) models.Add(name + " " + string.Join(" · ", amounts));
        }

        if (models.Count == 0) return new("", "当前账户暂无可用模型配额，AI 积分见 /credits");
        var detail = models.Count > 1 ? string.Join(" · ", models.Skip(1)) : "剩余模型额度";
        return new("Antigravity  " + models[0], detail + " · 积分见 /credits");
    }

    private static async Task<string?> RunAsync(string cli, string[] args, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(cli, args)
        {
            WorkingDirectory = Path.GetDirectoryName(cli)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        using var process = new Process { StartInfo = start };
        process.Start();
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null, 4096);
        var exit = process.WaitForExitAsync();
        try
        {
            await exit.WaitAsync(cancel).ConfigureAwait(false);
        }
        finally
        {
            if (!process.HasExited) process.Kill();
            await Task.WhenAll(exit, output, errors).ConfigureAwait(false);
        }
        return process.ExitCode == 0 ? await output.ConfigureAwait(false) : null;
    }
}
