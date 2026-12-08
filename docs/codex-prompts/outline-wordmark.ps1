Add-Type -AssemblyName System.Drawing
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$fonts = New-Object System.Drawing.Text.PrivateFontCollection
$fonts.AddFontFile("$root/unity/Assets/_Project/UI/Fonts/Inter-SemiBold.ttf")
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$path.AddString('Bombay Blues', $fonts.Families[0], 0, 64, (New-Object System.Drawing.PointF(0,0)), [System.Drawing.StringFormat]::GenericTypographic)
$pts = $path.PathPoints
$types = $path.PathTypes
$ci = [Globalization.CultureInfo]::InvariantCulture
function XY($p) { $p.X.ToString('0.###',$ci) + ' ' + $p.Y.ToString('0.###',$ci) }
$d = ''
for ($i=0; $i -lt $pts.Length; $i++) {
  $t = $types[$i] -band 7
  if ($t -eq 0) { $d += 'M' + (XY $pts[$i]) }
  elseif ($t -eq 1) { $d += 'L' + (XY $pts[$i]) }
  elseif ($t -eq 3) { $d += 'C' + (XY $pts[$i]) + ' ' + (XY $pts[$i+1]) + ' ' + (XY $pts[$i+2]); $i += 2 }
  if (($types[$i] -band 128) -ne 0) { $d += 'Z' }
}
[IO.File]::WriteAllText("$PSScriptRoot/wordmark-path.txt",$d)
