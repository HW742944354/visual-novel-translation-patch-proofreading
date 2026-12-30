param([Parameter(Mandatory=$true)][string]$GameExe,[ValidateRange(0,5)][int]$OnlineSamples=0,[ValidateRange(1,100000)][int]$MinExpected=1)
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$app=$asm.GetType('App')
$f=[Reflection.BindingFlags]'Static,NonPublic'
$app.GetMethod('Load',$f).Invoke($null,$null)
$p=$app.GetField('p',$f).GetValue($null)
$path=$app.GetMethod('JournalFile',$f).Invoke($null,@($GameExe))
$journal=Get-Content $path -Raw -Encoding UTF8|ConvertFrom-Json
if(!$journal.Rows -or $journal.Rows.Count -le 0){throw 'empty journal'}
$run=$asm.GetType('Offline').GetMethod('Run')
$request=$app.GetMethods($f)|Where-Object {$_.Name -eq 'Request' -and $_.GetParameters().Length -eq 3}
$ok=$errors=$paired=$online=$identical=$skipped=0
$failIdx=@()
$time=[Diagnostics.Stopwatch]::StartNew()
for($i=0;$i -lt $journal.Rows.Count;$i++){
 $r=$journal.Rows[$i]
 if([string]::IsNullOrWhiteSpace([string]$r.Text)){$skipped++;continue}
 try{$value=$run.Invoke($null,@(3,[string]$r.Text,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()}
 catch{$errors++;$failIdx+=($i+1);continue}
 if($value -notmatch '[一-龥]'){$errors++;$failIdx+=($i+1);continue}
 $ok++
 if($r.Target -match '[一-龥]'){$paired++;if($value -eq $r.Target){$identical++}}
 if($online -lt $OnlineSamples -and $r.Text.Length -gt 25){
  if(($p.Protocol -ne 0 -and $p.Protocol -ne 10) -or (($p.Protocol -eq 10 -and $p.DsUrl -ne 'https://api.deepseek.com') -or ($p.Protocol -eq 0 -and $p.Url -ne 'https://api.deepseek.com'))){throw 'Expected saved DeepSeek profile'}
  $cfg=$p.TranslationProfile($p.Prompt)
  $cfg.BackupModel=''
  $result=$request.Invoke($null,@($cfg,[string]$r.Text,$false)).GetAwaiter().GetResult()
  if($result -notmatch '[一-龥]'){throw 'Invalid API translation'}
  $online++
 }
}
$expected=$journal.Rows.Count-$skipped
"Total $($journal.Rows.Count) Expected $expected Skipped $skipped Chinese $ok Review $errors PriorPairs $paired Identical $identical NewDeepSeek $online ElapsedMs $($time.ElapsedMilliseconds)"
if($expected -lt $MinExpected -or $errors -gt 0 -or $ok -ne $expected -or $online -ne $OnlineSamples){
 throw "STRICT ACCEPTANCE FAILED: errors=$errors ok=$ok expected=$expected minExpected=$MinExpected online=$online failRows=$($failIdx -join ',')"
}
