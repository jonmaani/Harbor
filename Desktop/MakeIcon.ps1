# Render at 4x and downsample each Windows shell size separately.
Add-Type -AssemblyName System.Drawing
$images = [System.Collections.Generic.List[byte[]]]::new()
$sizes = 16,20,24,32,40,48,64,96,128,256
foreach ($size in $sizes) {
    $image=[Drawing.Bitmap]::new($size*4,$size*4)
    $ctx=[Drawing.Graphics]::FromImage($image)
    $ctx.SmoothingMode='AntiAlias'
    $ctx.ScaleTransform($size/24.0,$size/24.0)
    $shape=[Drawing.Drawing2D.GraphicsPath]::new()
    foreach ($arc in @(@(1,1,180),@(47,1,270),@(47,47,0),@(1,47,90))) {
        $shape.AddArc($arc[0],$arc[1],48,48,$arc[2],90)
    }
    $shape.CloseFigure()
    $fill=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(0,96),[Drawing.Color]::FromArgb(36,41,39),[Drawing.Color]::FromArgb(3,5,5))
    $ctx.FillPath($fill,$shape)
    $edge=[Drawing.Pen]::new([Drawing.Color]::FromArgb(95,162,175,166),1.6)
    $ctx.DrawPath($edge,$shape)
    $arrow=[Drawing.Pen]::new([Drawing.Color]::FromArgb(248,250,248),$(if($size -le 20){10}else{8.5}))
    $arrow.StartCap=$arrow.EndCap=[Drawing.Drawing2D.LineCap]::Round
    $arrow.LineJoin='Round'
    $ctx.DrawLine($arrow,48,21,48,54)
    $ctx.DrawLines($arrow,[Drawing.Point[]]@('32,40','48,56','64,40'))
    $arrow.Color=[Drawing.Color]::FromArgb(188,209,188)
    $arrow.Width=7.5
    $tray=[Drawing.Drawing2D.GraphicsPath]::new()
    $tray.AddLine(21,59,21,63)
    $tray.AddArc(21,55,16,16,180,-90)
    $tray.AddLine(29,71,67,71)
    $tray.AddArc(59,55,16,16,90,-90)
    $tray.AddLine(75,63,75,59)
    $ctx.DrawPath($arrow,$tray)
    $small=[Drawing.Bitmap]::new($size,$size)
    $scaled=[Drawing.Graphics]::FromImage($small)
    $scaled.InterpolationMode='HighQualityBicubic'
    $scaled.PixelOffsetMode='HighQuality'
    $scaled.DrawImage($image,0,0,$size,$size)
    $stream=[IO.MemoryStream]::new()
    $small.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $images.Add($stream.ToArray())
    foreach ($obj in @($stream,$scaled,$small,$arrow,$edge,$tray,$fill,$shape,$ctx,$image)) { $obj.Dispose() }
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot/Harbor.ico"))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Length)
    $offset=6+16*$sizes.Length
    for ($i=0; $i -lt $sizes.Length; $i++) {
        $writer.Write([byte]($sizes[$i]%256))
        $writer.Write([byte]($sizes[$i]%256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$images[$i].Length)
        $writer.Write([int]$offset)
        $offset+=$images[$i].Length
    }
    foreach ($bytes in $images) { $writer.Write($bytes) }
} finally { $writer.Dispose() }
