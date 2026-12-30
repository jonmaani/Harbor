using System.Windows.Media.Animation;

namespace Harbor;

// The moving parts are drawn in one visual. An animation invalidates only this
// visual, never the measure or arrange passes of the surrounding job view.
internal sealed class LiquidMeter : FrameworkElement
{
    static readonly DependencyProperty PositionProperty=DependencyProperty.Register("Position",typeof(double),
        typeof(LiquidMeter),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    static Brush Gradient(double angle,params string[] colors)
    {
        var stops=new GradientStopCollection();
        for(int i=0;i<colors.Length;i++)stops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(colors[i]),i/(colors.Length-1d)));
        var brush=new LinearGradientBrush(stops,angle);brush.Freeze();return brush;
    }
    static readonly Brush trench=Gradient(90,"#060B09","#18231E","#34463D");
    static readonly Brush fluid=Gradient(90,"#EDFFF5","#99D7B7","#65A984","#BCE9CE");
    static readonly Brush glass=Gradient(90,"#FFFFFF","#86FFFFFF","#20CEFFE6","#4506170D","#BDDCFFE7");
    static readonly Brush rim=Gradient(60,"#FFFFFFFF","#6688B9A6","#30FFFFFF","#F5FFFFFF");
    static readonly Brush shade=Gradient(90,"#99000000","#1A000000");
    static readonly Brush halo=new RadialGradientBrush(Color.FromArgb(116,135,255,185),Color.FromArgb(0,135,255,185));
    static readonly Pen bevel=new(Gradient(90,"#64000000","#22394E41","#7095AA9B"),1);
    static readonly Pen outline=new(rim,1.1);
    static readonly Pen reflection=new(Brushes.White,1.1){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
    readonly bool speed;
    bool running;
    internal double? Target {get;private set;}
    internal double Position=>(double)GetValue(PositionProperty);

    public LiquidMeter(bool speed=false)
    {
        this.speed=speed;
        Height=speed?20:26;
        this.Named(speed?"Speed relative to peak":"Progress");
        IsVisibleChanged+=(_,_)=>{if(running && Target==null)Pulse();};
        Unloaded+=(_,_)=>BeginAnimation(PositionProperty,null);
    }
    public void Reset()
    {
        running=false;Target=null;
        BeginAnimation(PositionProperty,null);SetValue(PositionProperty,0d);
        InvalidateVisual();
    }
    public void Show(double? percent)
    {
        double? fraction=percent is double p && double.IsFinite(p)?Math.Clamp(p/100,0,1):null;
        if(running && fraction==Target)return;
        double from=Target.HasValue?Position:0;
        running=true;Target=fraction;
        BeginAnimation(PositionProperty,null);
        if(fraction is double to)
        {
            SetValue(PositionProperty,to);
            if(Motion.Enabled && IsVisible && Math.Abs(to-from)>.00001)
                BeginAnimation(PositionProperty,Motion.To(from,to,speed?350:290));
        }
        else Pulse();
        InvalidateVisual();
    }
    void Pulse()
    {
        BeginAnimation(PositionProperty,null);
        SetValue(PositionProperty,.5);
        if(!Motion.Enabled || !IsVisible)return;
        BeginAnimation(PositionProperty,new DoubleAnimation(0,1,TimeSpan.FromSeconds(1.55)){
            AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,cy=ActualHeight/2,h=speed?7:12;
        if(w<42)return;
        dc.DrawRoundedRectangle(trench,bevel,new Rect(.5,cy-h/2,w-1,h),h/2,h/2);
        if(!running)return;
        double t=Position;
        double start=Target==null?(w*.78)*t:0,end=Target==null?start+w*.22:w*t;
        if(end-start>1)
            dc.DrawRoundedRectangle(fluid,null,new Rect(start+1,cy-h/2+1,end-start-1,h-2),h/2,h/2);
        double width=speed?22:36,height=speed?16:22;
        double center=Target==null?(start+end)*.5:Math.Clamp(end,width/2,w-width/2);
        double x=center-width/2,y=cy-height/2,r=height/2;
        dc.DrawEllipse(halo,null,new Point(center,cy),width*1.35,height*.9);
        dc.DrawRoundedRectangle(shade,null,new Rect(x,y+3,width,height),r,r);
        // The track magnifies inside the bead. Keep the transition at the true value.
        var bead=new Rect(x+.5,y+.5,width-1,height-1);
        dc.PushClip(new RectangleGeometry(bead,r,r));
        double magnified=Target==null?width:Math.Clamp(end-x,0,width);
        if(magnified>0)dc.DrawRoundedRectangle(fluid,null,new Rect(x-4,y+2,magnified+4,height-4),5,5);
        dc.Pop();
        dc.DrawRoundedRectangle(glass,outline,bead,r,r);
        dc.DrawLine(reflection,new Point(x+r*.82,y+2),new Point(center+1,y+2));
    }
}
