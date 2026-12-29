using Antigravity.Connect;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;

internal static partial class Program
{
    private static int passed,failed;
    private static readonly List<object> Results=[];
    private static void Check(string name,Action action)
    {
        try{action();passed++;Console.WriteLine("PASS "+name);Results.Add(new{name,pass=true});}
        catch(Exception e){failed++;Console.WriteLine("FAIL "+name+": "+e.Message);Results.Add(new{name,pass=false,error=e.Message});}
    }
    private static void Assert(bool condition,string message="Assertion failed"){if(!condition)throw new Exception(message);}
    private static RouteResult Result(string? proxy,int score=5,string source="本机代理监听")=>new(new(proxy,source),NetworkProbe.Endpoints.Select((e,i)=>new Probe(e.Name,new Uri(e.Url).Host,i<score,200,100,"fixture")).ToList());
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--render") return RenderPages(args[1]);
        var root=Path.Combine(Path.GetTempPath(),"AntigravityConnect-Tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        GeminiTests(root);
        Check("IDE 连接探测使用公开服务地址，拒绝登录重定向与代理限制", () =>
        {
            Assert(NetworkProbe.Endpoints.Any(e => new Uri(e.Url).Host == "daily-cloudcode-pa.googleapis.com"));
            Assert(!NetworkProbe.Endpoints.Any(e => e.Url.Contains(".sandbox.")));
            Assert(new[] {200,204,401,403,404}.All(NetworkProbe.IsTransportResponse));
            Assert(new[] {300,301,302,307,308,407,408,429,500,503}.All(code => !NetworkProbe.IsTransportResponse(code)));
        });
        Check("地区提示优先于泛化资格提示",()=>{var f=FaultCatalog.Analyze("Sorry this account is ineligible. It is not currently available in your location","fixture");Assert(f.Any(x=>x.Id=="region")&&!f.Any(x=>x.Id=="eligibility"));});
        Check("无法确定地区独立分类",()=>Assert(FaultCatalog.Analyze("Unable to determine your account's location","fixture").Any(x=>x.Id=="location-unknown")));
        Check("OCR换行不影响识别",()=>Assert(FaultCatalog.Analyze("not currently available\nin your location","fixture").Any(x=>x.Id=="region")));
        Check("泛化资格错误不伪判地区",()=>{var f=FaultCatalog.Analyze("Your account is not eligible. Authentication failed","fixture");Assert(f.Any(x=>x.Id=="eligibility")&&!f.Any(x=>x.Id=="region"));});
        Check("403不直接判定地区或封禁",()=>Assert(FaultCatalog.Analyze("HTTP 403 forbidden","fixture").Count==0));
        Check("正常日志不触发",()=>Assert(FaultCatalog.Analyze("Auth succeeded. Proxy connected. Model loaded.","fixture").Count==0));
        foreach(var fixture in new[]{("age","verify your age"),("organization","admin_policy_enforced"),("proxy-auth","HTTP 407 Proxy Authentication Required"),("tls","x509: certificate has expired"),("timeout","context deadline exceeded"),("refused","ECONNREFUSED"),("dns","ERR_NAME_NOT_RESOLVED"),("quota","RESOURCE_EXHAUSTED"),("server","HTTP 503 service unavailable"),("oauth","invalid_grant"),("verification","Verification Required"),("account-disabled","service has been disabled for violation of terms"),("unknown-error","unexpected error")})
            Check("故障分类 "+fixture.Item1,()=>Assert(FaultCatalog.Analyze(fixture.Item2,"fixture").Any(x=>x.Id==fixture.Item1)));
        Check("HTTP默认协议和自定义端口",()=>Assert(Discovery.NormalizeProxy("127.0.0.1:32345")=="http://127.0.0.1:32345"));
        Check("SOCKS5与IPv6",()=>Assert(Discovery.NormalizeProxy("socks5://[::1]:3321")=="socks5://[::1]:3321"));
        Check("拒绝代理密码与路径",()=>Assert(Discovery.NormalizeProxy("http://user:secret@localhost:8080")==null && Discovery.NormalizeProxy("http://localhost:8080/secret")==null));
        Check("拒绝无效协议端口",()=>Assert(Discovery.NormalizeProxy("ftp://localhost:23")==null && Discovery.NormalizeProxy("localhost:999999")==null));
        Check("健康直连优于无配置的代理",()=>Assert(NetworkProbe.Choose([Result("http://localhost:7890"),Result(null)])!.Route.Proxy==null));
        Check("健康系统代理保持用户现有路径",()=>Assert(NetworkProbe.Choose([Result(null),Result("http://localhost:23001",5,"系统代理")])!.Route.Proxy!=null));
        Check("直连失败选择经过完整验证的代理",()=>Assert(NetworkProbe.Choose([Result(null,1),Result("socks5://localhost:23001")])!.Route.Proxy!.StartsWith("socks5")));
        Check("不将部分连通算作修复成功",()=>Assert(NetworkProbe.Choose([Result(null,3),Result("http://localhost:7890",2)])==null));
        Check("Google登录发现文档需要正确issuer",()=>Assert(NetworkProbe.IsGoogleDiscovery("{\"issuer\":\"https://accounts.google.com\"}")&&!NetworkProbe.IsGoogleDiscovery("{\"issuer\":\"https://example.org\"}")&&!NetworkProbe.IsGoogleDiscovery("<html>portal</html>")));
        Check("代理启动参数和回调绕过",()=>{var p=RepairService.BuildStartInfo(@"C:\apps\Antigravity.exe",new("http://localhost:3489","fixture"),["--proxy-server=bad:1","--user-data-dir",@"C:\路径 含空格","--disable-extensions"]);Assert(p.Environment["HTTPS_PROXY"]=="http://localhost:3489");Assert(p.Environment["NO_PROXY"]!.Contains("::1"));Assert(p.ArgumentList.Contains(@"C:\路径 含空格")&&!p.ArgumentList.Any(x=>x.Contains("bad:1")));Assert(!p.UseShellExecute);});
        Check("直连移除继承代理且不改全局环境",()=>{var previous=Environment.GetEnvironmentVariable("ALL_PROXY");Environment.SetEnvironmentVariable("ALL_PROXY","http://localhost:8888");try{var p=RepairService.BuildStartInfo(@"C:\apps\Antigravity.exe",new(null,"fixture"),[]);Assert(!p.Environment.ContainsKey("ALL_PROXY")&&p.ArgumentList.Contains("--no-proxy-server"));Assert(Environment.GetEnvironmentVariable("ALL_PROXY")=="http://localhost:8888");}finally{Environment.SetEnvironmentVariable("ALL_PROXY",previous);}});
        Check("命令行保留中文、引号及路径空格",()=>{var items=Arguments.WithoutProxy(Arguments.Split("--proxy-server bad:1 --user-data-dir \"C:\\中文 路径\" --no-proxy-server --disable-extensions")).ToArray();Assert(items.SequenceEqual(new[]{"--user-data-dir",@"C:\中文 路径","--disable-extensions"}));});
        Check("原生快捷方式完整配置、幂等与字节恢复",()=>
        {
            var area=Path.Combine(root,"roundtrip");Directory.CreateDirectory(area);var target=Path.Combine(area,"Antigravity.exe");File.WriteAllText(target,"test fixture");
            var lnk=Path.Combine(area,"original.lnk");var original=new ShortcutInfo(lnk,target,"--user-data-dir \"C:\\test space\"",target+",1",area,1);Shortcuts.Write(original);var bytes=File.ReadAllBytes(lnk);
            var service=new RepairService(Path.Combine(area,"managed"));service.Configure(new(target,"fixture","test"),Result("http://localhost:4321"),Environment.ProcessPath!,[original]);
            Assert(Shortcuts.Read(lnk).Target==service.LauncherPath);Assert(Shortcuts.Read(lnk).Icon==original.Icon);Assert(service.Settings!.LastProxy=="http://localhost:4321");
            service.Configure(new(target,"fixture","test"),Result("http://localhost:9876"),Environment.ProcessPath!,[Shortcuts.Read(lnk)]);Assert(service.Settings!.LastProxy=="http://localhost:9876");
            Assert(JsonFile.Read<BackupManifest>(service.ManifestPath)!.Entries.Count==1);
            service.Restore();Assert(File.ReadAllBytes(lnk).SequenceEqual(bytes));Assert(!service.IsConfigured);
        });
        Check("恢复保留用户后续快捷方式改动",()=>
        {
            var area=Path.Combine(root,"conflict");Directory.CreateDirectory(area);var target=Path.Combine(area,"Antigravity.exe");File.WriteAllText(target,"fixture");var lnk=Path.Combine(area,"original.lnk");var original=new ShortcutInfo(lnk,target,"",target+",0",area,1);Shortcuts.Write(original);
            var service=new RepairService(Path.Combine(area,"managed"));service.Configure(new(target,"fixture","test"),Result(null),Environment.ProcessPath!,[original]);
            Shortcuts.Write(Shortcuts.Read(lnk) with{Arguments="--user-edited"});var bytes=File.ReadAllBytes(lnk);var message=service.Restore();Assert(File.ReadAllBytes(lnk).SequenceEqual(bytes)&&message.Contains("保留"));
        });
        Check("无可用网络时不写任何配置",()=>
        {
            var service=new RepairService(Path.Combine(root,"no-route"));bool threw=false;try{service.Configure(new("missing","test","test"),Result(null,0),Environment.ProcessPath!,[]);}catch(InvalidOperationException){threw=true;}Assert(threw&&!Directory.Exists(service.Root));
        });
        Check("诊断报告排除本机路径、代理和原始证据",()=>
        {
            var report=Path.Combine(root,"report.json");var d=new Diagnosis{Installations=[new(@"C:\Users\PRIVATE\Antigravity.exe","1.0","test")],Routes=[Result("http://private-proxy.example:1234")]};ReportWriter.Write(report,d);var json=File.ReadAllText(report);Assert(!json.Contains("PRIVATE")&&!json.Contains("private-proxy"));using var parsed=JsonDocument.Parse(json);Assert(parsed.RootElement.GetProperty("schema").GetString()=="antigravity-connect.diagnostic.v1");
        });
        Check("Windows本地OCR识别截图并分类",()=>
        {
            var visual=new DrawingVisual();using(var draw=visual.RenderOpen()){draw.DrawRectangle(Brushes.White,null,new Rect(0,0,1000,220));var text=new FormattedText("Not currently available in your location",CultureInfo.GetCultureInfo("en-US"),FlowDirection.LeftToRight,new Typeface("Segoe UI"),34,Brushes.Black,1);draw.DrawText(text,new Point(25,70));}
            var bitmap=new RenderTargetBitmap(1000,220,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var data=new MemoryStream();encoder.Save(data);
            var recognized=Task.Run(()=>EvidenceScanner.ReadImageBytesAsync(data.ToArray())).GetAwaiter().GetResult();Assert(FaultCatalog.Analyze(recognized,"OCR test").Any(x=>x.Id=="region"),"OCR text did not classify region: "+recognized);
        });
        if(args.Length>1 && Directory.Exists(args[1]))
            foreach(var fixture in new[]{("region-unknown.png","location-unknown"),("eligibility.png","eligibility"),("timeout.png","timeout")})
                Check("真实论坛截图OCR "+fixture.Item1,()=>{var text=Task.Run(()=>EvidenceScanner.ReadImageAsync(Path.Combine(args[1],fixture.Item1))).GetAwaiter().GetResult();Assert(FaultCatalog.Analyze(text,"official forum screenshot").Any(x=>x.Id==fixture.Item2),"Image not classified as expected");});
        if(args.Length>2 && File.Exists(args[2]))
            Check("实际子进程继承代理与原参数",()=>
            {
                var output=Path.Combine(root,"child-process.json");var original=Environment.GetEnvironmentVariable("CONNECT_FIXTURE_REPORT");
                Environment.SetEnvironmentVariable("CONNECT_FIXTURE_REPORT",output);
                try
                {
                    var service=new RepairService(Path.Combine(root,"launch"));JsonFile.Write(service.SettingsPath,new ManagedSettings{Target=Path.GetFullPath(args[2]),OriginalArguments=["--user-data-dir",@"C:\中文 空格目录"]});
                    service.LaunchAsync(new(Path.GetFullPath(args[2]),"fixture","test"),new("http://localhost:34567","fixture"),false).GetAwaiter().GetResult();
                    Assert(File.Exists(output),"Child process did not produce evidence");using var doc=JsonDocument.Parse(File.ReadAllText(output));
                    Assert(doc.RootElement.GetProperty("https").GetString()=="http://localhost:34567");Assert(doc.RootElement.GetProperty("noProxy").GetString()=="localhost,127.0.0.1,::1");
                    Assert(doc.RootElement.GetProperty("arguments").EnumerateArray().Any(x=>x.GetString()==@"C:\中文 空格目录"));
                }
                finally{Environment.SetEnvironmentVariable("CONNECT_FIXTURE_REPORT",original);}
            });
        Console.WriteLine($"{passed} passed, {failed} failed");
        if(args.Length>0)JsonFile.Write(Path.GetFullPath(args[0]),new{passed,failed,results=Results});
        // All temporary artifacts remain isolated below a unique temp folder; no real shortcuts or app settings touched.
        return failed==0?0:1;
    }
}



