using System.Windows.Media.Effects;

namespace Harbor;

internal sealed class Lens : ShaderEffect
{
    static readonly PixelShader shader=Load();
    static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(Lens),0,SamplingMode.Bilinear);
    static PixelShader Load()
    {
        using var stream=typeof(Lens).Assembly.GetManifestResourceStream("Lens.ps")!;
        var result=new PixelShader();
        result.SetStreamSource(stream);
        result.Freeze();
        return result;
    }
    public Lens()
    {
        PixelShader=shader;
        UpdateShaderValue(InputProperty);
    }
}
