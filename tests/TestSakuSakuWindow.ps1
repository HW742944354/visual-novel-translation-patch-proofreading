param(
    [Parameter(Mandatory=$true)][string]$GameExe,
    [string]$Region='20,82,86,98',
    [int]$MinConfidence=60,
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
$prepared=[OutlinedText]::Prepare($raw)
$jp=$asm.GetType('Japanese')
try {
    $line=[OutlinedText]::Normalize([GameCapture]::Clean($jp.GetMethod('ReadEnglish').Invoke($null,@($prepared.psobject.BaseObject))))
    $confidence=[int]$jp.GetProperty('Confidence').GetValue($null)
} finally {
    $jp.GetMethod('Close').Invoke($null,$null)
    $prepared.Dispose()
    $raw.Dispose()
}
# Do NOT print game dialogue text so copyrighted lines never enter logs/commits
$letters=([regex]::Matches($line,'[A-Za-z]')).Count
"OCR result stats: length=$($line.Length) letters=$letters confidence=$confidence"
if($confidence -lt $MinConfidence){throw "Low real-window OCR confidence: $confidence"}
if($letters -lt 2){throw 'No English dialogue letters detected in real window'}
if($Online){
    $app.GetMethod('Load',$f).Invoke($null,$null)
    $p=$app.GetField('p',$f).GetValue($null)
    if([string]::IsNullOrWhiteSpace($p.Url) -or [string]::IsNullOrWhiteSpace($p.Model)){throw 'API profile not configured'}
    $translated=$app.GetMethod('Request',$f).Invoke($null,@($p,$line,$false)).GetAwaiter().GetResult()
    if([string]::IsNullOrWhiteSpace($translated)){throw 'Empty online translation'}
    "Online translation ok: targetLength=$($translated.Length) endpoint=$($p.Url)"
}
'PASS: real-window OutlinedText capture and English OCR verified (no game text emitted)'
