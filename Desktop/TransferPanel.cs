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
    readonly LiquidMeter track=new(),needle=new(true);
    readonly TextBlock peakLabel=Readout(12);
    double peak;
    readonly Stopwatch sample=Stopwatch.StartNew();
    Job? job;
    bool finishing;
    Transfer? last;
    int waiting=-1;
    public TransferPanel()
    {
        Visibility=Visibility.Collapsed;MaxWidth=1120;
        CornerRadius=new(24);
        Background=new LinearGradientBrush(Color.FromRgb(31,43,37),Color.FromRgb(11,16,14),78);
        BorderBrush=(Brush)Application.Current.Resources["Rim"];BorderThickness=new(1);
        Padding=new(24,13,22,13);
        var arrow=Icon("download",16);
        arrow.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,Paint("#D8E9D8"));
        var title=Split(arrow,phase,false,8,true);
        var reading=Row(speed,unit.Space(11,7));
        var info=Stack(title,reading,needle);
        needle.Hint("Current speed","This gauge compares the current rate with this stream’s highest measured speed.");
        peakLabel.HorizontalAlignment=HorizontalAlignment.Right;
        var trend=Stack(peakLabel,chart.Space(5));
        trend.VerticalAlignment=VerticalAlignment.Center;
        info.Width=222;
        var cancel=Button("",()=>job?.Cancel(),"close","plain").Named("Cancel active job");
        cancel.Hint("Cancel active job","Stop this transfer and continue with the next waiting job.");cancel.Width=cancel.Height=40;cancel.Padding=new(0);
        cancel.Tag="Raised";cancel.BorderBrush=Paint("#6A7972");cancel.Background=Paint("#2D3430");cancel.Foreground=Brushes.White;
        cancel.VerticalAlignment=VerticalAlignment.Center;
        percent.HorizontalAlignment=eta.HorizontalAlignment=HorizontalAlignment.Right;
        var time=Stack(percent,eta); time.VerticalAlignment=VerticalAlignment.Center; time.MinWidth=106;
        var right=Row(time,cancel.Space(0,20));
        var dashboard=Split(Split(info,trend,false,27,true),right,false,22);
        var bottom=Split(amount,pending);
        Child=Stack(dashboard,track.Space(8),bottom.Space(2));
        this.Named("Live transfer");
        speed.Named("Current speed");eta.Named("Time remaining");percent.Named("Progress");
        SizeChanged+=(_,_)=>{info.Width=ActualWidth<800?184:222; speed.FontSize=ActualWidth<800?30:36;};
    }

    void Meter(double? bytes)
    {
        if(bytes is not double rate || rate<0 || !double.IsFinite(rate))
        {
            needle.Visibility=Visibility.Collapsed;needle.Reset();peakLabel.Text="";
            return;
        }
        needle.Visibility=Visibility.Visible;
        peak=Math.Max(peak,rate);
        peakLabel.Text="Peak  "+Transfer.Size(peak)+"/s";
        needle.Show(peak>0?100*(rate/peak):0);
        AutomationProperties.SetItemStatus(needle,Transfer.Size(rate)+"/s, "+peakLabel.Text);
    }

    public void Update(Job? current,int queued)
    {
        if(current==null)
        {
            if(finishing)return;
            if(job?.State==Status.Completed && Motion.Enabled && IsLoaded)
            {
                finishing=true;
                track.Show(100);percent.Text="100%";phase.Text="Completed";eta.Text="";
                needle.Show(0);speed.Text="—";unit.Text="";IsHitTestVisible=false;
                var fade=Motion.To(1,0,210);
                fade.BeginTime=TimeSpan.FromMilliseconds(360);
                fade.Completed+=(_,_)=>{
                    if(!finishing)return;
                    finishing=false;job=null;last=null;Visibility=Visibility.Collapsed;
                    track.Reset();needle.Reset();peak=0;
                };
                BeginAnimation(OpacityProperty,fade);
                return;
            }
            if(job!=null){track.Reset();needle.Reset();peak=0;}
            job=null;last=null;Visibility=Visibility.Collapsed;return;
        }
        if(finishing){finishing=false;job=null;last=null;}
        IsHitTestVisible=true;
        var t=current.Progress;
        bool fresh=current!=job;
        if(fresh)
        {
            job=current;peak=0;chart.Reset();track.Reset();needle.Reset();
            BeginAnimation(OpacityProperty,null);
            Visibility=Visibility.Visible;
            if(IsLoaded)Motion.Enter(this);
        }
        if(t!=last || fresh || queued!=waiting)
        {
            bool restart=t.Received<last?.Received || t.Phase!=last?.Phase;
            if(restart){peak=0;chart.Reset();track.Reset();needle.Reset();}
            Meter(t.BytesPerSecond);
            if(fresh || t.Speed!=last?.Speed) {
                var parts=t.Speed.Split(' ',2);
                speed.Text=parts[0] is "" or "N/A"?"—":parts[0];
                unit.Text=parts.Length==2?parts[1]:"";
            }
            phase.Text=t.Phase.Length>22?"Recovery":t.Phase+"   ·   "+current.Work.Name.Split("  ·  ").Last();
            percent.Text=t.Percent.HasValue?(t.Estimated?"≈ ":"")+t.Percent.Value.ToString("0.0",CultureInfo.InvariantCulture)+"%":"—";
            eta.Text=t.Eta.Length>0?"ETA  "+t.Eta:"ETA  —";
            amount.Text=t.Received is long done?new MediaSize(done).ToString()+(t.Total is >0?"  /  "+(t.Estimated?"≈ ":"")+new MediaSize(t.Total.Value).ToString():" transferred"):t.Phase;
            pending.Text=queued>0?$"{queued} waiting":"1 active";
            if(fresh || restart || t.Percent!=last?.Percent)track.Show(t.Percent);
            AutomationProperties.SetItemStatus(track,percent.Text+" "+t.Phase);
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
        readonly Brush fill=new LinearGradientBrush(new GradientStopCollection{
            new(Color.FromRgb(230,255,238),0),new(Color.FromRgb(153,211,178),.23),
            new(Color.FromRgb(78,125,102),.75),new(Color.FromRgb(57,79,68),1)},90);
        readonly Brush glow=new RadialGradientBrush(Color.FromArgb(96,162,255,200),Color.FromArgb(0,162,255,200));
        public RateChart(){Height=58; VerticalAlignment=VerticalAlignment.Center;ClipToBounds=true;this.Hint("Speed history","Up to 40 recent readings. The tallest bar is the fastest visible sample.");}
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
                bool latest=++index==Capacity;
                if(latest)dc.DrawEllipse(glow,null,new Point(x+w/2,ActualHeight-h/2),w*2.3,h*.77);
                dc.DrawRoundedRectangle(latest?Brushes.White:fill,null,new Rect(x,ActualHeight-h,w,h),w/2,w/2);
            }
        }
    }
}
