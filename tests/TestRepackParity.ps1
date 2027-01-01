$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
$g=Join-Path $repo 'dist\runtime\GARbro'
if(-not (Test-Path "$g\GameRes.dll")){throw "Missing repo runtime\GARbro at $g"}
$bridgeSrc=Join-Path $repo 'dist\runtime\garbro-bridge\garbro_bridge.exe'
if(-not (Test-Path $bridgeSrc)){throw "Missing garbro_bridge.exe at $bridgeSrc"}
$tmp=$null
$sha=$null
$preStages=@(Get-ChildItem -LiteralPath ([IO.Path]::GetTempPath()) -Directory -Filter 'vnt-stage-*' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name)

function Invoke-Bridge([string]$bridgeExe,[string[]]$argList,[int]$timeoutMs=120000){
 $psi=New-Object System.Diagnostics.ProcessStartInfo
 $psi.FileName=$bridgeExe
 $psi.UseShellExecute=$false
 $psi.CreateNoWindow=$true
 $psi.RedirectStandardOutput=$true
 $psi.RedirectStandardError=$true
 $psi.StandardOutputEncoding=[Text.Encoding]::UTF8
 $psi.StandardErrorEncoding=[Text.Encoding]::UTF8
 $quoted=foreach($a in $argList){ '"' + ($a -replace '\\+$','$0$0' -replace '"','\"') + '"' }
 $psi.Arguments=$quoted -join ' '
 $p=New-Object System.Diagnostics.Process
 $p.StartInfo=$psi
 try {
  [void]$p.Start()
  $outTask=$p.StandardOutput.ReadToEndAsync()
  $errTask=$p.StandardError.ReadToEndAsync()
  if(-not $p.WaitForExit($timeoutMs)){
   try{$p.Kill()}catch{}
   throw "Bridge timeout (${timeoutMs}ms): $($argList -join ' ')"
  }
  $p.WaitForExit()
  return [pscustomobject]@{Code=$p.ExitCode;Out=$outTask.Result;Err=$errTask.Result}
 } finally {
  $p.Dispose()
 }
}

