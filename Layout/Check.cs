using System.Windows.Media.Imaging;
namespace Harbor;

internal static class LayoutCheck
{
    [STAThread]
    static void Main(string[] args)
    {
        var app=new Application();
        using var stream=typeof(LayoutCheck).Assembly.GetManifestResourceStream("Theme.xaml")!;
        app.Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream);
        var shell=new MainWindow(["--offline-review"]);
        try { if(args.Contains("--compositor"))shell.CheckCompositor();else shell.CheckLayouts(); }
        catch(Exception e){ Console.Error.WriteLine(e); Environment.ExitCode=1; }
    }
}
internal sealed partial class MainWindow
{
    public void CheckLayouts()
    {
        // Render the actual controls to an in-memory visual tree without opening a window.
        Content=null;
        output.Text=prefs.Output=@"C:\Users\Alex\Downloads";
        var surface=new Border{Child=root,Background=Background,UseLayoutRounding=true};
        surface.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,FontFamily);
        surface.SetValue(System.Windows.Documents.TextElement.FontSizeProperty,FontSize);
        surface.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,Foreground);
        TextOptions.SetTextFormattingMode(surface,TextFormattingMode.Ideal);
        Console.WriteLine("Typeface: "+new Typeface(FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).FontFamily.Source);
        foreach(var width in new[]{1120,760,1440})
        {
            int height=width==760?540:810;
            int margin=width==760?22:40;
            live.Margin=new(margin,6,margin,16);
            body.Margin=new(margin,width==760?10:20,margin,32);
            foreach(var key in new[]{"Download","Batch","Convert","Merge","Tools","Activity","Settings","Help"})
            {
                if(key=="Activity")
                {
                    var fixture=new Job(new Work("Video  ·  localhost",prefs.Output,(_,_,_)=>Task.CompletedTask))
                    {State=Status.Running,Progress=new Transfer(63.2,"12.48 MiB/s","00:23","Downloading",13086228,516843110,817792896)};
                    jobs.Add(fixture);
                }
                Navigate(key);
                if(key=="Help" && jobs.Count>0 && live.Visibility!=Visibility.Visible)throw new Exception("Progress panel lost on navigation");
                body.BeginAnimation(OpacityProperty,null);body.RenderTransform=Transform.Identity;
                surface.Measure(new Size(width,height));surface.Arrange(new Rect(0,0,width,height));surface.UpdateLayout();
                surface.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                navigation.Select(nav.GetValueOrDefault(key));
                segments.Select(modes[mode]);
                foreach(var btn in nav.Values.Concat(utilities.Values))
                {
                    var pos=btn.TranslatePoint(new Point(),surface);
                    if(pos.X<0 || pos.X+btn.ActualWidth>width || btn.ActualWidth<30)throw new Exception("Invalid navigation bounds at "+width);
                }
                if(themeButton.ActualWidth<34 || themeButton.TranslatePoint(new Point(),surface).X+themeButton.ActualWidth>width)
                    throw new Exception("Theme switch clipped");
                if(key=="Download" && (url.ActualWidth<300 || go.ActualWidth<120))throw new Exception("Main action clipped");
                if(key is "Activity" or "Download" || width==1120)
                {
                    if(key=="Activity")
                    {
                        live.ChartFixture();
                        if(live.ActualHeight<80)throw new Exception("Missing live transfer");
                        var wait=new DispatcherFrame();
                        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(440)};
                        timer.Tick+=(_,_)=>{timer.Stop();wait.Continue=false;};
                        timer.Start();Dispatcher.PushFrame(wait);
                    }
                    foreach(bool dark in new[]{false,true})
                    {
                        prefs.DarkMode=dark;
                        Theme(dark);
                        ThemeLabel();
                        surface.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                        surface.UpdateLayout();
                        var frame=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                        frame.Render(surface);
                        var png=new PngBitmapEncoder();
                        png.Frames.Add(BitmapFrame.Create(frame));
                        using var output=File.Create(Path.Combine("Layout",key+width+(dark?"Dark":"")+".png"));
                        png.Save(output);
                    }
                }
            }
            jobs.Clear();RefreshJobs();
            if(live.Visibility!=Visibility.Collapsed)throw new Exception("Panel did not clear");
            if(width==1120)
            {
                Navigate("Download");surface.UpdateLayout();
                RenderTargetBitmap Render(string name,int w,int h,bool dark,bool glass=false)
                {
                    prefs.DarkMode=dark;prefs.Glass=glass;ApplyAppearance();ThemeLabel();
                    if(scroll.Content is FrameworkElement panel){panel.BeginAnimation(OpacityProperty,null);panel.RenderTransform=Transform.Identity;}
                    surface.Measure(new Size(w,h));surface.Arrange(new Rect(0,0,w,h));surface.UpdateLayout();
                    surface.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);surface.UpdateLayout();
                    navigation.Select(nav.GetValueOrDefault(current));segments.Select(modes[mode]);
                    surface.UpdateLayout();
                    var frame=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                    frame.Render(surface);
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(frame));
                    using var image=File.Create(Path.Combine("Layout",name+".png"));png.Save(image);
                    return frame;
                }
                url.Text="https://www.youtube.com/watch?v=abcdefghijk";
                inspectedLink=url.Text;
                ShowFormats(MediaFormats.Parse(StreamFixture.Data));
                primary!.Expand(true);
                Render("VideoPicker",1120,980,false);
                primary.Select(inspected!.Video.Single(v=>v.Id=="399"));
                additional!.Select(inspected.Audio.Single(a=>a.Id=="140"));
                if(selectedFormat!="399+140" || totalSize.Text!="4.39 GB")throw new Exception("Video + audio selection");
                additional.Expand(true);
                Render("Tracks",760,1010,true);
                SetMode("Audio");primary!.Expand(true);
                Render("AudioPicker",1120,980,true);
                primary.Select(inspected!.Audio.First(a=>a.Id=="251"));
                if(selectedFormat!="251" || totalSize.Text!="264.12 MB")throw new Exception("Audio selection");
                Authenticate();Render("SignIn",860,948,false);closeEditor!();
                if(auth.Active || closeEditor!=null)throw new Exception("Unexpected session");
                url.Clear();SetMode("Video");
                Render("Reset",1120,810,true);
                if(inspected!=null || selectedFormat!="" || go.FocusVisualStyle==null)throw new Exception("Picker or focus reset");
                Console.WriteLine("Checked stream choices, combined size, session dismissal and focus style");
                Navigate("Activity");
                Job Example(string line,bool update=false)
                {
                    var example=new Work("Video  ·  www.youtube.com",prefs.Output,(_,_,_)=>Task.CompletedTask);
                    if(line=="members only")example=example with {MemberLink="https://youtu.be/abcdefghijk",WithSession=_=>example};
                    if(update)example=example with { UpdateAndRetry=()=>example };
                    var job=new Job(example){State=Status.Failed,Issue=Problem.Read(line),ExitCode=1};
                    jobs.Add(job);return job;
                }
                var interrupted=Example("Network is unreachable");
                var outdated=Example("Unable to extract player",true);
                var account=Example("members only");
                DrawJobs();Render("Recovery",1120,880,true);
                Render("RecoveryCompact",760,900,false);
                RetryJob(interrupted,false);
                if(jobs.Count!=3 || jobs[0]!=interrupted || interrupted.Attempt!=2)throw new Exception("Duplicate retry");
                DismissJob(account);
                if(jobs.Count!=2 || log.Any(e=>e.Job==account))throw new Exception("Individual removal");
                var busy=new Job(outdated.Work){State=Status.Running};
                jobs.Add(busy);
                DismissJob();
                if(jobs.Any(j=>!j.Active) || !jobs.Contains(busy) || log.Any(e=>e.Job==outdated))throw new Exception("Clear history");
                jobs.Clear();seen.Clear();log.Clear();RefreshJobs();
                Navigate("Download");Render("Reset",1120,810,true);
                var lightGlass=Render("Glass",1120,810,false,true);
                var darkGlass=Render("GlassDark",1120,810,true,true);
                var opaque=Render("Opaque",1120,810,true);
                static byte Alpha(BitmapSource image,int x,int y)
                {
                    byte[] sample=new byte[4];
                    image.CopyPixels(new Int32Rect(x,y,1,1),sample,4,0);
                    return sample[3];
                }
                foreach(var sample in new[]{lightGlass,darkGlass})
                {
                    int background=Alpha(sample,20,400),card=Alpha(sample,55,370);
                    if(!SystemParameters.HighContrast && (background is <128 or >138 || card<=background || card>217))
                        throw new Exception($"Glass layer blocked the background. Alpha {background}, card {card}");
                    if(Alpha(sample,250,28)<249)throw new Exception("Selected tab is not opaque");
                    Console.WriteLine($"Measured background alpha {background}, card alpha {card}");
                }
                if(Alpha(opaque,20,400)!=255)throw new Exception("Opaque theme affected by Glass");
                Render("Glass",1120,810,false,true);
                var hint=(ToolTip)nav["Download"].ToolTip;
                hint.Measure(new Size(388,180));hint.Arrange(new Rect(hint.DesiredSize));hint.UpdateLayout();
                var bitmap=new RenderTargetBitmap((int)Math.Ceiling(hint.ActualWidth),(int)Math.Ceiling(hint.ActualHeight),96,96,PixelFormats.Pbgra32);
                bitmap.Render(hint);
                var popup=new Image{Source=bitmap,Stretch=Stretch.None,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
                    Margin=new(nav["Download"].TranslatePoint(new Point(),root).X+hint.HorizontalOffset,58,0,0)};
                root.Children.Add(popup);
                Render("Hint",1120,810,false,true);
                if(hint.ActualWidth<120 || hint.ActualHeight<40)throw new Exception("Hint layout failed");
                root.Children.Remove(popup);
                Navigate("Settings");Render("GlassSettings",1120,810,true,true);
                Render("GlassCompact",760,540,false,true);
                if(!SystemParameters.HighContrast)
                {
                    var slider=(Slider)((StackPanel)transparencyRow!).Children[1];
                    if(slider.ActualWidth<200)throw new Exception("Glass slider clipped");
                    slider.Value=70;
                    if(glassTint.Color.A!=76 || prefs.GlassTransparency!=70)throw new Exception("Slider did not apply");
                    slider.Value=48;saveTint.Stop();
                }
                if(themes["Glass"].ActualWidth<=60)throw new Exception("Appearance clipped");
                Navigate("Download");Render("Reset",1120,810,true);
                var placeholder=(TextBlock)url.Template.FindName("hint",url);
                if(placeholder.TranslatePoint(new Point(),url).X<url.Padding.Left+5)throw new Exception("Placeholder at caret");
                var chrome=(Border)go.Template.FindName("body",go);
                if(Math.Abs(chrome.CornerRadius.TopLeft-go.ActualHeight/2)>.1)throw new Exception("Button is not a true capsule");
                Console.WriteLine("Checked retry identity, removal, clear with active job and button radius");
                var before=root.Children.Count;
                Motion.Reveal(root,themeButton,()=>Theme(false));
                var wait=new DispatcherFrame();
                var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(750)};
                timer.Tick+=(_,_)=>{timer.Stop();wait.Continue=false;};
                timer.Start();Dispatcher.PushFrame(wait);
                if(root.Children.Count!=before || ((SolidColorBrush)url.Background).Color.R<220)
                    throw new Exception($"Theme switch did not finish. Layers {root.Children.Count} expected {before}, URL brush {url.Background}.");
                Console.WriteLine("Theme transition completed. Animation enabled = "+Motion.Enabled);
            }
            Console.WriteLine("Checked eight workspaces at "+width+" x "+height);
        }
        // A hidden presentation source exercises loaded animations and routed key handling.
        using var host=new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("Harbor check",1120,810){WindowStyle=0});
        host.RootVisual=surface;
        void Settle()
        {
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(360)};
            timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);
        }
        Settle();
        Navigate("Download");Settle();
        double Center(string page)=>nav[page].TranslatePoint(new Point(nav[page].ActualWidth/2,0),nav["Download"]).X;
        navigation.Begin(nav["Batch"],Center("Batch"));
        Settle();Settle();
        var lane=(Grid)((Grid)navigation.Child).Children[2];
        var matrix=((Border)lane.Children[0]).RenderTransform.Value;
        if(matrix.M12!=0 || matrix.M21!=0 || Motion.Enabled && matrix.M11<=1)throw new Exception("Hold must only scale");
        if(Motion.Enabled && Math.Abs(matrix.OffsetX-nav["Download"].ActualWidth)>1)throw new Exception("Hold highlighted the wrong tab");
        navigation.Track(Center("Merge"));
        if(current!="Download")throw new Exception("Navigated mid-drag");
        navigation.Finish(false);Settle();
        if(current!="Download")throw new Exception("Canceled drag changed page");
        navigation.Begin(nav["Download"],Center("Download"));
        navigation.Track(Center("Activity"));
        navigation.Finish(true);Settle();
        if(current!="Activity")throw new Exception("Drag destination not selected");
        Navigate("Download");Settle();
        segments.Begin(modes["Video"],30);segments.Track(160);
        if(mode!="Video")throw new Exception("Mode switched before release");
        segments.Finish(true);Settle();
        if(mode!="Audio")throw new Exception("Mode drop ignored");
        SetMode("Video");Settle();
        Console.WriteLine("Drag preview, cancel, release, appearance, hint layout and caret spacing passed");
        modes["Audio"].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Settle();
        if(!segments.IsLoaded || mode!="Audio" || modes["Audio"].Foreground!=ColorOf(Ink))throw new Exception("Sliding mode selection");
        ShowFormats(MediaFormats.Parse(StreamFixture.Data));primary!.Expand(true);
        KeyEventArgs KeyPress(Key key)=>new(Keyboard.PrimaryDevice,host,Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};
        primary.RaiseEvent(KeyPress(Key.Escape));
        if(primary.Expanded)throw new Exception("Escape failed to dismiss picker");
        Authenticate();Keys(this,KeyPress(Key.Escape));
        if(closeEditor!=null)throw new Exception("Escape failed to dismiss session panel");
        Keys(this,KeyPress(Key.F1));Settle();
        if(current!="Help")throw new Exception("Help shortcut");
        live.CheckMotion(Settle);
        host.RootVisual=null;
        // A real shader pass must move the stripe away from its undistorted position.
        var markerTest=new Grid{Width=120,Height=40,Background=Brushes.Transparent,Effect=new Lens()};
        markerTest.Children.Add(new Border{Background=Brushes.White,Width=3,Margin=new(11,0,0,0),HorizontalAlignment=HorizontalAlignment.Left});
        markerTest.Measure(new Size(120,40));markerTest.Arrange(new Rect(0,0,120,40));markerTest.UpdateLayout();
        var optical=new RenderTargetBitmap(120,40,96,96,PixelFormats.Pbgra32);
        optical.Render(markerTest);
        byte[] line=new byte[480];
        optical.CopyPixels(new Int32Rect(0,20,120,1),line,480,0);
        var hit=Enumerable.Range(0,120).Where(i=>line[i*4+3]>100).ToList();
        if(hit.Count==0 || hit[0]>=11)throw new Exception("Lens did not refract the test stripe");
        Console.WriteLine($"Lens displaced a test stripe from 11 to {hit[0]}");
        Console.WriteLine("Hidden WPF source checked animated mode switch, Escape and F1");
        var handle=new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
        var source=System.Windows.Interop.HwndSource.FromHwnd(handle);
        if(!AllowsTransparency || source?.UsesPerPixelOpacity!=true || WindowStyle!=WindowStyle.None)
            throw new Exception("Window not configured for per-pixel alpha");
        if(!System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(logo))
            throw new Exception("Window caption intercepted the logo");
        var film=new DrawingVisual();
        using(var draw=film.RenderOpen())
        {
            draw.DrawRectangle(Brushes.LightGray,null,new Rect(0,0,560,80));
            int index=0;
            foreach(var fraction in new[]{0,.14,.25,.5,.65,.75,1})
            {
                var sample=new HarborMark{Turn=fraction};
                sample.Measure(new Size(40,40));sample.Arrange(new Rect(0,0,40,40));sample.UpdateLayout();
                var tile=new RenderTargetBitmap(80,80,192,192,PixelFormats.Pbgra32);
                tile.Render(sample);
                var corner=new byte[4];
                tile.CopyPixels(new Int32Rect(12,40,1,1),corner,4,0);
                if((fraction is .25 or .75)!=(corner[3]==0))throw new Exception("Incorrect logo rotation profile");
                draw.DrawImage(tile,new Rect(index++*80,0,80,80));
            }
        }
        var strip=new RenderTargetBitmap(560,80,96,96,PixelFormats.Pbgra32);
        strip.Render(film);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(strip));
        using(var file=File.Create(Path.Combine("Layout","LogoMotion.png")))encoder.Save(file);
        logo.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseEnterEvent});
        Settle();
        if(Motion.Enabled && (logo.Turn<=0 || logo.Turn>=1))throw new Exception("Logo did not turn");
        Settle();Settle();Settle();
        if(logo.Turn!=0)throw new Exception("Logo did not return to idle");
        Console.WriteLine("Layered window, scale-only hold and single logo turn passed");
    }
}
internal sealed partial class TransferPanel
{
    internal void CheckMotion(Action settle)
    {
        var task=new Job(new Work("Video  ·  localhost","",(_,_,_)=>Task.CompletedTask)){State=Status.Running};
        Update(task,0);settle();
        if(track.Target!=null || needle.Visibility!=Visibility.Collapsed)throw new Exception("Unknown rate should have no needle");
        task.Progress=new Transfer(35,"8.00 MiB/s","00:08","Downloading",8388608,42,120);
        Update(task,0);settle();
        task.Progress=new Transfer(70,"2.00 MiB/s","00:12","Downloading",2097152,84,120);
        Update(task,0);settle();
        if(Math.Abs(needle.Position-.25)>.02 || Math.Abs(track.Position-.70)>.02)
            throw new Exception("Meters must settle independently");
        task.State=Status.Completed;Update(null,0);
        if(Motion.Enabled && track.Target!=1)throw new Exception("No completion transition");
        settle();settle();
        if(Visibility!=Visibility.Collapsed)throw new Exception("Meter stayed after completion");
        task.State=Status.Running;Update(task,0);settle();
        if(!IsHitTestVisible || Opacity<.99 || needle.Target!=1)throw new Exception("Subsequent job did not reset");
        task.State=Status.Canceled;Update(null,0);
        if(Visibility!=Visibility.Collapsed)throw new Exception("Cancellation showed completion");
        Console.WriteLine("Unknown progress, falling speed, completion, reset and cancellation passed");
    }

    // Exercise the renderer with a repeatable synthetic speed trace. Not part of Harbor.exe.
    public void ChartFixture()
    {
        chart.Reset();peak=0;
        foreach(var point in new double[]{1,2,3.3,4.1,3,2.8,4.7,6.8,7,7.6,6.4,9,12,13.1,10.8,9.6,11,8.2,7.1,6.6,6.8,8,9,11.4,10,9,10,11.1,10,9.2,10.1,10.7,10,11,12.6,14.1,13.9,12,11.6,12.48}){chart.Push(point*1048576);Meter(point*1048576);}
        if(needle.Target is not >.88 or >.89 || track.Target!=.632 || peakLabel.Text!="Peak  14.10 MiB/s")
            throw new Exception("Incorrect speed scale or completion target");
        if(percent.Text!="63.2%" || speed.Text!="12.48")throw new Exception("Incorrect speed or progress");
    }
}
