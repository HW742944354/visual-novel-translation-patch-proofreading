param([string]$RealCropPng)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$jp=$asm.GetType('Japanese')
if(-not [bool]$jp.GetProperty('HasEnglish').GetValue($null)){
    throw 'English OCR model not installed in %LOCALAPPDATA%\VNTranslate\ocr-jpn'
}

# Pure synthetic visual novel OCR regression suite (NO copyrighted game text or screenshots!)
$cases=@(
    @{ Name='White outlined light-blue'; Bg=[Drawing.Color]::FromArgb(140,175,205); Fill=[Drawing.Brushes]::White; Outline=[Drawing.Color]::FromArgb(30,45,65); Text='The train leaves in five minutes.'; Icon=$false; Expect='The train leaves in five minutes.'; MinConf=80 },
    @{ Name='White outlined + icon + border'; Bg=[Drawing.Color]::FromArgb(140,175,205); Fill=[Drawing.Brushes]::White; Outline=[Drawing.Color]::FromArgb(30,45,65); Text='The train leaves in five minutes.'; Icon=$true; Expect='The train leaves in five minutes.'; MinConf=80 },
    @{ Name='Gradient bg outlined + icon'; Bg=[Drawing.Color]::Empty; Fill=[Drawing.Brushes]::White; Outline=[Drawing.Color]::FromArgb(26,28,31); Text='The train leaves in five minutes.'; Icon=$true; Expect='The train leaves in five minutes.'; MinConf=80 },
    @{ Name='Quoted corner brackets'; Bg=[Drawing.Color]::FromArgb(140,175,205); Fill=[Drawing.Brushes]::White; Outline=[Drawing.Color]::FromArgb(30,45,65); Text='「Good morning, everyone!」'; Icon=$false; Expect='「Good morning, everyone!」'; MinConf=60 },
    @{ Name='Multi-line 2-row leading I'; Bg=[Drawing.Color]::FromArgb(140,175,205); Fill=[Drawing.Brushes]::White; Outline=[Drawing.Color]::FromArgb(30,45,65); Text="I was waiting by the station.`nDid you catch the early bus?"; Icon=$false; Expect='I was waiting by the station. Did you catch the early bus?'; MinConf=80 },
    @{ Name='Warm pink tinted outlined'; Bg=[Drawing.Color]::FromArgb(140,175,205); Fill=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,220,228)); Outline=[Drawing.Color]::FromArgb(70,35,45); Text='Wait for me at the corner.'; Icon=$false; Expect='Wait for me at the corner.'; MinConf=80 },
    @{ Name='Blue speaker outlined'; Bg=[Drawing.Color]::FromArgb(140,175,205); Fill=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(185,225,255)); Outline=[Drawing.Color]::FromArgb(20,40,70); Text='Sakura: Are you ready yet?'; Icon=$false; Expect='Sakura: Are you ready yet?'; MinConf=80 },
    @{ Name='Pale gold choice outlined'; Bg=[Drawing.Color]::FromArgb(140,175,205); Fill=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,240,160)); Outline=[Drawing.Color]::FromArgb(70,50,20); Text='Follow her to the roof.'; Icon=$false; Expect='Follow her to the roof.'; MinConf=80 },
    @{ Name='White NO outline dark bg'; Bg=[Drawing.Color]::FromArgb(25,35,55); Fill=[Drawing.Brushes]::White; Outline=[Drawing.Color]::Empty; Text='No outline on dark box.'; Icon=$false; Expect='No outline on dark box.'; MinConf=80 },
    @{ Name='High-saturation neon CG behind outlined'; Bg=[Drawing.Color]::FromArgb(140,175,205); Fill=[Drawing.Brushes]::White; Outline=[Drawing.Color]::FromArgb(25,30,38); Text='Stay quiet and listen closely.'; Icon=$false; Neon=$true; Expect='Stay quiet and listen closely.'; MinConf=80 },
    @{ Name='Heavy shadow >55% dark behind outlined'; Bg=[Drawing.Color]::FromArgb(150,175,200); Fill=[Drawing.Brushes]::White; Outline=[Drawing.Color]::FromArgb(20,24,30); Text='She stepped out of the shade.'; Icon=$false; Shadow=$true; Expect='She stepped out of the shade.'; MinConf=80 }
)

