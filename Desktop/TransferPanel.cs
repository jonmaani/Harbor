using System.Windows.Media.Animation;
using System.Windows.Shapes;
namespace Harbor;

internal sealed partial class TransferPanel : Border
{
    static SolidColorBrush Paint(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    static TextBlock Readout(double size,bool strong=false)
    {
        var text=new TextBlock{Foreground=Paint(strong?"#F8FAF8":"#B9C6BD"),FontFamily=AppFont,
            FontSize=size,FontWeight=strong?FontWeights.Medium:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        System.Windows.Documents.Typography.SetNumeralAlignment(text,FontNumeralAlignment.Tabular);
        return text;
    }
    readonly TextBlock speed=Readout(36,true),unit=Readout(15),phase=Readout(12),eta=Readout(13),
        percent=Readout(25,true),amount=Readout(12),pending=Readout(12);
    readonly RateChart chart=new();
    readonly ProgressTrack track=new();
    readonly Stopwatch sample=Stopwatch.StartNew();
    Job? job;
    Transfer? last;
    int waiting=-1;
    public TransferPanel()
    {
        Visibility=Visibility.Collapsed;MaxWidth=1120;
        CornerRadius=new(24);Background=Paint("#101412");BorderBrush=Paint("#343A36");BorderThickness=new(1);
        Padding=new(24,16,22,16);
        var arrow=Icon("download",16);
        arrow.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,Paint("#D8E9D8"));
        var title=Split(arrow,phase,false,8,true);
        var reading=Row(speed,unit.Space(11,7));
        var info=Stack(title,reading);
        info.Width=222;
        var cancel=Button("",()=>job?.Cancel(),"close","plain").Named("Cancel active job");
        cancel.ToolTip="Cancel active job";cancel.Width=cancel.Height=40;cancel.Padding=new(0);
        cancel.Background=Paint("#2D3430");cancel.Foreground=Brushes.White;
        cancel.VerticalAlignment=VerticalAlignment.Center;
        percent.HorizontalAlignment=eta.HorizontalAlignment=HorizontalAlignment.Right;
        var time=Stack(percent,eta); time.VerticalAlignment=VerticalAlignment.Center; time.MinWidth=106;
        var right=Row(time,cancel.Space(0,20));
        var dashboard=Split(Split(info,chart,false,16,true),right,false,16);
        var bottom=Split(amount,pending);
        Child=Stack(dashboard,track.Space(9),bottom.Space(7));
        this.Named("Live transfer");
        speed.Named("Current speed");eta.Named("Time remaining");percent.Named("Progress");
        SizeChanged+=(_,_)=>{info.Width=ActualWidth<800?184:222; speed.FontSize=ActualWidth<800?30:36;};
    }

    public void Update(Job? current,int queued)
    {
        if(current==null)
        {
            if(job!=null)track.Reset();
            job=null;last=null;Visibility=Visibility.Collapsed;return;
        }
        var t=current.Progress;
        bool fresh=current!=job;
        if(fresh)
        {
            job=current;chart.Reset();track.Reset();
            Visibility=Visibility.Visible;
            if(IsLoaded)Motion.Enter(this);
        }
        if(t!=last || fresh || queued!=waiting)
        {
            if(t.Received<last?.Received){chart.Reset();track.Reset();}
            if(fresh || t.Speed!=last?.Speed) {
                var parts=t.Speed.Split(' ',2);
                speed.Text=parts[0] is "" or "N/A"?"—":parts[0];
                unit.Text=parts.Length==2?parts[1]:"";
            }
            phase.Text=t.Phase.Length>22?"Recovery":t.Phase+"   /   "+current.Work.Name.Split("  ·  ").Last();
            percent.Text=t.Percent.HasValue?(t.Estimated?"≈ ":"")+t.Percent.Value.ToString("0.0",CultureInfo.InvariantCulture)+"%":"—";
            eta.Text=t.Eta.Length>0?"ETA  "+t.Eta:"ETA  —";
            amount.Text=t.Received is long done?new MediaSize(done).ToString()+(t.Total is >0?"  /  "+(t.Estimated?"≈ ":"")+new MediaSize(t.Total.Value).ToString():" transferred"):t.Phase;
            pending.Text=queued>0?$"{queued} waiting":"1 active";
            if(fresh || t.Percent!=last?.Percent)track.Show(t.Percent);
            if(t.Phase!=last?.Phase)chart.Reset();
            last=t;waiting=queued;
        }
        if(sample.ElapsedMilliseconds>=380 || fresh)
        {
            sample.Restart();
            if(t.BytesPerSecond is double bytes)chart.Push(bytes);
        }
    }

    // The chart stores the latest 40 measured rates. Empty sample positions remain unfilled.
    sealed class RateChart : FrameworkElement
    {
        const int Capacity=40;
        readonly Queue<double> rates=new();
        static readonly DependencyProperty Offset=DependencyProperty.Register("Offset",typeof(double),typeof(RateChart),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        readonly Brush faint=Paint("#36413A");
        readonly Brush fill=new LinearGradientBrush(Color.FromRgb(205,225,206),Color.FromRgb(61,81,69),90);
        public RateChart(){Height=58; VerticalAlignment=VerticalAlignment.Center;ClipToBounds=true;ToolTip="Recent transfer speed";}
        public void Reset(){rates.Clear();InvalidateVisual();}
        public void Push(double value)
        {
            if(rates.Count>=Capacity)rates.Dequeue();
            rates.Enqueue(value);
            BeginAnimation(Offset,Motion.To(1,0,320));
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            double step=ActualWidth/Capacity;
            if(step<1)return;
            double max=rates.Count==0?1:Math.Max(1,rates.Max());
            double w=Math.Max(1,step*.66);
            for(int i=0;i<Capacity;i++)dc.DrawRoundedRectangle(faint,null,new Rect(i*step,ActualHeight-3,w,3),1.5,1.5);
            int index=Capacity-rates.Count;
            foreach(double v in rates)
            {
                double h=Math.Max(3,(ActualHeight-3)*v/max);
                double x=(index+(double)GetValue(Offset))*step;
                dc.DrawRoundedRectangle(++index==Capacity?Brushes.White:fill,null,new Rect(x,ActualHeight-h,w,h),w/2,w/2);
            }
        }
    }

    sealed class ProgressTrack : Grid
    {
        readonly Border bar=new() {CornerRadius=new(6),HorizontalAlignment=HorizontalAlignment.Left,
            Background=new LinearGradientBrush(Color.FromRgb(148,176,151),Color.FromRgb(245,251,244),0)};
        readonly Border well=new(){Background=Paint("#303933"),CornerRadius=new(6)};
        readonly TranslateTransform travel=new();
        double? value;
        public ProgressTrack()
        {
            Height=10;ClipToBounds=true;
            Children.Add(well);Children.Add(bar);bar.RenderTransform=travel;
            SizeChanged+=(_,_)=>Show(value,false);
            Unloaded+=(_,_)=>travel.BeginAnimation(TranslateTransform.XProperty,null);
        }
        public void Reset(){value=null;travel.BeginAnimation(TranslateTransform.XProperty,null);bar.BeginAnimation(WidthProperty,null);bar.Width=0;}
        public void Show(double? percent,bool animate=true)
        {
            value=percent;
            if(ActualWidth<=0)return;
            travel.BeginAnimation(TranslateTransform.XProperty,null);
            if(value is double p)
            {
                var width=ActualWidth*Math.Clamp(p/100,0,1);
                bar.BeginAnimation(WidthProperty,Motion.To(null,width,animate?275:0));
            }
            else
            {
                bar.BeginAnimation(WidthProperty,null);
                bar.Width=ActualWidth*.22;
                if(Motion.Enabled)travel.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(0,ActualWidth-bar.Width,TimeSpan.FromSeconds(1.15)){
                        AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
            }
        }
    }
}
