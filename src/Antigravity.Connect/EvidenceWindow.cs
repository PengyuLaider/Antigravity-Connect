using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Antigravity.Connect;
public class EvidenceWindow:Window
{
    private readonly TextBox input=new(){AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=190,MaxHeight=300};
    public string ErrorText=>input.Text;
    public EvidenceWindow()
    {
        Foreground=(System.Windows.Media.Brush)FindResource("Ink");
        Title="识别报错 · 本地处理";Width=630;Height=440;MinWidth=500;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=(System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#142B38")!;
        var stack=new StackPanel{Margin=new(24)};
        stack.Children.Add(new TextBlock{Text="粘贴错误文字，或选择一张报错截图",FontSize=20,Margin=new(0,0,0,10)});
        stack.Children.Add(new TextBlock{Text="截图只在本机用 Windows OCR 识别，不上传。可编辑识别结果后再分类。",Margin=new(0,0,0,16)});
        stack.Children.Add(input);
        var buttons=new WrapPanel{Margin=new(0,16,0,0)};
        var file=new Button{Content="选择截图",Margin=new(0,0,10,0)};
        file.Click+=async(s,e)=>{var picker=new OpenFileDialog{Filter="截图|*.png;*.jpg;*.jpeg;*.bmp"};if(picker.ShowDialog(this)==true){file.IsEnabled=false;try{input.Text=await EvidenceScanner.ReadImageAsync(picker.FileName);}catch(Exception ex){MessageBox.Show(this,ex.Message,"截图识别");}finally{file.IsEnabled=true;}}};
        var ok=new Button{Content="识别并显示建议",Style=(Style)FindResource("Primary")};ok.Click+=(s,e)=>{if(!string.IsNullOrWhiteSpace(input.Text))DialogResult=true;};
        buttons.Children.Add(file);buttons.Children.Add(ok);stack.Children.Add(buttons);Content=stack;
    }
}
