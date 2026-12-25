param([string]$Out)
Add-Type -AssemblyName System.Drawing
$accent=[Drawing.Color]::FromArgb(156,175,136); $dark=[Drawing.Color]::FromArgb(46,43,40); $sand=[Drawing.Color]::FromArgb(226,208,172); $light=[Drawing.Color]::FromArgb(237,230,218)
function Round($x,$y,$w,$h,$r){ $p=New-Object Drawing.Drawing2D.GraphicsPath; $d=2*$r; $p.AddArc($x,$y,$d,$d,180,90); $p.AddArc($x+$w-$d,$y,$d,$d,270,90); $p.AddArc($x+$w-$d,$y+$h-$d,$d,$d,0,90); $p.AddArc($x,$y+$h-$d,$d,$d,90,90); $p.CloseFigure(); $p }
function Letter($g,$t,$font,$px,$color,$x,$y,$w,$h){ $f=New-Object Drawing.Font $font,$px,([Drawing.FontStyle]::Bold),([Drawing.GraphicsUnit]::Pixel); $sf=New-Object Drawing.StringFormat; $sf.Alignment='Center'; $sf.LineAlignment='Center'
  $b=New-Object Drawing.SolidBrush $color; $g.DrawString($t,$f,$b,(New-Object Drawing.RectangleF $x,$y,$w,$h),$sf); $f.Dispose(); $b.Dispose() }
function Cards($g,$s,$back,$front,$backFont,$frontFont){ $c=$s*0.62; $r=$s*0.14
  $p=Round 0 0 $c $c $r; $b=New-Object Drawing.SolidBrush $sand; $g.FillPath($b,$p)
  Letter $g $back $backFont ($c*0.72) $dark 0 ($c*0.02) $c $c
  $o=$s-$c; $p2=Round ($o-$s*0.04) ($o-$s*0.04) ($c+$s*0.04) ($c+$s*0.04) $r
  $g.CompositingMode='SourceCopy'; $t=New-Object Drawing.SolidBrush ([Drawing.Color]::Transparent); $g.FillPath($t,$p2); $g.CompositingMode='SourceOver'
  $p3=Round $o $o $c $c $r; $b2=New-Object Drawing.SolidBrush $accent; $g.FillPath($b2,$p3)
  Letter $g $front $frontFont ($c*0.72) $dark $o ($o+$c*0.02) $c $c }
function Frame($g,$s){ $p=Round 0 0 $s $s ($s*0.2); $b=New-Object Drawing.SolidBrush $dark; $g.FillPath($b,$p)
  $pen=New-Object Drawing.Pen $accent,([Math]::Max(1.5,$s*0.085)); $pen.StartCap='Round'; $pen.EndCap='Round'; $pen.LineJoin='Round'
  $m=$s*0.17; $l=$s*0.2; $e=$s-$m
  foreach($c in @(@($m,$m,1,1),@($e,$m,-1,1),@($m,$e,1,-1),@($e,$e,-1,-1))){ $pts=@((New-Object Drawing.PointF ($c[0]+$c[2]*$l),$c[1]),(New-Object Drawing.PointF $c[0],$c[1]),(New-Object Drawing.PointF $c[0],($c[1]+$c[3]*$l))); $g.DrawLines($pen,[Drawing.PointF[]]$pts) }
  Letter $g 'A' 'Segoe UI' ($s*0.5) $light 0 ($s*0.01) $s $s }
function Icon($n,$s){ $b=New-Object Drawing.Bitmap $s,$s; $g=[Drawing.Graphics]::FromImage($b); $g.SmoothingMode='AntiAlias'; $g.TextRenderingHint='AntiAliasGridFit'; $g.PixelOffsetMode='HighQuality'
  switch($n){ 1 { Cards $g $s 'A' 'Я' 'Segoe UI' 'Segoe UI' } 2 { Cards $g $s '文' 'A' 'Microsoft YaHei UI' 'Segoe UI' } 3 { Frame $g $s } }; $g.Dispose(); $b }
$W=760; $H=3*190+10; $sheet=New-Object Drawing.Bitmap $W,$H; $g=[Drawing.Graphics]::FromImage($sheet); $g.Clear([Drawing.Color]::FromArgb(250,248,244)); $g.TextRenderingHint='AntiAliasGridFit'
$lf=New-Object Drawing.Font 'Segoe UI',15,([Drawing.FontStyle]::Bold); $names='1. Карточки «A» и «Я»','2. Карточки «文» и «A»','3. Рамка выделения'
for($i=1;$i -le 3;$i++){ $y=($i-1)*190+10
  $g.DrawString($names[$i-1],$lf,[Drawing.Brushes]::Black,10,$y)
  $big=Icon $i 128; $g.DrawImage($big,20,$y+40); 
  $x=190; foreach($bg in @([Drawing.Color]::FromArgb(32,32,32),[Drawing.Color]::FromArgb(243,243,243))){ $br=New-Object Drawing.SolidBrush $bg; $g.FillRectangle($br,$x,$y+40,260,128)
    $g.DrawImage((Icon $i 48),$x+20,$y+80); $g.DrawImage((Icon $i 32),$x+95,$y+88); $g.DrawImage((Icon $i 24),$x+150,$y+92); $g.DrawImage((Icon $i 16),$x+200,$y+96); $x+=280 } }
$sheet.Save($Out); 'saved'
