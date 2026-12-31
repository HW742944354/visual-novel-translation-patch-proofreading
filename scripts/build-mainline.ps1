param(
 [Parameter(Mandatory)][string]$GameDir,
 [Parameter(Mandatory)][string]$PrologueDir,
 [Parameter(Mandatory)][string]$OutputDir,
 [string]$VnExe,
 [ValidateRange(1,4)][int]$Workers=4,
 [ValidateRange(1,16)][int]$Threads=4,
 [ValidateSet('chapter5m','chapter4','chapter5w','chapter1','chapter3','chapter2','winter')][string]$SingleChapter,
 [switch]$VerifyPrologueOnly
)
$ErrorActionPreference='Stop'
$OutputDir=[IO.Path]::GetFullPath($OutputDir)
$GameDir=(Resolve-Path -LiteralPath $GameDir).Path
$PrologueDir=(Resolve-Path -LiteralPath $PrologueDir).Path
if(!$VnExe){$VnExe=Join-Path $PSScriptRoot '..\dist\VNTranslate.exe'}
$VnExe=(Resolve-Path -LiteralPath $VnExe).Path
foreach($protected in @($GameDir,$PrologueDir)){
 if(($OutputDir+'\').StartsWith($protected.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Choose an independent output directory'}
}
$files=@((Join-Path $GameDir 'data.xp3'),(Join-Path $GameDir 'append_animate.xp3'))
$expected=(Get-Content "$PrologueDir\report.json" -Raw|ConvertFrom-Json)
$hashes=@($files|ForEach-Object {(Get-FileHash -LiteralPath $_).Hash})
if($expected.route -ne 'zh-ja' -or ($hashes -join ',') -ne ($expected.inputSha256 -join ',')){throw 'Prologue source or route mismatch'}
[void][IO.Directory]::CreateDirectory($OutputDir)
if($SingleChapter){
 $env:VN_MT_THREADS="$Threads"
 $prefix=if($SingleChapter -eq 'winter'){'scenario/side_chapter_winter.ks:'}else{"scenario/$SingleChapter/"}
 $dest=Join-Path $OutputDir $SingleChapter
 & "$PSScriptRoot\build-offline-patch.ps1" -VnExe $VnExe -Xp3Paths $files -Legacy cp932 -Route zh-ja -IncludePrefix $prefix -ExcludeContains '_en/' -BatchSize 256 -CheckpointEvery 4 -WorkDir "$dest\work" -OutPatch "$dest\chapter.vnpatch" -OutXp3 "$dest\chapter.xp3" -OutReport "$dest\report.json"
 if(!(Test-Path "$dest\report.json")){throw 'Missing chapter report'}
 return
}
if(!$VerifyPrologueOnly){
 $pending=[Collections.Generic.Queue[string]]::new()
 foreach($name in 'chapter5m','chapter4','chapter5w','chapter1','chapter3','chapter2','winter'){
  if(!(Test-Path "$OutputDir\$name\report.json")){$pending.Enqueue($name)}
 }
 $active=@{}
 $failed=@()
 while($pending.Count -or $active.Count){
  while($active.Count -lt $Workers -and $pending.Count){
   $name=$pending.Dequeue()
   $argsList=@('-NoProfile','-ExecutionPolicy','Bypass','-File',$PSCommandPath,'-GameDir',$GameDir,'-PrologueDir',$PrologueDir,'-OutputDir',$OutputDir,'-VnExe',$VnExe,'-Threads',$Threads,'-SingleChapter',$name)
   $quoted=($argsList|ForEach-Object {if(([string]$_).Contains('"')){throw 'Invalid argument'};'"'+([string]$_ -replace '(\\+)$','$1$1')+'"'}) -join ' '
   $active[$name]=Start-Process -FilePath "$PSHOME\powershell.exe" -WindowStyle Hidden -ArgumentList $quoted -PassThru -RedirectStandardOutput "$OutputDir\$name.log" -RedirectStandardError "$OutputDir\$name.err"
   [void]$active[$name].Handle
   Write-Output "Started $name"
  }
  Start-Sleep -Seconds 2
  foreach($name in @($active.Keys)){
   $proc=$active[$name]
   if(!$proc.HasExited){continue}
   $proc.WaitForExit()
   if(($null -ne $proc.ExitCode -and $proc.ExitCode -ne 0) -or !(Test-Path "$OutputDir\$name\report.json")){$failed+=$name}
   Write-Output "Finished $name ($($proc.ExitCode))"
   $proc.Dispose()
   $active.Remove($name)
  }
 }
 if($failed.Count){throw "Failed chapters: $($failed -join ', ')"}
}
$options=@()
if($VerifyPrologueOnly){$options+='--prologue-only'}
& py.exe -3.12 -I -B "$PSScriptRoot\merge-mainline.py" $PrologueDir $OutputDir $VnExe @options
if($LASTEXITCODE){throw 'Merge or rollback verification failed'}
