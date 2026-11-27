using Microsoft.Win32;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Antigravity.Connect;

public static class Discovery
{
    public static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static List<Installation> FindInstallations(string? custom = null)
    {
        var found = new Dictionary<string, Installation>(StringComparer.OrdinalIgnoreCase);
        void Add(string? path, string source)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                path = Environment.ExpandEnvironmentVariables(path.Trim('"'));
                if (Directory.Exists(path)) path = Path.Combine(path, "Antigravity.exe");
                path = Path.GetFullPath(path);
                if (!File.Exists(path) || !Path.GetFileName(path).Equals("Antigravity.exe", StringComparison.OrdinalIgnoreCase)) return;
                found.TryAdd(path, new(path, FileVersionInfo.GetVersionInfo(path).ProductVersion ?? "未知版本", source));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        Add(custom, "指定位置");
        foreach (var p in Process.GetProcessesByName("Antigravity"))
        {
            using (p) { try { Add(p.MainModule?.FileName, "运行中的程序"); } catch { } }
        }
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var app = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\Antigravity.exe");
            Add(app?.GetValue("") as string, "应用注册表");
            foreach (var uninstall in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            {
                using var root = hive.OpenSubKey(uninstall);
                if (root == null) continue;
                foreach (var sub in root.GetSubKeyNames())
                {
                    using var key = root.OpenSubKey(sub);
                    if ((key?.GetValue("DisplayName") as string)?.Contains("Antigravity", StringComparison.OrdinalIgnoreCase) != true) continue;
                    Add(key?.GetValue("InstallLocation") as string, "安装记录");
                    var icon = (key?.GetValue("DisplayIcon") as string)?.Split(',')[0].Trim('"');
                    Add(icon, "安装记录");
                }
            }
        }
        foreach (var parent in new[] { Path.Combine(Local, "Programs"), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            Add(Path.Combine(parent, "Antigravity", "Antigravity.exe"), "标准安装位置");
        foreach (var item in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            if (string.IsNullOrWhiteSpace(item)) continue;
            Add(Path.Combine(item, "Antigravity.exe"), "PATH");
            if (item.Contains("antigravity", StringComparison.OrdinalIgnoreCase)) Add(Path.Combine(item, "..", "Antigravity.exe"), "PATH");
        }
        foreach (var link in Shortcuts.Discover())
        {
            Add(link.Target, "快捷方式");
            Add(link.Icon?.Split(',')[0], "快捷方式图标");
        }
        foreach (var drive in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed))
            foreach (var sub in new[] { "Antigravity", @"Programs\Antigravity", @"Program Files\Antigravity", @"Apps\Antigravity", @"Gemini\Antigravity" })
                Add(Path.Combine(drive.RootDirectory.FullName, sub, "Antigravity.exe"), "其他磁盘标准位置");
        return found.Values.ToList();
    }

    public static string? NormalizeProxy(string? value, string scheme = "http")
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        value = value.Trim();
        if (!value.Contains("://")) value = scheme + "://" + value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Port is <= 0 or > 65535 || uri.UserInfo.Length > 0) return null;
        if (uri.Scheme is not ("http" or "https" or "socks5")) return null;
        if (uri.AbsolutePath is not ("" or "/") || uri.Query.Length > 0 || uri.Fragment.Length > 0) return null;
        return uri.GetLeftPart(UriPartial.Authority);
    }

    public static List<Route> FindRoutes(List<string> notes)
    {
        var candidates = new Dictionary<string, Route>(StringComparer.OrdinalIgnoreCase);
        void Add(string? raw, string source, string scheme = "http")
        {
            var normalized = NormalizeProxy(raw, scheme);
            if (normalized != null) candidates.TryAdd(normalized, new(normalized, source));
        }
        foreach (var name in new[] { "HTTPS_PROXY", "HTTP_PROXY", "ALL_PROXY" }) Add(Environment.GetEnvironmentVariable(name), "环境变量");
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
        {
            if (Convert.ToInt32(key?.GetValue("ProxyEnable") ?? 0) == 1)
            {
                var server = key?.GetValue("ProxyServer") as string;
                foreach (var part in (server ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var fields = part.Split('=', 2);
                    Add(fields[^1], "系统代理", fields.Length == 2 && fields[0] == "socks" ? "socks5" : "http");
                }
            }
            if (!string.IsNullOrWhiteSpace(key?.GetValue("AutoConfigURL") as string))
            {
                notes.Add("发现 PAC 自动代理：尝试解析 Google 登录与 API 的实际代理；每个域名可能有不同规则。");
                try
                {
                    foreach (var target in new[] { new Uri(NetworkProbe.Endpoints[0].Url), new Uri(NetworkProbe.Endpoints[2].Url) })
                    {
                        var proxy = HttpClient.DefaultProxy.GetProxy(target);
                        if (proxy != null && proxy != target) Add(proxy.ToString(), "系统 PAC");
                    }
                }
                catch { notes.Add("PAC 解析失败，继续检查本机代理监听端口。"); }
            }
        }
        var live = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        var ports = live.Select(x => x.Port).ToHashSet();
        var knownPorts = new[] {7890,7897,7891,1080,10808,10809,1087,1086,8080,8888,20171,2080};
        var owned = NativeTcp.Listeners().Where(x => IsProxyProcess(x.Pid)).Select(x => x.Port);
        // Probe only listeners belonging to known clients or conventional proxy ports; never scan remote hosts.
        foreach (var port in owned.Concat(knownPorts.Where(ports.Contains)).Distinct().Take(12))
        {
            var host = live.Any(x => x.Port == port && (x.Address.Equals(IPAddress.Any) || x.Address.Equals(IPAddress.Loopback))) ? "127.0.0.1" : "[::1]";
            Add($"{host}:{port}", "本机代理监听");
            Add($"{host}:{port}", "本机 SOCKS5", "socks5");
        }
        return new[] { new Route(null, "直连") }.Concat(candidates.Values.Take(28)).ToList();
    }
    private static bool IsProxyProcess(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return Regex.IsMatch(p.ProcessName, "clash|mihomo|v2ray|xray|sing-box|singbox|verge|nyanpasu|nekoray|hysteria", RegexOptions.IgnoreCase); }
        catch { return false; }
    }
}

internal static class NativeTcp
{
    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int family, int tableClass, uint reserved);
    public static IEnumerable<(int Port, int Pid)> Listeners()
    {
        var result = new List<(int,int)>();
        foreach (var family in new[] {2,23})
        {
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, 3, 0); // OWNER_PID_LISTENER
            if (size <= 0) continue;
            var ptr = Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedTcpTable(ptr, ref size, false, family, 3, 0) != 0) continue;
                int count = Marshal.ReadInt32(ptr);
                int rowSize = family == 2 ? 24 : 56;
                for (int i=0; i<count; i++)
                {
                    int offset = 4 + i * rowSize;
                    int portOffset = family == 2 ? 8 : 20;
                    int pidOffset = family == 2 ? 20 : 52;
                    var port = (Marshal.ReadByte(ptr, offset+portOffset) << 8) | Marshal.ReadByte(ptr, offset+portOffset+1);
                    result.Add((port, Marshal.ReadInt32(ptr, offset+pidOffset)));
                }
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }
        return result;
    }
}
