using System.Diagnostics;
using System.Security.Cryptography;

namespace Antigravity.Connect;

public class ManagedSettings
{
    public string Target {get;set;}="";
    public string[] OriginalArguments {get;set;}=[];
    public string? LastProxy {get;set;}
    public DateTimeOffset ConfiguredAt {get;set;}=DateTimeOffset.Now;
}
public class BackupEntry
{
    public string Path {get;set;}="";
    public string? OriginalBase64 {get;set;}
    public string? AppliedHash {get;set;}
    public string[] OriginalArguments {get;set;}=[];
}
public class BackupManifest
{
    public List<BackupEntry> Entries {get;set;}=[];
    public bool Active {get;set;}
}
public class RepairService
{
    public string Root {get;}
    public string SettingsPath=>Path.Combine(Root,"settings.json");
    public string ManifestPath=>Path.Combine(Root,"shortcut-backup.json");
    public string LauncherPath=>Path.Combine(Root,"AntigravityConnect.exe");
    public RepairService(string? root=null){Root=root??Path.Combine(Discovery.Local,"AntigravityConnect");}
    public ManagedSettings? Settings=>JsonFile.Read<ManagedSettings>(SettingsPath);
    public bool IsConfigured=>JsonFile.Read<BackupManifest>(ManifestPath)?.Active==true && Settings!=null;
    public static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    private static bool Under(string path,string root)=>Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);

    public string Configure(Installation app,RouteResult route,string sourceExe,List<ShortcutInfo>? testLinks=null)
    {
        if(!route.Healthy)throw new InvalidOperationException("网络检查尚未通过，未写入配置。");
        if(!File.Exists(app.Path))throw new FileNotFoundException("Antigravity 安装位置已变化，请重新检测。");
        Directory.CreateDirectory(Root);
        using var guard=new Mutex(false,@"Local\AntigravityConnect.Repair");
        if(!guard.WaitOne(0))throw new InvalidOperationException("另一个窗口正在配置，请稍后再试。");
        try
        {
            if(!Path.GetFullPath(sourceExe).Equals(Path.GetFullPath(LauncherPath),StringComparison.OrdinalIgnoreCase))
            {
                var staged=LauncherPath+".new";File.Copy(sourceExe,staged,true);File.Move(staged,LauncherPath,true);
            }
            var manifest=JsonFile.Read<BackupManifest>(ManifestPath)??new();
            if(!manifest.Active && manifest.Entries.Count>0)throw new InvalidOperationException("检测到未完成的恢复记录，请先恢复后再配置。");
            var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var start=Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
            var links=testLinks??Shortcuts.Discover().Where(x=>Under(x.Path,desktop)||Under(x.Path,start)).Where(x=>
                x.Target.Equals(app.Path,StringComparison.OrdinalIgnoreCase) ||
                x.Target.Equals(LauncherPath,StringComparison.OrdinalIgnoreCase) ||
                // Support the tutorial's legacy batch shortcut only when the icon points at the discovered installation.
                (Path.GetFileName(x.Target).Equals("cmd.exe",StringComparison.OrdinalIgnoreCase) && x.Icon.Split(',')[0].Equals(app.Path,StringComparison.OrdinalIgnoreCase) && x.Arguments.Contains("launch_proxy",StringComparison.OrdinalIgnoreCase))).ToList();
            if(links.Count==0)
                links.Add(new(Path.Combine(start,"Programs","Antigravity Connect.lnk"),app.Path,"",app.Path+",0",Path.GetDirectoryName(app.Path)!,1));
            foreach(var link in links)
            {
                var existing=manifest.Entries.FirstOrDefault(x=>x.Path.Equals(link.Path,StringComparison.OrdinalIgnoreCase));
                if(existing!=null && File.Exists(link.Path) && existing.AppliedHash!=Hash(link.Path))
                    throw new InvalidOperationException("快捷方式在上次配置后被修改，请先恢复或保留该修改后再试。");
            }
            var added=new List<BackupEntry>();
            foreach(var link in links)
            {
                if(manifest.Entries.Any(x=>x.Path.Equals(link.Path,StringComparison.OrdinalIgnoreCase)))continue;
                var args=link.Target.Equals(app.Path,StringComparison.OrdinalIgnoreCase)?Arguments.WithoutProxy(Arguments.Split(link.Arguments)).ToArray():Array.Empty<string>();
                var entry=new BackupEntry{Path=link.Path,OriginalBase64=File.Exists(link.Path)?Convert.ToBase64String(File.ReadAllBytes(link.Path)):null,OriginalArguments=args};
                manifest.Entries.Add(entry);added.Add(entry);
            }
            manifest.Active=true;
            JsonFile.Write(ManifestPath,manifest); // Write-ahead backup before any shortcut mutation.
            var settings=new ManagedSettings{Target=app.Path,LastProxy=route.Route.Proxy,OriginalArguments=manifest.Entries.FirstOrDefault()?.OriginalArguments??[]};
            JsonFile.Write(SettingsPath,settings);
            foreach(var link in links)
            {
                var entry=manifest.Entries.First(x=>x.Path.Equals(link.Path,StringComparison.OrdinalIgnoreCase));
                int index=manifest.Entries.IndexOf(entry);
                Shortcuts.Write(link with{Target=LauncherPath,Arguments=$"--launch --shortcut {index}",Icon=string.IsNullOrWhiteSpace(link.Icon)?app.Path+",0":link.Icon,WorkingDirectory=Path.GetDirectoryName(app.Path)!,WindowStyle=1});
                entry.AppliedHash=Hash(link.Path);
                JsonFile.Write(ManifestPath,manifest);
            }
            return $"已配置 {links.Count} 个快捷方式。以后启动时自动重测网络；原快捷方式已备份。";
        }
        finally{guard.ReleaseMutex();}
    }

    public string Restore()
    {
        using var guard=new Mutex(false,@"Local\AntigravityConnect.Repair");
        if(!guard.WaitOne(0))throw new InvalidOperationException("另一个窗口正在配置，请稍后再试。");
        try
        {
            var manifest=JsonFile.Read<BackupManifest>(ManifestPath);
            if(manifest==null || !manifest.Active)return "没有需要恢复的快捷方式。";
            var conflicts=new List<string>();
            foreach(var entry in manifest.Entries.ToList())
            {
                if(File.Exists(entry.Path) && entry.AppliedHash!=null && Hash(entry.Path)!=entry.AppliedHash)
                {conflicts.Add(Path.GetFileName(entry.Path));continue;}
                // For a crash between journal and hash, only replace a shortcut still owned by us or unchanged from its backup.
                if(File.Exists(entry.Path) && entry.AppliedHash==null)
                {
                    bool original=entry.OriginalBase64!=null && Convert.ToBase64String(File.ReadAllBytes(entry.Path))==entry.OriginalBase64;
                    if(!original && !Shortcuts.Read(entry.Path).Target.Equals(LauncherPath,StringComparison.OrdinalIgnoreCase)){conflicts.Add(Path.GetFileName(entry.Path));continue;}
                }
                if(entry.OriginalBase64==null){if(File.Exists(entry.Path))File.Delete(entry.Path);}
                else File.WriteAllBytes(entry.Path,Convert.FromBase64String(entry.OriginalBase64));
                manifest.Entries.Remove(entry);JsonFile.Write(ManifestPath,manifest);
            }
            manifest.Active=manifest.Entries.Count>0;JsonFile.Write(ManifestPath,manifest);
            if(!manifest.Active && File.Exists(SettingsPath))File.Delete(SettingsPath);
            return conflicts.Count>0 ? $"已恢复未冲突项目；{conflicts.Count} 个快捷方式有后续修改，已保留。备份在 {Root}" : "已恢复原快捷方式。自动网络启动配置已停用。";
        }
        finally{guard.ReleaseMutex();}
    }

    public static ProcessStartInfo BuildStartInfo(string target,Route route,IEnumerable<string> arguments)
    {
        var info=new ProcessStartInfo(target){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(target)!};
        foreach(var key in info.Environment.Keys.Where(x=>new[]{"HTTP_PROXY","HTTPS_PROXY","ALL_PROXY","NO_PROXY"}.Contains(x,StringComparer.OrdinalIgnoreCase)).ToArray())info.Environment.Remove(key);
        if(route.Proxy!=null)
        {
            info.Environment["HTTP_PROXY"]=route.Proxy;info.Environment["HTTPS_PROXY"]=route.Proxy;info.Environment["ALL_PROXY"]=route.Proxy;
            info.ArgumentList.Add("--proxy-server="+route.Proxy);
            info.ArgumentList.Add("--proxy-bypass-list=localhost;127.0.0.1;[::1]");
        }
        else info.ArgumentList.Add("--no-proxy-server");
        info.Environment["NO_PROXY"]="localhost,127.0.0.1,::1";
        foreach(var argument in Arguments.WithoutProxy(arguments))info.ArgumentList.Add(argument);
        return info;
    }

    public async Task<string> LaunchAsync(Installation app,Route route,bool restart,int? shortcutIndex=null)
    {
        var running=Process.GetProcessesByName("Antigravity").Where(p=>{try{return p.MainModule?.FileName?.Equals(app.Path,StringComparison.OrdinalIgnoreCase)==true;}catch{return false;}}).ToList();
        try
        {
            if(running.Count>0)
            {
                if(!restart)throw new InvalidOperationException("Antigravity 已运行。请保存工作并选择“正常重启并启动”，新代理参数需要在完整退出后生效。");
                foreach(var p in running.Where(x=>x.MainWindowHandle!=IntPtr.Zero))p.CloseMainWindow();
                var end=DateTime.UtcNow.AddSeconds(15);
                while(running.Any(x=>!x.HasExited)&&DateTime.UtcNow<end)await Task.Delay(250);
                if(running.Any(x=>!x.HasExited))throw new InvalidOperationException("Antigravity 仍在运行，可能正在等待保存文件。请处理应用内提示后再试；没有强制结束进程。");
            }
        }
        finally{foreach(var p in running)p.Dispose();}
        var settings=Settings;
        var args=settings?.OriginalArguments??[];
        var entries=JsonFile.Read<BackupManifest>(ManifestPath)?.Entries;
        if(shortcutIndex is >=0 && entries!=null && shortcutIndex<entries.Count)args=entries[shortcutIndex.Value].OriginalArguments;
        using var launched=Process.Start(BuildStartInfo(app.Path,route,args))??throw new InvalidOperationException("未能启动 Antigravity。");
        await Task.Delay(1500);
        if(launched.HasExited && launched.ExitCode!=0)throw new InvalidOperationException($"Antigravity 启动失败（退出码 {launched.ExitCode}）。");
        return "已使用检测到的网络路径启动。请在 Antigravity 中确认登录与模型请求。";
    }
}
