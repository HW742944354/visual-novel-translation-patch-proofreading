param([Parameter(Mandatory=$true)][string]$GameExe,[ValidateRange(0,5)][int]$OnlineSamples=0)
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$app=$asm.GetType('App')
$f=[Reflection.BindingFlags]'Static,NonPublic'
$app.GetMethod('Load',$f).Invoke($null,$null)
$p=$app.GetField('p',$f).GetValue($null)
$path=$app.GetMethod('JournalFile',$f).Invoke($null,@($GameExe))
$journal=Get-Content $path -Raw -Encoding UTF8|ConvertFrom-Json
$run=$asm.GetType('Offline').GetMethod('Run')
$request=$app.GetMethods($f)|Where-Object {$_.Name -eq 'Request' -and $_.GetParameters().Length -eq 3}
$ok=$errors=$paired=$online=$identical=0
$time=[Diagnostics.Stopwatch]::StartNew()
foreach($r in $journal.Rows){
 try{$value=$run.Invoke($null,@(3,[string]$r.Text,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()}
 catch{$errors++;continue}
 if($value -notmatch '[一-龥]'){$errors++;continue}
 $ok++
 if($r.Target -match '[一-龥]'){$paired++;if($value -eq $r.Target){$identical++}}
 if($online -lt $OnlineSamples -and $r.Text.Length -gt 25){
  if($p.Url -ne 'https://api.deepseek.com' -or $p.Protocol -ne 0){throw 'Expected saved DeepSeek profile'}
  $p.BackupModel=''
  $result=$request.Invoke($null,@($p,[string]$r.Text,$false)).GetAwaiter().GetResult()
  if($result -notmatch '[一-龥]'){throw 'Invalid API translation'}
  $online++
 }
}
"Total $($journal.Rows.Count) Chinese $ok Review $errors PriorPairs $paired Identical $identical NewDeepSeek $online ElapsedMs $($time.ElapsedMilliseconds)"
if(!$ok -or $online -ne $OnlineSamples){throw 'incomplete test'}
