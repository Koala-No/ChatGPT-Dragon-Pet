using BailongPet;

internal static class AntigravityCheck
{
    public static void Run()
    {
        const string empty = """
            {"status":"SUCCESS","num_turns":0,"command":{"name":"credits","data":{}}}
            """;
        const string quota = """
            {"status":"SUCCESS","num_turns":0,"command":{"name":"usage","data":{"groups":[
              {"name":"Gemini Models","buckets":[
                {"window":"weekly","remaining_fraction":0.62,"reset_time":"2026-12-30T08:00:00Z"},
                {"window":"5h","remaining_fraction":0.21,"reset_time":"2026-12-29T08:00:00Z"}]},
              {"name":"Claude and GPT models","buckets":[
                {"window":"5h","disabled":true,"remaining_fraction":0},
                {"window":"weekly","remaining_fraction":0.72}]}]}}}
            """;
        static UsageReading Read(string credits, string? usage = null, string version = "1.6.4")
        {
            Task<string?> RunCli(string[] args, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                string? result = args switch
                {
                    ["--version"] => version,
                    ["-p", "/credits", "--output-format", "json"] => credits,
                    ["usage", "--json"] when usage != null => usage,
                    _ => throw new InvalidOperationException("Unexpected Antigravity CLI query.")
                };
                return Task.FromResult<string?>(result);
            }
            return AntigravityQuota.QueryAsync(RunCli, CancellationToken.None).GetAwaiter().GetResult();
        }

        const string balance = """
            {"status":"SUCCESS","num_turns":0,"usage":{"total_tokens":0},
             "command":{"name":"credits","data":{"remaining_credits":1234,"upgrade_uri":"https://example.org"}}}
            """;
        var paid = Read(balance);
        if (paid.Summary != "Antigravity  1,234 AI 积分" || paid.Detail.Contains("https:"))
            throw new InvalidOperationException("Antigravity balance or unexpected external URL.");
        if (Read(balance.Replace("1234", "0")).Summary != "Antigravity  0 AI 积分")
            throw new InvalidOperationException("Zero credits were mistaken for an unavailable balance.");

        var model = Read(empty, quota);
        if (!model.Summary.Contains("Gemini 5h 21% · 本周 62%") || !model.Detail.Contains("Claude/GPT 本周 72%")
            || model.Detail.Contains("5h 0%") || model.Summary.Contains("积分"))
            throw new InvalidOperationException("Antigravity quota groups, disabled windows or percentage units.");

        if (Read(balance.Replace("1234", "-1")).Summary.Length != 0 ||
            Read(balance.Replace("\"num_turns\":0", "\"num_turns\":1")).Summary.Length != 0 ||
            Read(empty, quota.Replace("0.62", "1.2")).Summary.Length != 0 ||
            Read(balance, version: "1.4.0").Summary.Length != 0)
            throw new InvalidOperationException("Unexpected Antigravity responses must not show a balance.");
        Console.WriteLine("Antigravity credits, quota groups, invalid responses and CLI compatibility OK.");
    }
}
