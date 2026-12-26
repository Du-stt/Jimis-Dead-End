$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
$root=(Get-Item $PSScriptRoot).Parent.Parent.Parent.Parent.FullName
$proj=(Get-ChildItem "$root/*/ProjectSettings/ProjectVersion.txt").Directory.Parent.FullName
$colors=0x1a172b,0xf89b42,0xffecc6,0xea4540,0x34425c,0xffc458,0xe6b16b,0xc68e52,0xa76740,0x814034,0xf58a77,0xdb782f
$body=@(
"...#rrrrrrrr#..."
"....#bbbbbb#...."
"...#bbbyybbb#..."
"...#obbbbbbo#..."
"....#yyyyyy#...."
"....#bb##bb#...."
"....#ww##ww#....")
$heads=[ordered]@{
Calm=@(
".....######....."
"...##lltltl##..."
".##sslltlttll##."
".#tsllllllllll#."
".#ssl##llll##l#."
".#lttw##ll##wl#."
"..#sllllwnwwl#.."
"...#sswwwwww#..."
"....########...."
)
Hiss=@(
".....######....."
"...##lltltl##..."
".##sslltlttll##."
".#tsl#llllll#l#."
".#ssll##lnl##l#."
".#lttlww###wwl#."
"..#sllw#####w#.."
"...#ssw#pp#w#..."
"....########...."
)
Chouju=@(
"..##.......##..."
"..#ap#####pa#..."
"..#aattaatta##.."
".#staaooooooos#."
".#aa##ooooo##a#."
".#st##owwwo##s#."
"..#aaawwnnwww#.."
"...##sww##ww#..."
"....########...."
)
}
function Save-Pixels($name,$rows){
 $im=[Drawing.Bitmap]::new(128,128)
 $g=[Drawing.Graphics]::FromImage($im)
 $y=0
 foreach($row in $rows){
 if($row.Length -ne 16){throw $row}
 for($x=0;$x -lt 16;$x++){
 if($row[$x] -eq '.'){continue}
 $i="#owrbylstnpa".IndexOf($row[$x])
 if($i -lt 0){throw $row}
 $b=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(-16777216 -bor $colors[$i]))
 $g.FillRectangle($b,8*$x,8*$y,8,8)
 $b.Dispose()
 }
 $y++
 }
 $g.Dispose()
 $im.Save("$PSScriptRoot/$name.png",[Drawing.Imaging.ImageFormat]::Png)
 $im.Dispose()
}
Save-Pixels Body (@("................")*9+$body)
$sheet=[Drawing.Bitmap]::new(624,336)
$p=[Drawing.Graphics]::FromImage($sheet)
$p.Clear([Drawing.ColorTranslator]::FromHtml("#565067"))
$p.InterpolationMode="NearestNeighbor"
$p.PixelOffsetMode="Half"
$x=0
foreach($name in $heads.Keys){
 $head=$heads[$name]
 if($head.Count -ne 9){throw $name}
 Save-Pixels "Head_$name" $head
 Save-Pixels $name ($head+$body)
 $im=[Drawing.Image]::FromFile("$PSScriptRoot/$name.png")
 $p.DrawImage($im,$x+8,8,192,192)
 $p.DrawImage($im,$x+6,216,106,106)
 $im.RotateFlip("RotateNoneFlipX")
 $p.DrawImage($im,$x+124,251,71,71)
 $im.Dispose()
 $x+=208
}
$p.Dispose()
$sheet.Save("$PSScriptRoot/Compare.png",[Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose()
