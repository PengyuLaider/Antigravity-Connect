using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Antigravity.Connect;

public enum GeminiReach { Unchecked, NoProxy, Ok, Timeout, Dns, Tls, ProxyError, Unexpected, Unavailable }
public record GeminiProbe(GeminiReach State = GeminiReach.Unchecked, long? Milliseconds = null, int? Status = null)
{
    private static readonly Uri Target = new("https://www.googleapis.com/oauth2/v4/token");
    public string Label => State switch
    {
        GeminiReach.Ok => "可达", GeminiReach.Timeout => "超时", GeminiReach.NoProxy => "此地址走直连",
        GeminiReach.Tls => "证书或握手失败", GeminiReach.Dns => "域名解析失败",
        GeminiReach.ProxyError => "代理连接失败", GeminiReach.Unavailable => "连接失败",
        GeminiReach.Unexpected => "响应异常", _ => "未检测"
    };
    public string Duration => Milliseconds is long ms ? ms >= 1000 ? $"{ms / 1000d:0.00} s" : $"{ms} ms" : "—";

    public static bool IsOAuthError(int status, string body)
    {
        if (status != 400) return false;
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String &&
                error.GetString() is "invalid_request" or "unsupported_grant_type" or "invalid_client" or "invalid_grant";
        }
        catch (JsonException) { return false; }
    }

    private static Uri? ResolveWindowsProxy()
    {
        // This API reads Windows settings, not the process HTTPS_PROXY used by the IDE launcher.
#pragma warning disable SYSLIB0014
        var system = WebRequest.GetSystemWebProxy();
#pragma warning restore SYSLIB0014
        var uri = system.GetProxy(Target);
        if (uri == null || uri == Target) return null;
        string? value = Discovery.NormalizeProxy(uri.AbsoluteUri);
        return value == null ? throw new InvalidOperationException() : new Uri(value);
    }

    public static async Task<GeminiProbe> RunAsync(bool viaWindows, CancellationToken ct)
    {
        var timer = Stopwatch.StartNew();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(6));
        var token = deadline.Token;
        try
        {
            var uri = viaWindows ? await Task.Run(ResolveWindowsProxy, token).WaitAsync(token) : null;
            if (viaWindows && uri == null) return new(GeminiReach.NoProxy);
            using var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false, UseCookies = false, UseProxy = uri != null,
                Proxy = uri == null ? null : new WebProxy(uri), ConnectTimeout = TimeSpan.FromSeconds(6)
            };
            using var client = new HttpClient(handler) { MaxResponseContentBufferSize = 16384 };
            // Deliberately empty, never replay a user's actual login request.
            using var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("grant_type", "") });
            using var response = await client.PostAsync(Target, content, token);
            int code = (int)response.StatusCode;
            var state = code == 407 ? GeminiReach.ProxyError :
                IsOAuthError(code, await response.Content.ReadAsStringAsync(token)) ? GeminiReach.Ok : GeminiReach.Unexpected;
            return new(state, timer.ElapsedMilliseconds, code);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return new(GeminiReach.Timeout, timer.ElapsedMilliseconds); }
        catch (HttpRequestException e)
        {
            return new(e.HttpRequestError switch
            {
                HttpRequestError.SecureConnectionError => GeminiReach.Tls,
                HttpRequestError.NameResolutionError => GeminiReach.Dns,
                HttpRequestError.ProxyTunnelError => GeminiReach.ProxyError,
                _ => GeminiReach.Unavailable
            }, timer.ElapsedMilliseconds);
        }
        catch (Exception e) when (e is not OperationCanceledException) { return new(GeminiReach.Unavailable); }
    }
}

public record GeminiDiagnostic(GeminiConfig Config, GeminiLoginLog Login,
    GeminiProbe Direct, GeminiProbe Windows, DateTimeOffset CheckedAt)
{
    public bool Loaded => Config.Preference == GeminiPreference.Enabled &&
        Login.ResolverLoaded != null && Login.ResolverLoaded >= Config.ModifiedAt?.AddSeconds(-1);

    public bool CanRepair => Config.Installed && Config.Preference is GeminiPreference.Absent or GeminiPreference.Disabled
        && Config.Backup == GeminiBackup.None && Windows.State == GeminiReach.Ok
        && Login.Phase is GeminiPhase.NoAttempt or GeminiPhase.ExchangeTimeout;

    public static async Task<GeminiDiagnostic> ScanAsync(GeminiPreferences preferences, CancellationToken ct)
    {
        var config = await Task.Run(preferences.Inspect, ct);
        GeminiProbe[] probes = config.Installed ? await Task.WhenAll(
            GeminiProbe.RunAsync(false, ct), GeminiProbe.RunAsync(true, ct)) : [new(), new()];
        return new(config, GeminiLoginLog.Read(preferences.Log), probes[0], probes[1], DateTimeOffset.Now);
    }

    public void WriteReport(string path)
    {
        // Strict allow-list. No proxy server, command line, log text, local paths, backup or account data.
        object ProbeInfo(GeminiProbe p) => new { p.State, p.Status, p.Milliseconds };
        var report = new
        {
            schema = "antigravity-connect.gemini.v1", version = "1.1.0", checkedAt = CheckedAt,
            client = new { Config.Installed, Config.Version, Config.Preference, Config.Backup, resolverObserved = Loaded },
            login = Login, direct = ProbeInfo(Direct), systemProxy = ProbeInfo(Windows),
            canRepair = CanRepair, note = "HTTP 400 with the expected OAuth error confirms transport only."
        };
        JsonFile.Write(Path.GetFullPath(path), JsonSerializer.SerializeToElement(report, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Converters = { new JsonStringEnumConverter() }
        }));
    }
}