$fail=0
try {
    foreach($c in $cases){
        $bmp=[Drawing.Bitmap]::new(844,115)
        $g=[Drawing.Graphics]::FromImage($bmp)
        $g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        if($c.Bg -eq [Drawing.Color]::Empty){
            $lg=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(844,0),[Drawing.Color]::FromArgb(200,222,242),[Drawing.Color]::FromArgb(110,138,169))
            $g.FillRectangle($lg,0,0,844,115);$lg.Dispose()
        } else { $g.Clear($c.Bg) }
        if($c.Neon){
            # High-saturation vivid red/green CG blobs next to dark shadows (should be ignored!)
            $rb=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,35,45))
            $gb=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(30,225,55))
            $db=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(20,20,30))
            $g.FillRectangle($rb,520,10,90,95);$g.FillRectangle($db,610,10,40,95);$g.FillRectangle($gb,650,10,90,95)
            $rb.Dispose();$gb.Dispose();$db.Dispose()
        }
        if($c.Shadow){
            $sb=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(40,45,60))
            $g.FillRectangle($sb,0,0,844,68)
            $sb.Dispose()
        }
        if($c.Icon){
            $g.FillEllipse([Drawing.Brushes]::White,795,78,22,22)
            $g.DrawLine([Drawing.Pens]::White,0,2,844,2)
        }
        $font=[Drawing.Font]::new('Arial',[single]22,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
        if($c.Outline -ne [Drawing.Color]::Empty){
            $ob=[Drawing.SolidBrush]::new($c.Outline)
            foreach($dx in -1,0,1){foreach($dy in -1,0,1){if($dx -ne 0 -or $dy -ne 0){$g.DrawString($c.Text,$font,$ob,20+$dx,14+$dy)}}}
            $ob.Dispose()
        }
        $g.DrawString($c.Text,$font,$c.Fill,20,14)
        $font.Dispose();$g.Dispose()
        $prep=[OutlinedText]::Prepare($bmp)
        $got=[OutlinedText]::Normalize([GameCapture]::Clean($jp.GetMethod('ReadEnglish').Invoke($null,@($prep.psobject.BaseObject))))
        $conf=[int]$jp.GetProperty('Confidence').GetValue($null)
        $prep.Dispose();$bmp.Dispose()
        $ok=($got -eq $c.Expect -and $conf -ge $c.MinConf)
        "CASE [$($c.Name)] ok=$ok conf=$conf got=[$got]"
        if(-not $ok){$fail++}
    }

    # Unit checks for Normalize guardrails (must NOT corrupt [player_name], single quotes, or parens)
    if([OutlinedText]::Normalize('[player_name]') -ne '[player_name]'){throw 'Normalize corrupted [player_name]'}
    if([OutlinedText]::Normalize('(whispering)') -ne '(whispering)'){throw 'Normalize corrupted real parens'}
    if([OutlinedText]::Normalize('''hello''') -ne '''hello'''){throw 'Normalize corrupted single quotes'}
    if([OutlinedText]::Normalize('[Hello world.|') -ne '「Hello world.」'){throw 'Normalize failed bracket repair'}
    if([OutlinedText]::Normalize('/Hello world.|') -ne '「Hello world.」'){throw 'Normalize failed slash-pipe bracket repair'}
    if([OutlinedText]::Normalize('(Hello world.|') -ne '「Hello world.」'){throw 'Normalize failed paren-pipe bracket repair'}
    if([OutlinedText]::Normalize('[Are you sure?') -ne '「Are you sure?'){throw 'Normalize failed unpaired open bracket repair'}
    if([OutlinedText]::Normalize('[Wait a second!') -ne '「Wait a second!'){throw 'Normalize failed unpaired open bracket ! repair'}
    if([OutlinedText]::Normalize('...and then she smiled.]') -ne '...and then she smiled.」'){throw 'Normalize failed unpaired close bracket repair'}
    if([OutlinedText]::Normalize('Hello [note].') -ne 'Hello [note].'){throw 'Normalize corrupted inline brackets'}
    if([OutlinedText]::Normalize('Choice A] [Choice B') -ne 'Choice A] [Choice B'){throw 'Normalize corrupted paired brackets'}
    if([OutlinedText]::Normalize('Section 2]') -ne 'Section 2]'){throw 'Normalize corrupted non-dialogue trailing bracket'}
    if([OutlinedText]::Normalize('┌Hello world.J') -ne '「Hello world.」'){throw 'Normalize failed ┌ or .J bracket repair'}
    if([OutlinedText]::Normalize('「Stop right there!J') -ne '「Stop right there!」'){throw 'Normalize failed !J bracket repair'}
    if([OutlinedText]::Normalize('「Wait a second.!') -ne '「Wait a second.」'){throw 'Normalize failed .! bracket repair'}
    if([OutlinedText]::Normalize('IWait a minute.」') -ne '「Wait a minute.」'){throw 'Normalize failed leading I-glued 「 repair'}
    if([OutlinedText]::Normalize('Wait € here.') -ne 'Wait here.'){throw 'Normalize failed noise symbol strip'}
    if([OutlinedText]::Normalize('| am here.') -ne 'I am here.'){throw 'Normalize failed leading I repair'}
    if([OutlinedText]::EditDistance('/Hello world.|','(Hello world.|') -ne 1){throw 'EditDistance check failed'}
    if([OutlinedText]::Similarity('/Hello world.|','(Hello world.|') -lt 0.90){throw 'Similarity check failed'}

    # Optional real crop.png metrics check (no dialogue emitted!)
    if($RealCropPng -and (Test-Path -LiteralPath $RealCropPng)){
        $raw=[Drawing.Bitmap]::new($RealCropPng)
        $prep=[OutlinedText]::Prepare($raw)
        $line=[OutlinedText]::Normalize([GameCapture]::Clean($jp.GetMethod('ReadEnglish').Invoke($null,@($prep.psobject.BaseObject))))
        $conf=[int]$jp.GetProperty('Confidence').GetValue($null)
        $letters=([regex]::Matches($line,'[A-Za-z]')).Count
        $prep.Dispose();$raw.Dispose()
        "REAL_CROP metrics: len=$($line.Length) letters=$letters confidence=$conf"
        if($conf -lt 85 -or $letters -lt 20){$fail++}
    }

    # RapidOCR (ONNX deep-learning) synthetic regression when installed
    $rapid=$asm.GetType('RapidOcr')
    if([bool]$rapid.GetProperty('Installed').GetValue($null)){
        try {
            $rPass=0
            foreach($c in $cases){
                $bmp=[Drawing.Bitmap]::new(844,115)
                $g=[Drawing.Graphics]::FromImage($bmp)
                $g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
                if($c.Bg -eq [Drawing.Color]::Empty){
                    $lg=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(844,0),[Drawing.Color]::FromArgb(200,222,242),[Drawing.Color]::FromArgb(110,138,169))
                    $g.FillRectangle($lg,0,0,844,115);$lg.Dispose()
                } else { $g.Clear($c.Bg) }
                if($c.Neon){
                    $rb=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,35,45))
                    $gb=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(30,225,55))
                    $db=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(20,20,30))
                    $g.FillRectangle($rb,520,10,90,95);$g.FillRectangle($db,610,10,40,95);$g.FillRectangle($gb,650,10,90,95)
                    $rb.Dispose();$gb.Dispose();$db.Dispose()
                }
                if($c.Shadow){
                    $sb=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(40,45,60))
                    $g.FillRectangle($sb,0,0,844,68);$sb.Dispose()
                }
                if($c.Icon){
                    $g.FillEllipse([Drawing.Brushes]::White,795,78,22,22)
                    $g.DrawLine([Drawing.Pens]::White,0,2,844,2)
                }
                $fontName=if($c.Text -match '「'){'Microsoft YaHei'}else{'Arial'}
                $font=[Drawing.Font]::new($fontName,[single]22,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
                if($c.Outline -ne [Drawing.Color]::Empty){
                    $ob=[Drawing.SolidBrush]::new($c.Outline)
                    foreach($dx in -1,0,1){foreach($dy in -1,0,1){if($dx -ne 0 -or $dy -ne 0){$g.DrawString($c.Text,$font,$ob,20+$dx,14+$dy)}}}
                    $ob.Dispose()
                }
                $g.DrawString($c.Text,$font,$c.Fill,20,14)
                $font.Dispose();$g.Dispose()
                $got=[OutlinedText]::Normalize([GameCapture]::Clean($rapid.GetMethod('Read',[Type[]]@([Drawing.Bitmap],[string])).Invoke($null,@($bmp.psobject.BaseObject,'en'))))
                $conf=[int]$rapid.GetProperty('Confidence').GetValue($null)
                $ms=[int]$rapid.GetProperty('LastMs').GetValue($null)
                $bmp.Dispose()
                $ok=($got -eq $c.Expect -and $conf -ge 80)
                "RAPID [$($c.Name)] ok=$ok conf=$conf ${ms}ms got=[$got]"
                if($ok){$rPass++}else{$fail++}
            }
            if([bool]$rapid.GetProperty('HasJapanese').GetValue($null)){
                $bmp=[Drawing.Bitmap]::new(844,115)
                $g=[Drawing.Graphics]::FromImage($bmp)
                $g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
                $g.Clear([Drawing.Color]::FromArgb(140,175,205))
                $g.FillEllipse([Drawing.Brushes]::White,795,78,22,22)
                $font=[Drawing.Font]::new('Yu Gothic',[single]24,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
                $ob=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(25,30,38))
                $jpExpect='「おはよう、みんな！」今日はいい天気だね。'
                foreach($dx in -1,0,1){foreach($dy in -1,0,1){if($dx -ne 0 -or $dy -ne 0){$g.DrawString($jpExpect,$font,$ob,20+$dx,28+$dy)}}}
                $g.DrawString($jpExpect,$font,[Drawing.Brushes]::White,20,28)
                $ob.Dispose();$font.Dispose();$g.Dispose()
                $got=$rapid.GetMethod('Read',[Type[]]@([Drawing.Bitmap],[string])).Invoke($null,@($bmp.psobject.BaseObject,'ja'))
                $conf=[int]$rapid.GetProperty('Confidence').GetValue($null)
                $ms=[int]$rapid.GetProperty('LastMs').GetValue($null)
                $bmp.Dispose()
                $ok=($got -eq $jpExpect -and $conf -ge 90)
                "RAPID [Japanese outlined + icon] ok=$ok conf=$conf ${ms}ms got=[$got]"
                if(-not $ok){$fail++}
            }
            # Speaker nameplate 2x upscale regression check (Yuma / Yuri must never clip leading Y!)
            foreach($nm in @('Yuma','Yuri')){
                $sb=[Drawing.Bitmap]::new(340,68)
                $sg=[Drawing.Graphics]::FromImage($sb)
                $sg.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
                $sg.Clear([Drawing.Color]::FromArgb(145,175,205))
                $sf=[Drawing.Font]::new('Arial',[single]22,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
                $sob=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(25,30,38))
                foreach($dx in -1,0,1){foreach($dy in -1,0,1){if($dx -ne 0 -or $dy -ne 0){$sg.DrawString($nm,$sf,$sob,16+$dx,18+$dy)}}}
                $sg.DrawString($nm,$sf,[Drawing.Brushes]::White,16,18)
                $sob.Dispose();$sf.Dispose();$sg.Dispose()
                $sgot=$rapid.GetMethod('Read',[Type[]]@([Drawing.Bitmap],[string],[bool])).Invoke($null,@($sb.psobject.BaseObject,'en',$true))
                $sconf=[int]$rapid.GetProperty('Confidence').GetValue($null)
                $sms=[int]$rapid.GetProperty('LastMs').GetValue($null)
                $sb.Dispose()
                $sok=($sgot -eq $nm -and $sconf -ge 80)
                "RAPID [Speaker $nm] ok=$sok conf=$sconf ${sms}ms got=[$sgot]"
                if(-not $sok){$fail++}
            }
            "RapidOCR summary: $rPass/$($cases.Count) English cases exact"
        } finally {
            $rapid.GetMethod('Close').Invoke($null,$null)
        }
    }
} finally {
    $jp.GetMethod('Close').Invoke($null,$null)
}
if($fail -gt 0){throw "OCR suite failed: $fail case(s)"}
'PASS: all synthetic OCR edge cases (Tesseract + RapidOCR), Normalize guardrails, and fuzzy metrics passed'
