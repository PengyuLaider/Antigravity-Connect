using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using System.Windows.Media.Imaging;

namespace Antigravity.Connect;

public partial class MainWindow
{
    private static TextBlock Text(string value, double size = 13, string key = "Ink")
    {
        var label = new TextBlock { Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty,key);
        return label;
    }
    private static string RouteKey(RouteResult result) => result.Route.Proxy ?? "direct";
    public static RouteResult? FindPreferred(Diagnosis d, string key) =>
        d.Routes.FirstOrDefault(r => r.Healthy && RouteKey(r).Equals(key,StringComparison.OrdinalIgnoreCase));

    private void Display(Diagnosis value)
    {
        ScanProgress.Value = 100;
        ProgressLabel.Text = Demo ? "刚刚更新" : $"{value.CheckedAt:HH:mm:ss} 更新";
        StatePill.Text = value.CanConfigure ? "路径就绪" : "需要处理";
        StatusTitle.Text = value.CanConfigure ? "可以连接 Antigravity" :
            value.Installations.Count == 0 ? "未找到 Antigravity" : "没有完整可用的路径";
        StatusDetail.Text = value.CanConfigure ? "可将选中的路径应用到快捷方式。以后每次启动都会复检网络。" :
            value.Installations.Count == 0 ? "请选择应用位置。只修复 Gemini 登录时，请直接打开左侧「Gemini 登录」。" :
            "请检查代理服务或网络，再查看「网络路径」中未通过的项目。";
        InstallLabel.Text = value.Installations.FirstOrDefault() is {} app ? $"Antigravity  {app.Version}" : "尚未找到安装";
        InstallPath.Text = value.Installations.FirstOrDefault()?.Path ?? "可手动选择程序位置";
        InstallPath.ToolTip = InstallPath.Text;
        RouteLabel.Text = value.Selected?.Route.Label ?? "暂无可用路径";
        RouteLabel.ToolTip = RouteLabel.Text;
        RouteDetail.Text = value.Selected is {} selected
            ? $"{selected.Route.Source}  ·  {(preferredRoute != null ? "本次手选" : "自动选择")}" : "请检查系统代理与本地网络";
        var best = value.Selected ?? value.Routes.OrderByDescending(x=>x.Score).FirstOrDefault();
        Dial.Passed = best?.Score ?? 0; Dial.Ready = true; Dial.InvalidateVisual();
        System.Windows.Automation.AutomationProperties.SetName(Dial,$"共 {NetworkProbe.Endpoints.Length} 项服务，通过 {Dial.Passed} 项");
        ProbeRows.Children.Clear();
        foreach (var p in best?.Probes ?? []) ProbeRows.Children.Add(ProbeRow(p));
        NotesLabel.Text = string.Join("\n",value.Notes);
        DisplayRoutes(value);
        DisplayFindings();
    }

