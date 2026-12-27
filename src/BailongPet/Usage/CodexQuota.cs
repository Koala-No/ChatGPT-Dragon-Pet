using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BailongPet;

internal static class CodexQuota
{
    private sealed record Window(int? WindowDurationMins, [property: JsonRequired] int UsedPercent, long? ResetsAt);
    private readonly record struct Bucket(string? LimitId, Window? Primary, Window? Secondary);

    internal static async Task<UsageReading> ReadAsync(string executable, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if (!Path.IsPathFullyQualified(executable))
            throw new ArgumentException("Codex requires an absolute executable path.", nameof(executable));

        try
        {
            var work = Directory.CreateTempSubdirectory("BailongPet-");
            try
            {
                using var server = new Process
                {
                    StartInfo = new ProcessStartInfo(executable)
                    {
                        ArgumentList = { "app-server", "--listen", "stdio://" },
                        WorkingDirectory = work.FullName,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardInputEncoding = new UTF8Encoding(false),
                        StandardOutputEncoding = Encoding.UTF8
                    }
                };
                server.Start();
                using var input = server.StandardInput;
                using var output = server.StandardOutput;
                using var errors = server.StandardError;
                var drain = errors.BaseStream.CopyToAsync(Stream.Null);
                try
                {
                    // Closing the local server releases Windows anonymous pipes blocked in a read.
                    // Kill on this task so any process error goes through the I/O boundary.
                    var query = QueryAsync(output, input, cancel);
                    var deadline = Task.Delay(Timeout.Infinite, cancel);
                    if (await Task.WhenAny(query, deadline).ConfigureAwait(false) == deadline && !server.HasExited)
                        server.Kill();
                    return await query.ConfigureAwait(false);
                }
                finally
                {
                    input.Close();
                    var exit = server.WaitForExitAsync();
                    if (!exit.IsCompleted && await Task.WhenAny(exit, Task.Delay(300)).ConfigureAwait(false) != exit)
                        server.Kill();
                    await exit.ConfigureAwait(false);
                    await drain.ConfigureAwait(false);
                }
            }
            finally
            {
                work.Delete();
            }
        }
        catch (Win32Exception)
        {
            return new("", "请重新打开 Codex 后刷新额度");
        }
        catch (UnauthorizedAccessException)
        {
            return new("", "请检查 Codex 和临时目录的访问权限");
        }
        catch (IOException)
        {
            return new("", "Codex 连接中断，请稍后刷新");
        }
        catch (JsonException)
        {
            return new("", "额度格式有变，请更新 Codex 后刷新");
        }
        finally
        {
            cancel.ThrowIfCancellationRequested();
        }
    }

    internal static async Task<UsageReading> QueryAsync(TextReader output, TextWriter input, CancellationToken cancel)
    {
        var clientInfo = new
        {
            name = "bailong_pet",
            title = "白龙娘",
            version = typeof(CodexQuota).Assembly.GetName().Version!.ToString(3)
        };
        var initialize = JsonSerializer.Serialize(new { method = "initialize", id = 1, @params = new { clientInfo } });
        await input.WriteLineAsync(initialize.AsMemory(), cancel).ConfigureAwait(false);
        await input.FlushAsync(cancel).ConfigureAwait(false);
        if (await ReceiveAsync(output, 1, cancel).ConfigureAwait(false) is null)
            return new("", "请更新 Codex 后刷新额度");

        await input.WriteLineAsync("""{"method":"initialized","params":{}}""".AsMemory(), cancel).ConfigureAwait(false);
        await input.WriteLineAsync("""{"method":"account/rateLimits/read","id":2}""".AsMemory(), cancel).ConfigureAwait(false);
        await input.FlushAsync(cancel).ConfigureAwait(false);
        var result = await ReceiveAsync(output, 2, cancel).ConfigureAwait(false);
        return result is { } limits ? Format(limits) : new("", "请在 Codex 中检查 ChatGPT 登录和网络连接");
    }

    private static async Task<JsonElement?> ReceiveAsync(TextReader output, int id, CancellationToken cancel)
    {
        while (await output.ReadLineAsync(cancel).ConfigureAwait(false) is { } line)
        {
            var message = JsonElement.Parse(line);
            if (message.ValueKind != JsonValueKind.Object) throw new JsonException();
            if (message.TryGetProperty("method", out _) || !message.TryGetProperty("id", out var responseId)
                || responseId.ValueKind != JsonValueKind.Number || !responseId.TryGetInt32(out int n) || n != id)
                continue;
            if (message.TryGetProperty("error", out _)) return null;
            if (!message.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object)
                throw new JsonException();
            return result;
        }
        throw new EndOfStreamException();
    }

    private static UsageReading Format(JsonElement result)
    {
        var unavailable = new UsageReading("", "Codex 暂未提供 5 小时或每周额度");
        bool hasMap = result.TryGetProperty("rateLimitsByLimitId", out var map) && map.ValueKind != JsonValueKind.Null;
        if (hasMap && map.ValueKind != JsonValueKind.Object) throw new JsonException();
        JsonElement selected = default;
        bool keyed = hasMap && map.TryGetProperty("codex", out selected);
        if (!keyed && !result.TryGetProperty("rateLimits", out selected)) return unavailable;
        if (selected.ValueKind == JsonValueKind.Null) return unavailable;
        var bucket = selected.Deserialize<Bucket>(JsonSerializerOptions.Web);
        if (bucket.LimitId is not (null or "codex") || (hasMap && !keyed && bucket.LimitId is null))
            return unavailable;

        var amounts = new List<string>(2);
        var resets = new List<string>(2);
        void Add(int minutes, string label)
        {
            var window = bucket.Primary?.WindowDurationMins == minutes ? bucket.Primary : bucket.Secondary;
            if (window?.WindowDurationMins != minutes) return;
            if (window.UsedPercent is < 0 or > 100) throw new JsonException();
            amounts.Add($"{label} {100 - window.UsedPercent}%");
            if (window.ResetsAt is not long seconds) return;
            if (seconds is < 0 or > 253402300799) throw new JsonException();
            var reset = DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime();
            resets.Add($"{label} {reset:MM-dd HH:mm}");
        }
        Add(300, "5h");
        Add(10080, "本周");
        if (amounts.Count == 0) return unavailable;
        return new("Codex  " + string.Join(" · ", amounts),
            resets.Count == 0 ? "重置时间待公布" : "重置  " + string.Join(" · ", resets));
    }
}
