using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BailongPet;

internal static class DeepSeekBalance
{
    private const string Origin = "https://api.deepseek.com";
    private const string Key = "DEEPSEEK_API_KEY";
    private const string BaseUrl = "DEEPSEEK_BASE_URL";
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(8),
        MaxResponseContentBufferSize = 16 * 1024
    };

    private sealed record Balance(bool IsAvailable, Wallet[] BalanceInfos);
    private sealed record Wallet(string Currency, decimal TotalBalance, decimal? GrantedBalance = null);
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    internal static Task<UsageReading> ReadAsync(CancellationToken cancel) =>
        ReadAsync(Client, Environment.GetEnvironmentVariable, cancel);

    internal static async Task<UsageReading> ReadAsync(HttpClient client,
        Func<string, EnvironmentVariableTarget, string?> lookup, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        // Check both scopes before resolving a key. The configured URL is never a request target.
        if (!Official(lookup(BaseUrl, EnvironmentVariableTarget.Process)) ||
            !Official(lookup(BaseUrl, EnvironmentVariableTarget.User)))
            return new(string.Empty, "当前使用自定义网关，请在网关查看余额。");

        var key = lookup(Key, EnvironmentVariableTarget.User)?.Trim();
        if (string.IsNullOrEmpty(key)) key = lookup(Key, EnvironmentVariableTarget.Process)?.Trim();
        if (string.IsNullOrEmpty(key))
            return new(string.Empty, "请在用户环境变量 DEEPSEEK_API_KEY 中填写官方 API 密钥。");
        if (key.Any(c => !char.IsAsciiLetterOrDigit(c) && !"-._~+/=".Contains(c)))
            return new(string.Empty, "请检查 DEEPSEEK_API_KEY 的格式。");

        using var request = new HttpRequestMessage(HttpMethod.Get, Origin + "/user/balance");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        try
        {
            using var response = await client.SendAsync(request, cancel).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
                return new(string.Empty, response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "请检查官方 API 密钥 DEEPSEEK_API_KEY。",
                    HttpStatusCode.TooManyRequests => "余额查询过于频繁，稍后再试。",
                    _ => $"余额服务返回 HTTP {(int)response.StatusCode}。"
                });

            var bytes = await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
            var balance = JsonSerializer.Deserialize<Balance>(bytes, Json);
            if (balance == null || balance.BalanceInfos.Length == 0 ||
                balance.BalanceInfos.Any(w => w == null || w.Currency is not ("CNY" or "USD")))
                return new(string.Empty, "余额服务返回的数据不完整。");

            var totals = balance.BalanceInfos.Select(w => Money(w.Currency, w.TotalBalance));
            var detail = balance.BalanceInfos.Select(w => w.GrantedBalance is > 0
                ? $"{Money(w.Currency, w.TotalBalance)}（含赠金 {Money(w.Currency, w.GrantedBalance.Value)}）"
                : Money(w.Currency, w.TotalBalance));
            string state = balance.IsAvailable ? "可用余额" : "余额不足";
            return new("DeepSeek  " + string.Join(" · ", totals), state + " " + string.Join(" · ", detail));
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            return new(string.Empty, "查询余额超时，请检查网络。");
        }
        catch (HttpRequestException)
        {
            return new(string.Empty, "连接余额服务失败，请检查网络。");
        }
        catch (JsonException)
        {
            return new(string.Empty, "余额服务返回的数据格式有误。");
        }
    }

    private static bool Official(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return true;
        var url = address.Trim().TrimEnd('/');
        return url.Equals(Origin, StringComparison.OrdinalIgnoreCase)
            || url.Equals(Origin + "/v1", StringComparison.OrdinalIgnoreCase)
            || url.Equals(Origin + "/anthropic", StringComparison.OrdinalIgnoreCase);
    }

    private static string Money(string currency, decimal value)
    {
        string symbol = currency == "CNY" ? "¥" : "$";
        if (value is > 0 and < .01m) return "<" + symbol + "0.01";
        return symbol + value.ToString("F2", CultureInfo.InvariantCulture);
    }
}
