namespace Antigravity.Connect;
public static class ReportWriter
{
    public static string Summary(Diagnosis d)
    {
        var best = d.Selected ?? d.Routes.OrderByDescending(x => x.Score).FirstOrDefault();
        string route = best == null ? "未检测" : best.Route.Proxy == null ? "直连" : new Uri(best.Route.Proxy).Scheme;
        var codes = string.Join(" / ", d.Findings.Select(f => f.Id).Distinct());
        return $"Antigravity Connect 1.1.0 · {d.CheckedAt:yyyy-MM-dd HH:mm}\n" +
            $"找到应用 {(d.Installations.Count > 0 ? "是" : "否")} · 可用路径 {d.Routes.Count(r => r.Healthy)}/{d.Routes.Count}\n" +
            $"检测路径 {route} · 服务可达 {best?.Score ?? 0}/{NetworkProbe.Endpoints.Length}\n" +
            $"错误分类 {(codes.Length == 0 ? "暂无" : codes)}";
    }

    public static string Summary(GeminiDiagnostic d) =>
        $"Gemini Windows · {d.Config.Version ?? "未知版本"} · {d.CheckedAt:yyyy-MM-dd HH:mm}\n" +
        $"{GeminiAdvice.From(d).Title}\n直连 {d.Direct.Label} {d.Direct.Duration} · 系统代理 {d.Windows.Label} {d.Windows.Duration}\n" +
        $"代理解析 {d.Config.Preference} · 最近登录阶段 {d.Login.Phase}";
    public static void Write(string path,Diagnosis diagnosis)
    {
        // Explicit allow-list: no usernames, raw logs, screenshots, tokens, public IPs, or proxy credentials.
        var report=new
        {
            schema="antigravity-connect.diagnostic.v1",version="1.1.0",checkedAt=diagnosis.CheckedAt,
            platform=diagnosis.Platform,
            installations=diagnosis.Installations.Select(x=>new{version=x.Version,source=x.Source}),
            routes=diagnosis.Routes.Select(x=>new{kind=x.Route.Proxy==null?"direct":new Uri(x.Route.Proxy).Scheme,source=x.Route.Source,healthy=x.Healthy,probes=x.Probes}),
            findings=diagnosis.Findings.Select(x=>new{id=x.Id,title=x.Title,detail=x.Detail,evidence=x.Evidence,officialHelp=x.Url}),
            notes=diagnosis.Notes,
            limitation="Network reachability does not prove account eligibility or successful authentication."
        };
        JsonFile.Write(Path.GetFullPath(path),report);
    }
}
