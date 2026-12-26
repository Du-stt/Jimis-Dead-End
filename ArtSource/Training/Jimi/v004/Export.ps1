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
# Snap the edges and keep the tiny mouth legible at game scale.
for($y=0;$y -lt 74;$y++){
 for($x=14;$x -lt 114;$x++){
 $c=$head.GetPixel($x,$y)
 if($c.A -lt 128){$head.SetPixel($x,$y,[Drawing.Color]::Transparent);continue}
 $rgb=if($c.R -lt 85){if($c.B -gt 34){0x151631}else{0x17141c}}elseif($c.G -lt 110){0x814535}elseif($c.G -lt 161){0xba8655}elseif($c.G -lt 196){0xdcae75}elseif($c.G -lt 208){0xdec49e}else{0xf3dec2}
 $head.SetPixel($x,$y,[Drawing.Color]::FromArgb(-16777216 -bor $rgb))
 }
}
# Three-pixel cells centered on the nine-pixel nose (x=68..76).
$mouth=@("...N...","#..#..#",".##.##.")
$inks=@{"N"=0x814535;"#"=0x45241b;"."=0xf3dec2}
for($y=0;$y -lt 9;$y++){
 for($x=0;$x -lt 21;$x++){
 $key=[string]$mouth[[Math]::Floor($y/3)][[Math]::Floor($x/3)]
 $head.SetPixel(62+$x,53+$y,[Drawing.Color]::FromArgb(-16777216 -bor $inks[$key]))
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



