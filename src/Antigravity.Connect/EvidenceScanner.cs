using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

using Windows.Storage.Streams;

namespace Antigravity.Connect;

public static class EvidenceScanner
{
    public static List<Finding> ReadRecentLogs(List<string> notes)
    {
        var roots = new[] { Path.Combine(Discovery.Roaming,"Antigravity","logs"), Path.Combine(Discovery.Profile,".gemini","antigravity","logs"), Path.Combine(Discovery.Profile,".gemini","antigravity","log"), Path.Combine(Discovery.Profile,".gemini","antigravity-ide","logs"), Path.Combine(Discovery.Profile,".antigravity","logs") };
        var files = new List<FileInfo>();
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 5, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
                files.AddRange(Directory.EnumerateFiles(root,"*",options).Take(2000).Where(x => Path.GetExtension(x) is ".log" or ".txt").Select(x => new FileInfo(x)).Where(x => x.LastWriteTimeUtc > DateTime.UtcNow.AddHours(-24)));
            }
            catch (IOException) { notes.Add("部分日志目录无法读取。"); }
        }
        var findings = new List<Finding>();
        int read = 0;
        foreach (var file in files.OrderByDescending(x => x.LastWriteTimeUtc).Take(10))
        {
            try
            {
                using var stream = new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete);
                bool truncated = stream.Length > 96 * 1024;
                if (truncated) stream.Seek(-96*1024,SeekOrigin.End);
                using var reader = new StreamReader(stream, Encoding.UTF8, true);
                if (truncated) reader.ReadLine();
                var text = reader.ReadToEnd();
                // Findings carry only the rule and time, never log contents or filenames that may identify projects.
                findings.AddRange(FaultCatalog.Analyze(text,$"最近日志 · {file.LastWriteTime:MM-dd HH:mm}（可能包含已恢复的历史错误）"));
                read++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        notes.Add(read == 0 ? "未找到近 24 小时可读日志；没有日志不等于没有故障。" : $"已检查 {read} 份近期日志尾部；仅保留故障类别，不保存日志原文。");
        return findings.DistinctBy(x => x.Id).ToList();
    }

    public static async Task<List<Finding>> ReadVisibleErrorAsync()
    {
        var work = Task.Run(async () =>
        {
            foreach (var p in Process.GetProcessesByName("Antigravity"))
            {
                using (p)
                {
                    if (p.MainWindowHandle == IntPtr.Zero) continue;
                    try
                    {
                        var element = AutomationElement.FromHandle(p.MainWindowHandle);
                        var nodes = element.FindAll(TreeScope.Descendants, new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)));
                        var text = new StringBuilder();
                        foreach (AutomationElement node in nodes.Cast<AutomationElement>().Take(180))
                            if (!node.Current.IsPassword && !node.Current.IsOffscreen) text.AppendLine(node.Current.Name);
                        var hits = FaultCatalog.Analyze(text.ToString(), "当前 Antigravity 窗口文字");
                        if (hits.Count > 0) return hits;
                        // Only capture the Antigravity window, not the desktop or other applications.
                        if (!IsIconic(p.MainWindowHandle))
                        {
                            var png = CaptureWindow(p.MainWindowHandle);
                            if (png != null) return FaultCatalog.Analyze(await ReadImageBytesAsync(png),"当前 Antigravity 窗口 · 本地 OCR");
                        }
                    }
                    catch { /* UI providers may not expose content. Logs and manual import remain available. */ }
                }
            }
            return new List<Finding>();
        });
        return await work.WaitAsync(TimeSpan.FromSeconds(7));
    }

    public static async Task<string> ReadImageAsync(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > 20*1024*1024) throw new InvalidOperationException("请选择小于 20 MB 的报错截图。");
        return await ReadImageBytesAsync(await File.ReadAllBytesAsync(path));
    }
    public static async Task<string> ReadImageBytesAsync(byte[] data)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0))) { writer.WriteBytes(data); await writer.StoreAsync(); }
        stream.Seek(0);
        var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
        if (decoder.PixelWidth > OcrEngine.MaxImageDimension || decoder.PixelHeight > OcrEngine.MaxImageDimension)
            throw new InvalidOperationException("截图尺寸过大，请裁剪到报错区域再导入。");
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied);
        var engine = OcrEngine.TryCreateFromUserProfileLanguages() ?? OcrEngine.TryCreateFromLanguage(new Language("en-US"));
        if (engine == null) throw new InvalidOperationException("Windows 未安装可用的 OCR 语言。可直接粘贴错误文字进行识别。");
        var result = await engine.RecognizeAsync(bitmap);
        return result.Text;
    }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd,out Rect rect);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd,IntPtr dc);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hWnd,IntPtr dc,uint flags);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int width,int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left,Top,Right,Bottom; }
    private static byte[]? CaptureWindow(IntPtr handle)
    {
        if (!GetWindowRect(handle,out var r)) return null;
        int w=r.Right-r.Left, h=r.Bottom-r.Top;
        if (w<20 || h<20 || w>4096 || h>4096) return null;
        var dc=GetWindowDC(handle); var mem=CreateCompatibleDC(dc); var bitmap=CreateCompatibleBitmap(dc,w,h); var old=SelectObject(mem,bitmap);
        try
        {
            if (!PrintWindow(handle,mem,2)) return null;
            var source=Imaging.CreateBitmapSourceFromHBitmap(bitmap,IntPtr.Zero,System.Windows.Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(source));
            using var output=new MemoryStream();encoder.Save(output);return output.ToArray();
        }
        finally { SelectObject(mem,old);DeleteObject(bitmap);DeleteDC(mem);ReleaseDC(handle,dc); }
    }
}

