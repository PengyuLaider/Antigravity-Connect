using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;

namespace Antigravity.Connect;

// All colors are resolved at runtime so the six views can switch palettes together.
internal static class LiquidTheme
{
    public static bool Light { get; private set; }

    private static Color ColorOf(string value) => (Color)ColorConverter.ConvertFromString("#" + value);
    private static string Preference => Path.Combine(Discovery.Local, "AntigravityConnect", "appearance.json");
    public static bool ReadLight()
    {
        try { return JsonFile.Read<string>(Preference) == "light"; }
        catch { return false; }
    }
    public static void Save() => JsonFile.Write(Preference, Light ? "light" : "dark");

    public static void Apply(bool light)
    {
        Light = light;
        var resources = Application.Current.Resources;
        void Set(string name, string day, string night)
        {
            var colors = (light ? day : night).Split(' ').Select(ColorOf).ToArray();
            Brush brush;
            if (colors.Length == 1) brush = new SolidColorBrush(colors[0]);
            else
            {
                var gradient = new LinearGradientBrush { StartPoint = new(0,0), EndPoint = new(1,1) };
                for (int i = 0; i < colors.Length; i++)
                    gradient.GradientStops.Add(new(colors[i], (double)i / (colors.Length - 1)));
                brush = gradient;
            }
            brush.Freeze();
            resources[name] = brush;
        }
        Set("Ink", "102E47", "F5FAFF");
        Set("Muted", "2A465C", "D1E3F1");
        Set("Accent", "00584D", "89F7DC");
        Set("HintBlue", "225D9D", "A2D3FF");
        Set("Warning", "914208", "FFD1A3");
        Set("Backdrop", "C8E9FF E9F5FB C5F4E8", "102D49 09172A 102D38");
        Set("Chrome", "AEFFFFFF 70E8F4FF 9CFFFFFF", "A11F3956 9A13233C B7132D3F");
        Set("Panel", "DCFFFFFF A4F8FCFF A6F2FFFF", "AE284561 AE112D43 C015293F");
        Set("Hero", "DAFFFFFF 96F3FCFF AAE3FAF1", "B221435A AA12304C A51B4252");
        Set("Rim", "FFFFFFFF 99FFFFFF FFFFFFFF 9CFFFFFF", "D1DCFBFF 3673A1C4 456CA1C3 9983DEE6");
        Set("Edge", "45305B7B", "4F91B1CD");
        Set("Chip", "979DDED9", "6525706C");
        Set("NavSelected", "E5FFFFFF A1BDEEE9", "8150A6B2 562F768A");
        Set("Frost", "E3FFFFFF 9AE8F5FF", "9054758A 6032546A");
        Set("Hover", "400B7B78", "32B9F4FF");
        Set("PrimaryFill", "42DFC4 6DEDDA 78D7DB", "ACFAE6 65E7D0 65CFDD");
        Set("PrimaryInk", "073D3F", "052F3A");
        Set("Entry", "9AFFFFFF", "92091D31");
        Set("Track", "345F8B9C", "494C7796");
        Set("Meter", "006958 007CAB", "9CFBE0 58D7F4");
        Set("SoftBlue", "A4C5E8FA", "463F72A9");
        if (!SystemParameters.HighContrast) return;
        foreach (string name in new[] { "Ink","Muted","Accent","HintBlue","Warning","Edge","Rim","Meter","PrimaryInk" })
            resources[name] = SystemColors.WindowTextBrush;
        foreach (string name in new[] { "Chrome","Panel","Hero","Chip","Backdrop","Frost","PrimaryFill","Entry","Track","SoftBlue" })
            resources[name] = SystemColors.WindowBrush;
        resources["NavSelected"] = SystemColors.HighlightBrush;
        resources["Hover"] = Brushes.Transparent;
    }
}

