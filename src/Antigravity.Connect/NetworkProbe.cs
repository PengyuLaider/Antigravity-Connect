using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.Json;

namespace Antigravity.Connect;

public static class NetworkProbe
{
    public static readonly (string Name, string Url, bool Discovery)[] Endpoints =
    [
        ("Google 登录", "https://accounts.google.com/.well-known/openid-configuration", true),
        ("令牌服务", "https://oauth2.googleapis.com/token", false),
        ("Cloud Code API", "https://cloudcode-pa.googleapis.com/", false),
        ("AI 编排 API", "https://businessaicode.googleapis.com/", false),
        // Consumer endpoint in Google's networking guide. The legacy sandbox host can redirect to a corporate sign-in page.
        ("IDE API", "https://daily-cloudcode-pa.googleapis.com/", false)
    ];

    public static bool IsTransportResponse(int status) =>
        status is >= 200 and < 300 or 400 or 401 or 403 or 404 or 405;

    public static async Task<RouteResult> CheckAsync(Route route, CancellationToken ct, int timeoutSeconds = 6)
    {
        using var handler = new SocketsHttpHandler
        {
            UseProxy = route.Proxy != null,
            Proxy = route.Proxy == null ? null : new WebProxy(route.Proxy),
            ConnectTimeout = TimeSpan.FromSeconds(timeoutSeconds),
            AllowAutoRedirect = false,
            UseCookies = false
        };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AntigravityConnect/1.1");
        var checks = Endpoints.Select(async e =>
        {
            var timer = Stopwatch.StartNew();
            try
            {
                using var response = await http.GetAsync(e.Url, HttpCompletionOption.ResponseHeadersRead, ct);
                var status = (int)response.StatusCode;
                bool ok;
                string detail;
                if (e.Discovery)
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                    // Limit the public discovery document; never read account endpoints or tokens.
                    await response.Content.LoadIntoBufferAsync(64 * 1024, timeout.Token);
                    var body = await response.Content.ReadAsStringAsync(timeout.Token);
                    ok = status == 200 && IsGoogleDiscovery(body);
                    detail = ok ? "登录发现文档验证通过" : "登录端点未返回预期文档";
                }
                else
                {
                    // Unauthenticated probes establish transport only. 401/403/404 are NOT login success.
                    ok = IsTransportResponse(status);
                    detail = ok ? $"HTTP {status} · 仅证明网络可达" : $"HTTP {status} · 需要检查";
                }
                return new Probe(e.Name, new Uri(e.Url).Host, ok, status, timer.ElapsedMilliseconds, detail);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return new Probe(e.Name, new Uri(e.Url).Host, false, null, timer.ElapsedMilliseconds, "连接超时"); }
            catch (HttpRequestException ex)
            {
                var detail = ex.HttpRequestError switch
                {
                    HttpRequestError.SecureConnectionError => "TLS 证书或握手失败",
                    HttpRequestError.NameResolutionError => "DNS 解析失败",
                    HttpRequestError.ProxyTunnelError => "代理隧道失败 / 检查认证",
                    _ => "连接失败 / 检查监听端口与网络"
                };
                return new Probe(e.Name, new Uri(e.Url).Host, false, null, timer.ElapsedMilliseconds, detail);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return new Probe(e.Name, new Uri(e.Url).Host, false, null, timer.ElapsedMilliseconds, "响应格式异常"); }
        });
        return new(route, (await Task.WhenAll(checks)).ToList());
    }
    public static bool IsGoogleDiscovery(string body)
    {
        try { using var doc = JsonDocument.Parse(body); return doc.RootElement.TryGetProperty("issuer", out var issuer) && issuer.GetString() == "https://accounts.google.com"; }
        catch (JsonException) { return false; }
    }
    public static RouteResult? Choose(IEnumerable<RouteResult> routes) => routes.Where(x => x.Healthy)
        .OrderBy(x => x.Route.Source is "系统代理" or "环境变量" ? 0 : x.Route.Proxy == null ? 1 : 2)
        .ThenBy(x => x.Latency).FirstOrDefault();
}
