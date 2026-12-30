using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
namespace Harbor;

internal static class Motion
{
    public static bool Enabled => SystemParameters.ClientAreaAnimation;
    public static DoubleAnimation To(double? from,double to,int duration=200) => new()
    {
        From=from,To=to,Duration=TimeSpan.FromMilliseconds(Enabled?duration:0),
        EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}
    };
    public static void Enter(FrameworkElement element)
    {
        if(!Enabled) return;
        var translate=new TranslateTransform();
        element.RenderTransform=translate;
        translate.BeginAnimation(TranslateTransform.YProperty,To(7,0,210));
        element.BeginAnimation(UIElement.OpacityProperty,To(0,1,175));
    }

    public static void Press(Button button)
    {
        var zoom=new ScaleTransform();
        button.RenderTransform=zoom; button.RenderTransformOrigin=new(.5,.5);
        void Scale(double value)
        {
            var animation=To(null,value,130);
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty,animation);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty,animation);
        }
        button.MouseEnter+=(_,_)=>Scale(1.02);
        button.MouseLeave+=(_,_)=>Scale(1);
        button.PreviewMouseDown+=(_,_)=>Scale(.955);
        button.PreviewMouseUp+=(_,_)=>Scale(button.IsMouseOver?1.02:1);
        button.LostMouseCapture+=(_,_)=>Scale(button.IsMouseOver?1.02:1);
        button.PreviewKeyDown+=(_,e)=>{if(e.Key is Key.Space or Key.Enter)Scale(.96);};
        button.PreviewKeyUp+=(_,_)=>Scale(1);
    }

    public static void SlideSwitch(object sender,RoutedEventArgs e)
    {
        if(e.OriginalSource is CheckBox { IsLoaded:true } box &&
            box.Template.FindName("knob",box) is FrameworkElement knob)
        {
            var slide=new TranslateTransform();
            knob.RenderTransform=slide;
            slide.BeginAnimation(TranslateTransform.XProperty,To(box.On()?-16:16,0,180));
        }
    }

    public static void Reveal(Grid root,FrameworkElement origin,Action swap)
    {
        if(!Enabled || root.ActualWidth==0){swap();return;}
        var bounds=new Rect(root.RenderSize);
        var center=origin.TranslatePoint(new Point(origin.ActualWidth/2,origin.ActualHeight/2),root);
        var dpi=VisualTreeHelper.GetDpi(root);
        var bitmap=new RenderTargetBitmap((int)(bounds.Width*dpi.DpiScaleX),(int)(bounds.Height*dpi.DpiScaleY),
            dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var circle=new EllipseGeometry(center,1,1);
        var overlay=new Image {Source=bitmap,Stretch=Stretch.Fill,IsHitTestVisible=false,
            Clip=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(bounds),circle)};
        root.Children.Add(overlay);
        swap();
        var wipe=To(1,Math.Sqrt(bounds.Width*bounds.Width+bounds.Height*bounds.Height),460);
        circle.BeginAnimation(EllipseGeometry.RadiusXProperty,wipe);
        wipe.Completed+=(_,_)=>root.Children.Remove(overlay);
        circle.BeginAnimation(EllipseGeometry.RadiusYProperty,wipe);
    }
}

// During travel, recolor only the part of each glyph covered by the moving pill.
// At rest the original controls render the type, including native text hinting.
internal sealed class SelectorStrip : Border
{
    readonly StackPanel buttons=Row();
    readonly Border marker;
    readonly TranslateTransform position=new();
    readonly string selectedInk;
    readonly Border overlay;
    readonly VisualBrush mask;
    Button? selected;
    int revision;

