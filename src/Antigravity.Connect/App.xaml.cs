using System.Windows;

namespace Antigravity.Connect;
public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--diagnose-gemini"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                int index = Array.IndexOf(e.Args, "--out");
                if (index < 0 || index + 1 >= e.Args.Length) throw new ArgumentException();
                var report = await GeminiDiagnostic.ScanAsync(new GeminiPreferences(), CancellationToken.None);
                report.WriteReport(e.Args[index + 1]);
                Shutdown(0);
            }
            catch { Shutdown(1); }
            return;
        }
        DispatcherUnhandledException+=(s,args)=>{MessageBox.Show("操作未完成："+args.Exception.Message,"Antigravity Connect",MessageBoxButton.OK,MessageBoxImage.Information);args.Handled=true;};
        if(e.Args.Contains("--diagnose"))
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try
            {
                var index=Array.IndexOf(e.Args,"--out");
                if(index<0 || index+1>=e.Args.Length)throw new ArgumentException("--diagnose requires --out <file>");
                var result=await new DiagnosticEngine().RunAsync(new Progress<(int,string)>(),CancellationToken.None,readWindow:false);
                ReportWriter.Write(e.Args[index+1],result);Shutdown(0);
            }
            catch {Shutdown(1);}
            return;
        }
        var window=new MainWindow(e.Args);MainWindow=window;window.Show();
    }
}
