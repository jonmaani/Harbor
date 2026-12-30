using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Harbor;

// Opt-in local rendering test. Uses two owned test surfaces and samples one empty
// margin pixel over two known colors. Never saves a capture of the desktop.
internal sealed partial class MainWindow
{
    [DllImport("user32.dll")] static extern nint GetDC(nint window);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint window,nint dc);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(NativePoint point);
    [DllImport("gdi32.dll")] static extern uint GetPixel(nint dc,int x,int y);
    [StructLayout(LayoutKind.Sequential)] struct NativePoint {public int X,Y;}

    internal void CheckCompositor()
    {
        if(SystemParameters.HighContrast)throw new InvalidOperationException("High contrast disables Glass");
        var pattern=new Grid{Background=Brushes.Gray};
        var panel=new Border{Width=480,Height=420,HorizontalAlignment=HorizontalAlignment.Left};
        pattern.Children.Add(panel);
        // Pin both fixtures to the primary work area so pixel coordinates use the same display.
        var source=new Window{Topmost=true,Content=pattern,WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,
            Width=960,Height=640,Left=SystemParameters.WorkArea.Left+70,Top=SystemParameters.WorkArea.Top+50,WindowStartupLocation=WindowStartupLocation.Manual};
        ShowActivated=false;ShowInTaskbar=false;Width=760;Height=540;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        source.Show();Owner=source;Show();
        var handle=new WindowInteropHelper(this).Handle;
        try
        {
            int Read(bool white,Brush? stripes=null)
            {
                panel.Background=stripes??(white?Brushes.White:Brushes.Black);
                var frame=new DispatcherFrame();
                var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(260)};
                timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
                timer.Start();Dispatcher.PushFrame(frame);
                var p=root.PointToScreen(new Point(14,280));
                var pos=new NativePoint{X=(int)p.X,Y=(int)p.Y};
                if(WindowFromPoint(pos)!=handle)throw new Exception("The test window was obscured.");
                var dc=GetDC(0);
                try
                {
                    uint pixel=GetPixel(dc,pos.X,pos.Y);
                    if(pixel==uint.MaxValue)throw new Exception("Cannot sample the fixture.");
                    if(stripes==null)return (int)(pixel&255);
                    var samples=Enumerable.Range(0,8).Select(i=>(int)(GetPixel(dc,pos.X+i,pos.Y)&255)).ToArray();
                    return samples.Max()-samples.Min();
                }
                finally {ReleaseDC(0,dc);}
            }
            prefs.SoftenBackdrop=false;
            foreach(var (dark,glass,amount) in new[]{(false,false,48),(false,true,48),(true,true,48),(true,true,70),(false,true,20),(true,false,48)})
            {
                prefs.DarkMode=dark;prefs.Glass=glass;prefs.GlassTransparency=amount;
                ApplyAppearance();
                int difference=Read(true)-Read(false);
                int expected=glass?(int)Math.Round(255d*amount/100):0;
                Console.WriteLine($"Glass {glass}, dark {dark}, target {expected}, measured channel change {difference}");
                if(Math.Abs(difference-expected)>9)throw new Exception("Windows did not transmit the expected background.");
            }
            prefs.Glass=true;prefs.DarkMode=true;prefs.GlassTransparency=55;ApplyAppearance();
            var stripes=new LinearGradientBrush(Colors.Black,Colors.White,0){
                MappingMode=BrushMappingMode.Absolute,EndPoint=new Point(8,0),SpreadMethod=GradientSpreadMethod.Repeat};
            stripes.GradientStops[0].Offset=.499;stripes.GradientStops[1].Offset=.5;
            int clear=Read(false,stripes);
            prefs.SoftenBackdrop=true;ApplyBackdrop();
            if(!backdrop.Active){Console.WriteLine("Native blur unavailable. Clear mode verified.");return;}
            int soft=Read(false,stripes),contrast=Read(true)-Read(false);
            Console.WriteLine($"Stripe range {clear} clear, {soft} soft. Wide patch contrast {contrast}.");
            if(clear<110 || soft>clear/3 || contrast<60)throw new Exception("Backdrop did not diffuse detail while retaining color");
            prefs.Glass=false;ApplyAppearance();
            if(backdrop.Active || Read(true)!=Read(false))throw new Exception("Backdrop remained active in Dark");
            prefs.Glass=true;prefs.SoftenBackdrop=false;ApplyAppearance();
            if(Read(false,stripes)<110)throw new Exception("Clear glass did not recover");
        }
        finally {Hide();source.Hide();}
    }
}
