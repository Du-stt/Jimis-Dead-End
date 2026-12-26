$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
$d=$PSScriptRoot
$src=[Drawing.Bitmap]::FromFile("$d/IdleSource.png")
$head=[Drawing.Bitmap]::new(128,128)
$g=[Drawing.Graphics]::FromImage($head)
$g.InterpolationMode="NearestNeighbor"
$g.PixelOffsetMode="Half"
$g.DrawImage($src,[Drawing.Rectangle]::new(14,0,100,74),[Drawing.Rectangle]::new(128,24,1310,960),[Drawing.GraphicsUnit]::Pixel)
$g.Dispose()
$src.Dispose()
# Align the two cream pads to the existing nose, keeping its original pixels.
$mask=@(
"..www...www.."
".wwww...wwww."
"twwwww.wwwwwt"
"twwwwwtwwwwwt"
".twwwtttwwwt."
"..ttt...ttt..")
$ink=@{w=0xfbe5c8;t=0xd5a569}
for($j=0;$j -lt $mask.Count;$j++){
 for($i=0;$i -lt 13;$i++){
  $key=[string]$mask[$j][$i]
  if($key -eq "."){continue}
  for($dy=0;$dy -lt 3;$dy++){for($dx=0;$dx -lt 3;$dx++){
   $x=53+3*$i+$dx
   $y=47+3*$j+$dy
   if($head.GetPixel($x,$y).R -ge 160){
    $head.SetPixel($x,$y,[Drawing.Color]::FromArgb(-16777216 -bor $ink[$key]))
   }
  }}
 }
}
$head.Save("$d/Head_Idle.png",[Drawing.Imaging.ImageFormat]::Png)
$body=[Drawing.Bitmap]::FromFile("$d/Body.png")
$g=[Drawing.Graphics]::FromImage($body)
$g.DrawImageUnscaled($head,0,0)
$g.Dispose()
$head.Dispose()
$body.Save("$d/Idle.png",[Drawing.Imaging.ImageFormat]::Png)
$sheet=[Drawing.Bitmap]::new(570,282)
$p=[Drawing.Graphics]::FromImage($sheet)
$p.Clear([Drawing.ColorTranslator]::FromHtml("#645873"))
$p.InterpolationMode="NearestNeighbor"
$p.PixelOffsetMode="Half"
$p.DrawImage($body,6,13,256,256)
$p.DrawImage($body,281,88,106,106)
$body.RotateFlip("RotateNoneFlipX")
$p.DrawImage($body,420,123,71,71)
$p.Dispose()
$sheet.Save("$d/Preview.png",[Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose()
$body.Dispose()






