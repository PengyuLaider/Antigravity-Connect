namespace Antigravity.Connect;

public class DiagnosticEngine
{
    public async Task<Diagnosis> RunAsync(IProgress<(int Percent,string Message)> progress, CancellationToken ct, string? custom = null, bool readWindow = true)
    {
        var result = new Diagnosis();
        progress.Report((5,"识别 Antigravity 安装位置"));
        result.Installations = await Task.Run(() => Discovery.FindInstallations(custom),ct);
        progress.Report((15,"读取系统代理与本机监听端口"));
        var routes = await Task.Run(() => Discovery.FindRoutes(result.Notes),ct).WaitAsync(TimeSpan.FromSeconds(12),ct);
        progress.Report((25,$"验证 {routes.Count} 条候选路径"));
        using var concurrency = new SemaphoreSlim(4);
        int done=0;
        var tasks = routes.Select(async route =>
        {
            await concurrency.WaitAsync(ct);
            try { return await NetworkProbe.CheckAsync(route,ct); }
            finally { concurrency.Release();int count=Interlocked.Increment(ref done);progress.Report((25+count*50/routes.Count,$"网络测试 {count}/{routes.Count}")); }
        });
        result.Routes=(await Task.WhenAll(tasks)).ToList();
        result.Selected=NetworkProbe.Choose(result.Routes);
        progress.Report((80,"检查近期错误证据"));
        result.Findings=await Task.Run(()=>EvidenceScanner.ReadRecentLogs(result.Notes),ct);
        if(readWindow)
        {
            try
            {
                var visible=await EvidenceScanner.ReadVisibleErrorAsync();
                result.Findings=visible.Concat(result.Findings).DistinctBy(x=>x.Id).ToList();
                if(visible.Count==0) result.Notes.Add("当前窗口未读到明确报错；可导入截图补充识别。");
            }
            catch {result.Notes.Add("窗口文字/OCR 不可用；已使用近期日志，可导入截图或文字。");}
        }
        if(result.Installations.Count==0) result.Findings.Insert(0,new("missing-app","未找到 Antigravity","已搜索标准安装目录、运行进程、注册表和快捷方式。如使用自定义便携目录，可在界面选择 EXE。","下载 Antigravity",OfficialLinks.Download,"本机检测"));
        if(result.Selected==null) result.Findings.Insert(0,new("no-route","暂无通过检查的网络路径","请连接可用网络，或在已安装的代理客户端恢复连接后重新检测。工具不会凭空提供代理服务，也不会关闭证书验证。","查看网络要求","https://antigravity.google/docs/enterprise","实时网络测试"));
        result.Notes.Add("网络可达只代表连接正常，不等于账号已登录、地区合规或模型服务可用。");
        progress.Report((100,"诊断完成"));
        return result;
    }
}
