using System.Globalization;

namespace Antigravity.Connect;

public enum GeminiPhase { NoAttempt, Waiting, Exchanging, ExchangeTimeout, Authorized, SignedIn, Failed, SessionFailed }

// A bounded, read-only view of the latest attempt. No log lines, IDs or URL parameters leave this parser.
public sealed record GeminiLoginLog
{
    public GeminiPhase Phase { get; private set; }
    public DateTimeOffset? Started { get; private set; }
    public DateTimeOffset? Callback { get; private set; }
    public DateTimeOffset? Exchange { get; private set; }
    public DateTimeOffset? Authorized { get; private set; }
    public DateTimeOffset? Completed { get; private set; }
    public DateTimeOffset? ResolverLoaded { get; private set; }
    public bool FixedProxy { get; private set; }
    public bool Readable { get; private set; } = true;

    public static GeminiLoginLog Read(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            long length = file.Length;
            file.Position = Math.Max(0, length - 512 * 1024);
            using var reader = new StreamReader(file);
            if (file.Position != 0) reader.ReadLine();
            return Parse(reader, DateTimeOffset.UtcNow);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new() { Readable = false };
        }
    }

    public static GeminiLoginLog Parse(TextReader input, DateTimeOffset now)
    {
        var result = new GeminiLoginLog();
        bool curlTimeout = false;
        while (input.ReadLine() is { } line)
        {
            int end = line.IndexOf(']');
            if (line.Length > 4096 || end is < 18 or > 35 || line[0] != '[' ||
                !DateTimeOffset.TryParse(line.AsSpan(1, end - 1), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var time) ||
                time < now.AddHours(-24) || time > now.AddMinutes(1)) continue;

            bool Has(string marker) => line.Contains(marker, StringComparison.Ordinal);
            if (Has("[argo_lib.cc:") && Has("enable_proxy_resolver="))
            {
                result = new() { ResolverLoaded = Has("enable_proxy_resolver=1") || Has("enable_proxy_resolver=true") ? time : null };
                curlTimeout = false;
                continue;
            }
            if (Has("[argo_lib.cc:") && Has("Enabling proxy resolver"))
            {
                result.ResolverLoaded = time;
                continue;
            }
            if (Has("[streamz]") && Has("sign_in_stage_latency_ms startup_auth_init completed"))
            {
                result = new() { ResolverLoaded = result.ResolverLoaded };
                curlTimeout = false;
                continue;
            }
            if (Has("[streamz]") && Has("sign_in_oauth_count ") && Has(" started "))
            {
                result = new() { Started = time, Phase = GeminiPhase.Waiting, ResolverLoaded = result.ResolverLoaded };
                curlTimeout = false;
                continue;
            }
            if (result.Started == null || time < result.Started || result.Phase is
                GeminiPhase.SignedIn or GeminiPhase.ExchangeTimeout or GeminiPhase.Failed or GeminiPhase.SessionFailed) continue;

            if (result.Phase == GeminiPhase.Waiting && Has("[oauth_http_server.cc:") && Has("Received ") && Has(" data bytes"))
                result.Callback ??= time;
            else if (Has("[oauth_credential.cc:") && Has("Exchanging authorization code"))
            {
                result.Exchange = time;
                result.Phase = GeminiPhase.Exchanging;
            }
            else if (result.Phase == GeminiPhase.Exchanging && Has("[proxy.cc:") && Has("Proxy type resolved to FIXED"))
                result.FixedProxy = true;
            else if (result.Phase == GeminiPhase.Exchanging && Has("[curl_api.cc:") && Has("Remapped curl code 28 to 86"))
                curlTimeout = true;
            else if (Has("[oauth_credential.cc:") && Has("Failed to exchange auth code"))
            {
                result.Phase = result.Callback != null && result.Exchange != null &&
                    (curlTimeout || Has("Transport error: 86")) ? GeminiPhase.ExchangeTimeout : GeminiPhase.Failed;
                result.Completed = time;
            }
            else if (Has("[streamz]") && Has("sign_in_oauth_count ") && Has(" failed "))
            {
                result.Phase = GeminiPhase.Failed;
                result.Completed = time;
            }
            else if (Has("[sign_in] startNewOAuth callback 0") ||
                (Has("[streamz]") && Has("sign_in_oauth_count ") && Has(" succeeded ")))
            {
                result.Authorized ??= time;
                result.Phase = GeminiPhase.Authorized;
            }
            else if (result.Phase == GeminiPhase.Authorized && Has("[streamz]") &&
                (Has("sign_in_cookie_exchange_count flow post_oauth succeeded") ||
                 Has("sign_in_stage_latency_ms cookie_exchange_flow succeeded") ||
                 Has("sign_in_daily_device_count succeeded")))
            {
                result.Completed = time;
                result.Phase = GeminiPhase.SignedIn;
            }
            else if (result.Phase == GeminiPhase.Authorized && Has("[streamz]") &&
                (Has("sign_in_cookie_exchange_count flow post_oauth failed") ||
                 Has("sign_in_stage_latency_ms cookie_exchange_flow failed")))
            {
                result.Completed = time;
                result.Phase = GeminiPhase.SessionFailed;
            }
        }
        return result;
    }
}
