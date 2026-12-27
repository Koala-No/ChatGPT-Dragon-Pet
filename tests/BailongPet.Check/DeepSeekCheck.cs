using System.Net;
using System.Net.Http;
using BailongPet;

internal static class DeepSeekCheck
{
    private const string FakeKey = "fake-balance-test-key";

    private sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
            => send(request, cancel);
    }

    public static void Run()
    {
        using var cancel = new CancellationTokenSource();
        int requests = 0;
        var status = HttpStatusCode.OK;
        string body = """
            {"is_available":true,"balance_infos":[
              {"currency":"CNY","total_balance":"12.34","granted_balance":"1.20","topped_up_balance":"11.14"},
              {"currency":"USD","total_balance":"0.003"}]}
            """;
        bool abort = false;
        using var client = new HttpClient(new FakeHandler((request, token) =>
        {
            requests++;
            if (request.Method != HttpMethod.Get || request.RequestUri?.AbsoluteUri != "https://api.deepseek.com/user/balance"
                || request.Headers.Authorization is not { Scheme: "Bearer", Parameter: FakeKey })
                throw new InvalidOperationException("DeepSeek request target or authentication mismatch.");
            if (abort)
            {
                cancel.Cancel();
                return Task.FromCanceled<HttpResponseMessage>(token);
            }
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }));

        string? Lookup(string name, EnvironmentVariableTarget scope) => (name, scope) switch
        {
            ("DEEPSEEK_BASE_URL", EnvironmentVariableTarget.Process) => "https://api.deepseek.com/v1/",
            ("DEEPSEEK_API_KEY", EnvironmentVariableTarget.User) => FakeKey,
            _ => null
        };
        UsageReading Read() => DeepSeekBalance.ReadAsync(client, Lookup, cancel.Token).GetAwaiter().GetResult();

        var gateway = DeepSeekBalance.ReadAsync(client, (name, scope) => name == "DEEPSEEK_BASE_URL"
            ? scope == EnvironmentVariableTarget.Process ? null : "https://api.deepseek.com.example.invalid"
            : throw new InvalidOperationException("Gateway key lookup."), cancel.Token).GetAwaiter().GetResult();
        var missing = DeepSeekBalance.ReadAsync(client, (_, _) => null, cancel.Token).GetAwaiter().GetResult();
        if (requests != 0 || gateway.Summary != "" || !gateway.Detail.Contains("网关") ||
            missing.Summary != "" || !missing.Detail.Contains("DEEPSEEK_API_KEY"))
            throw new InvalidOperationException("DeepSeek configuration checks.");

        var balance = Read();
        if (balance.Summary != "DeepSeek  ¥12.34 · <$0.01" || !balance.Detail.Contains("赠金 ¥1.20"))
            throw new InvalidOperationException("DeepSeek currency or grant display.");
        body = """{"is_available":false,"balance_infos":[{"currency":"CNY","total_balance":"0"}]}""";
        var zero = Read();
        if (zero.Summary != "DeepSeek  ¥0.00" || !zero.Detail.Contains("余额不足"))
            throw new InvalidOperationException("Zero balance should remain visible.");

        body = """{"is_available":true,"balance_infos":[{"currency":"CNY"}]}""";
        if (Read().Summary != "") throw new InvalidOperationException("Missing amount was shown as zero.");
        status = HttpStatusCode.Unauthorized;
        body = FakeKey;
        var denied = Read();
        if (denied.Summary != "" || denied.Detail.Contains(FakeKey) || !denied.Detail.Contains("DEEPSEEK_API_KEY"))
            throw new InvalidOperationException("DeepSeek authentication error handling.");

        abort = true;
        try
        {
            Read();
            throw new InvalidOperationException("DeepSeek cancellation swallowed.");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            Console.WriteLine("DeepSeek balance checks passed with simulated HTTP.");
        }
    }
}
