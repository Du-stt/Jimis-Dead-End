$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
$root=(Get-Item $PSScriptRoot).Parent.Parent.Parent.FullName
$proj=(Get-ChildItem "$root/*/ProjectSettings/ProjectVersion.txt").Directory.Parent.FullName
$src=Get-Content "$proj/Assets/_Project/TrainingView.cs" -Raw
$rows=[regex]::Matches($src,'"([.#owrby]{16})"')
if($rows.Count -ne 16){throw "Check sprite layout"}
$colors=0x1a172b,0xf89b42,0xffecc6,0xea4540,0x34425c,0xffc458
$head=[Drawing.Bitmap]::FromFile("$PSScriptRoot/Head_v001.png")
$preview=[Drawing.Bitmap]::new(550,150)
$p=[Drawing.Graphics]::FromImage($preview)
$p.Clear([Drawing.ColorTranslator]::FromHtml("#86516a"))
$p.InterpolationMode="NearestNeighbor"
$p.PixelOffsetMode="Half"
foreach($version in 0,1){
 $sprite=[Drawing.Bitmap]::new(128,128)
 $g=[Drawing.Graphics]::FromImage($sprite)
 for($y=9*$version;$y -lt 16;$y++){
  for($x=0;$x -lt 16;$x++){
   $i="#owrby".IndexOf($rows[$y].Groups[1].Value[$x])
   if($i -lt 0){continue}
   $brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(-16777216 -bor $colors[$i]))
   $g.FillRectangle($brush,$x*8,$y*8,8,8)
   $brush.Dispose()
  }
 }
 if($version){
  $g.InterpolationMode="HighQualityBicubic"
  $g.PixelOffsetMode="Half"
  $g.DrawImage($head,15,0,102,74)
 }
 $g.Dispose()
 if($version){$sprite.Save("$proj/Assets/_Project/Resources/TrainingArt/Jimi.png",[Drawing.Imaging.ImageFormat]::Png)}
 $p.DrawImage($sprite,(12+130*$version),22,106,106)
 if($version){
  $sprite.RotateFlip("RotateNoneFlipX")
  $p.DrawImage($sprite,275,22,106,106)
  $sprite.RotateFlip("RotateNoneFlipX")
  $p.DrawImage($sprite,425,40,71,71)
 }
 $sprite.Dispose()
}
$p.Dispose()
$preview.Save("$PSScriptRoot/Preview.png",[Drawing.Imaging.ImageFormat]::Png)
$preview.Dispose()
$head.Dispose()
