namespace Harbor;

internal sealed partial class MainWindow
{
    readonly Backdrop backdrop=new();
    readonly BrightnessSwitch brightness=new();
    SelectorStrip? appearance;
    FrameworkElement? transparencyRow;
    readonly SolidColorBrush glassTint=new();
    readonly Border titleShade=new(){Height=178,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Top};
    readonly DispatcherTimer saveTint=new(){Interval=TimeSpan.FromMilliseconds(350)};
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
        var transparency=new Slider{Minimum=20,Maximum=70,SmallChange=1,LargeChange=5,
            TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Value=prefs.GlassTransparency,
            Width=220,VerticalAlignment=VerticalAlignment.Center}.Named("Glass transparency");
        var value=Text($"{transparency.Value:0}%",13,Ink,true);
        value.Width=42;value.TextAlignment=TextAlignment.Right;
        transparency.ValueChanged+=(_,_)=>{
            prefs.GlassTransparency=(int)Math.Round(transparency.Value);
            value.Text=$"{prefs.GlassTransparency}%";
            UpdateTint();
            saveTint.Stop();saveTint.Start();
        };
        var soften=Check("Soften background",prefs.SoftenBackdrop);
        soften.IsEnabled=backdrop.Supported;
        soften.Hint("Soften background","Diffuse fine details behind the window. Turn off for a clear view.");
        soften.Click+=(_,_)=>{
            prefs.SoftenBackdrop=soften.On();
            ApplyBackdrop();Save();
            if(!backdrop.Supported)Notify("Windows could not soften this window. Clear glass is still available.");
        };
        transparencyRow=Row(Text("Transparency",13,Ink,true),transparency.Space(0,16,6),value,soften.Space(0,18)).Space(14);
        ThemeLabel();
        return Stack(Text("Appearance",18,Ink,true),strip.Space(12),transparencyRow,
            Text(SystemParameters.HighContrast?"Windows High Contrast keeps the background opaque.":
                "Use the sun or moon to change brightness. Changes save automatically.",12,Muted).Space(8));
    }

    void ThemeLabel()
    {
        string hint=prefs.DarkMode?"Switch to light mode":"Switch to dark mode";
        brightness.Select(prefs.DarkMode);
        themeButton.Named(hint).Hint(hint,prefs.Glass?"Keep Glass and change its brightness.":"Choose Glass in Settings for translucency.");
        if(transparencyRow!=null)transparencyRow.Visibility=prefs.Glass && !SystemParameters.HighContrast?Visibility.Visible:Visibility.Collapsed;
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

    void UpdateTint()
    {
        int amount=Math.Clamp(prefs.GlassTransparency,20,70);
        byte opacity=(byte)Math.Round(255*(100-amount)/100d);
        glassTint.Color=prefs.DarkMode?Color.FromArgb(opacity,4,12,10):Color.FromArgb(opacity,246,252,247);
    }

    void ApplyBackdrop()=>backdrop.Apply(this,prefs.Glass && prefs.SoftenBackdrop && !SystemParameters.HighContrast);

    void ApplyAppearance()
    {
        bool glass=prefs.Glass && !SystemParameters.HighContrast;
        ApplyBackdrop();
        Theme(prefs.DarkMode,glass);
        UpdateTint();
        // The HWND stays layered. Only the fill transmits the desktop. Text stays fully opaque.
        Background=Brushes.Transparent;
        root.Background=glass?glassTint:ColorOf(Paper);
        // Give the caption and page title a little more contrast over busy windows.
        var tint=glassTint.Color;
        tint.A=110;
        var clear=tint;clear.A=0;
        titleShade.Background=glass?new LinearGradientBrush(new GradientStopCollection{
            new(tint,0),new(tint,.32),new(clear,1)},90):null;
    }
}
