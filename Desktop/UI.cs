global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Input;
global using System.Windows.Automation;
global using System.Windows.Threading;
global using Microsoft.Win32;
global using static Harbor.UI;
global using Path = System.IO.Path;

namespace Harbor;

internal static class UI
{
    static UI()
    {
        // A pill radius is half the actual shorter side, including font scaling and compact navigation.
        EventManager.RegisterClassHandler(typeof(Border),FrameworkElement.SizeChangedEvent,
            new SizeChangedEventHandler((sender,e)=>{
                if(sender is not Border edge)return;
                if(edge.Tag is "Pill")edge.CornerRadius=new(Math.Min(e.NewSize.Width,e.NewSize.Height)/2);
                else if(edge.Tag is "Multiline")edge.CornerRadius=new(14);
            }));
    }
    public static readonly FontFamily AppFont=ChooseFont();
    static FontFamily ChooseFont()
    {
        var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","Windows","Fonts");
        if(File.Exists(Path.Combine(AppContext.BaseDirectory,"Fonts","Poppins-Regular.ttf")))
            folder=Path.Combine(AppContext.BaseDirectory,"Fonts");
        var local=File.Exists(Path.Combine(folder,"Poppins-Regular.ttf"))?new Uri(folder+Path.DirectorySeparatorChar).AbsoluteUri+"#Poppins, ":"";
        return new FontFamily(local+"Poppins, Segoe UI Variable Text, Segoe UI");
    }
    public const string Ink="Ink", Muted="Muted", Accent="Accent", Line="Line", Paper="Paper", Surface="Surface", Well="Well", Error="Error";
    static readonly Dictionary<string,SolidColorBrush> palette=new();
    public static SolidColorBrush ColorOf(string name)
    {
        if(!palette.TryGetValue(name,out var brush)) palette[name]=brush=new SolidColorBrush();
        return brush;
    }
    public static readonly ResourceDictionary ThemeResources=new();
    public static void Theme(bool dark,bool glass=false)
    {
        void Set(string name,string light,string night)
        {
            var brush=ColorOf(name);
            brush.Color=(Color)ColorConverter.ConvertFromString(dark?night:light);
            Application.Current.Resources[name]=brush.Clone();
            ThemeResources[name]=brush.Clone();
        }
        Application.Current.Resources["BodyTypeface"]=AppFont;
        Application.Current.Resources["PopupMotion"]=Motion.Enabled?System.Windows.Controls.Primitives.PopupAnimation.Slide:System.Windows.Controls.Primitives.PopupAnimation.None;
        Set("HintPaper","#FCFDFB","#232925");
        Set(Paper,"#E1E5DD","#090B0B");
        Set(Ink,"#090D0B","#F2F5F3");
        Set(Surface,"#EDEFEF","#191D1B");
        Set("ShadowFill","#EDEFEF","#191D1B");
        Set("Nav","#F6F8F7","#222523");
        Set(Well,"#E2E5E5","#202222");
        Set("Control","#F9FBFA","#242A27");
        Set("Tab","#FFFFFF","#454F49");
        Set("Edge","#CCD3CD","#424944");
        Set("Hover","#160A120F","#20FFFFFF");
        Set("Focus","#536858","#ADCEB4");
        Set(Accent,"#060908","#E9F0EB");
        Set("Reverse","#FFFFFF","#0B0F0C");
        Set(Muted,"#505B54","#B2BDB6");
        Set(Line,"#D7DDD8","#313633");
        Set(Error,"#25633E","#ACDCB7");
        Set("Good","#25633E","#ACDCB7");
        Set("GlassLight",glass?"#FFFFFFFF":"#B0FFFFFF",glass?"#DDF1FFF9":"#90DEFFEB");
        if(!glass)return;
        Set(Paper,"#C1D3CD","#142420");
        Set(Surface,"#72F6FBF8","#77101C18");
        Set("ShadowFill","#1CF6FBF8","#20101C18");
        Set("Nav","#AAFFFFFF","#AB1D2924");
        Set(Well,"#412A5145","#480C1714");
        Set("Control","#9DFFFFFE","#951F3029");
        Set("Tab","#E8FFFFFF","#BE566D62");
        Set("Edge","#79778E83","#8E93B5A5");
        Set(Line,"#9FFFFFFF","#4089B29E");
        Set(Muted,"#24342D","#E1EBE5");
        Set("Focus","#224A3D","#BAE9D0");
        Set("Good","#124F37","#C3F5CF");
        Set(Accent,"#10221B","#EDF8F0");
    }
    public static string L(string text) => Language.Translate(text);
    public static TextBlock Text(string text, double size=14, string color=Ink, bool bold=false) =>
        new() { Text=L(text), FontFamily=AppFont,FontSize=size, Foreground=ColorOf(color), FontWeight=bold?(size>=18?FontWeights.SemiBold:FontWeights.Medium):FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap, VerticalAlignment=VerticalAlignment.Center };
    public static FrameworkElement Icon(string code, double size=17) => Art.Glyph(code,size);
    public static T Space<T>(this T view, double top=0, double left=0, double right=0, double bottom=0) where T:FrameworkElement
    { view.Margin=new Thickness(left,top,right,bottom); return view; }
    public static T Named<T>(this T view, string name) where T:FrameworkElement
    { AutomationProperties.SetName(view,L(name)); return view; }
    public static StackPanel Stack(params UIElement[] children)
    {
        var box = new StackPanel();
        foreach (var child in children) box.Children.Add(child);
        return box;
    }
    public static StackPanel Row(params UIElement[] children)
    { var box=Stack(children); box.Orientation=Orientation.Horizontal; return box; }
    public static WrapPanel Wrap(params UIElement[] children)
    {
        var p = new WrapPanel();
        foreach (var child in children) { if (child is FrameworkElement e) e.Space(0,0,8,4); p.Children.Add(child); }
        return p;
    }
    public static Grid Split(UIElement first, UIElement last, bool equal=false, int gap=12, bool growRight=false)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new(){Width=growRight?GridLength.Auto:new(1,GridUnitType.Star)});
        g.ColumnDefinitions.Add(new(){Width=new GridLength(gap)});
        g.ColumnDefinitions.Add(new(){Width=equal||growRight?new(1,GridUnitType.Star):GridLength.Auto});
        Grid.SetColumn(last,2); g.Children.Add(first); g.Children.Add(last);
        return g;
    }

    public static Border Card(UIElement content,int padding=24)
    {
        var layer=new Grid();
        layer.Children.Add(new Border { Background=ColorOf("ShadowFill"),CornerRadius=new(22),
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=20,ShadowDepth=7,Opacity=.14,Direction=270}});
        var surface=new Grid();
        surface.Children.Add(new Border{IsHitTestVisible=false,CornerRadius=new(21),
            Background=new LinearGradientBrush(new GradientStopCollection {
                new(Color.FromArgb(17,255,255,255),0),new(Color.FromArgb(0,255,255,255),.31),
                new(Color.FromArgb(0,230,255,241),.67),new(Color.FromArgb(9,204,243,222),1)
            },40)});
        surface.Children.Add(new Border{Child=content,Padding=new(padding-1)});
        layer.Children.Add(new Border { Background=ColorOf(Surface),CornerRadius=new(22),BorderThickness=new(1),BorderBrush=(Brush)Application.Current.Resources["Rim"],Child=surface });
        // Paired edge reflections move locally. No redraw loop when the pointer rests.
        var glint=new RadialGradientBrush(Colors.White,Colors.Transparent){MappingMode=BrushMappingMode.Absolute,RadiusX=185,RadiusY=110};
        var shine=new Border{IsHitTestVisible=false,CornerRadius=new(22),BorderThickness=new(1.6),
            BorderBrush=ColorOf("GlassLight"),OpacityMask=glint,Opacity=0};
        layer.Children.Add(shine);
        layer.MouseMove+=(_,e)=>{
            if(!Motion.Enabled)return;
            glint.GradientOrigin=glint.Center=e.GetPosition(layer);
        };
        layer.MouseEnter+=(_,_)=>{if(Motion.Enabled)shine.BeginAnimation(UIElement.OpacityProperty,Motion.To(null,.9,140));};
        layer.MouseLeave+=(_,_)=>shine.BeginAnimation(UIElement.OpacityProperty,Motion.To(null,0,240));
        return new Border{Child=layer};
    }
    public static Border Rule() => new Border {Height=1, Background=ColorOf(Line)}.Space(20,0,0,16);

    public static T Hint<T>(this T target,string title,string detail,string key="") where T:FrameworkElement
    {
        var line=Row(Text(title,13,Ink,true));
        if(key!="")line.Children.Add(new Border{Background=ColorOf(Well),CornerRadius=new(6),
            Padding=new(7,2,7,2),Child=Text(key,11,Ink,true)}.Space(0,16));
        var content=Stack(line,Text(detail,12,Muted).Space(4));
        content.MaxWidth=286;
        target.ToolTip=new ToolTip{Content=content,HorizontalOffset=title==L("Download")?64:0,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        AutomationProperties.SetHelpText(target,detail+(key!=""?" "+key:""));
        return target;
    }

    public static Button Button(string label, Action action, string glyph="", string kind="")
    {
        var button = new Button {FontFamily=AppFont,FontSize=13,FontWeight=FontWeights.Medium}.Named(label);
        var caption = new TextBlock { Text=L(label), VerticalAlignment=VerticalAlignment.Center };
        button.Content = glyph=="" ? caption : Row(Icon(glyph).Space(0,0,label==""?0:9),caption);
        if (kind is "plain" or "nav" or "mode" or "table")
        {
            button.Background=Brushes.Transparent;
            button.BorderBrush=Brushes.Transparent;
            button.Foreground=ColorOf(kind=="plain"?Ink:Muted);
            button.Padding=new(8,6,8,6);
        }
        if (kind=="primary")
        {
            button.Tag="Raised";button.Background=button.BorderBrush=ColorOf(Accent); button.Foreground=ColorOf("Reverse");
            button.Padding=new(24,10,24,10); button.MinHeight=44;
        }
        if(kind=="")button.Tag="Raised";
        if(kind is not ("nav" or "mode" or "table" or "selector")) Motion.Press(button);
        button.Click+=(_,_)=>action();
        return button;
    }
    public static TextBox Box(string value="", string hint="", bool multi=false)
    {
        var box = new TextBox { FontFamily=AppFont, Text=value, Tag=L(hint), AcceptsReturn=multi, TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,
            VerticalContentAlignment=multi?VerticalAlignment.Top:VerticalAlignment.Center,
            VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden };
        if (multi) box.Height=128;
        return box.Named(hint);
    }
    public static ComboBox Choice(string[] items, string value="")
    {
        var c = new ComboBox { ItemsSource=items, SelectedIndex=Math.Max(0,Array.IndexOf(items,value)) };
        return c;
    }
    public static string Value(this ComboBox c) => c.SelectedItem?.ToString() ?? "";
    public static CheckBox Check(string name, bool on=false) => new CheckBox { Content=L(name), IsChecked=on }.Named(name);
    public static bool On(this CheckBox c) => c.IsChecked == true;
    public static StackPanel Field(string label, FrameworkElement control, int gap=16)
    {
        control.Named(label);
        return Stack(Text(label,13,Muted,true).Space(0,0,0,7),control).Space(gap);
    }
    public static ScrollViewer Scroll(UIElement child) => new() {Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
    public static string[] PickFiles(bool several=false, string filter="All files|*.*")
    {
        var picker=new OpenFileDialog {Multiselect=several,Filter=filter};
        return picker.ShowDialog()==true?picker.FileNames:[];
    }
    public static Grid FileField(TextBox box, bool folder=false, bool save=false)
    {
        var browse=Button("Browse",()=>{
            if (folder)
            {
                var picker=new OpenFolderDialog();
                if(picker.ShowDialog()==true) box.Text=picker.FolderName;
            }
            else if (save)
            {
                var picker=new SaveFileDialog { FileName=Path.GetFileName(box.Text),OverwritePrompt=false };
                if(picker.ShowDialog()==true) box.Text=picker.FileName;
            }
            else if(PickFiles().FirstOrDefault() is string picked) box.Text=picked;
        },"folder");
        return Split(box,browse,false,8);
    }
    public static void Open(string path) => Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
}
