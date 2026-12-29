using Microsoft.Win32;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Antigravity.Connect;

public partial class MainWindow : Window
{
    private readonly string[] args;
    private readonly RepairService repair = new();
    private readonly List<Finding> imported = [];
    private Diagnosis? diagnosis;
    private CancellationTokenSource? cancellation;
    private string? customPath, preferredRoute;
    private string page = "Home";
    private bool busy, cancelAllowed, readingImage;
    private bool Demo => args.Contains("--preview");

    public MainWindow(string[] arguments)
    {
        args = arguments;
        LiquidTheme.Apply(Demo ? args.Contains("--light") : LiquidTheme.ReadLight());
        InitializeComponent();
        var index = Array.IndexOf(args, "--width");
        if (index >= 0 && index+1 < args.Length && int.TryParse(args[index+1], out int width))
            Width = Math.Clamp(width,940,1600);
        if (!Demo)
        {
            var area = SystemParameters.WorkArea;
            MinHeight = Math.Min(MinHeight,area.Height);
            Height = Math.Min(Height,area.Height);
            Width = Math.Min(Width,area.Width);
        }
        ThemeButton.IsEnabled = !SystemParameters.HighContrast;
        UpdateTheme();
        Workspace.SizeChanged += (_, _) => RefreshPanes(Workspace);
        StateChanged += (_,_) => FrameArea.Margin = WindowState == WindowState.Maximized ? new(23,7,23,23) : new(16,0,16,16);
        Loaded += Ready;
        Closing += (_,e) =>
        {
            if (Gemini.Writing || (busy && !cancelAllowed)) { e.Cancel = true; return; }
            Gemini.Stop();
            cancellation?.Cancel();
        };
    }

    private static void RefreshPanes(DependencyObject visual)
    {
        if (visual is GlassPanel pane) pane.InvalidateVisual();
        for (int i=0; i<VisualTreeHelper.GetChildrenCount(visual); i++)
            RefreshPanes(VisualTreeHelper.GetChild(visual,i));
    }

