using Microsoft.Win32;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Antigravity.Connect;

public partial class GeminiPage : UserControl
{
    private readonly GeminiPreferences preferences = new();
    private readonly DispatcherTimer watcher = new() { Interval = TimeSpan.FromSeconds(2) };
    private GeminiDiagnostic? current;
    private CancellationTokenSource? operation;
    private bool preview, reading, waitingForExit;
    private DateTime lastWrite;
    public bool Writing { get; private set; }

    public GeminiPage()
    {
        InitializeComponent();
        ConfigLocation.Text = GeminiPreferences.DisplayPath;
        watcher.Tick += async (_, _) => await ReadChanges();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) Stop();
            else if (!preview) watcher.Start();
        };
        Unloaded += (_, _) => Stop();
    }

    public void Stop()
    {
        watcher.Stop();
        operation?.Cancel();
    }

    public async Task OpenAsync()
    {
        if (operation != null || preview) return;
        watcher.Start();
        await RefreshAsync();
    }

    private void ShowMessage(string message, bool warning = false)
    {
        Feedback.Text = message;
        Feedback.Visibility = message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Feedback.Foreground = (Brush)FindResource(warning ? "Warning" : "Accent");
    }

    private void Buttons()
    {
        bool busy = operation != null;
        bool enabled = current?.Config.Preference == GeminiPreference.Enabled;
        bool canOffer = !enabled && current?.Login.Phase != GeminiPhase.SignedIn;
        EnableButton.Visibility = canOffer ? Visibility.Visible : Visibility.Collapsed;
        EnableButton.IsEnabled = !busy && current?.CanRepair == true;
        RefreshButton.IsEnabled = !busy;
        RefreshButton.Content = busy && !waitingForExit ? "检测中…" : "重新检测";
        RefreshButton.Style = (Style)FindResource(canOffer && current?.CanRepair == true ? typeof(Button) : "Primary");
        StartButton.Content = waitingForExit ? "取消等待" : "启动 Gemini";
        StartButton.IsEnabled = waitingForExit || (!busy && current?.Config.Installed == true);
        CopyButton.IsEnabled = ExportButton.IsEnabled = !busy && current != null;
        UndoButton.IsEnabled = !busy && current?.Config.Backup == GeminiBackup.Available;
    }

    private async Task RefreshAsync(bool enable = false)
    {
        if (preview || operation != null) return;
        using var task = operation = new();
        ShowMessage("");
        Buttons();
        try
        {
            var result = await GeminiDiagnostic.ScanAsync(preferences, task.Token);
            task.Token.ThrowIfCancellationRequested();
            if (enable && result.CanRepair)
            {
                Writing = true;
                bool changed = await Task.Run(preferences.Enable);
                result = result with { Config = preferences.Inspect() };
                ShowMessage(changed ? "已保存。请从系统托盘退出 Gemini，再点「启动 Gemini」。" : "该开关已经启用，保留现有配置。");
            }
            else if (enable) ShowMessage("复检结果已变化，本次未写入文件。请查看最新诊断。", true);
            Display(result);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { ShowMessage("操作未完成。请检查文件权限、配置格式和代理，再重新检测。原有备份会保留。", true); }
        finally { Writing = false; operation = null; Buttons(); }
    }

    // Refresh only local evidence on change. A timer tick never sends a request or launches an app.
    private async Task ReadChanges()
    {
        if (preview || reading || current == null || (operation != null && !waitingForExit) || !IsVisible) return;
        reading = true;
        var previous = current;
        try
        {
            var stamp = File.GetLastWriteTimeUtc(preferences.Log);
            if (stamp == lastWrite && File.GetLastWriteTimeUtc(preferences.ConfigPath) ==
                (current.Config.ModifiedAt?.UtcDateTime ?? DateTime.FromFileTimeUtc(0))) return;
            var update = await Task.Run(() => (config: preferences.Inspect(), login: GeminiLoginLog.Read(preferences.Log)));
            if (previous != current || !IsVisible || Writing) return;
            lastWrite = stamp;
            if (update.config != previous.Config || update.login != previous.Login)
            {
                if (!waitingForExit) ShowMessage("");
                Display(previous with { Config = update.config, Login = update.login });
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        finally { reading = false; }
    }

    private record Step(string Title, string Detail, Brush Color, Geometry Icon);
    private Step Stage(string name, string detail, bool done, bool problem = false)
    {
        var color = (Brush)FindResource(problem ? "Warning" : done ? "Accent" : "Muted");
        return new(name, detail, color, Geometry.Parse(problem ? "M8,3 L8,9 M8,12 L8,12.3" :
            done ? "M2,8 L6,12 L14,4" : "M3,8 H13"));
    }
    private static string Duration(DateTimeOffset? from, DateTimeOffset? to)
    {
        if (from == null || to == null || to < from) return "";
        var span = to.Value - from.Value;
        return span.TotalSeconds >= 1 ? $" · {span.TotalSeconds:0.00} s" : $" · {span.TotalMilliseconds:0} ms";
    }

    private void Display(GeminiDiagnostic d)
    {
        current = d;
        var advice = GeminiAdvice.From(d);
        var config = d.Config;
        var log = d.Login;
        Headline.Text = advice.Title;
        Summary.Text = advice.Detail;
        BadgeText.Text = advice.Badge;
        BadgeText.Foreground = (Brush)FindResource(advice.Warn ? "Warning" : "Accent");
        ClientLabel.Text = !config.Installed ? "未检测到客户端" : "Gemini  " + (config.Version ?? "Windows 版");
        CheckedLabel.Text = preview ? "离线预览" : $"网络检测  {d.CheckedAt:HH:mm:ss}";

        bool timedOut = log.Phase == GeminiPhase.ExchangeTimeout;
        bool failed = log.Phase == GeminiPhase.Failed;
        bool signedIn = log.Phase == GeminiPhase.SignedIn;
        CallbackStage.Content = Stage("浏览器回调", log.Callback is {} time ? $"已收到 · {time.LocalDateTime:HH:mm:ss}"
            : log.Phase == GeminiPhase.Waiting ? "等待确认" : "暂无记录", log.Callback != null);
        ExchangeStage.Content = Stage("换取凭证", timedOut ? "超时" + Duration(log.Exchange, log.Completed)
            : log.Authorized != null ? "成功" + Duration(log.Exchange, log.Authorized)
            : failed ? "未完成" : log.Exchange != null ? "等待响应" : "暂无记录", log.Authorized != null, timedOut || failed);
        SessionStage.Content = Stage("客户端会话", signedIn ? $"已建立 · {log.Completed?.LocalDateTime:HH:mm:ss}"
            : log.Phase == GeminiPhase.SessionFailed ? "建立失败" : timedOut || failed ? "未建立"
            : log.Authorized != null ? "等待建立" : "暂无记录", signedIn, log.Phase == GeminiPhase.SessionFailed);
        void MeasureRoute(GeminiProbe probe, TextBlock status, TextBlock timeLabel)
        {
            status.Text = probe.Label;
            timeLabel.Text = probe.Duration;
            status.Foreground = (Brush)FindResource(probe.State switch
            {
                GeminiReach.Ok => "Accent", GeminiReach.NoProxy or GeminiReach.Unchecked => "Muted", _ => "Warning"
            });
        }
        MeasureRoute(d.Direct, DirectStatus, DirectTime);
        MeasureRoute(d.Windows, ProxyStatus, ProxyTime);
        ConfigState.Text = config.Preference switch
        {
            GeminiPreference.Enabled => "已启用", GeminiPreference.Disabled => "已关闭",
            GeminiPreference.Unreadable => "无法读取", _ => "未设置"
        };
        ConfigState.Foreground = (Brush)FindResource(config.Preference == GeminiPreference.Enabled ? "Accent" : "Ink");
        LoadState.Text = d.Loaded ? "已加载" : log.Readable ? "暂无记录" : "日志不可用";
        BackupHint.Text = config.Backup switch
        {
            GeminiBackup.Available => "已为本次修改保留备份。可点「撤销修复」恢复之前的设置。",
            GeminiBackup.Conflict => "后续修改受保护。已保留当前配置和原始备份。",
            _ when config.Preference == GeminiPreference.Enabled => "原有设置已保留。本工具没有修改记录，无需撤销。",
            _ => "修改前自动备份。只影响当前用户的 Gemini 设置。"
        };
        GuideTitle.Text = signedIn ? "下次登录" : "修复后怎么登录";
        Guide.Text = signedIn
            ? "保持现有网络设置，按平时的方式打开 Gemini 即可。若再次回到登录页，点「重新检测」查看最新结果。"
            : "先点「启动 Gemini」。若它正在运行，请在两分钟内从任务栏托盘退出，工具会自动重开。随后点「登录」，在浏览器确认账号。保留本页即可查看进度。";
        Footnote.Text = preview ? "界面演示 · 所有数值均为示例，不执行修复。" :
            log.Readable ? "本机分析近 24 小时的登录记录，不上传日志或账号信息。" :
            "未读到登录日志。请打开一次 Gemini，再重新检测。";
        Buttons();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void Enable_Click(object sender, RoutedEventArgs e)
    {
        if (preview || current?.CanRepair != true) return;
        if (MessageBox.Show(Window.GetWindow(this),
            "将备份原有配置，只把 EnableProxyResolver 设为 true，让 Gemini 使用现有的 Windows 代理。\n\n" +
            GeminiPreferences.DisplayPath + "\n\n不会更改系统代理或强制关闭应用。是否继续？",
            "启用 Gemini 代理解析", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await RefreshAsync(enable: true);
    }

    private async void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (preview || operation != null || current?.Config.Backup != GeminiBackup.Available) return;
        if (MessageBox.Show(Window.GetWindow(this), "还原启用前的 Gemini 配置？原来没有配置文件时，只移除本工具创建的文件。后续修改将保留。",
            "撤销 Gemini 修复", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        using var task = operation = new();
        Writing = true;
        Buttons();
        try
        {
            var changed = await Task.Run(preferences.Restore);
            ShowMessage(changed ? "原配置已还原，请从系统托盘退出并重新打开 Gemini。" : "没有需要还原的配置。");
        }
        catch { ShowMessage("文件已有变更或暂时无法恢复，已保留现有配置。请重新检测。", true); }
        finally
        {
            Writing = false;
            operation = null;
            Display(current with { Config = preferences.Inspect() });
        }
    }

    private bool IsGeminiRunning()
    {
        foreach (string name in new[] { "Gemini", "GeminiAppLauncher" })
        {
            var clients = Process.GetProcessesByName(name);
            try
            {
                foreach (var process in clients)
                {
                    try
                    {
                        if (process.MainModule?.FileName is string path &&
                            path.StartsWith(preferences.Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
            }
            finally { foreach (var process in clients) process.Dispose(); }
        }
        return false;
    }

    private async void Start_Click(object sender, RoutedEventArgs e)
    {
        if (preview) return;
        if (waitingForExit) { operation?.Cancel(); return; }
        if (operation != null) return;
        using var task = operation = new();
        try
        {
            if (IsGeminiRunning())
            {
                waitingForExit = true;
                Buttons();
                ShowMessage("Gemini 正在运行。请在右下角托盘右键 Gemini 并选「退出」。两分钟内退出后会自动重开，离开本页即取消。");
                task.CancelAfter(TimeSpan.FromMinutes(2));
                do { await Task.Delay(1000, task.Token); } while (IsGeminiRunning());
            }
            task.Token.ThrowIfCancellationRequested();
            var exe = preferences.Exe;
            if (!File.Exists(exe) || FileVersionInfo.GetVersionInfo(exe).CompanyName != "Google LLC")
                throw new IOException();
            using var app = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = preferences.Root, UseShellExecute = false })
                ?? throw new IOException();
            ShowMessage("已请求启动 Gemini。请在客户端登录，本页会自动更新。");
        }
        catch (OperationCanceledException) { ShowMessage("等待已结束，未启动 Gemini。"); }
        catch { ShowMessage("无法确认或启动 Gemini，请从 Windows 开始菜单手动打开。", true); }
        finally { waitingForExit = false; operation = null; Buttons(); }
    }

    public void UpdateTheme()
    {
        if (current != null) Display(current);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (current == null || preview) return;
        try { Clipboard.SetText(ReportWriter.Summary(current)); ShowMessage("已复制脱敏摘要。"); }
        catch { ShowMessage("剪贴板忙，请稍后再试。", true); }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (preview || current == null) return;
        var dialog = new SaveFileDialog { Title = "导出 Gemini 脱敏诊断", FileName = $"Gemini-{DateTime.Now:yyyyMMdd-HHmm}.json", Filter = "JSON 诊断|*.json" };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try { current.WriteReport(dialog.FileName); ShowMessage("已导出诊断，不包含代理地址、账号或日志原文。"); }
        catch { ShowMessage("导出失败，请选择可写入的位置。", true); }
    }

    public void Preview(GeminiDiagnostic example)
    {
        preview = true;
        Stop();
        Display(example);
    }
}
