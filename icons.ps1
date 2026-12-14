Add-Type -AssemblyName System.Drawing
foreach ($pair in @(@('icon-192',192),@('icon-512',512),@('apple',180),@('mask',512))){
  $size=$pair[1];$bitmap=[Drawing.Bitmap]::new($size,$size)
  $g=[Drawing.Graphics]::FromImage($bitmap)
  $g.SmoothingMode='AntiAlias'
  $g.Clear([Drawing.Color]::FromArgb(8,16,34))
  $scale=$size/40 * $(if ($pair[0] -eq 'mask'){0.67}else{0.8})
  $g.TranslateTransform(($size-$scale*40)/2,($size-$scale*40)/2)
  $g.ScaleTransform($scale,$scale)
  $brush=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,1),[Drawing.Point]::new(39,25),[Drawing.Color]::Cyan,[Drawing.Color]::FromArgb(41,88,255))
  $points=[Drawing.Point[]]@('11,4','38,4','24,29','21,33','17,35','12,36','1,36','5,29','13,29','16,28','18,25','26,11','7,11')
  $g.FillPolygon($brush,$points)
  $g.FillPolygon([Drawing.Brushes]::DeepSkyBlue,[Drawing.Point[]]@('6,15','20,15','16,22','2,22'))
  $bitmap.Save("$PSScriptRoot\public\$($pair[0]).png",[Drawing.Imaging.ImageFormat]::Png)
  $g.Dispose();$bitmap.Dispose();$brush.Dispose()
}
