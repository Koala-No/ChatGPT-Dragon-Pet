using System.Text.Json;
using BailongPet;

internal static class CodexQuotaCheck
{
    public static void Cancel()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var source = new CancellationTokenSource(550);
        try
        {
            CodexQuota.ReadAsync(Environment.ProcessPath!,source.Token).GetAwaiter().GetResult();
            throw new InvalidOperationException("Cancellation did not stop the read.");
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            if (clock.ElapsedMilliseconds > 2700) throw new TimeoutException("Blocked JSONL pipe");
            Console.WriteLine($"Stalled local pipe stopped in {clock.ElapsedMilliseconds} ms.");
        }
    }

    public static void Run()
    {
        using var sent = new StringWriter();
        UsageReading Query(string replies)
        {
            sent.GetStringBuilder().Clear();
            using var server = new StringReader(replies);
            return CodexQuota.QueryAsync(server, sent, CancellationToken.None).GetAwaiter().GetResult();
        }

        var both = Query("""
            {"method":"account/rateLimits/updated","params":{}}
            {"id":2,"error":{"message":"unrelated"}}
            {"id":1,"result":{}}
            {"id":2,"method":"unrelated"}
            {"id":2,"result":{"rateLimits":{"limitId":"codex_other","primary":{"windowDurationMins":300,"usedPercent":99}},"rateLimitsByLimitId":{"codex_other":{},"codex":{"primary":{"windowDurationMins":10080,"usedPercent":36,"resetsAt":1800000000},"secondary":{"windowDurationMins":300,"usedPercent":18,"resetsAt":1799900000}}}}}
            """);
        var shortReset = DateTimeOffset.FromUnixTimeSeconds(1799900000).ToLocalTime();
        var weekReset = DateTimeOffset.FromUnixTimeSeconds(1800000000).ToLocalTime();
        if (both.Summary != "Codex  5h 82% · 本周 64%" ||
            both.Detail != $"重置  5h {shortReset:MM-dd HH:mm} · 本周 {weekReset:MM-dd HH:mm}")
            throw new InvalidOperationException("Codex quota window selection or local reset time.");

        var requests = sent.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonElement.Parse(line)).ToArray();
        var info = requests[0].GetProperty("params").GetProperty("clientInfo");
        if (requests.Length != 3 || requests[0].GetProperty("method").GetString() != "initialize"
            || requests[0].GetProperty("id").GetInt32() != 1
            || new[] { "name", "title", "version" }.Any(field => string.IsNullOrWhiteSpace(info.GetProperty(field).GetString()))
            || requests[1].GetProperty("method").GetString() != "initialized" || requests[1].TryGetProperty("id", out _)
            || requests[2].GetProperty("method").GetString() != "account/rateLimits/read"
            || requests[2].GetProperty("id").GetInt32() != 2)
            throw new InvalidOperationException("Codex handshake or read request.");

        var weekly = Query("""
            {"id":1,"result":{}}
            {"id":2,"result":{"rateLimits":{"primary":null,"secondary":{"windowDurationMins":10080,"usedPercent":100,"resetsAt":null}}}}
            """);
        if (weekly.Summary != "Codex  本周 0%" || weekly.Detail != "重置时间待公布")
            throw new InvalidOperationException("Codex single-bucket weekly quota.");

        var other = Query("""
            {"id":1,"result":{}}
            {"id":2,"result":{"rateLimits":{"limitId":"codex_other","primary":{"windowDurationMins":300,"usedPercent":25}}}}
            """);
        if (other.Summary.Length != 0 || other.Detail.Length == 0)
            throw new InvalidOperationException("Unexpected quota from a different product.");

        var denied = Query("""{"id":1,"error":{"code":-1,"message":"private-data"}}""");
        if (denied.Summary.Length != 0 || denied.Detail.Contains("private-data") ||
            sent.ToString().Contains("account/rateLimits/read"))
            throw new InvalidOperationException("Failed initialization should end the exchange with a safe message.");

        Console.WriteLine("Codex offline handshake, quota windows, local resets and isolation OK.");
    }
}