// Translucent panes reveal a vector surface inside the app. No desktop capture or system transparency setting.
public sealed class LiquidBackdrop : FrameworkElement
{
    private static readonly Dictionary<bool, BitmapSource> Soft = [];
    internal static BitmapSource Texture()
    {
        bool light = LiquidTheme.Light;
        if (Soft.TryGetValue(light,out var cached)) return cached;
        // Only the app's vector wallpaper is sampled. Blur it once per palette, not once per panel/frame.
        var canvas = new DrawingVisual { Effect = new BlurEffect { Radius = 9, KernelType = KernelType.Gaussian } };
        using (var g = canvas.RenderOpen())
        {
            g.PushTransform(new ScaleTransform(.25,.25));
            g.DrawRectangle((Brush)Application.Current.FindResource("Backdrop"),null,new Rect(-80,-80,1360,1000));
            Paint(g);
            g.Pop();
        }
        var bitmap = new RenderTargetBitmap(300,210,96,96,PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        bitmap.Freeze();
        return Soft[light] = bitmap;
    }
    protected override void OnRender(DrawingContext g)
    {
        if (SystemParameters.HighContrast || ActualWidth < 1 || ActualHeight < 1) return;
        g.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        g.PushTransform(new ScaleTransform(ActualWidth / 1200, ActualHeight / 840));
        Paint(g);
        g.Pop(); g.Pop();
    }
    private static void Paint(DrawingContext g)
    {
        bool day = LiquidTheme.Light;
        static Color C(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
        void Glow(double x, double y, double width, double height, string hex)
        {
            var brush = new RadialGradientBrush(C(hex), C("00" + hex[2..]));
            g.DrawEllipse(brush, null, new Point(x,y), width,height);
        }
        void Ribbon(string path, string start, string middle, string end, string rim)
        {
            var fill = new LinearGradientBrush { StartPoint = new(0,0), EndPoint = new(0.3,1) };
            fill.GradientStops.Add(new(C(start),0)); fill.GradientStops.Add(new(C(middle),0.52));
            fill.GradientStops.Add(new(C(end),1));
            g.DrawGeometry(fill, new Pen(new SolidColorBrush(C(rim)),1.4), Geometry.Parse(path));
        }
        Glow(80,20,570,560,day ? "AE88BFFF":"8C146DC4");
        Glow(1160,135,495,520,day ? "9642E5D3":"7032BCB0");
        Glow(720,860,620,330,day ? "AF99C7F2":"7633438D");
        Ribbon("M-90,450 C330,660 408,-90 930,155 S1210,510 1370,210 L1390,930 L-90,930 Z",
            day?"89FFFFFF":"473EB7C8", "052590BC","00297AE0", day?"99FFFFFF":"3329DDE8");
        Ribbon("M-180,755 C205,495 264,930 666,744 C1050,565 716,141 1300,-40 L1260,870 L-180,880 Z",
            day?"ACFFFEFF":"5976FFE1",day?"368FD0F4":"2625AEC6","030A4254",day?"99FFFFFF":"659DEEF8");
        Ribbon("M-80,64 C360,142 -98,720 483,777 S1024,686 1340,570 L1300,990 L-80,910 Z",
            day?"93D3FCFF":"685B92E0","035D8CE1",day?"858AEBDD":"316DD6B5",day?"CDFFFFFF":"6177DFEC");
        Ribbon("M-50,60 C245,-45 384,390 757,155 S1115,96 1280,282 C1130,134 1090,26 722,193 S254,-7 -50,106 Z",
            day?"B6FFFFFF":"0A6CBEDF",day?"534FC4F9":"392E74C1",day?"70A6F9F6":"255ED8C3",day?"62FFFFFF":"183CFAD8");
        Ribbon("M-90,508 C261,148 467,939 837,715 S1040,212 1300,235 C1100,255 1123,548 880,738 S255,305 -90,638 Z",
            day?"9BFFFFFF":"355F77D4",day?"509C90FC":"516754D3",day?"ACBCFBEA":"286DD6B5",day?"B5FFFFFF":"3CA3B8FF");
        Glow(15,750,400,300,day?"B283F1E5":"97128E96");
        Glow(1000,825,430,130,day?"9AF6FFFF":"A208223A");
    }
}

public sealed class GlassPanel : Border
{
    private FrameworkElement? surface;
    protected override void OnRender(DrawingContext dc)
    {
        if (SystemParameters.HighContrast || RenderSize.Width < 10 || RenderSize.Height < 10)
        {
            base.OnRender(dc);
            return;
        }
        var bounds = new Rect(RenderSize);
        double radius = CornerRadius.TopLeft;
        if (surface == null)
        {
            for (DependencyObject? p = this; p != null; p = VisualTreeHelper.GetParent(p))
                if (p is FrameworkElement { Name: "Workspace" } root) { surface = root; break; }
        }
        if (surface != null && surface.IsAncestorOf(this))
        {
            Point center = TranslatePoint(new(ActualWidth / 2,ActualHeight / 2),surface);
            double w = surface.ActualWidth > 0 ? surface.ActualWidth : Math.Max(940, surface.DesiredSize.Width);
            double h = surface.ActualHeight > 0 ? surface.ActualHeight : Math.Max(690, surface.DesiredSize.Height);
            // A slightly enlarged, softened sample gives the edge a lens-like offset.
            var sample = new ImageBrush(LiquidBackdrop.Texture())
            {
                Viewbox = new((center.X-ActualWidth*.46)/w,(center.Y-ActualHeight*.46)/h,
                    ActualWidth*.92/w,ActualHeight*.92/h)
            };
            dc.DrawRoundedRectangle(sample,null,bounds,radius,radius);
        }
        base.OnRender(dc);
        var shine = new LinearGradientBrush { StartPoint=new(0,0), EndPoint=new(0,1) };
        shine.GradientStops.Add(new(Color.FromArgb(52,255,255,255),0));
        shine.GradientStops.Add(new(Color.FromArgb(5,255,255,255),Math.Min(.09,14/ActualHeight)));
        shine.GradientStops.Add(new(Color.FromArgb(0,185,230,250),.70));
        shine.GradientStops.Add(new(Color.FromArgb(16,186,245,255),1));
        bounds.Inflate(-1.6,-1.6);
        dc.DrawRoundedRectangle(shine,new Pen(new SolidColorBrush(Color.FromArgb(28,224,252,255)),1.3),
            bounds,radius-1.6,radius-1.6);
    }
}

public sealed class ProbeDial : FrameworkElement
{
    public int Passed { get; set; }
    public bool Ready { get; set; }
    protected override void OnRender(DrawingContext drawing)
    {
        double side = Math.Min(ActualWidth,ActualHeight);
        if (side < 40) return;
        double mid = side / 2;
        Point PointAt(double angle,double r) => new(mid + Math.Sin(angle)*r, mid - Math.Cos(angle)*r);
        Brush B(string key) => (Brush)FindResource(key);
        drawing.DrawEllipse(B("Frost"), new Pen(B("Rim"),1), new(mid,mid), mid-1, mid-1);
        drawing.DrawEllipse(B("Entry"), new Pen(B("Edge"),1), new(mid,mid), mid-18, mid-18);
        int n = NetworkProbe.Endpoints.Length;
        for (int i=0; i<n; i++)
        {
            double a = Math.Tau*i/n + .066, b = Math.Tau*(i+1)/n - .066, r = mid-10;
            var segment = new PathFigure { StartPoint=PointAt(a,r), IsClosed=false };
            segment.Segments.Add(new ArcSegment(PointAt(b,r),new(r,r),0,false,SweepDirection.Clockwise,true));
            var pen = new Pen(B(i<Passed?"Meter":"Track"), 6.8) { StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round };
            drawing.DrawGeometry(null,pen,new PathGeometry([segment]));
        }
        void Label(string text,double size,double y,Brush color)
        {
            var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold, Microsoft YaHei UI"),size,color, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            drawing.DrawText(formatted,new Point(mid-formatted.Width/2,mid+y-formatted.Height/2));
        }
        Label(Ready?$"{Passed}/{n}":"···",side*.205,-9,B("Ink"));
        Label(Ready?"服务可达":"检测中",12,18,B("Muted"));
    }
}
