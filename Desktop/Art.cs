using System.Windows.Media.Imaging;
using System.Windows.Documents;

namespace Harbor;

internal static class Art
{
    public static Image Mark()
    {
        using var stream=typeof(Art).Assembly.GetManifestResourceStream("Harbor.ico")!;
        var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        return new Image {Width=40,Height=40,Source=decoder.Frames.OrderBy(f=>f.PixelWidth).First(f=>f.PixelWidth>=96)};
    }

    // Each path is in the same 24 by 24 coordinate system.
    public static FrameworkElement Glyph(string key,double size)
    {
        var path=key switch
        {
            "download"=>"M12 3V15 M7 10L12 15 17 10 M3 16V19Q3 21 5 21H19Q21 21 21 19V16",
            "batch"=>"M3 7L12 2 21 7 12 12Z M3 12L12 17 21 12 M3 17L12 22 21 17",
            "convert"=>"M3 8H20L16 4 M21 16H4L8 20",
            "merge"=>"M5 20V17Q5 14 9 12L12 10 M19 20V17Q19 14 15 12L12 10V3 M8 7L12 3 16 7",
            "tools"=>"M3 4H10V11H3Z M14 14H21V21H14Z M14 4H21V11H14Z M3 14H10V21H3Z",
            "retry"=>"M3 5V10H8 M3.5 9A9 9 0 1 1 4 17",
            "history"=>"M3 5V10H8 M3.5 9A9 9 0 1 1 4 17 M12 7V12L15.5 14",
            "help"=>"M21.5 12A9.5 9.5 0 1 1 2.5 12A9.5 9.5 0 1 1 21.5 12 M9 9C9 5 15 5 15 9C15 11.5 12 11 12 14 M12 17H12.1",
            "settings"=>"M10 2H14L14.6 4.4L16.8 5.6L19 5L21.2 8.5L19.5 10.5V13.5L21.2 15.5L19 19L16.8 18.4L14.6 19.6L14 22H10L9.4 19.6L7.2 18.4L5 19L2.8 15.5L4.5 13.5V10.5L2.8 8.5L5 5L7.2 5.6L9.4 4.4Z M15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12",
            "options"=>"M3 7H7 M12 7H21 M3 17H12 M17 17H21 M12 7A2.5 2.5 0 1 1 7 7A2.5 2.5 0 1 1 12 7 M17 17A2.5 2.5 0 1 1 12 17A2.5 2.5 0 1 1 17 17",
            "sun"=>"M17 12A5 5 0 1 1 7 12A5 5 0 1 1 17 12 M12 2V4 M12 20V22 M2 12H4 M20 12H22 M5 5L6.4 6.4 M17.6 17.6L19 19 M5 19L6.4 17.6 M17.6 6.4L19 5",
            "glass"=>"M16 9A7 7 0 1 0 2 9A7 7 0 1 0 16 9 M22 15A7 7 0 1 0 8 15A7 7 0 1 0 22 15",
            "moon"=>"M21 14A9.5 9.5 0 1 1 10 3A8 8 0 0 0 21 14Z",
            "folder"=>"M2 7Q2 4 5 4H10L13 7H20Q22 7 22 9V18Q22 20 20 20H4Q2 20 2 18Z M3 10H21",
            "audio"=>"M9 17V5L20 3V15 M9 17A3 3 0 1 1 3 17A3 3 0 1 1 9 17 M20 15A3 3 0 1 1 14 15A3 3 0 1 1 20 15",
            "video"=>"M5 4H19Q22 4 22 7V17Q22 20 19 20H5Q2 20 2 17V7Q2 4 5 4Z M10 9L15 12 10 15Z",
            "code"=>"M7 7L2 12 7 17 M17 7L22 12 17 17 M14 4L10 20",
            "link"=>"M10 14L14 10 M9 9L13.5 4.5A4.25 4.25 0 0 1 19.5 10.5L16 14 M15 15L10.5 19.5A4.25 4.25 0 0 1 4.5 13.5L8 10",
            "paste"=>"M8 5H6Q4 5 4 7V20Q4 22 6 22H18Q20 22 20 20V7Q20 5 18 5H16 M8 3H16V7H8Z M8 12H16 M8 16H13",
            "search"=>"M17.5 10.5A7 7 0 1 1 3.5 10.5A7 7 0 1 1 17.5 10.5 M16 16L21 21",
            "lock"=>"M7 10V7A5 5 0 0 1 17 7V10 M6 10H18Q20 10 20 12V19Q20 21 18 21H6Q4 21 4 19V12Q4 10 6 10Z M12 14V17",
            "next"=>"M4 12H20 M14 6L20 12 14 18",
            "check"=>"M4 12L9 17 20 6", "play"=>"M6 4L20 12 6 20Z",
            "edit"=>"M3 21L4 16 17 3 21 7 8 20Z M14 6L18 10",
            "inbox"=>"M2 13L5 5Q5 4 7 4H17Q19 4 19 5L22 13V18Q22 20 20 20H4Q2 20 2 18Z M2 13H8L10 16H14L16 13H22",
            "close"=>"M5 5L19 19 M19 5L5 19","maximize"=>"M5 5H19V19H5Z","minimize"=>"M5 12H19",
            "restore"=>"M5 8H16V19H5Z M8 8V5H19V16H16",
            _=>throw new ArgumentException("Unknown icon " + key)
        };
        var stroke=new System.Windows.Shapes.Path {Data=Geometry.Parse(path), StrokeThickness=1.75,
            StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round, StrokeLineJoin=PenLineJoin.Round};
        stroke.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding {RelativeSource=System.Windows.Data.RelativeSource.Self,
            Path=new PropertyPath(TextElement.ForegroundProperty)});
        return new Viewbox { Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,Child=new Grid{Width=24,Height=24,Children={stroke}} };
    }
}
