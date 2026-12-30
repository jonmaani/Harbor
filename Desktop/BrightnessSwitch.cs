using System.Windows.Media.Effects;

namespace Harbor;

// One focusable command, with both destinations visible.
internal sealed class BrightnessSwitch : Grid
{
    readonly TranslateTransform offset=new();
    readonly FrameworkElement sun=Icon("sun",16),moon=Icon("moon",16);
    bool? state;
    public BrightnessSwitch()
    {
        Width=70;Height=34;IsHitTestVisible=false;
        var lens=new Border{
            Width=32,Height=32,HorizontalAlignment=HorizontalAlignment.Left,
            Margin=new(1,0,0,0),CornerRadius=new(16),Background=ColorOf("Tab"),
            BorderBrush=(Brush)Application.Current.Resources["Rim"],BorderThickness=new(1.2),
            RenderTransform=offset,
            Effect=new DropShadowEffect{BlurRadius=8,Direction=270,ShadowDepth=2,Opacity=.4},
            Child=new Border{CornerRadius=new(16),Background=(Brush)Application.Current.Resources["Bead"]}
        };
        Children.Add(lens);
        sun.HorizontalAlignment=HorizontalAlignment.Left;sun.Margin=new(9,0,0,0);
        moon.HorizontalAlignment=HorizontalAlignment.Right;moon.Margin=new(0,0,9,0);
        Children.Add(sun);Children.Add(moon);
    }
    public void Select(bool dark)
    {
        if(state==dark)return;
        bool animate=IsLoaded && state.HasValue && Motion.Enabled;
        state=dark;
        double old=offset.X;
        offset.X=dark?36:0;
        offset.BeginAnimation(TranslateTransform.XProperty,animate?Motion.To(old,dark?36:0,340):null);
        foreach(var icon in new[]{sun,moon})
        {
            bool active=dark==(icon==moon);
            double start=icon.Opacity;
            icon.Opacity=active?1:.62;
            icon.BeginAnimation(OpacityProperty,animate?Motion.To(start,icon.Opacity,200):null);
        }
    }
}