try {
 $tmp=Join-Path $env:TEMP ('vnt-parity-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory -Force "$tmp\src","$tmp\subsrc\nested","$tmp\dupflat\a","$tmp\dupflat\b","$tmp\empty","$tmp\out" | Out-Null
 # Copy the exact repo runtime\GARbro into TEMP so D: network-load policy never interferes, without mixing installed copies
 $localGar=Join-Path $tmp 'GARbro'
 Copy-Item -LiteralPath $g -Destination $localGar -Recurse -Force
 $g=$localGar
 $bridge=Join-Path $tmp 'garbro_bridge.exe'
 Copy-Item -LiteralPath $bridgeSrc -Destination $bridge -Force
 $payload=[Text.UTF8Encoding]::new($false).GetBytes("hello VNTranslate v2.1.0 parity!`r`nline2 日本語 中文 123456`r`n")
 [IO.File]::WriteAllBytes("$tmp\src\hello.txt",$payload)
 [IO.File]::WriteAllBytes("$tmp\subsrc\nested\hello.txt",$payload)
 [IO.File]::WriteAllBytes("$tmp\dupflat\a\same.txt",$payload)
 [IO.File]::WriteAllBytes("$tmp\dupflat\b\same.txt",$payload)
 $sha=[Security.Cryptography.SHA256]::Create()
 $origHash=[BitConverter]::ToString($sha.ComputeHash($payload))

 # 1. Strict writable-formats check
 $wf=Invoke-Bridge $bridge @('--engine',$g,'writable-formats')
 if($wf.Code -ne 0){throw "writable-formats failed: $($wf.Out) $($wf.Err)"}
 $direct=@(); $gated=@(); $extMap=@{}
 foreach($ln in ($wf.Out -split "`r?`n")){
  $p=$ln -split "`t"
  if($p[0] -eq 'FORMAT'){
   $ext=($p[2] -split ',')[0].Trim()
   if(-not $ext){$ext='bin'}
   $extMap[$p[1]]=$ext
   if($p[3] -eq '1'){$gated+=$p[1]}else{$direct+=$p[1]}
  }
 }
 if($direct.Count -ne 19){throw "Expected 19 direct formats, got $($direct.Count): $($direct -join ',')"}
 if($gated.Count -ne 3){throw "Expected 3 gated formats, got $($gated.Count): $($gated -join ',')"}
 "DIRECT_FORMATS=$($direct.Count) ($($direct -join ', '))"
 "GATED_FORMATS=$($gated.Count) ($($gated -join ', '))"

 # 2. Strict 18/18 generic archive round-trip gate
 $arcOk=0; $arcFail=@()
 foreach($tag in $direct){
  if($tag -eq 'XP3'){continue}
  $safeTag=$tag -replace '/','_'
  $ext=$extMap[$tag]
  $outF="$tmp\out\arc_$safeTag.$ext"
  $extDir="$tmp\out\ext_$safeTag"
  $r=Invoke-Bridge $bridge @('--engine',$g,'repack-arc',$tag,"$tmp\src",$outF)
  $doneHits=@([regex]::Matches($r.Out,'(?m)^DONE\t\d+\t1\t')).Count
  $arcFiles=@(Get-ChildItem "$tmp\out" -Filter "arc_$safeTag.$ext*").Count
  if($r.Code -ne 0 -or -not (Test-Path $outF) -or $doneHits -ne 1 -or $arcFiles -ne 1){
   $arcFail+="$tag : repack failed/protocol/tmp ($doneHits/$arcFiles) ($($r.Out.Trim()))"; continue
  }
  $er=Invoke-Bridge $bridge @('--engine',$g,'extract',$outF,$extDir,'')
  $ef="$extDir\hello.txt"
  if($er.Code -ne 0 -or -not (Test-Path $ef)){$arcFail+="$tag : extract failed ($($er.Out.Trim()))"; continue}
  $h=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($ef)))
  if($h -ne $origHash){$arcFail+="$tag : SHA256 mismatch"; continue}
  $arcOk++
 }
 "GENERIC_ROUNDTRIP_OK=$arcOk / 18"
 if($arcFail.Count -gt 0 -or $arcOk -ne 18){throw "Generic archive round-trip failed ($arcOk/18): $($arcFail -join ' | ')"}

 # 3. Nested dir preservation, --flatten, duplicate rejection, empty dir rejection, overwrite protection
 $flatZip="$tmp\out\flat.zip"
 $fz=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\subsrc",$flatZip,'--flatten')
 if($fz.Code -ne 0 -or -not (Test-Path $flatZip)){throw "ZIP --flatten failed: $($fz.Out)"}
 $fze=Invoke-Bridge $bridge @('--engine',$g,'extract',$flatZip,"$tmp\out\ext_flat_zip",'')
 if($fze.Code -ne 0 -or -not (Test-Path "$tmp\out\ext_flat_zip\hello.txt")){throw "ZIP --flatten missing leaf: $($fze.Out)"}
 if([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes("$tmp\out\ext_flat_zip\hello.txt"))) -ne $origHash){throw 'ZIP --flatten hash mismatch'}

 $nestZip="$tmp\out\nest.zip"
 $nz=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\subsrc",$nestZip)
 if($nz.Code -ne 0 -or -not (Test-Path $nestZip)){throw "ZIP nested failed: $($nz.Out)"}
 $nze=Invoke-Bridge $bridge @('--engine',$g,'extract',$nestZip,"$tmp\out\ext_nest_zip",'')
 if($nze.Code -ne 0 -or -not (Test-Path "$tmp\out\ext_nest_zip\nested\hello.txt")){throw "ZIP nested missing nested/hello.txt: $($nze.Out)"}

 $dupOut="$tmp\out\dup.zip"
 $dr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\dupflat",$dupOut,'--flatten')
 if($dr.Code -eq 0 -or $dr.Out -notmatch '重名' -or @(Get-ChildItem "$tmp\out" -Filter 'dup.zip*').Count -ne 0){throw "Duplicate flatten check failed: $($dr.Out)"}

 $empOut="$tmp\out\empty.zip"
 $emr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\empty",$empOut)
 if($emr.Code -eq 0 -or $emr.Out -notmatch '空' -or @(Get-ChildItem "$tmp\out" -Filter 'empty.zip*').Count -ne 0){throw "Empty dir check failed: $($emr.Out)"}

 $origZipHash=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($flatZip)))
 $ovr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\src",$flatZip)
 if($ovr.Code -eq 0 -or $ovr.Out -notmatch '已存在' -or [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($flatZip))) -ne $origZipHash){throw "Overwrite refusal failed: $($ovr.Out)"}

 # 4. Strict XP3 scheme class gate (expected 8 unsupported, 2 known risk, >=43 exact round-trip, 0 unexpected)
 $sc=Invoke-Bridge $bridge @('--engine',$g,'schemes')
 if($sc.Code -ne 0){throw "schemes failed: $($sc.Out) $($sc.Err)"}
 $reps=@{}
 foreach($ln in ($sc.Out -split "`r?`n")){
  $p=$ln -split "`t"
  if($p[0] -eq 'SCHEME' -and -not $reps.ContainsKey($p[2])){$reps[$p[2]]=$p[1]}
 }
 if($reps.Count -lt 53){throw "Expected >=53 XP3 scheme types, got $($reps.Count)"}
 if($reps.ContainsKey('CxEncryption')){$reps['CxEncryption']='Koi ga Saku Koro Sakura Doki'}
 $expectedUnsupported=@('ChainReactionCrypt','ChocolatCrypt','HachukanoCrypt','HxCrypt','HxCryptLite','NinkiSeiyuuCrypt','SisMikoCrypt','XanaduCrypt')
 $expectedRisk=@('SeitenCrypt','RhapsodyCrypt')
 $xp3Ok=0; $xp3Unsup=@(); $xp3Risk=@(); $xp3Unexpected=@()
 foreach($tp in ($reps.Keys | Sort-Object)){
  $sn=$reps[$tp]
  $outF="$tmp\out\xp3_$tp.xp3"
  $extDir="$tmp\out\ext_xp3_$tp"
  $r=Invoke-Bridge $bridge @('--engine',$g,'repack-xp3',"$tmp\subsrc",$outF,$sn,'--flatten')
  if($expectedUnsupported -contains $tp){
   if($r.Code -eq 0 -or $r.Out -notmatch '未实现|暂不支持' -or @(Get-ChildItem "$tmp\out" -Filter "xp3_$tp.xp3*").Count -ne 0){
    $xp3Unexpected+="$tp ($sn): expected clean unsupported refusal, got: $($r.Out.Trim())"
   } else { $xp3Unsup+=$tp }
   continue
  }
  $doneHits=@([regex]::Matches($r.Out,'(?m)^DONE\t\d+\t1\t')).Count
  $xp3Files=@(Get-ChildItem "$tmp\out" -Filter "xp3_$tp.xp3*")
  if($r.Code -ne 0 -or -not (Test-Path $outF) -or $doneHits -ne 1 -or $xp3Files.Count -ne 1){
   $xp3Unexpected+="$tp ($sn): repack failed/protocol/tmp (done=$doneHits files=$($xp3Files.Count)) $($r.Out.Trim())"
   continue
  }
  $er=Invoke-Bridge $bridge @('--engine',$g,'extract',$outF,$extDir,$sn)
  $ef="$extDir\hello.txt"
  $hashOk=($er.Code -eq 0 -and (Test-Path $ef) -and ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($ef))) -eq $origHash))
  if(-not $hashOk){
   if($tp -eq 'SeitenCrypt' -and $er.Code -eq 0 -and (Test-Path $ef)){$xp3Risk+="$tp (known risk: hash mismatch on readback)"}
   elseif($tp -eq 'RhapsodyCrypt' -and $er.Code -eq 0 -and -not (Test-Path $ef)){$xp3Risk+="$tp (known risk: garbled filename on readback)"}
   else{$xp3Unexpected+="$tp ($sn): extract/hash mismatch ($($er.Out.Trim()))"}
   continue
  }
  $xp3Ok++
 }
 "XP3_CLASS_ROUNDTRIP_OK=$xp3Ok / $($reps.Count) | EXPECTED_UNSUP=$($xp3Unsup.Count) | KNOWN_RISK=$($xp3Risk.Count) | UNEXPECTED=$($xp3Unexpected.Count)"
 if($xp3Unexpected.Count -gt 0){throw "Unexpected XP3 scheme failures: $($xp3Unexpected -join ' | ')"}
 if($xp3Unsup.Count -ne 8){throw "Expected 8 unsupported XP3 classes, got $($xp3Unsup.Count)"}
 if($xp3Risk.Count -ne 2){throw "Expected 2 known-risk XP3 classes, got $($xp3Risk.Count)"}
 if($xp3Ok -lt 43){throw "Expected >=43 verified XP3 classes, got $xp3Ok"}

 # 5. Confirm gated formats refuse cleanly with zero leftover files
 foreach($gt in $gated){
  $gf="$tmp\out\gated_$gt.bin"
  $gr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc',$gt,"$tmp\src",$gf)
  if($gr.Code -eq 0 -or @(Get-ChildItem "$tmp\out" -Filter "gated_$gt.bin*").Count -ne 0){throw "Gated format $gt should have refused cleanly"}
 }

 # 6. Confirm bridge left zero *.tmp files or new vnt-stage-* temp directories behind
 $tmpLeaks=@(Get-ChildItem -LiteralPath "$tmp\out" -Recurse -File -Filter '*.tmp' -ErrorAction SilentlyContinue)
 if($tmpLeaks.Count -gt 0){throw "Leaked .tmp files: $(($tmpLeaks | ForEach-Object {$_.Name}) -join ', ')"}
 $postStages=@(Get-ChildItem -LiteralPath ([IO.Path]::GetTempPath()) -Directory -Filter 'vnt-stage-*' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name)
 $leaked=@($postStages | Where-Object { $preStages -notcontains $_ })
 if($leaked.Count -gt 0){throw "Leaked temp stage dirs: $($leaked -join ', ')"}

 "PASS: strict repack parity gate (generic=18/18, xp3_verified=$xp3Ok, unsup=8, risk=$($xp3Risk.Count), gated=3, zero_leaks=True)"
} finally {
 if($sha -ne $null){$sha.Dispose()}
 if($tmp -and (Test-Path -LiteralPath $tmp)){Remove-Item -LiteralPath $tmp -Recurse -Force}
}