    private void UpdateTheme()
    {
        ThemeText.Text = LiquidTheme.Light ? "深色模式" : "浅色模式";
        Water.InvalidateVisual(); Dial.InvalidateVisual();
        Gemini.UpdateTheme();
    }
    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        LiquidTheme.Apply(!LiquidTheme.Light);
        UpdateTheme();
        if (!Demo)
            try { LiquidTheme.Save(); }
            catch { FooterLabel.Text = "主题已切换，未能保存偏好。"; }
    }
    private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private async void Ready(object sender, RoutedEventArgs e)
    {
        if (Demo)
        {
            PreviewPage(args.Contains("--gemini") ? "Gemini" : args.Contains("--region-preview") ? "Region" : "Home");
            int at = Array.IndexOf(args,"--screenshot");
            if (at >= 0 && at+1 < args.Length)
            {
                await Task.Delay(250);
                UpdateLayout();
                var bitmap = new RenderTargetBitmap((int)Workspace.ActualWidth, (int)Workspace.ActualHeight,96,96,PixelFormats.Pbgra32);
                bitmap.Render(Workspace);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var file = File.Create(args[at+1])) encoder.Save(file);
                Close();
            }
            return;
        }
        try { customPath = repair.Settings?.Target; } catch { FooterLabel.Text = "现有配置无法读取，已重新检测。"; }
        if (args.Contains("--gemini") && !args.Contains("--launch"))
        {
            ShowPage("Gemini");
            await Gemini.OpenAsync();
            return;
        }
        if (await Scan() && args.Contains("--launch") && diagnosis?.CanConfigure == true)
        {
            int? index = null;
            int at = Array.IndexOf(args,"--shortcut");
            if (at >= 0 && at+1 < args.Length && int.TryParse(args[at+1],out int parsed)) index = parsed;
            if (await Launch(false,index)) Close();
        }
    }

    private void ShowPage(string target)
    {
        page = target;
        foreach (Button nav in Navigation.Children.OfType<Button>())
            nav.Style = (Style)FindResource((string)nav.Tag == target ? "SelectedNav" : "Nav");
        Gemini.Visibility = target == "Gemini" ? Visibility.Visible : Visibility.Collapsed;
        StandardPages.Visibility = target == "Gemini" ? Visibility.Collapsed : Visibility.Visible;
        foreach (var panel in new[] { HomePage, RoutesPage, IssuesPage, RegionPage, HelpPage })
            panel.Visibility = panel.Name == target+"Page" ? Visibility.Visible : Visibility.Collapsed;
        (PageTitle.Text, PageIntro.Text) = target switch
        {
            "Routes" => ("网络路径", "按同一组 Google 服务比较连接。只可选择全部通过的路径。"),
            "Issues" => ("报错识别", "查看 Antigravity 的近期错误，或导入截图和文字辅助判断。"),
            "Region" => ("地区与账号", "核实账号归属、服务资格和本人验证要求。"),
            "Help" => ("使用说明", "根据遇到的问题，选择对应的工具。"),
            _ => ("连接诊断", "检查 Antigravity 的连接状态，为启动器选择可用网络。")
        };
        ScanActions.Visibility = target is "Home" or "Routes" ? Visibility.Visible : Visibility.Collapsed;
        FooterBar.Visibility = target is "Help" or "Region" ? Visibility.Collapsed : Visibility.Visible;
        RestoreButton.Visibility = target == "Home" ? Visibility.Visible : Visibility.Collapsed;
        FooterLabel.Text = target switch
        {
            "Routes" => "路径选择只用于 Antigravity。",
            "Issues" => "只导出故障分类，不含截图和输入原文。",
            _ => "只影响 Antigravity 的启动配置。"
        };
        MainScroll.ScrollToTop();
    }

    private async void Navigate_Click(object sender, RoutedEventArgs e)
    {
        if (Gemini.Writing || (busy && !cancelAllowed) || sender is not Button { Tag: string target }) return;
        if (page == target) { MainScroll.ScrollToTop(); return; }
        ShowPage(target);
        if (target == "Gemini")
        {
            await Gemini.OpenAsync();
        }
        else if (diagnosis == null && !busy && target is "Home" or "Routes" or "Issues") await Scan();
    }

    private void SetBusy(bool value, bool cancellable = false)
    {
        busy = value; cancelAllowed = cancellable;
        RepairButton.IsEnabled = LaunchButton.IsEnabled = !busy && diagnosis?.CanConfigure == true && !Demo;
        RestoreButton.IsEnabled = BrowseButton.IsEnabled = !busy && !Demo;
        ScanButton.IsEnabled = !busy && !Demo;
        ScanButton.Visibility = cancellable ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = cancellable ? Visibility.Visible : Visibility.Collapsed;
        ScanProgress.Visibility = cancellable ? Visibility.Visible : Visibility.Collapsed;
        CopyButton.IsEnabled = ExportButton.IsEnabled = !busy && diagnosis != null;
        AutoRoute.IsEnabled = !busy && preferredRoute != null;
        RouteList.IsEnabled = !busy;
    }

    private async Task<bool> Scan()
    {
        if (busy || Demo) return false;
        SetBusy(true,true);
        cancellation?.Dispose();
        var task = cancellation = new();
        StatePill.Text = "检测中";
        StatusTitle.Text = "正在检查连接";
        Dial.Ready = false; Dial.Passed = 0; Dial.InvalidateVisual();
        ScanProgress.Value = 0;
        try
        {
            var progress = new Progress<(int Percent,string Message)>(p =>
            {
                if (task != cancellation || !cancelAllowed) return;
                ScanProgress.Value = p.Percent;
                ProgressLabel.Text = $"检测 {p.Percent}%";
                StatusDetail.Text = p.Message;
            });
            var result = await new DiagnosticEngine().RunAsync(progress,task.Token,customPath);
            task.Token.ThrowIfCancellationRequested();
            result.Findings = imported.Concat(result.Findings).DistinctBy(x => x.Id).ToList();
            diagnosis = result;
            if (preferredRoute != null)
            {
                var match = FindPreferred(result, preferredRoute);
                if (match == null)
                {
                    preferredRoute = null;
                    FooterLabel.Text = "上次选择的路径未通过复检，已恢复自动选择。";
                }
                else result.Selected = match;
            }
            Display(result);
            return true;
        }
        catch (OperationCanceledException)
        {
            ProgressLabel.Text = StatePill.Text = "已取消";
            StatusTitle.Text = "检测已取消";
            StatusDetail.Text = "没有写入配置。可点击「重新检测」。";
            return false;
        }
        catch
        {
            ProgressLabel.Text = StatePill.Text = "需要检查";
            StatusTitle.Text = "检测未完成";
            StatusDetail.Text = "请先检查网络和本机文件的读取权限，再重新检测。";
            return false;
        }
        finally { SetBusy(false); }
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await Scan();
    private void Cancel_Click(object sender, RoutedEventArgs e) => cancellation?.Cancel();
    private async void Repair_Click(object sender, RoutedEventArgs e)
    {
        if (!await Scan() || diagnosis?.CanConfigure != true) return;
        SetBusy(true);
        StatePill.Text = "正在配置";
        try
        {
            StatusDetail.Text = await Task.Run(() => repair.Configure(diagnosis.Installations[0],diagnosis.Selected!,Environment.ProcessPath!));
            StatusTitle.Text = "快捷方式已配置";
            StatePill.Text = "已配置";
        }
        catch (Exception ex) { StatusTitle.Text = "配置未完成"; StatusDetail.Text = ex.Message; StatePill.Text = "需要检查"; return; }
        finally { SetBusy(false); }
        if (RestartAfterRepair.IsChecked == true) await Launch(true);
    }

    private async void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (await Scan()) await Launch(true);
    }
    private async Task<bool> Launch(bool restart, int? index = null)
    {
        if (diagnosis?.CanConfigure != true || Demo) return false;
        SetBusy(true);
        try
        {
            StatusDetail.Text = await repair.LaunchAsync(diagnosis.Installations[0],diagnosis.Selected!.Route,restart,index);
            StatusTitle.Text = "Antigravity 已启动";
            StatePill.Text = "等待验证";
            return true;
        }
        catch (Exception ex) { StatusDetail.Text = ex.Message; StatusTitle.Text = "启动需要处理"; return false; }
        finally { SetBusy(false); }
    }
    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (busy || Demo) return;
        if (MessageBox.Show(this,"还原由本工具修改的 Antigravity 快捷方式？后续自行修改的文件将保留。","恢复快捷方式",
            MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No) != MessageBoxResult.Yes) return;
        SetBusy(true);
        try
        {
            StatusDetail.Text = await Task.Run(repair.Restore);
            StatusTitle.Text = "恢复结果"; StatePill.Text = "配置已检查";
        }
        catch (Exception ex) { StatusDetail.Text = ex.Message; StatusTitle.Text = "恢复需要处理"; }
        finally { SetBusy(false); }
    }

    private async void Browse_Click(object sender, RoutedEventArgs e)
    {
        if (busy || Demo) return;
        var dialog = new OpenFileDialog { Title="选择 Antigravity.exe", Filter="Antigravity|Antigravity.exe" };
        if (dialog.ShowDialog(this) == true) { customPath = dialog.FileName; await Scan(); }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (diagnosis == null) return;
        var dialog = new SaveFileDialog { Title="导出脱敏诊断", FileName=$"AntigravityConnect-{DateTime.Now:yyyyMMdd-HHmm}.json", Filter="JSON 诊断|*.json" };
        if (dialog.ShowDialog(this) == true)
        {
            try { ReportWriter.Write(dialog.FileName,diagnosis); FooterLabel.Text = "已导出脱敏报告。"; }
            catch { FooterLabel.Text = "写入失败，请选择可写目录。"; }
        }
    }
    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (diagnosis == null) return;
        try { Clipboard.SetText(ReportWriter.Summary(diagnosis)); FooterLabel.Text = "已复制脱敏摘要。"; }
        catch { FooterLabel.Text = "剪贴板忙，请稍后再试。"; }
    }
    private void Link_Click(object sender,RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string url } || !Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme != "https") return;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
