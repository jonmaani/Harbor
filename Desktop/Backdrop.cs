using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Harbor;

// Optional Windows composition effect. No desktop readback, capture loop or second window.
internal sealed class Backdrop
{
    const int AccentPolicy=19, Acrylic=4;
    [StructLayout(LayoutKind.Sequential)]
    struct AttributeData { public int Attribute; public nint Data; public nuint Size; }

    [DllImport("user32.dll",ExactSpelling=true)]
    static extern int SetWindowCompositionAttribute(nint window,ref AttributeData data);

    public bool Active {get;private set;}
    public bool Supported {get;private set;}=OperatingSystem.IsWindowsVersionAtLeast(10,0,17763);

    public void Apply(Window window,bool enable)
    {
        if(!Supported || enable==Active)return;
        var handle=new WindowInteropHelper(window).Handle;
        if(handle==0)return;
        // State, flags, ABGR, animation. The almost transparent neutral tint lets
        // WPF control brightness. A black accent crushes color on Windows 11.
        var policy=new[]{enable?Acrylic:0,0,enable?0x01888888:0,0};
        var pin=GCHandle.Alloc(policy,GCHandleType.Pinned);
        try
        {
            var attribute=new AttributeData{Attribute=AccentPolicy,Data=pin.AddrOfPinnedObject(),Size=16};
            if(SetWindowCompositionAttribute(handle,ref attribute)!=0)Active=enable;
            else Supported=false;
        }
        catch(EntryPointNotFoundException){Supported=false;}
        finally {pin.Free();}
    }
}
