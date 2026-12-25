Add-Type -AssemblyName PresentationCore,WindowsBase,PresentationFramework
$sizes=16,20,24,32,40,48,64,96,128,256
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\app.ico"))
$writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]$sizes.Count)
$offset=6+16*$sizes.Count
$images=[Collections.Generic.List[byte[]]]::new()
foreach($s in $sizes){
 $v=[Windows.Media.DrawingVisual]::new()
 $dc=$v.RenderOpen()
 $dc.PushTransform([Windows.Media.ScaleTransform]::new($s/100,$s/100))
 $bg=[Windows.Media.LinearGradientBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#47CEFF'),[Windows.Media.ColorConverter]::ConvertFromString('#2935DE'),62.0)
 $bg.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.ColorConverter]::ConvertFromString('#1677FF'),0.52))
 $dc.DrawRoundedRectangle($bg,$null,[Windows.Rect]::new(2,2,96,96),27,27)
 $cyan=[Windows.Media.BrushConverter]::new().ConvertFromString('#8CF2FC')
 $dc.DrawGeometry($cyan,$null,[Windows.Media.Geometry]::Parse('M47 68 Q72 68 74 41 C87 47 88 64 79 72 L81 82 68 77 Q47 80 40 68 Z'))
 $dc.DrawGeometry([Windows.Media.Brushes]::White,$null,[Windows.Media.Geometry]::Parse('M16 42 C16 27 28 18 43 18 C59 18 71 27 71 42 C71 57 57 66 36 64 L22 71 24 59 Q16 53 16 42Z'))
 foreach($x in 31,43,55){$dc.DrawEllipse([Windows.Media.Brushes]::RoyalBlue,$null,[Windows.Point]::new($x,42),3.8,3.8)}
 $dc.Pop();$dc.Close()
 $pic=[Windows.Media.Imaging.RenderTargetBitmap]::new($s,$s,96,96,[Windows.Media.PixelFormats]::Pbgra32);$pic.Render($v)
 $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new();$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($pic))
 $m=[IO.MemoryStream]::new();$enc.Save($m);$bytes=$m.ToArray();$images.Add($bytes)
 $writer.Write([byte]($s%256));$writer.Write([byte]($s%256));$writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]32);$writer.Write([int]$bytes.Length);$writer.Write([int]$offset);$offset+=$bytes.Length
 if($s -eq 256){[IO.File]::WriteAllBytes("$PSScriptRoot\logo.png",$bytes)}
}
foreach($bytes in $images){$writer.Write($bytes)}
$writer.Dispose()