    private static Grid ProbeRow(Probe probe)
    {
        var row = new Grid { Height=40,ToolTip=probe.Host+"  ·  "+probe.Detail };
        row.ColumnDefinitions.Add(new() { Width=new(132) });
        row.ColumnDefinitions.Add(new() { Width=new(1,GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width=new(77) });
        string color = probe.Reachable ? "Accent" : "Warning";
        var name = Text(probe.Name,12.5);
        row.Children.Add(name);
        var track = new Border { CornerRadius=new(3),Height=5,VerticalAlignment=VerticalAlignment.Center };
        track.SetResourceReference(Border.BackgroundProperty,"Track");
        Grid.SetColumn(track,1); row.Children.Add(track);
        var length = new Border { CornerRadius=new(3),Height=5,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left };
        length.SetResourceReference(Border.BackgroundProperty,color);
        // Common scale (0–1 s). The numeric value and technical detail remain available for longer requests.
        track.SizeChanged += (_,_) => length.Width = Math.Max(0,track.ActualWidth*Math.Clamp(probe.Milliseconds/1000d,.035,1));
        Grid.SetColumn(length,1); row.Children.Add(length);
        var timing = Text(probe.Reachable ? $"{probe.Milliseconds} ms" : probe.Detail.Contains("超时") ? "超时" : "未通过",12.5,color);
        timing.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(timing,2); row.Children.Add(timing);
        return row;
    }

    private void DisplayRoutes(Diagnosis d)
    {
        RouteList.Children.Clear();
        int count = d.Routes.Count(r=>r.Healthy);
        RouteSummary.Text = $"{count} / {d.Routes.Count} 条路径可用";
        SelectionHint.Text = preferredRoute == null ? "自动优先已配置的健康路径，再考虑直连和本地代理。点击路径详情查看每项结果。"
            : "手动选择只影响当前窗口。修复和启动前会复检，路径失效时恢复自动选择。";
        AutoRoute.IsEnabled = !busy && preferredRoute != null;
        foreach (var route in d.Routes.OrderByDescending(r => r == d.Selected).ThenByDescending(r=>r.Score).ThenBy(r=>r.Latency))
        {
            bool chosen = route == d.Selected;
            var card = new GlassPanel { Style=(Style)FindResource("Glass"), Margin=new(0,0,0,13), Padding=new(20,17,20,17) };
            if (chosen) card.SetResourceReference(Border.BorderBrushProperty,"Accent");
            var body = new StackPanel();
            var top = new DockPanel();
            var button = new Button { Content=chosen ? "已选中" : route.Healthy ? "本次优先" : "未通过", Padding=new(15,9,15,9),
                IsEnabled=route.Healthy && !chosen, VerticalAlignment=VerticalAlignment.Center, Margin=new(15,0,0,0) };
            if (chosen) { button.IsEnabled = true; button.Style=(Style)FindResource("Primary"); }
            button.Click += (_,_) =>
            {
                if (busy || diagnosis == null) return;
                if (!chosen)
                {
                    preferredRoute = RouteKey(route);
                    diagnosis.Selected = route;
                    Display(diagnosis);
                }
                ShowPage("Home");
                FooterLabel.Text = "已选择路径。启动或配置前会再次验证。";
            };
            DockPanel.SetDock(button,Dock.Right); top.Children.Add(button);
            var info = new StackPanel();
            var title = Text(route.Route.Label,16); title.FontWeight=FontWeights.SemiBold; info.Children.Add(title);
            string latency = route.Healthy ? $"平均 {route.Latency / route.Probes.Count} ms" : "请查看失败项";
            var sub = Text($"{route.Route.Source}    ·    {route.Score}/{NetworkProbe.Endpoints.Length} 通过    ·    {latency}",12.5,route.Healthy?"Accent":"Warning");
            sub.Margin = new(0,6,0,0); info.Children.Add(sub);
            top.Children.Add(info); body.Children.Add(top);
            var details = new StackPanel { Margin=new(0,8,0,0) };
            foreach (var probe in route.Probes)
            {
                var line = Text($"{probe.Name}   /   {probe.Milliseconds} ms   /   {probe.Detail}",12,probe.Reachable?"Muted":"Warning");
                line.Margin = new(0,4,0,4);
                details.Children.Add(line);
            }
            body.Children.Add(new Expander { Header="路径详情",Content=details,Margin=new(0,11,0,0),FontSize=12 });
            card.Child = body;
            RouteList.Children.Add(card);
        }
    }

    private void AutoRoute_Click(object sender,RoutedEventArgs e)
    {
        if (diagnosis == null || busy) return;
        preferredRoute = null;
        diagnosis.Selected = NetworkProbe.Choose(diagnosis.Routes);
        Display(diagnosis);
        FooterLabel.Text = "已恢复自动选择。";
    }

    private void DisplayFindings()
    {
        var items = diagnosis?.Findings ?? imported;
        FindingsPanel.Children.Clear();
        FaultTitle.Text = items.Count > 0 ? $"发现 {items.Count} 条错误线索" : "没有匹配的近期报错";
        FaultDetail.Text = items.Count > 0 ? items[0].Title : "若仍有问题，请导入截图或错误文字。";
        var account = items.FirstOrDefault(f => f.Id is "region" or "location-unknown" or "age" or "eligibility" or "organization");
        RegionFinding.Text = account == null ? "单凭 IP 地址或 HTTP 403，无法判断 Google 账号关联的国家或地区。" :
            $"近期线索 · {account.Title}。请结合当前登录的账号核对，历史提示可能已经失效。";
        if (items.Count == 0) FindingsPanel.Children.Add(Text("暂未匹配到已知错误。可以在上方补充具体的报错文字。",13,"Muted"));
        foreach (var finding in items)
        {
            var body = new StackPanel();
            var title = Text(finding.Title,16,"Warning"); title.FontWeight = FontWeights.SemiBold; body.Children.Add(title);
            var detail = Text(finding.Detail,13); detail.LineHeight=22; detail.Margin=new(0,9,0,11); body.Children.Add(detail);
            var bottom = new DockPanel();
            var action = new Button { Content=finding.Action + "  ↗", Tag=finding.Url, Padding=new(14,9,14,9),FontSize=12 };
            if (finding.Id == "gemini-exchange") { action.Content="检查 Gemini 登录  ›"; action.Tag="Gemini"; action.Click+=Navigate_Click; }
            else action.Click += Link_Click;
            DockPanel.SetDock(action,Dock.Right); bottom.Children.Add(action);
            bottom.Children.Add(Text(finding.Evidence,12,"Muted")); body.Children.Add(bottom);
            FindingsPanel.Children.Add(new GlassPanel { Style=(Style)FindResource("Glass"),Padding=new(20),Margin=new(0,0,0,13),Child=body });
        }
    }

    private void InputNote(string text)
    {
        InputStatus.Text = text;
        InputStatus.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    private void Analyze_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ErrorInput.Text)) { InputNote("请先输入一段错误提示。"); return; }
        var hits = FaultCatalog.Analyze(ErrorInput.Text,"用户导入 · 本地分析");
        imported.Clear(); imported.AddRange(hits);
        if (diagnosis != null) diagnosis.Findings = hits.Concat(diagnosis.Findings.Where(f=>!f.Evidence.StartsWith("用户导入"))).DistinctBy(f=>f.Id).ToList();
        DisplayFindings();
        InputNote(hits.Count == 0 ? "输入内容没有匹配到已知错误。请核对文字或查看下方近期线索。" : $"本次匹配 {hits.Count} 类问题，处理建议见下方。");
    }
    private void Clear_Click(object sender,RoutedEventArgs e)
    {
        ErrorInput.Clear(); ErrorInput.IsUndoEnabled = false; ErrorInput.IsUndoEnabled = true; InputNote("");
        imported.Clear();
        diagnosis?.Findings.RemoveAll(f => f.Evidence.StartsWith("用户导入"));
        DisplayFindings();
    }
    private async void Paste_Click(object sender,RoutedEventArgs e)
    {
        try
        {
            if (Clipboard.ContainsText()) { ErrorInput.Text = Clipboard.GetText(); InputNote("已粘贴文字，请确认后识别。"); }
            else if (Clipboard.ContainsImage() && Clipboard.GetImage() is {} image)
            {
                using var data = new MemoryStream();
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image)); encoder.Save(data);
                if (data.Length > 20*1024*1024) { InputNote("请先裁剪截图至 20 MB 以内。"); return; }
                await ReadImage(() => EvidenceScanner.ReadImageBytesAsync(data.ToArray()));
            }
            else InputNote("剪贴板中没有文字或截图。");
        }
        catch { InputNote("暂时无法粘贴，请重新复制或手动输入。"); }
    }
    private async void PickImage_Click(object sender,RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter="截图|*.png;*.jpg;*.jpeg;*.bmp" };
        if (dialog.ShowDialog(this) == true) await ReadImage(() => EvidenceScanner.ReadImageAsync(dialog.FileName));
    }
    private static string? DroppedImage(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths &&
        Path.GetExtension(paths[0]).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" ? paths[0] : null;
    private void Screenshot_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedImage(e) == null ? DragDropEffects.None : DragDropEffects.Copy; e.Handled=true;
    }
    private async void Screenshot_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DroppedImage(e) is string file) await ReadImage(() => EvidenceScanner.ReadImageAsync(file));
    }
    private async Task ReadImage(Func<Task<string>> read)
    {
        if (readingImage) return;
        readingImage=true; PickImage.IsEnabled=AnalyzeButton.IsEnabled=false;
        InputNote("正在本机识别截图…");
        try
        {
            var text = await read();
            if (string.IsNullOrWhiteSpace(text)) InputNote("没有识别出文字。请裁剪截图或直接粘贴报错文字。");
            else { ErrorInput.Text = text; InputNote("已提取文字，核对后点「识别并给出建议」。"); }
        }
        catch { InputNote("识别失败。请检查截图大小、格式和 Windows OCR 语言，或手动输入文字。"); }
        finally { readingImage=false; PickImage.IsEnabled=AnalyzeButton.IsEnabled=true; }
    }

    public void PreviewPage(string target, GeminiDiagnostic? example = null)
    {
        if (!Demo) throw new InvalidOperationException();
        DemoLabel.Visibility = Visibility.Visible;
        var timings = new[] { 162, 473, 321, 206, 257 };
        RouteResult ExampleRoute(string? address, string source, int add) =>
            new(new(address,source),NetworkProbe.Endpoints.Select((e,i) =>
                new Probe(e.Name,new Uri(e.Url).Host,address != null,address == null ? null : i == 0 ? 200 : 404,
                    address == null ? 6000 : timings[i]+add,address == null ? "连接超时" : i==0 ? "登录发现文档验证通过" : "HTTP 404 · 仅证明网络可达")).ToList());
        var route = ExampleRoute("http://127.0.0.1:7890","系统代理",0);
        diagnosis = new()
        {
            Installations=[new(@"C:\Users\Demo\AppData\Local\Programs\Antigravity\Antigravity.exe","2.36.0","标准安装位置")],
            Routes=[route,ExampleRoute("socks5://127.0.0.1:7890","本机代理监听",31),ExampleRoute(null,"当前网络",0)],
            Selected=route,Findings=FaultCatalog.Analyze("Not currently available in your location","演示样例 · 地区提示"),
            Notes=["界面演示，无真实网络请求。"]
        };
        Gemini.Preview(example ?? new(new(true,"1.29.3",GeminiPreference.Absent,GeminiBackup.None,null),
            new(), new(GeminiReach.Timeout,6000), new(GeminiReach.Ok,473,400),DateTimeOffset.Now));
        ShowPage(target); Display(diagnosis); SetBusy(false);
        RepairButton.IsEnabled = LaunchButton.IsEnabled = BrowseButton.IsEnabled = ScanButton.IsEnabled = RestoreButton.IsEnabled = true;
        if (target == "Issues") ErrorInput.Text="This service is not currently available in your location.";
        FooterLabel.Text="演示数据 · 实际结果以本机检测为准";
    }
}
