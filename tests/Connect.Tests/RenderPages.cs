using Antigravity.Connect;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static partial class Program
{
    // Render connected WPF content without showing a window, touching live configuration or starting network probes.
    private static int RenderPages(string directory)
    {
        Directory.CreateDirectory(directory);
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.InitializeComponent();
        foreach (bool light in new[] {false,true})
        {
            var window = new MainWindow(light ? ["--preview","--light"] : ["--preview"]);
            var root = (FrameworkElement)window.Content;
            window.Content = null;
            TextElement.SetFontFamily(root,window.FontFamily);
            TextElement.SetFontSize(root,window.FontSize);
            TextElement.SetForeground(root,window.Foreground);
            foreach (var page in new[] {"Home","Routes","Gemini","Success","Region","Issues","Help"})
            {
                window.PreviewPage(page == "Success" ? "Gemini" : page,Example(page == "Success"));
                foreach (var size in new[] {new Size(1160,850), new Size(940,690), new Size(1380,940)})
                {
                    root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
                    Assert(root.RenderSize == size, $"Unexpected size on {page}");
                    var panel = (FrameworkElement)window.FindName(page is "Gemini" or "Success" ? "Gemini" : page+"Page");
                    Assert(panel.Visibility == Visibility.Visible && panel.ActualWidth > 500,$"Missing content on {page}");
                    if (page is "Gemini" or "Success")
                    {
                        var enable = (Button)panel.FindName("EnableButton");
                        var undo = (Button)panel.FindName("UndoButton");
                        Assert(enable.IsEnabled != undo.IsEnabled && enable.IsEnabled == (page == "Gemini"));
                    }
                    var bitmap = new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
                    bitmap.Render(root);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    string name = $"{page.ToLowerInvariant()}-{(light?"light":"dark")}-{size.Width}.png";
                    using var output = File.Create(Path.Combine(directory,name));
                    encoder.Save(output);
                    Console.WriteLine(name);
                }
            }
            var routeNav = (Button)window.FindName("RoutesNav");
            routeNav.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var routeList = (StackPanel)window.FindName("RouteList");
            Assert(routeList.Children.Count == 3, "Expected three routes");
            var routeCard = (StackPanel)((Border)routeList.Children[1]).Child;
            ((Button)((DockPanel)routeCard.Children[0]).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(((TextBlock)window.FindName("RouteLabel")).Text.StartsWith("socks5://"));
            ((Button)window.FindName("AutoRoute")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(((TextBlock)window.FindName("RouteLabel")).Text.StartsWith("http://"));
            ((Button)window.FindName("IssuesNav")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((TextBox)window.FindName("ErrorInput")).Text="Failed to exchange auth code. Transport error: 86";
            ((Button)window.FindName("AnalyzeButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(((TextBlock)window.FindName("InputStatus")).Text.Contains("匹配 1 类"));
            var theme = (Button)window.FindName("ThemeButton");
            var label = (TextBlock)window.FindName("ThemeText");
            string previous = label.Text;
            theme.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(previous != label.Text);
        }
        return 0;
    }
}
