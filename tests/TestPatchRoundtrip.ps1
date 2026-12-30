param([switch]$Offline)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path dist\VNTranslate.exe).Path)
$app=$assembly.GetType("App")
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$root=Join-Path $env:TEMP ("vn-round-"+[guid]::NewGuid())
New-Item -ItemType Directory -Path $root|Out-Null
py -3.12 -B -c "import scripts.xp3 as x,sys;x.pack([('chapter/a.ks',b'#Hero\r\n [font]Good[r]morning[p]\r\n[iscript]\r\nskip\r\n[endscript]')],x.Path(sys.argv[1]))" "$root\base.xp3"
if($LASTEXITCODE){throw 'fixture'}
py -3.12 scripts/xp3.py extract "$root\base.xp3" "$root\work"
if($LASTEXITCODE){throw 'extract'}
foreach($type in 'work','rpg'){
 $dir="$root\$type"
 if($type -eq 'rpg'){
  New-Item -ItemType Directory -Path "$dir\data"|Out-Null
  [IO.File]::WriteAllText("$dir\data\System.json",'{}')
  $file="$dir\data\Actors.json"
  [IO.File]::WriteAllText($file,'[null,{"name":"A","profile":"B","note":"skip"}]')
 }else{$file="$dir\scenario\chapter\a.ks"}
 $hash=(Get-FileHash $file).Hash
 $p=[Extraction]::Scan($dir)
 if($p.Rows.Count -ne 2){throw 'scan'}
 $p.Rows[0].Target='早上'
 $p.Rows[1].Target='好'
 if($Offline -and $type -eq 'work'){
  foreach($row in $p.Rows){
   $candidate=$assembly.GetType('Offline').GetMethod('Run').Invoke($null,@(3,[string]$row.Text,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
   if($candidate -notmatch '[一-龥]'){throw 'offline candidate'}
   $row.History.Add($candidate)
   $row.Locked=$true
  }
  'PASS offline candidates and fixed review targets'
 }
 $patch=$app.GetMethod('Build',$flags).Invoke($null,@($dir,$p))
 $install=$app.GetMethod('Install',$flags)
 $install.Invoke($null,@($dir,$patch,$false))
 if([Extraction]::Scan($dir).Rows[1].Text -ne '好'){throw 'readback'}
 if($type -eq 'work'){
  py -3.12 scripts/xp3.py pack $dir "$root\patch.xp3"
  py -3.12 scripts/xp3.py extract "$root\patch.xp3" "$root\check"
  if($LASTEXITCODE -or [IO.File]::ReadAllText("$root\check\scenario\chapter\a.ks") -cne "#Hero中".Replace('中',"`r`n [font]早上[r]好[p]`r`n[iscript]`r`nskip`r`n[endscript]")){throw 'control tags'}
 }
 $install.Invoke($null,@($dir,$patch,$true))
 if((Get-FileHash $file).Hash -ne $hash){throw 'rollback'}
 "PASS $type"
}
# Test UTF-16LE BOM + cp932 strict writeback + KAG denoise preserving original line/part indices
$encDir=Join-Path $root 'kag-enc'
New-Item -ItemType Directory -Path "$encDir\scenario"|Out-Null
$u16Bytes=[Extraction]::EncodeText("#Hero`r`n......`r`n[font]Hello[r]World[p]`r`nvar a=1;`r`n",'utf-16-le-bom')
[IO.File]::WriteAllBytes("$encDir\scenario\u16.ks",$u16Bytes)
$cpBytes=[Extraction]::EncodeText("#Hero`r`nおはよう[p]`r`n",'cp932')
[IO.File]::WriteAllBytes("$encDir\scenario\jp.ks",$cpBytes)
$u16Hash=(Get-FileHash "$encDir\scenario\u16.ks").Hash
$scan=[Extraction]::Scan($encDir,'cp932')
if($scan.Errors.Count -ne 0 -or $scan.Rows.Count -ne 3 -or $scan.FilteredCandidates -ne 2){throw "kag-enc scan $($scan.Rows.Count)/$($scan.FilteredCandidates)"}
if($scan.FileEncodings['scenario\u16.ks'] -ne 'utf-16-le-bom' -or $scan.FileEncodings['scenario\jp.ks'] -ne 'cp932'){throw 'kag-enc labels'}
foreach($r in $scan.Rows){$r.Target=$r.Text}
($scan.Rows | Where-Object {$_.Location -eq 'scenario\u16.ks:3.2'}).Target='你好'
($scan.Rows | Where-Object {$_.Location -eq 'scenario\u16.ks:3.4'}).Target='世界'
$ep=$app.GetMethod('Build',$flags).Invoke($null,@([string]$encDir,$scan))
$app.GetMethod('Install',$flags).Invoke($null,@([string]$encDir,$ep,$false))
$rawAfter=[IO.File]::ReadAllBytes("$encDir\scenario\u16.ks")
if($rawAfter[0] -ne 0xFF -or $rawAfter[1] -ne 0xFE){throw 'utf16 bom lost'}
$app.GetMethod('Install',$flags).Invoke($null,@([string]$encDir,$ep,$true))
if((Get-FileHash "$encDir\scenario\u16.ks").Hash -ne $u16Hash){throw 'u16 rollback'}
'PASS utf16-le-bom/cp932/denoise roundtrip'
# Test --flat patch packing (for Kirikiri patchN.xp3) & duplicate basename rejection
$flatSrc=Join-Path $root 'flat-work'
New-Item -ItemType Directory -Path "$flatSrc\scenario\ch1" | Out-Null
$fb=[Text.UTF8Encoding]::new($false).GetBytes("#Hero`r`nおはよう[p]`r`n")
[IO.File]::WriteAllBytes("$flatSrc\scenario\ch1\a.ks",$fb)
[IO.File]::WriteAllBytes("$flatSrc\scenario\ch1\a.ks.vn-original",$fb)
[IO.File]::WriteAllText("$flatSrc\scenario-encodings.json",'{"version":1,"encodings":{"ch1/a.ks":"utf-16-le-bom"}}',[Text.UTF8Encoding]::new($false))
py -3.12 -I -B scripts/xp3.py pack $flatSrc "$root\flat.xp3" --flat
if($LASTEXITCODE){throw 'flat pack failed'}
py -3.12 -I -B scripts/xp3.py extract "$root\flat.xp3" "$root\flat-check"
if($LASTEXITCODE -or !(Test-Path "$root\flat-check\scenario\a.ks") -or (Test-Path "$root\flat-check\scenario\ch1\a.ks")){throw 'flat layout mismatch'}
$fcMeta=Get-Content "$root\flat-check\scenario-encodings.json" -Raw | ConvertFrom-Json
if($fcMeta.encodings.'a.ks' -ne 'utf-16-le-bom'){throw 'flat encoding lost'}
New-Item -ItemType Directory -Path "$flatSrc\scenario\ch2" | Out-Null
[IO.File]::WriteAllBytes("$flatSrc\scenario\ch2\a.ks",$fb)
[IO.File]::WriteAllBytes("$flatSrc\scenario\ch2\a.ks.vn-original",$fb)
$prevEap=$ErrorActionPreference;$ErrorActionPreference='Continue'
$null=& py -3.12 -I -B scripts/xp3.py pack $flatSrc "$root\flat-dup.xp3" --flat 2>&1
$dupCode=$LASTEXITCODE
$ErrorActionPreference=$prevEap
if($dupCode -eq 0){throw 'duplicate flat basename must fail'}
'PASS flat patchN.xp3 pack + encoding preservation + duplicate rejection'
