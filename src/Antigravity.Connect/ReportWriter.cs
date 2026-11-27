namespace Antigravity.Connect;
public static class ReportWriter
{
    public static void Write(string path,Diagnosis diagnosis)
    {
        // Explicit allow-list: no usernames, raw logs, screenshots, tokens, public IPs, or proxy credentials.
        var report=new
        {
            schema="antigravity-connect.diagnostic.v1",version="1.0.0",checkedAt=diagnosis.CheckedAt,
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
