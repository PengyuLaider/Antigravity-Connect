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
    private readonly RepairService repair=new();
    private Diagnosis? diagnosis;
    private CancellationTokenSource? cancellation;
    private string? customPath;
    private bool busy;
    public MainWindow(string[] arguments)
    {
        InitializeComponent();args=arguments;
        var widthIndex=Array.IndexOf(args,"--width");
        if(widthIndex>=0 && widthIndex+1<args.Length && int.TryParse(args[widthIndex+1],out int previewWidth))Width=Math.Clamp(previewWidth,940,1600);
        if(SystemParameters.HighContrast)
        {
            Application.Current.Resources["Ink"]=SystemColors.WindowTextBrush;
            Application.Current.Resources["Muted"]=SystemColors.WindowTextBrush;
            Application.Current.Resources["Panel"]=SystemColors.WindowBrush;
            Application.Current.Resources["Accent"]=SystemColors.HighlightBrush;
        }
        Loaded+=Ready;
        if(SystemParameters.HighContrast)LayoutUpdated+=(s,e)=>ApplyHighContrast(this);
        Closing+=(s,e)=>{if(busy){e.Cancel=true;StatusDetail.Text="请先取消检测，或等待当前操作完成。";}else cancellation?.Cancel();};
    }
    private async void Ready(object sender,RoutedEventArgs e)
    {
        if(args.Contains("--preview"))
        {
            diagnosis=Preview();Display(diagnosis);StatePill.Text="演示数据";FooterLabel.Text="界面预览 · 此数据为演示，不代表本机检测";
            var at=Array.IndexOf(args,"--screenshot");
            if(at>=0 && at+1<args.Length)
            {
                await Task.Delay(400);UpdateLayout();
                if(args.Contains("--region-preview")){RegionPanel.BringIntoView();await Task.Delay(150);UpdateLayout();}
                var surface=(FrameworkElement)Content;
                var bitmap=new RenderTargetBitmap((int)surface.ActualWidth,(int)surface.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(surface);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using(var file=File.Create(args[at+1]))encoder.Save(file);
                Close();
            }
            return;
        }
        try{customPath=repair.Settings?.Target;}catch{StatusDetail.Text="现有配置无法读取，请重新检测。";}
        await Scan();
        if(args.Contains("--launch") && diagnosis?.CanConfigure==true)
        {
            int? index=null;var at=Array.IndexOf(args,"--shortcut");if(at>=0 && at+1<args.Length && int.TryParse(args[at+1],out int parsed))index=parsed;
            if(await Launch(false,index))Close();
        }
    }
    private void SetBusy(bool value,bool cancellable=false)
    {
        busy=value;RepairButton.IsEnabled=!value;ScanButton.IsEnabled=!value;LaunchButton.IsEnabled=!value;
        RestoreButton.IsEnabled=!value;ExportButton.IsEnabled=!value;
        CancelButton.Visibility=value && cancellable?Visibility.Visible:Visibility.Collapsed;
    }
    private static void ApplyHighContrast(DependencyObject root)
    {
        // Respect the actual OS palette, including controls created after diagnosis.
        if(root is TextBlock t && t.Foreground!=SystemColors.WindowTextBrush)t.Foreground=SystemColors.WindowTextBrush;
        if(root is Border b){if(b.Background!=SystemColors.WindowBrush)b.Background=SystemColors.WindowBrush;if(b.BorderBrush!=SystemColors.WindowTextBrush)b.BorderBrush=SystemColors.WindowTextBrush;}
        if(root is Grid g && g.Background!=null && g.Background!=SystemColors.WindowBrush)g.Background=SystemColors.WindowBrush;
        if(root is Control c && c.Foreground!=SystemColors.WindowTextBrush)c.Foreground=SystemColors.WindowTextBrush;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)ApplyHighContrast(VisualTreeHelper.GetChild(root,i));
    }
    private async Task<bool> Scan()
    {
        if(busy)return false;
        SetBusy(true,true);cancellation?.Dispose();cancellation=new();StatePill.Text="检测中";
        try
        {
            var progress=new Progress<(int Percent,string Message)>(p=>{ScanProgress.Value=p.Percent;ProgressLabel.Text=p.Message;});
            diagnosis=await new DiagnosticEngine().RunAsync(progress,cancellation.Token,customPath);
            Display(diagnosis);return true;
        }
        catch(OperationCanceledException){StatusTitle.Text="检测已取消";StatusDetail.Text="尚未写入任何配置。";StatePill.Text="已取消";return false;}
        catch(Exception ex){StatusTitle.Text="检测未完成";StatusDetail.Text=ex.Message;StatePill.Text="需要检查";return false;}
        finally{SetBusy(false);}
    }
    private void Display(Diagnosis value)
    {
        ScanProgress.Value=100;ProgressLabel.Text=$"最后检测 {value.CheckedAt:HH:mm:ss} · {value.Platform}";
        StatePill.Text=value.CanConfigure?"网络路径就绪":"需要处理";
        StatusTitle.Text=value.CanConfigure?"找到可用的连接路径":"还有问题需要处理";
        StatusDetail.Text=value.CanConfigure?"可将已验证的路径应用到 Antigravity。账号地区、资格和登录状态仍需在应用中确认。":"请查看下方检测结果；网络和安装位置满足条件后才能自动配置。";
        InstallLabel.Text=value.Installations.FirstOrDefault() is {} app?$"Antigravity  {app.Version}":"尚未找到安装";
        InstallPath.Text=value.Installations.FirstOrDefault()?.Path??"可选择自定义安装位置";InstallPath.ToolTip=InstallPath.Text;
        RouteLabel.Text=value.Selected?.Route.Label??"没有通过检查的路径";
        RouteDetail.Text=value.Selected is {} route?$"{route.Route.Source} · {route.Score}/{NetworkProbe.Endpoints.Length} 项通过":"请检查当前网络或已有代理客户端";
        ProbeRows.Children.Clear();
        var best=value.Selected??value.Routes.OrderByDescending(x=>x.Score).FirstOrDefault();
        foreach(var p in best?.Probes??[])
        {
            var grid=new Grid{Margin=new Thickness(0,9,0,9)};grid.ColumnDefinitions.Add(new(){Width=new GridLength(24)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(140)});grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            var icon=Text(p.Reachable?"●":"○",12,p.Reachable?"#91E8D0":"#FFD09E");grid.Children.Add(icon);
            var name=Text(p.Name,13);Grid.SetColumn(name,1);grid.Children.Add(name);
            var detail=Text(p.Detail,11,"#AFBFCA");Grid.SetColumn(detail,2);grid.Children.Add(detail);
            var time=Text($"{p.Milliseconds} ms",11,"#AFBFCA");Grid.SetColumn(time,3);grid.Children.Add(time);ProbeRows.Children.Add(grid);
        }
        RouteHistory.Text=string.Join("\n",value.Routes.Select(x=>$"{(x.Healthy?"通过":"未通过")}  {x.Route.Label}  ·  {x.Route.Source}  ·  {x.Score}/{NetworkProbe.Endpoints.Length}"));
        NotesLabel.Text=string.Join("\n",value.Notes);
        DisplayFindings();
    }
    private static TextBlock Text(string text,double size=13,string color="#F2F7FA")=>new(){Text=text,FontSize=size,Foreground=(Brush)new BrushConverter().ConvertFromString(color)!,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    private void DisplayFindings()
    {
        FindingsPanel.Children.Clear();
        if(diagnosis==null)return;
        if(diagnosis.Findings.Count==0)
        {
            var label=Text("没有发现可分类的近期报错。这不代表登录成功；仍有报错时可导入截图或文字。",12,"#AFBFCA");label.Margin=new(0,0,0,18);FindingsPanel.Children.Add(label);
        }
        foreach(var f in diagnosis.Findings)
        {
            var content=new StackPanel();content.Children.Add(Text(f.Title,16,"#FFE0B5"));
            var detail=Text(f.Detail,12,"#C5D2D9");detail.Margin=new(0,9,0,10);detail.LineHeight=21;content.Children.Add(detail);
            var source=Text(f.Evidence,10,"#AFBFCA");source.Margin=new(0,0,0,12);content.Children.Add(source);
            var button=new Button{Content=f.Action,Tag=f.Url,HorizontalAlignment=HorizontalAlignment.Left,Padding=new(14,8,14,8),FontSize=11};button.Click+=Link_Click;content.Children.Add(button);
            FindingsPanel.Children.Add(new Border{Style=(Style)FindResource("Glass"),Margin=new(0,0,0,14),Padding=new(20),Child=content});
        }
    }
    private async void Scan_Click(object sender,RoutedEventArgs e)=>await Scan();
    private void Cancel_Click(object sender,RoutedEventArgs e)=>cancellation?.Cancel();
    private async void Repair_Click(object sender,RoutedEventArgs e)
    {
        if(!await Scan() || diagnosis?.CanConfigure!=true)return;
        SetBusy(true);StatePill.Text="正在配置";
        try
        {
            var app=diagnosis.Installations[0];
            StatusDetail.Text=await Task.Run(()=>repair.Configure(app,diagnosis.Selected!,Environment.ProcessPath!));
            StatusTitle.Text="自动启动配置已保存";StatePill.Text="已配置";
        }
        catch(Exception ex){StatusTitle.Text="配置未完成";StatusDetail.Text=ex.Message;StatePill.Text="需要检查";SetBusy(false);return;}
        SetBusy(false);
        if(RestartAfterRepair.IsChecked==true)await Launch(true);
    }
    private async void Launch_Click(object sender,RoutedEventArgs e)
    {
        if(!await Scan())return;
        await Launch(true);
    }
    private async Task<bool> Launch(bool restart,int? index=null)
    {
        if(diagnosis?.CanConfigure!=true)return false;
        SetBusy(true);
        try
        {
            StatusDetail.Text=await repair.LaunchAsync(diagnosis.Installations[0],diagnosis.Selected!.Route,restart,index);
            StatusTitle.Text="Antigravity 已启动";StatePill.Text="等待应用验证";return true;
        }
        catch(Exception ex){StatusTitle.Text="启动需要处理";StatusDetail.Text=ex.Message;return false;}
        finally{SetBusy(false);}
    }
    private async void Restore_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        SetBusy(true);
        try{StatusDetail.Text=await Task.Run(repair.Restore);StatusTitle.Text="恢复结果";StatePill.Text="配置已检查";}
        catch(Exception ex){StatusDetail.Text=ex.Message;}
        finally{SetBusy(false);}
    }
    private void Export_Click(object sender,RoutedEventArgs e)
    {
        if(diagnosis==null)return;
        var dialog=new SaveFileDialog{Title="导出脱敏诊断",FileName=$"AntigravityConnect-{DateTime.Now:yyyyMMdd-HHmm}.json",Filter="JSON 诊断|*.json"};
        if(dialog.ShowDialog(this)==true){ReportWriter.Write(dialog.FileName,diagnosis);FooterLabel.Text="已导出脱敏报告（不含日志原文或账号信息）";}
    }
    private async void Browse_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        var dialog=new OpenFileDialog{Title="选择 Antigravity.exe",Filter="Antigravity|Antigravity.exe"};
        if(dialog.ShowDialog(this)==true){customPath=dialog.FileName;await Scan();}
    }
    private void Import_Click(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        var dialog=new EvidenceWindow{Owner=this};
        if(dialog.ShowDialog()==true)
        {
            diagnosis??=new();var hits=FaultCatalog.Analyze(dialog.ErrorText,"用户导入的报错截图 / 文字");
            diagnosis.Findings=hits.Concat(diagnosis.Findings).DistinctBy(x=>x.Id).ToList();DisplayFindings();
            if(hits.Count==0)MessageBox.Show(this,"未识别到已收录的错误。请保留完整提示，结合网络检测结果联系官方支持。","识别结果");
            FaultSection.BringIntoView();
        }
    }
    private void Link_Click(object sender,RoutedEventArgs e)
    {
        var url=(sender as Button)?.Tag as string;
        if(url==null || !Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme!="https")return;
        Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    }
    private void Home_Click(object sender,RoutedEventArgs e)=>MainScroll.ScrollToTop();
    private void Region_Click(object sender,RoutedEventArgs e)=>RegionPanel.BringIntoView();
    private void Help_Click(object sender,RoutedEventArgs e)=>MessageBox.Show(this,"1. 打开后自动检测。\n2. 点击“一键检测并修复”，备份并配置快捷方式。\n3. 以后从原快捷方式启动，自动适配代理端口。\n\n本程序自带运行时，不依赖 Python、PowerShell 或浏览器组件。已有网络/代理服务需本身可用；地区更正、年龄验证需要本人在官方网页完成。\n\n只读取近期日志与 Antigravity 窗口用于本地分类；导出时不包含原文。首次配置会将本 EXE 复制到本机应用数据目录，因此可以移动最初下载的文件。\n\n遇到未知错误可导入截图/文字。恢复按钮可还原被修改的快捷方式。","使用说明");
    public static Diagnosis Preview()
    {
        var route=new RouteResult(new("http://127.0.0.1:7897","本机代理监听"),NetworkProbe.Endpoints.Select((e,i)=>new Probe(e.Name,new Uri(e.Url).Host,true,i==0?200:404,118+i*17,i==0?"登录发现文档验证通过":"HTTP 404 · 仅证明网络可达")).ToList());
        return new(){Installations=[new(@"C:\Users\Demo\AppData\Local\Programs\Antigravity\Antigravity.exe","2.x","标准安装位置")],Routes=[route],Selected=route,Findings=FaultCatalog.Analyze("not currently available in your location","演示样例 · 地区提示"),Notes=["界面演示数据，未进行真实网络检测。","规则来源：Google Antigravity FAQ 与官方支持论坛。"]};
    }
}
