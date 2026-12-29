param([Parameter(Mandatory=$true)][string]$GameExe,[switch]$Online)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$app=$asm.GetType('App')
$f=[Reflection.BindingFlags]'Static,NonPublic'
$root=Split-Path $GameExe
$scan=[Extraction]::Scan($root)
if($scan.Engine -notlike '*XP3*'){throw 'Engine detection failed'}
$game=[GameCapture]::Find($GameExe)
if(!$game){throw 'Launch the game first'}
"Engine $($scan.Engine), PID $($game.Id)"
$game.Dispose()
$crop=[GameCapture]::Grab($GameExe,[int[]](8,73,92,93))
"Client crop $($crop.Width) x $($crop.Height)"
$jp=$asm.GetType('Japanese')
$fontset=[Drawing.Text.PrivateFontCollection]::new()
$fontset.AddFontFile((Join-Path $root 'SakuSaku Custom.ttf'))
$sentence='The train leaves in five minutes.'
$font=[Drawing.Font]::new($fontset.Families[0],[single]22,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$g=[Drawing.Graphics]::FromImage($crop)
$g.Clear([Drawing.Color]::FromArgb(30,40,52))
$g.DrawString($sentence,$font,[Drawing.Brushes]::White,16,10)
$g.Dispose()
$filtered=[GameCapture]::LightText($crop)
$line=$jp.GetMethod('ReadEnglish').Invoke($null,@($filtered.psobject.BaseObject))
$jp.GetMethod('Close').Invoke($null,$null)
$filtered.Dispose();$crop.Dispose();$font.Dispose();$fontset.Dispose()
"Local font sample (not game dialogue): $line"
$confidence=$jp.GetProperty("Confidence").GetValue($null)
"Sample confidence: $confidence"
if($confidence -lt 60){throw 'Low sample confidence'}
if($line -ne $sentence){throw 'OCR mismatch'}
if($Online){
 $app.GetMethod('Load',$f).Invoke($null,$null)
 $p=$app.GetField('p',$f).GetValue($null)
 if($p.Url -ne 'https://api.deepseek.com'){throw 'Unexpected endpoint'}
 $result=($app.GetMethods($f)|Where-Object {$_.Name -eq 'Request' -and $_.GetParameters().Length -eq 3}).Invoke($null,@($p,$sentence,$false)).GetAwaiter().GetResult()
 "Sample translation: $result"
}
