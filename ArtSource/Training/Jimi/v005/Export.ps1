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




