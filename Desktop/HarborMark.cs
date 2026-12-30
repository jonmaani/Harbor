using System.Windows.Media.Animation;

namespace Harbor;

// A rounded, two-sided badge. Draw its front and back in orthographic projection
// so the rim keeps its thickness even when the face turns edge-on.
internal sealed class HarborMark : FrameworkElement
{
    static readonly DependencyProperty TurnProperty=DependencyProperty.Register(nameof(Turn),typeof(double),
        typeof(HarborMark),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    internal double Turn {get=>(double)GetValue(TurnProperty);set=>SetValue(TurnProperty,value);}
    readonly ImageSource front=Art.Mark().Source;
    static readonly Rect face=new(-20,-20,40,40);
    static readonly Brush metal=new LinearGradientBrush(new GradientStopCollection {
        new(Color.FromRgb(235,249,240),0),new(Color.FromRgb(103,134,117),.24),
        new(Color.FromRgb(46,64,56),.63),new(Color.FromRgb(166,196,180),.94),
        new(Color.FromRgb(43,57,51),1)},90);
    static readonly Brush mint=new LinearGradientBrush(Colors.White,Color.FromRgb(151,188,164),65);
    static readonly Geometry arrow=Geometry.Parse("M0 -11V3 M-7 -3 L0 4 7 -3 M-11 5V7Q-11 10 -8 10H8Q11 10 11 7V5");
    static readonly Pen engraving=new(new SolidColorBrush(Color.FromRgb(14,28,21)),3.4){
        StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
    bool turning;

    public HarborMark()
    {
        Width=Height=40;VerticalAlignment=VerticalAlignment.Center;
        this.Named("Harbor");
        MouseEnter+=(_,_)=>Spin();
    }

    internal void Spin()
    {
        if(turning || !Motion.Enabled)return;
        turning=true;
        var turn=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        turn.KeyFrames.Add(new SplineDoubleKeyFrame(.5,TimeSpan.FromMilliseconds(410),new KeySpline(.4,.02,.35,1)));
        turn.KeyFrames.Add(new SplineDoubleKeyFrame(1,TimeSpan.FromMilliseconds(940),new KeySpline(.63,0,.28,1)));
        turn.Completed+=(_,_)=>{turning=false;BeginAnimation(TurnProperty,null);};
        BeginAnimation(TurnProperty,turn);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bounds=new Rect(0,0,40,40);
        dc.DrawRectangle(Brushes.Transparent,null,bounds);
        if(Turn<=0 || Turn>=1){dc.DrawImage(front,bounds);return;}
        double angle=Turn*2*Math.PI;
        double x=Math.Cos(angle),s=Math.Sin(angle);
        double halfThickness=2.65*s*Math.Sign(x);
        dc.PushTransform(new TranslateTransform(20,20));
        for(int i=-3;i<=3;i++)
        {
            double center=i*halfThickness/3;
            double w=19.3*Math.Abs(x)+.55;
            dc.DrawRoundedRectangle(metal,null,new Rect(center-w,-19.4,2*w,38.8),9.5*Math.Abs(x),9.5);
        }
        dc.PushTransform(new TranslateTransform(halfThickness,0));
        dc.PushTransform(new ScaleTransform(Math.Abs(x),1));
        if(x>=0)dc.DrawImage(front,face);
        else
        {
            dc.DrawRoundedRectangle(mint,null,face,10,10);
            dc.DrawGeometry(null,engraving,arrow);
        }
        var reflection=new LinearGradientBrush(new GradientStopCollection{
            new(Colors.Transparent,0),new(Color.FromArgb((byte)(110*Math.Abs(s)),255,255,255),.5),
            new(Colors.Transparent,1)},new Point(.5-s*.65-.42,0),new Point(.5-s*.65+.42,.29));
        dc.DrawRoundedRectangle(reflection,null,face,10,10);
        dc.Pop();dc.Pop();dc.Pop();
    }
}
