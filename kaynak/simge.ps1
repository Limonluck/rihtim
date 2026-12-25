Add-Type -AssemblyName System.Drawing
$parts=@()
foreach($s in 16,24,32,48,64,128,256){
  $b=New-Object System.Drawing.Bitmap $s,$s; $g=[System.Drawing.Graphics]::FromImage($b); $g.SmoothingMode='AntiAlias'; $k=$s/64.0
  function Box($l,$t,$en,$boy,$r,$c){ $p=New-Object System.Drawing.Drawing2D.GraphicsPath; $q=$r*2*$k; $l*=$k;$t*=$k;$en*=$k;$boy*=$k; $p.AddArc($l,$t,$q,$q,180,90);$p.AddArc($l+$en-$q,$t,$q,$q,270,90);$p.AddArc($l+$en-$q,$t+$boy-$q,$q,$q,0,90);$p.AddArc($l,$t+$boy-$q,$q,$q,90,90);$p.CloseFigure(); $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($c))),$p) }
  Box 2 2 60 60 14 '#1A1D24'; Box 9 30 13 13 4 '#2F7DF6'; Box 24.5 22 15 21 4 '#F08A24'; Box 42 30 13 13 4 '#1FA971'; Box 9 48 46 4 2 '#FFFFFF'
  $m=New-Object System.IO.MemoryStream; $b.Save($m,[System.Drawing.Imaging.ImageFormat]::Png); $parts+=,@($s,$m.ToArray())
}
$o=New-Object System.IO.MemoryStream; $w=New-Object System.IO.BinaryWriter $o; $w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]$parts.Count); $off=6+16*$parts.Count
foreach($p in $parts){ $z=if($p[0] -eq 256){0}else{$p[0]}; $w.Write([byte]$z);$w.Write([byte]$z);$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]32);$w.Write([uint32]$p[1].Length);$w.Write([uint32]$off);$off+=$p[1].Length }
foreach($p in $parts){ $w.Write([byte[]]$p[1]) }
[IO.File]::WriteAllBytes("$PSScriptRoot\simge.ico",$o.ToArray())
