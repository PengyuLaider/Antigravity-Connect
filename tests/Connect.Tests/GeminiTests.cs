using Antigravity.Connect;
using System.IO;
using System.Text;
using System.Text.Json;

internal static partial class Program
{
    private static readonly DateTimeOffset Clock = new(2026, 12, 20, 14, 32, 0, TimeSpan.Zero);
    private const string Begin = "[streamz] Recorded sign-in Streamz metric: sign_in_oauth_count overlay_new_account started none";
    private const string Callback = "[oauth_http_server.cc:227] Received 898 data bytes for client-1";
    private const string Exchange = "[oauth_credential.cc:832] Exchanging authorization code";
    private const string Timeout = "[oauth_credential.cc:847] Failed to exchange auth code. Transport error: 86";
    private const string Failed = "[streamz] sign_in_oauth_count overlay_new_account failed consent_timeout";
    private const string Resolver = "[argo_lib.cc:150] Enabling proxy resolver";
    private const string Fixed = "[proxy.cc:165] Proxy type resolved to FIXED";
    private const string Authorized = "[sign_in] startNewOAuth callback 0";
    private const string SignedIn = "[streamz] sign_in_cookie_exchange_count flow post_oauth succeeded none";
    private static string Line(int ms, string text) => $"[{Clock.AddMilliseconds(ms).UtcDateTime:O}] [INFO] {text}\n";
    private static GeminiLoginLog Events(params string[] markers) =>
        GeminiLoginLog.Parse(new StringReader(string.Concat(markers.Select((s,i) => Line(i * 1000, s)))), Clock.AddMinutes(2));

    private static GeminiDiagnostic Example(bool success)
    {
        var log = (success ? Line(-1000, Resolver) : "") + Line(0, Begin) + Line(7210, Callback) + Line(7211, Exchange) +
            (success ? Line(7230, Fixed) + Line(7927, Authorized) + Line(12100, SignedIn)
                     : Line(13219, Timeout) + Line(13221, Failed));
        var config = new GeminiConfig(true, "1.29.3",
            success ? GeminiPreference.Enabled : GeminiPreference.Absent,
            success ? GeminiBackup.Available : GeminiBackup.None, success ? Clock.AddMinutes(-1) : null);
        return new(config, GeminiLoginLog.Parse(new StringReader(log), Clock.AddMinutes(1)),
            new(GeminiReach.Timeout, 6005), new(GeminiReach.Ok, 473, 400), Clock.AddMinutes(1));
    }

