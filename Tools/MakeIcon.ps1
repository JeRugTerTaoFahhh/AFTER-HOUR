# The icon of the game: the exit door of floor 2 and him, cut from the picture of the title (AfterHours.Editor.TitlePicture.Make), a little lighter.
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot; $src = [Drawing.Image]::FromFile("$root\Assets\_Game\Resources\Title\Night_Him.jpg")
$out = New-Object Drawing.Bitmap 512, 512; $g = [Drawing.Graphics]::FromImage($out); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
$light = New-Object Drawing.Imaging.ImageAttributes; $light.SetGamma(.66)
$to = New-Object Drawing.Rectangle 0, 0, 512, 512; $g.DrawImage($src, $to, 1352, 418, 200, 200, [Drawing.GraphicsUnit]::Pixel, $light)
New-Item -ItemType Directory -Force "$root\Assets\_Game\Art\UI" | Out-Null; $out.Save("$root\Assets\_Game\Art\UI\Icon.png"); $g.Dispose(); $out.Dispose(); $src.Dispose()
