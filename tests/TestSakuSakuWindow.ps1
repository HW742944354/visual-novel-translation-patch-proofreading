param(
    [Parameter(Mandatory=$true)][string]$GameExe,
    [string]$Region='20,82,86,98',
    [int]$MinConfidence=60,
    [ValidateSet('Auto','Rapid','Tesseract')][string]$Engine='Auto',
    [switch]$Offline,
    [switch]$Online
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$app=$asm.GetType('App')
$f=[Reflection.BindingFlags]'Static,NonPublic'
$game=[GameCapture]::Find($GameExe)
if(!$game){throw 'Launch the game first (no duplicate launch performed)'}
"Process located: PID $($game.Id)"
$game.Dispose()
$box=[int[]]($Region.Split(',') | ForEach-Object { [int]$_.Trim() })
$raw=[GameCapture]::Grab($GameExe,$box)
"Real window crop: $($raw.Width) x $($raw.Height) (region $Region)"
$rapid=$asm.GetType('RapidOcr')
$useRapid=($Engine -eq 'Rapid') -or ($Engine -eq 'Auto' -and [bool]$rapid.GetProperty('Installed').GetValue($null))
$jp=$asm.GetType('Japanese')
try {
    if($useRapid){
        $line=[OutlinedText]::Normalize([GameCapture]::Clean($rapid.GetMethod('Read',[Type[]]@([Drawing.Bitmap],[string])).Invoke($null,@($raw.psobject.BaseObject,'en'))))
        $confidence=[int]$rapid.GetProperty('Confidence').GetValue($null)
        $ms=[int]$rapid.GetProperty('LastMs').GetValue($null)
        "Engine: RapidOCR (en, raw color, ${ms}ms)"
    } else {
        $prepared=[OutlinedText]::Prepare($raw)
        try {
            $line=[OutlinedText]::Normalize([GameCapture]::Clean($jp.GetMethod('ReadEnglish').Invoke($null,@($prepared.psobject.BaseObject))))
            $confidence=[int]$jp.GetProperty('Confidence').GetValue($null)
        } finally { $prepared.Dispose() }
        "Engine: Tesseract (OutlinedText)"
    }
} finally {
    $rapid.GetMethod('Close').Invoke($null,$null)
    $jp.GetMethod('Close').Invoke($null,$null)
    $raw.Dispose()
}
# Do NOT print game dialogue text so copyrighted lines never enter logs/commits
$letters=([regex]::Matches($line,'[A-Za-z]')).Count
$weird=([regex]::Matches($line,'[^A-Za-z0-9\s.,''"!?:\;\-()「」…—éÉ]')).Count
"OCR result stats: length=$($line.Length) letters=$letters weirdSymbols=$weird confidence=$confidence"
if($confidence -lt $MinConfidence){throw "Low real-window OCR confidence: $confidence"}
if($letters -lt 2){throw 'No English dialogue letters detected in real window'}
if($Offline){
    $local=$asm.GetType('Offline').GetMethod('Run').Invoke($null,@(3,[string]$line,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
    if($local -notmatch '[一-龥]'){throw 'Invalid offline translation'}
    "PASS offline chars=$($local.Length)"
}
if($Online){
    $app.GetMethod('Load',$f).Invoke($null,$null)
    $p=$app.GetField('p',$f).GetValue($null)
    $cfg=$p.TranslationProfile($p.Prompt)
    if([string]::IsNullOrWhiteSpace($cfg.Url) -or [string]::IsNullOrWhiteSpace($cfg.Model)){throw 'API profile not configured'}
    $translated=($app.GetMethods($f)|Where-Object {$_.Name -eq 'Request' -and $_.GetParameters().Length -eq 3}).Invoke($null,@($cfg,$line,$false)).GetAwaiter().GetResult()
    if([string]::IsNullOrWhiteSpace($translated)){throw 'Empty online translation'}
    "Online translation ok: targetLength=$($translated.Length) endpoint=$($cfg.Url) model=$($cfg.Model)"
}
'PASS: real-window capture and English OCR verified (no game text emitted)'