    private static void GeminiTests(string root)
    {
        Check("报错导入识别 Gemini 凭证超时，不误认一般授权失败", () =>
        {
            Assert(FaultCatalog.Analyze("Failed to exchange auth code. Transport error: 86","test").Any(x => x.Id=="gemini-exchange"));
            Assert(!FaultCatalog.Analyze("startNewOAuth callback 4","test").Any(x => x.Id=="gemini-exchange"));
        });
        Check("手选网络路径复测失效即放弃", () =>
        {
            var d = new Diagnosis { Routes=[Result("http://localhost:9000"),Result(null)] };
            Assert(MainWindow.FindPreferred(d,"direct")?.Route.Proxy == null && MainWindow.FindPreferred(d,"direct") != null);
            Assert(MainWindow.FindPreferred(d,"http://localhost:9000") == d.Routes[0]);
            d.Routes[0] = Result("http://localhost:9000",3);
            Assert(MainWindow.FindPreferred(d,"http://localhost:9000") == null);
            Assert(MainWindow.FindPreferred(d,"http://localhost:9001") == null);
        });
        Check("复制摘要不带路径、代理地址、输入原文", () =>
        {
            var d = new Diagnosis { Installations=[new(@"C:\Users\PRIVATE\executable", "1.0","test")],
                Routes=[Result("http://intranet.private:3128")],
                Findings=FaultCatalog.Analyze("connection refused PRIVATE","local") };
            var text = ReportWriter.Summary(d)+ReportWriter.Summary(Example(false));
            Assert(text.Contains("5/5") && !text.Contains("PRIVATE") && !text.Contains("3128") && !text.Contains("intranet"));
        });
        Check("旧登录成功与当前网络故障分开呈现", () =>
        {
            var d = Example(true) with { Windows=new(GeminiReach.Tls) };
            Assert(!d.CanRepair && GeminiAdvice.From(d).Warn && d.Login.Phase == GeminiPhase.SignedIn);
        });
        Check("解析关闭标记和重复开启标记不会误判", () =>
        {
            Assert(Events("[argo_lib.cc:94] enable_proxy_resolver=false").ResolverLoaded == null);
            Assert(Events(Begin, Callback, Exchange, Resolver, Authorized, SignedIn).Phase == GeminiPhase.SignedIn);
        });
        GeminiPreferences Setup(byte[]? existing = null)
        {
            var prefs = new GeminiPreferences(Path.Combine(root, "测试 文件", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(prefs.Root);
            File.WriteAllText(prefs.Exe, "fixture");
            if (existing != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(prefs.ConfigPath)!);
                File.WriteAllBytes(prefs.ConfigPath, existing);
            }
            return prefs;
        }
        void ExpectRefusal(Func<bool> change)
        {
            try { change(); }
            catch (Exception ex) when (ex is JsonException or IOException or ArgumentException) { return; }
            throw new Exception("Expected refusal");
        }
        Check("Gemini 只读检测不创建目录或修改文件", () =>
        {
            var p = Setup();
            var state = p.Inspect();
            Assert(state.Installed && state.Preference == GeminiPreference.Absent);
            Assert(!Directory.Exists(Path.GetDirectoryName(p.ConfigPath)) && !File.Exists(p.BackupPath));
        });
        Check("Gemini 新建单开关、重复启用、撤销不留配置", () =>
        {
            var p = Setup();
            Assert(p.Enable());
            using var doc = JsonDocument.Parse(File.ReadAllBytes(p.ConfigPath));
            Assert(doc.RootElement.EnumerateObject().Count() == 1 && doc.RootElement.GetProperty(GeminiPreferences.Key).GetBoolean());
            var backup = File.ReadAllBytes(p.BackupPath);
            Assert(!p.Enable() && backup.SequenceEqual(File.ReadAllBytes(p.BackupPath)));
            Assert(p.Inspect().Backup == GeminiBackup.Available && p.Restore() && !p.Restore());
            Assert(!File.Exists(p.BackupPath) && !File.Exists(p.ConfigPath));
        });
        Check("Gemini 保留中文、嵌套键和原始 BOM，字节级撤销", () =>
        {
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(
                "{\r\n  \"extra\": {\"中文\":[false,7]}, \"EnableProxyResolver\": false\r\n}\r\n")).ToArray();
            var p = Setup(bytes);
            Assert(p.Inspect().Preference == GeminiPreference.Disabled && p.Enable());
            using var doc = JsonDocument.Parse(File.ReadAllBytes(p.ConfigPath));
            Assert(doc.RootElement.GetProperty("extra").GetProperty("中文")[1].GetInt32() == 7);
            Assert(p.Restore() && bytes.SequenceEqual(File.ReadAllBytes(p.ConfigPath)));
        });
        Check("Gemini 保留事先手动启用的设置，不接管撤销", () =>
        {
            byte[] bytes = "{ \"EnableProxyResolver\": true, \"other\": 42 }"u8.ToArray();
            var p = Setup(bytes);
            Assert(!p.Enable() && !p.Restore() && !File.Exists(p.BackupPath));
            Assert(bytes.SequenceEqual(File.ReadAllBytes(p.ConfigPath)));
        });
        Check("Gemini 用户后改文件时拒绝撤销与覆盖", () =>
        {
            var p = Setup();
            p.Enable();
            File.WriteAllText(p.ConfigPath, "{\"new\":1}");
            Assert(p.Inspect().Backup == GeminiBackup.Conflict);
            ExpectRefusal(p.Restore); ExpectRefusal(p.Enable);
            Assert(File.ReadAllText(p.ConfigPath) == "{\"new\":1}" && File.Exists(p.BackupPath));
        });
        Check("Gemini 恢复写入中断的原始状态并允许重试", () =>
        {
            var p = Setup("{}"u8.ToArray());
            p.Enable();
            File.WriteAllText(p.ConfigPath, "{}");
            Assert(p.Enable() && p.Restore() && File.ReadAllText(p.ConfigPath) == "{}");
        });
        Check("Gemini 后续删除文件不会被自动重建覆盖", () =>
        {
            var p = Setup("{\"legacy\":true}"u8.ToArray());
            p.Enable();
            File.Delete(p.ConfigPath);
            ExpectRefusal(p.Restore);
            Assert(!File.Exists(p.ConfigPath) && File.Exists(p.BackupPath));
        });
        Check("Gemini 损坏的备份不影响现有文件", () =>
        {
            var p = Setup();
            p.Enable();
            var bytes = File.ReadAllBytes(p.ConfigPath);
            File.WriteAllText(p.BackupPath, "{\"Original\":\"e30=\",\"AppliedHash\":\"bad\"}");
            ExpectRefusal(p.Restore);
            Assert(p.Inspect().Preference == GeminiPreference.Unreadable && File.ReadAllBytes(p.ConfigPath).SequenceEqual(bytes));
        });
        Check("Gemini 格式异常、重复键、非布尔和大小写冲突全部保留", () =>
        {
            foreach (string broken in new[] { "", "{", "null", "[]", "{\"a\":true,\"a\":false}",
                "{\"EnableProxyResolver\":null}", "{\"EnableProxyResolver\":\"false\"}", "{\"enableproxyresolver\":false}" })
            {
                var p = Setup(Encoding.UTF8.GetBytes(broken));
                Assert(p.Inspect().Preference == GeminiPreference.Unreadable, "Accepted invalid input " + broken);
                ExpectRefusal(p.Enable);
                Assert(!File.Exists(p.BackupPath) && File.ReadAllText(p.ConfigPath) == broken);
            }
        });
        Check("Gemini 安装缺失时不落盘", () =>
        {
            var p = new GeminiPreferences(Path.Combine(root, "absent"));
            ExpectRefusal(p.Enable);
            Assert(!p.Inspect().Installed && !File.Exists(p.BackupPath));
        });
        Check("Gemini 真实失败顺序识别回调后六秒超时", () =>
        {
            var d = Example(false);
            Assert(d.Login.Phase == GeminiPhase.ExchangeTimeout && d.CanRepair && GeminiAdvice.From(d).Warn);
            Assert((d.Login.Completed - d.Login.Exchange)?.TotalMilliseconds == 6008);
        });
        Check("Gemini 空参数 OAuth 错误仅作为通路证据", () =>
        {
            Assert(GeminiProbe.IsOAuthError(400, "{\"error\":\"invalid_request\"}"));
            Assert(!GeminiProbe.IsOAuthError(200, "{\"error\":\"invalid_request\"}"));
            Assert(!GeminiProbe.IsOAuthError(400, "<html>portal</html>"));
            Assert(!GeminiProbe.IsOAuthError(400, "{\"error\":\"access_denied\"}"));
            Assert(!GeminiProbe.IsOAuthError(407, "{}"));
        });
        Check("Gemini 未找到可用系统代理时禁止修复", () =>
        {
            foreach (var state in Enum.GetValues<GeminiReach>().Where(x => x != GeminiReach.Ok))
                Assert(!(Example(false) with { Windows = new(state) }).CanRepair);
        });
        Check("Gemini 未回调、授权失败和会话失败不判定代理超时", () =>
        {
            Assert(Events(Begin).Phase == GeminiPhase.Waiting);
            Assert(Events(Begin, Failed).Phase == GeminiPhase.Failed);
            Assert(Events(Begin, Exchange, Timeout).Phase == GeminiPhase.Failed);
            Assert(Events(Begin, Callback, Exchange, Authorized).Phase == GeminiPhase.Authorized);
            var session = Events(Begin, Callback, Exchange, Authorized, "[streamz] sign_in_cookie_exchange_count flow post_oauth failed none");
            Assert(session.Phase == GeminiPhase.SessionFailed && !(Example(false) with { Login = session }).CanRepair);
        });
        Check("Gemini 成功覆盖上次超时，新登录再次清空旧结果", () =>
        {
            var ok = Events(Begin, Callback, Exchange, Timeout, Failed, Resolver, Begin, Callback, Exchange, Fixed, Authorized, SignedIn);
            Assert(ok.Phase == GeminiPhase.SignedIn && ok.FixedProxy && ok.ResolverLoaded != null);
            Assert(Events(Begin, Callback, Exchange, Authorized, SignedIn, Begin).Phase == GeminiPhase.Waiting);
            Assert(Example(true).Loaded && !Example(true).CanRepair);
        });
        Check("Gemini 重启与过期日志清除旧结论", () =>
        {
            Assert(Events(Begin, Callback, Exchange, Timeout, Resolver, "[streamz] sign_in_stage_latency_ms startup_auth_init completed").Phase == GeminiPhase.NoAttempt);
            Assert(GeminiLoginLog.Parse(new StringReader(Line(0, Begin)), Clock.AddDays(2)).Phase == GeminiPhase.NoAttempt);
            Assert(Events("[streamz] sign_in_daily_device_count succeeded").Phase == GeminiPhase.NoAttempt);
        });
        Check("Gemini 报告排除原始日志、安装路径、账号和凭证", () =>
        {
            var log = Events(Begin, Callback, Exchange, "[info] test@example.org ?code=PRIVATE https://127.0.0.1:9876", Fixed, Authorized, SignedIn);
            var output = Path.Combine(root, "sanitized.json");
            (Example(true) with { Login = log }).WriteReport(output);
            var text = File.ReadAllText(output);
            Assert(text.Contains("SignedIn") && text.Contains("antigravity-connect.gemini.v1"));
            foreach (var value in new[] { "PRIVATE", "test@example.org", "127.0.0.1", "AppData", "sys_preferences", "client-1", "oauth_http_server" })
                Assert(!text.Contains(value));
        });
    }
}