    public SelectorStrip(bool navigation)
    {
        selectedInk=navigation?"Reverse":Ink;
        Tag="Pill";
        Background=ColorOf(navigation?"Nav":Well);
        BorderThickness=new(1);
        BorderBrush=ColorOf(Line);
        var track=new Border{Tag="Pill",CornerRadius=new(20),IsHitTestVisible=false,
            Background=new LinearGradientBrush(new GradientStopCollection {
                new(Color.FromArgb(navigation?(byte)9:(byte)40,0,0,0),0),
                new(Colors.Transparent,.42),new(Color.FromArgb(25,255,255,255),1)
            },90)};
        var face=ColorOf(navigation?Accent:"Tab");
        var shadow=new Border{Tag="Pill",CornerRadius=new(20),Background=face,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=8,ShadowDepth=3,Direction=270,Opacity=.34}};
        var polish=new Border{Tag="Pill",CornerRadius=new(20),BorderThickness=new(1),
            Background=(Brush)Application.Current.Resources["Sheen"],BorderBrush=(Brush)Application.Current.Resources["Rim"]};
        mask=new VisualBrush(buttons){ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill};
        overlay=new Border{Background=ColorOf(selectedInk),Visibility=Visibility.Collapsed,OpacityMask=mask};
        marker=new Border{HorizontalAlignment=HorizontalAlignment.Left,RenderTransform=position,IsHitTestVisible=false,
            Child=new Grid{Children={shadow,new Border{Background=face,Tag="Pill",CornerRadius=new(20)},polish,overlay}}};
        var lane=new Grid{Margin=new(5),Children={marker,buttons}};
        var glint=new RadialGradientBrush(Colors.White,Colors.Transparent){RadiusX=.28,RadiusY=1.25};
        var highlight=new Border{Tag="Pill",BorderThickness=new(1.4),BorderBrush=ColorOf("GlassLight"),
            IsHitTestVisible=false,OpacityMask=glint};
        MouseMove+=(_,e)=>{
            if(ColorOf("GlassLight").Color.A==0 || !Motion.Enabled || ActualWidth<=0)return;
            var p=e.GetPosition(this);
            glint.Center=glint.GradientOrigin=new Point(p.X/ActualWidth,p.Y/ActualHeight);
        };
        Child=new Grid{Children={track,lane,highlight}};
        buttons.SizeChanged+=(_,_)=>Move(false);
        Loaded+=(_,_)=>Move(false);
        EnableDrag();
    }
    readonly ScaleTransform lift=new();
    readonly RotateTransform tilt=new();
    readonly DispatcherTimer hold=new(){Interval=TimeSpan.FromMilliseconds(225)};
    Button? pressed;
    double downX,anchor;
    bool dragging;

    void EnableDrag()
    {
        var transforms=new TransformGroup();
        transforms.Children.Add(lift);transforms.Children.Add(tilt);transforms.Children.Add(position);
        marker.RenderTransform=transforms;
        marker.RenderTransformOrigin=new(.5,.5);
        hold.Tick+=(_,_)=>{
            hold.Stop();
            if(pressed==null || dragging || !Motion.Enabled)return;
            Lift(true);
            var wiggle=new DoubleAnimationUsingKeyFrames();
            foreach(var (ms,value) in new[]{(0,0d),(55,-2.6),(125,2d),(185,-.85),(245,0d)})
                wiggle.KeyFrames.Add(new LinearDoubleKeyFrame(value,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms))));
            tilt.BeginAnimation(RotateTransform.AngleProperty,wiggle);
        };
        PreviewMouseLeftButtonDown+=(_,e)=>{
            var p=e.GetPosition(buttons);
            var b=At(p.X);
            if(b==null || p.Y<0 || p.Y>buttons.ActualHeight || !CaptureMouse())return;
            b.Focus();
            Begin(b,p.X);
            e.Handled=true;
        };
        PreviewMouseMove+=(_,e)=>{
            if(pressed==null)return;
            if(e.LeftButton!=MouseButtonState.Pressed){Finish(false);return;}
            Track(e.GetPosition(buttons).X);
        };
        PreviewMouseLeftButtonUp+=(_,e)=>{
            if(pressed==null)return;
            var p=e.GetPosition(buttons);
            Track(p.X);
            Finish(p.Y>=-22 && p.Y<=buttons.ActualHeight+22);
            e.Handled=true;
        };
        LostMouseCapture+=(_,_)=>{if(pressed!=null && !IsMouseCaptured)Finish(false);};
        PreviewKeyDown+=(_,e)=>{
            if(pressed!=null && e.Key==Key.Escape){Finish(false);e.Handled=true;return;}
            if(pressed!=null || e.Key is not (Key.Left or Key.Right) || Keyboard.FocusedElement is not Button focus)return;
            var next=buttons.Children.IndexOf(focus)+(e.Key==Key.Right?1:-1);
            if(next>=0 && next<buttons.Children.Count)buttons.Children[next].Focus();
            e.Handled=true;
        };
        Unloaded+=(_,_)=>Finish(false);
    }

    Button? At(double x)
    {
        if(x<0)return null;
        foreach(Button button in buttons.Children)
        {
            if(x<button.ActualWidth)return button;
            x-=button.ActualWidth;
        }
        return null;
    }
    void Lift(bool up)
    {
        lift.BeginAnimation(ScaleTransform.ScaleXProperty,Motion.To(null,up?1.025:1,160));
        lift.BeginAnimation(ScaleTransform.ScaleYProperty,Motion.To(null,up?1.12:1,190));
    }
    internal void Begin(Button button,double x)
    {
        pressed=button;downX=x;
        anchor=button.TransformToAncestor(buttons).Transform(new Point()).X;
        ToolTipService.SetIsEnabled(this,false);
        foreach(Button b in buttons.Children)ToolTipService.SetIsEnabled(b,false);
        hold.Start();
    }
    internal void Track(double x)
    {
        if(pressed==null || (!dragging && Math.Abs(x-downX)<SystemParameters.MinimumHorizontalDragDistance))return;
        if(!dragging)
        {
            hold.Stop();dragging=true;revision++;
            tilt.BeginAnimation(RotateTransform.AngleProperty,null);
            Lift(true);
            marker.Visibility=Visibility.Visible;
            marker.BeginAnimation(WidthProperty,null);
            marker.Width=pressed.ActualWidth;
            position.BeginAnimation(TranslateTransform.XProperty,null);
            mask.BeginAnimation(TileBrush.ViewboxProperty,null);
            Panel.SetZIndex(marker,1);
            foreach(Button b in buttons.Children)b.Foreground=ColorOf(Muted);
            overlay.Visibility=Visibility.Visible;
        }
        position.X=Math.Clamp(anchor+x-downX,0,Math.Max(0,buttons.ActualWidth-marker.Width));
        mask.Viewbox=new Rect(position.X,0,marker.Width,buttons.ActualHeight);
    }
    internal void Finish(bool commit)
    {
        if(pressed==null)return;
        var target=dragging?At(position.X+marker.Width/2):pressed;
        bool wasDragging=dragging;
        hold.Stop();pressed=null;dragging=false;
        if(IsMouseCaptured)ReleaseMouseCapture();
        ToolTipService.SetIsEnabled(this,true);
        foreach(Button b in buttons.Children)ToolTipService.SetIsEnabled(b,true);
        tilt.BeginAnimation(RotateTransform.AngleProperty,null);
        Lift(false);
        if(commit && target!=null && target.IsEnabled && (!wasDragging || target!=selected))
        {
            target.Focus();
            target.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent,target));
        }
        else if(wasDragging)Move(true);
    }
    public void Add(Button button)
    {
        button.Tag="Segment";
        buttons.Children.Add(button);
    }
    public void Select(Button? active)
    {
        if(pressed!=null)Finish(false);
        selected=active;
        Move(true);
    }
    void Move(bool animate)
    {
        if(dragging)return;
        var version=++revision;
        marker.Visibility=selected==null?Visibility.Collapsed:Visibility.Visible;
        void Settle()
        {
            if(version!=revision)return;
            Panel.SetZIndex(marker,0);
            overlay.Visibility=Visibility.Collapsed;
            foreach(Button item in buttons.Children)item.Foreground=ColorOf(item==selected?selectedInk:Muted);
        }
        if(selected==null || selected.ActualWidth==0){Settle();return;}
        double x=buttons.Children.Cast<Button>().TakeWhile(b=>b!=selected).Sum(b=>b.ActualWidth);
        double width=selected.ActualWidth;
        var old=marker.Width;
        var start=position.X;
        bool slide=animate && IsLoaded && Motion.Enabled && !double.IsNaN(old) && Math.Abs(start-x)>.5;
        marker.Width=width;
        position.X=x;
        marker.BeginAnimation(WidthProperty,slide?Motion.To(old,width,260):null);
        position.BeginAnimation(TranslateTransform.XProperty,slide?Motion.To(start,x,260):null);
        if(!slide){Settle();return;}
        Panel.SetZIndex(marker,1);
        foreach(Button item in buttons.Children)item.Foreground=ColorOf(Muted);
        overlay.Visibility=Visibility.Visible;
        var sweep=new RectAnimation(new Rect(start,0,old,buttons.ActualHeight),new Rect(x,0,width,buttons.ActualHeight),
            TimeSpan.FromMilliseconds(260)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
        sweep.Completed+=(_,_)=>Settle();
        mask.BeginAnimation(TileBrush.ViewboxProperty,sweep);
    }
}
