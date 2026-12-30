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
        var panel=new Border{Width=120,Height=160,HorizontalAlignment=HorizontalAlignment.Left};
        pattern.Children.Add(panel);
        // Pin both fixtures to the primary work area so pixel coordinates use the same display.
        var source=new Window{Topmost=true,Content=pattern,WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,
            Width=800,Height=580,Left=SystemParameters.WorkArea.Left+70,Top=SystemParameters.WorkArea.Top+50,WindowStartupLocation=WindowStartupLocation.Manual};
        ShowActivated=false;ShowInTaskbar=false;Width=760;Height=540;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        source.Show();Owner=source;Show();
        var handle=new WindowInteropHelper(this).Handle;
        try
        {
            int Read(bool white)
            {
                panel.Background=white?Brushes.White:Brushes.Black;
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
                    return (int)(pixel&255);
                }
                finally {ReleaseDC(0,dc);}
            }
            foreach(var (dark,glass,amount) in new[]{(false,false,48),(false,true,48),(true,true,48),(true,true,70),(false,true,20),(true,false,48)})
            {
                prefs.DarkMode=dark;prefs.Glass=glass;prefs.GlassTransparency=amount;
                ApplyAppearance();
                int difference=Read(true)-Read(false);
                int expected=glass?(int)Math.Round(255d*amount/100):0;
                Console.WriteLine($"Glass {glass}, dark {dark}, target {expected}, measured channel change {difference}");
                if(Math.Abs(difference-expected)>9)throw new Exception("Windows did not transmit the expected background.");
            }
        }
        finally {Hide();source.Hide();}
    }
}
