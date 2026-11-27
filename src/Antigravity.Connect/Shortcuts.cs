using System.Runtime.InteropServices;

namespace Antigravity.Connect;

public record ShortcutInfo(string Path,string Target,string Arguments,string Icon,string WorkingDirectory,int WindowStyle);
public static class Shortcuts
{
    public static T Sta<T>(Func<T> operation)
    {
        if(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA) return operation();
        T? value=default; Exception? error=null;
        var thread=new Thread(()=>{try{value=operation();}catch(Exception ex){error=ex;}});
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(error!=null) throw new InvalidOperationException("快捷方式操作失败",error);
        return value!;
    }
    public static ShortcutInfo Read(string path) => Sta(()=>
    {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic link=shell.CreateShortcut(path);
        try{return new ShortcutInfo(path,(string)link.TargetPath,(string)link.Arguments,(string)link.IconLocation,(string)link.WorkingDirectory,(int)link.WindowStyle);}
        finally{Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
    });
    public static void Write(ShortcutInfo value) => Sta(()=>
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(value.Path)!);
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic link=shell.CreateShortcut(value.Path);
        try{link.TargetPath=value.Target;link.Arguments=value.Arguments;link.IconLocation=value.Icon;link.WorkingDirectory=value.WorkingDirectory;link.WindowStyle=value.WindowStyle;link.Description="Antigravity Connect · 自动选择可用网络";link.Save();return true;}
        finally{Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
    });
    public static List<ShortcutInfo> Discover()
    {
        var links=new List<ShortcutInfo>();
        foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)})
        {
            if(!Directory.Exists(root))continue;
            try
            {
                var options=new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=4,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint};
                foreach(var path in Directory.EnumerateFiles(root,"*Antigravity*.lnk",options).Take(50))
                    try{links.Add(Read(path));}catch{ }
            }
            catch(IOException){ }
        }
        return links;
    }
}

public static class Arguments
{
    [DllImport("shell32.dll",SetLastError=true,CharSet=CharSet.Unicode)] private static extern IntPtr CommandLineToArgvW(string command,out int count);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr ptr);
    public static string[] Split(string text)
    {
        var ptr=CommandLineToArgvW("app.exe "+text,out int count);
        if(ptr==IntPtr.Zero)throw new InvalidOperationException("无法解析启动参数");
        try{return Enumerable.Range(1,count-1).Select(i=>Marshal.PtrToStringUni(Marshal.ReadIntPtr(ptr,i*IntPtr.Size))!).ToArray();}
        finally{LocalFree(ptr);}
    }
    public static IEnumerable<string> WithoutProxy(IEnumerable<string> arguments)
    {
        bool skip=false;
        foreach(var arg in arguments)
        {
            if(skip){skip=false;continue;}
            if(arg is "--proxy-server" or "--proxy-pac-url" or "--proxy-bypass-list"){skip=true;continue;}
            if(arg.StartsWith("--proxy-server=") || arg.StartsWith("--proxy-pac-url=") || arg.StartsWith("--proxy-bypass-list=") || arg is "--no-proxy-server" or "--proxy-auto-detect")continue;
            yield return arg;
        }
    }
}
