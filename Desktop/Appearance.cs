using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Shell;

namespace Harbor;

internal sealed partial class MainWindow
{
    SelectorStrip? appearance;
    readonly Dictionary<string,Button> themes=new();
    string AppearanceName=>prefs.Glass?"Glass":prefs.DarkMode?"Dark":"Light";

    FrameworkElement AppearancePicker()
    {
        var strip=new SelectorStrip(false){HorizontalAlignment=HorizontalAlignment.Left};
        appearance=strip;
        themes.Clear();
        foreach(var (name,icon) in new[]{("Light","sun"),("Dark","moon"),("Glass","glass")})
        {
            Button choice=null!;
            choice=Button(name,()=>ChangeAppearance(name=="Glass"?prefs.DarkMode:name=="Dark",name=="Glass",choice),icon,"mode");
            choice.MinHeight=38;
            choice.Padding=new(17,6,17,6);
            strip.Add(choice);
            themes.Add(name,choice);
        }
        ThemeLabel();
        return Stack(Text("Appearance",18,Ink,true),strip.Space(12),
            Text("Changes are saved immediately. Use the sun or moon to change the brightness of Glass.",12,Muted).Space(10));
    }

    void ThemeLabel()
    {
        string hint=prefs.DarkMode?"Switch to light mode":"Switch to dark mode";
        themeButton.Content=Icon(prefs.DarkMode?"sun":"moon",18);
        themeButton.Named(hint).Hint(hint,prefs.Glass?"Keep Glass and change its brightness.":"Choose Glass in Settings for translucency.");
        appearance?.Select(themes[AppearanceName]);
        foreach(var (name,button) in themes)button.Named(name+(name==AppearanceName?" selected":""));
    }

    void ChangeAppearance(bool dark,bool glass,FrameworkElement origin)
    {
        if(dark==prefs.DarkMode && glass==prefs.Glass)return;
        Motion.Reveal(root,origin,()=>{
            prefs.DarkMode=dark;prefs.Glass=glass;
            ApplyAppearance();ThemeLabel();Save();
        });
    }

    void ApplyAppearance()
    {
        bool glass=prefs.Glass && !SystemParameters.HighContrast;
        Theme(prefs.DarkMode,glass);
        bool native=GlassBackdrop.Enable(this,glass,prefs.DarkMode);
        Background=native?Brushes.Transparent:ColorOf(Paper);
        root.Background=glass?GlassBackdrop.Wash(prefs.DarkMode,native):ColorOf(Paper);
    }
}

internal static class GlassBackdrop
{
    const int ImmersiveDarkMode=20,SystemBackdropType=38;
    const int None=1,Acrylic=3;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);

    public static bool Enable(Window window,bool glass,bool dark)
    {
        var handle=new WindowInteropHelper(window).Handle;
        if(handle==IntPtr.Zero || !OperatingSystem.IsWindowsVersionAtLeast(10,0,22621) ||
           HwndSource.FromHwnd(handle) is not HwndSource source ||
           WindowChrome.GetWindowChrome(window) is not WindowChrome chrome)return false;
        int tint=dark?1:0,material=glass?Acrylic:None;
        DwmSetWindowAttribute(source.Handle,ImmersiveDarkMode,ref tint,sizeof(int));
        bool enabled=DwmSetWindowAttribute(source.Handle,SystemBackdropType,ref material,sizeof(int))==0 && glass;
        chrome.GlassFrameThickness=enabled?WindowChrome.GlassFrameCompleteThickness:new Thickness(0);
        source.CompositionTarget.BackgroundColor=enabled?Colors.Transparent:ColorOf(Paper).Color;
        return enabled;
    }

    // A fixed tonal range keeps text readable even over a high-contrast desktop.
    public static Brush Wash(bool dark,bool native)
    {
        var layer=new DrawingGroup();
        using(var dc=layer.Open())
        {
            Color Tint(string hex)
            {
                var c=(Color)ColorConverter.ConvertFromString(hex);
                if(native)c.A=dark?(byte)150:(byte)134;
                return c;
            }
            var baseColor=new LinearGradientBrush(new GradientStopCollection {
                new(Tint(dark?"#0D1B1C":"#94B6AC"),0),
                new(Tint(dark?"#355B50":"#E4EEE9"),.39),
                new(Tint(dark?"#172427":"#A8BEBE"),.68),
                new(Tint(dark?"#3B534B":"#CCDDCB"),1)},new Point(0,0),new Point(1,1));
            dc.DrawRectangle(baseColor,null,new Rect(0,0,1200,800));
            var edge=new LinearGradientBrush(Color.FromArgb(0,255,255,255),Color.FromArgb(dark?(byte)43:(byte)115,255,255,255),74);
            var ridge=Geometry.Parse("M0,0 H1200 V58 C845,70 896,426 481,552 C223,631 95,525 0,691 Z");
            dc.DrawGeometry(edge,new Pen(new SolidColorBrush(Color.FromArgb(61,250,255,255)),1.2),ridge);
            var shade=new LinearGradientBrush(Color.FromArgb(0,15,45,37),Color.FromArgb(62,12,48,38),55);
            dc.DrawGeometry(shade,null,Geometry.Parse("M0,800 V746 C259,539 711,862 1200,181 V800 Z"));
        }
        var brush=new DrawingBrush(layer){Stretch=Stretch.Fill};
        brush.Freeze();
        return brush;
    }
}
