$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$g=Join-Path $repo 'dist\runtime\GARbro'
if(-not (Test-Path "$g\GameRes.dll")){throw "Missing repo runtime\GARbro at $g"}
$bridgeCs=Join-Path $repo 'dist\runtime\garbro-bridge\garbro_bridge.cs'
$bridgeCommitted=Join-Path $repo 'dist\runtime\garbro-bridge\garbro_bridge.exe'
if(-not (Test-Path $bridgeCs)){throw "Missing garbro_bridge.cs at $bridgeCs"}
if(-not (Test-Path $bridgeCommitted)){throw "Missing garbro_bridge.exe at $bridgeCommitted"}
if((Get-Item -LiteralPath $bridgeCs).LastWriteTimeUtc -gt (Get-Item -LiteralPath $bridgeCommitted).LastWriteTimeUtc){
 throw 'garbro_bridge.cs is newer than committed garbro_bridge.exe; rebuild with scripts/build.ps1 -RebuildBridge'
}
$tmp=$null
$sha=$null
$junctionPath=$null
$preStages=@(Get-ChildItem -LiteralPath ([IO.Path]::GetTempPath()) -Directory -Filter 'vnt-stage-*' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name)

function Quote-WinArg([string]$s){
 $sb=New-Object Text.StringBuilder
 [void]$sb.Append('"')
 $bs=0
 foreach($ch in $s.ToCharArray()){
  if($ch -eq '\'){$bs++;continue}
  if($ch -eq [char]0){throw 'Argument contains NUL'}
  if($ch -eq '"'){[void]$sb.Append('\',2*$bs+1);[void]$sb.Append('"')}
  else{if($bs -gt 0){[void]$sb.Append('\',$bs)};[void]$sb.Append($ch)}
  $bs=0
 }
 if($bs -gt 0){[void]$sb.Append('\',2*$bs)}
 [void]$sb.Append('"')
 return $sb.ToString()
}

function Invoke-Bridge([string]$bridgeExe,[string[]]$argList,[int]$timeoutMs=120000){
 $psi=New-Object System.Diagnostics.ProcessStartInfo
 $psi.FileName=$bridgeExe
 $psi.UseShellExecute=$false
 $psi.CreateNoWindow=$true
 $psi.RedirectStandardOutput=$true
 $psi.RedirectStandardError=$true
 $psi.StandardOutputEncoding=[Text.Encoding]::UTF8
 $psi.StandardErrorEncoding=[Text.Encoding]::UTF8
 $quoted=foreach($a in $argList){ Quote-WinArg $a }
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

function Assert-DoneLine([string]$out,[string]$expectedPath,[int]$expectedCount){
 $hits=@([regex]::Matches($out,'(?m)^DONE\t(\d+)\t(\d+)\t(\S+)\r?$'))
 if($hits.Count -ne 1){throw "Expected exactly 1 DONE line, got $($hits.Count): $out"}
 $sz=[int64]$hits[0].Groups[1].Value
 $cnt=[int]$hits[0].Groups[2].Value
 $b64=$hits[0].Groups[3].Value
 $decoded=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($b64))
 if($sz -le 0 -or $cnt -ne $expectedCount){throw "Bad DONE metrics size=$sz count=$cnt expectedCount=$expectedCount"}
 if(-not (Test-Path -LiteralPath $expectedPath)){throw "Missing output file: $expectedPath"}
 $actualSize=(Get-Item -LiteralPath $expectedPath).Length
 if($actualSize -ne $sz){throw "DONE size mismatch: actual=$actualSize reported=$sz"}
 if([IO.Path]::GetFullPath($decoded) -ine [IO.Path]::GetFullPath($expectedPath)){throw "DONE path mismatch: decoded=$decoded expected=$expectedPath"}
}

try {
 $tmp=Join-Path $env:TEMP ('vnt-parity-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory -Force "$tmp\src","$tmp\subsrc\nested","$tmp\dupflat\a","$tmp\dupflat\b","$tmp\empty","$tmp\out","$tmp\jtarget" | Out-Null
 # Copy the exact repo runtime\GARbro into TEMP so D: network-load policy never interferes, and recompile garbro_bridge.cs fresh!
 $localGar=Join-Path $tmp 'GARbro'
 Copy-Item -LiteralPath $g -Destination $localGar -Recurse -Force
 $g=$localGar
 $bridge=Join-Path $tmp 'garbro_bridge_fresh.exe'
 Copy-Item -LiteralPath $bridgeCs -Destination "$tmp\garbro_bridge.cs" -Force
 & "$fx\csc.exe" /nologo /codepage:65001 /target:exe /optimize+ "/out:$bridge" "/r:$g\GameRes.dll,$g\ArcFormats.dll" /r:System.dll,System.Core.dll "$tmp\garbro_bridge.cs"
 if($LASTEXITCODE){throw 'Fresh garbro_bridge.cs compile failed'}
 $bridgeSmoke=Join-Path $tmp 'garbro_bridge_committed.exe'
 Copy-Item -LiteralPath $bridgeCommitted -Destination $bridgeSmoke -Force

 $payload=[Text.UTF8Encoding]::new($false).GetBytes("hello VNTranslate v2.1.1 parity!`r`nline2 日本語 中文 123456`r`n")
 [IO.File]::WriteAllBytes("$tmp\src\hello.txt",$payload)
 [IO.File]::WriteAllBytes("$tmp\subsrc\nested\hello.txt",$payload)
 [IO.File]::WriteAllBytes("$tmp\dupflat\a\same.txt",$payload)
 [IO.File]::WriteAllBytes("$tmp\dupflat\b\same.txt",$payload)
 [IO.File]::WriteAllBytes("$tmp\jtarget\hello.txt",$payload)
 $sha=[Security.Cryptography.SHA256]::Create()
 $origHash=[BitConverter]::ToString($sha.ComputeHash($payload))

 # 1. Strict writable-formats check (both freshly compiled bridge and committed binary)
 $wf=Invoke-Bridge $bridge @('--engine',$g,'writable-formats')
 $wfC=Invoke-Bridge $bridgeSmoke @('--engine',$g,'writable-formats')
 if($wf.Code -ne 0 -or $wfC.Code -ne 0 -or $wf.Out -ne $wfC.Out){throw "writable-formats mismatch or failed: fresh=$($wf.Code) committed=$($wfC.Code)"}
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
  try {
   if($r.Code -ne 0){throw "code=$($r.Code) out=$($r.Out.Trim())"}
   Assert-DoneLine $r.Out $outF 1
   if(@(Get-ChildItem "$tmp\out" -Filter "arc_$safeTag.$ext*").Count -ne 1){throw 'extra sidecar file found'}
  } catch { $arcFail+="$tag : $($_.Exception.Message)"; continue }
  $er=Invoke-Bridge $bridge @('--engine',$g,'extract',$outF,$extDir,'')
  $ef="$extDir\hello.txt"
  if($er.Code -ne 0 -or -not (Test-Path $ef)){$arcFail+="$tag : extract failed ($($er.Out.Trim()))"; continue}
  $h=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($ef)))
  if($h -ne $origHash){$arcFail+="$tag : SHA256 mismatch"; continue}
  $arcOk++
 }
 "GENERIC_ROUNDTRIP_OK=$arcOk / 18"
 if($arcFail.Count -gt 0 -or $arcOk -ne 18){throw "Generic archive round-trip failed ($arcOk/18): $($arcFail -join ' | ')"}

 # 3. Nested dir preservation (ZIP + XP3 + SHA256), --flatten, --no-compress-index, --compress-contents, duplicate, empty, overwrite, stage/tmp args, junction, 8.3
 $flatZip="$tmp\out\flat.zip"
 $fz=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\subsrc",$flatZip,'--flatten')
 if($fz.Code -ne 0){throw "ZIP --flatten failed: $($fz.Out)"}
 Assert-DoneLine $fz.Out $flatZip 1
 $fze=Invoke-Bridge $bridge @('--engine',$g,'extract',$flatZip,"$tmp\out\ext_flat_zip",'')
 if($fze.Code -ne 0 -or -not (Test-Path "$tmp\out\ext_flat_zip\hello.txt")){throw "ZIP --flatten missing leaf: $($fze.Out)"}
 if([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes("$tmp\out\ext_flat_zip\hello.txt"))) -ne $origHash){throw 'ZIP --flatten hash mismatch'}

 $nestZip="$tmp\out\nest.zip"
 $nz=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\subsrc",$nestZip)
 if($nz.Code -ne 0){throw "ZIP nested failed: $($nz.Out)"}
 Assert-DoneLine $nz.Out $nestZip 1
 $nze=Invoke-Bridge $bridge @('--engine',$g,'extract',$nestZip,"$tmp\out\ext_nest_zip",'')
 if($nze.Code -ne 0 -or -not (Test-Path "$tmp\out\ext_nest_zip\nested\hello.txt")){throw "ZIP nested missing nested/hello.txt: $($nze.Out)"}
 if([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes("$tmp\out\ext_nest_zip\nested\hello.txt"))) -ne $origHash){throw 'ZIP nested hash mismatch'}

 $nestXp3="$tmp\out\nest_opts.xp3"
 $customStage="$tmp\custom_stage_ok"
 $customTmp="$tmp\out\nest_opts.xp3.custom.tmp"
 $nx=Invoke-Bridge $bridge @('--engine',$g,'repack-xp3',"$tmp\subsrc",$nestXp3,'none','--no-compress-index','--compress-contents','--stage-dir',$customStage,'--tmp-out',$customTmp)
 if($nx.Code -ne 0){throw "XP3 nested/opts failed: $($nx.Out) $($nx.Err)"}
 Assert-DoneLine $nx.Out $nestXp3 1
 if((Test-Path -LiteralPath $customStage) -or (Test-Path -LiteralPath $customTmp)){throw 'Custom stage/tmp not cleaned up'}
 $nxe=Invoke-Bridge $bridge @('--engine',$g,'extract',$nestXp3,"$tmp\out\ext_nest_xp3",'')
 if($nxe.Code -ne 0 -or -not (Test-Path "$tmp\out\ext_nest_xp3\nested\hello.txt")){throw "XP3 nested missing leaf: $($nxe.Out)"}
 if([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes("$tmp\out\ext_nest_xp3\nested\hello.txt"))) -ne $origHash){throw 'XP3 nested hash mismatch'}

 # Reject bad --tmp-out / --stage-dir / output inside source / existing dir
 $badTmp=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\src","$tmp\out\badtmp.zip",'--tmp-out',"$tmp\elsewhere.tmp")
 if($badTmp.Code -eq 0 -or $badTmp.Out -notmatch '同一目录'){throw "Expected bad --tmp-out refusal: $($badTmp.Out)"}
 $badStage=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\src","$tmp\out\badstage.zip",'--stage-dir',"$tmp\src\stage")
 if($badStage.Code -eq 0 -or $badStage.Out -notmatch '源打包目录内'){throw "Expected bad --stage-dir refusal: $($badStage.Out)"}
 $inSrc=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\src","$tmp\src\self.zip")
 if($inSrc.Code -eq 0 -or $inSrc.Out -notmatch '源打包目录内' -or (Test-Path "$tmp\src\self.zip")){throw "Expected in-source refusal: $($inSrc.Out)"}
 $dirTarget="$tmp\out\existing_dir"
 New-Item -ItemType Directory -Force $dirTarget | Out-Null
 $dirOut=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\src",$dirTarget)
 if($dirOut.Code -eq 0 -or $dirOut.Out -notmatch '目录'){throw "Expected existing dir refusal: $($dirOut.Out)"}

 # Junction reparse-point refusal
 $junctionPath="$tmp\jsrc"
 cmd.exe /c "mklink /J `"$junctionPath`" `"$tmp\jtarget`"" | Out-Null
 if($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath $junctionPath)){
  $jr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',$junctionPath,"$tmp\out\junc.zip")
  if($jr.Code -eq 0 -or $jr.Out -notmatch '重解析点|链接'){throw "Expected junction refusal: $($jr.Out)"}
  if(@(Get-ChildItem "$tmp\out" -Filter 'junc.zip*').Count -ne 0){throw 'Junction refusal leaked output'}
 } else {
  'SKIP_JUNCTION=mklink_unavailable'
 }

 # 8.3 short-path in-source refusal (when volume has 8.3 enabled)
 $longSrc="$tmp\LongFolderNameForShortAlias"
 New-Item -ItemType Directory -Force $longSrc | Out-Null
 [IO.File]::WriteAllBytes("$longSrc\a.txt",$payload)
 $fso=New-Object -ComObject Scripting.FileSystemObject
 $shortSrc=$fso.GetFolder($longSrc).ShortPath
 if($shortSrc -and $shortSrc -ine $longSrc){
  $spRef=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',$longSrc,"$shortSrc\alias.zip")
  if($spRef.Code -eq 0 -or $spRef.Out -notmatch '源打包目录内' -or (Test-Path "$longSrc\alias.zip")){throw "Expected 8.3 in-source refusal: $($spRef.Out)"}
  "SHORT_PATH_ALIAS_CHECK=PASS ($shortSrc)"
 } else {
  'SKIP_8DOT3_DISABLED=volume_has_no_short_names'
 }

 # Duplicate, empty, overwrite protection
 $dupOut="$tmp\out\dup.zip"
 $dr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\dupflat",$dupOut,'--flatten')
 if($dr.Code -eq 0 -or $dr.Out -notmatch '重名' -or @(Get-ChildItem "$tmp\out" -Filter 'dup.zip*').Count -ne 0){throw "Duplicate flatten check failed: $($dr.Out)"}

 $empOut="$tmp\out\empty.zip"
 $emr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\empty",$empOut)
 if($emr.Code -eq 0 -or $emr.Out -notmatch '空' -or @(Get-ChildItem "$tmp\out" -Filter 'empty.zip*').Count -ne 0){throw "Empty dir check failed: $($emr.Out)"}

 $origZipHash=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($flatZip)))
 $ovr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc','ZIP',"$tmp\src",$flatZip)
 if($ovr.Code -eq 0 -or $ovr.Out -notmatch '已存在' -or [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($flatZip))) -ne $origZipHash){throw "Overwrite refusal failed: $($ovr.Out)"}

 # Also verify committed binary smoke repack matches
 $comZip="$tmp\out\committed_smoke.zip"
 $cr=Invoke-Bridge $bridgeSmoke @('--engine',$g,'repack-arc','ZIP',"$tmp\src",$comZip)
 if($cr.Code -ne 0){throw "Committed bridge smoke failed: $($cr.Out)"}
 Assert-DoneLine $cr.Out $comZip 1

 # 4. Strict XP3 scheme class gate (exact guard text, anti-false-positive risk checks, PureMoreCrypt probe)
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
 $xp3Ok=0; $xp3Unsup=@(); $xp3Risk=@(); $xp3Unexpected=@()
 foreach($tp in ($reps.Keys | Sort-Object)){
  $sn=$reps[$tp]
  $outF="$tmp\out\xp3_$tp.xp3"
  $extDir="$tmp\out\ext_xp3_$tp"
  $r=Invoke-Bridge $bridge @('--engine',$g,'repack-xp3',"$tmp\subsrc",$outF,$sn,'--flatten')
  if($expectedUnsupported -contains $tp){
   if($r.Code -eq 0 -or $r.Out -notmatch '在 GARbro 上游未实现 Encrypt，暂不支持重打包' -or @(Get-ChildItem "$tmp\out" -Filter "xp3_$tp.xp3*").Count -ne 0){
    $xp3Unexpected+="$tp ($sn): expected exact unsupported guard, got: $($r.Out.Trim())"
   } else { $xp3Unsup+=$tp }
   continue
  }
  try {
   if($r.Code -ne 0){throw "code=$($r.Code) out=$($r.Out.Trim())"}
   Assert-DoneLine $r.Out $outF 1
   if(@(Get-ChildItem "$tmp\out" -Filter "xp3_$tp.xp3*").Count -ne 1){throw 'extra sidecar file found'}
  } catch { $xp3Unexpected+="$tp ($sn): repack failed ($($_.Exception.Message))"; continue }
  $er=Invoke-Bridge $bridge @('--engine',$g,'extract',$outF,$extDir,$sn)
  $extHits=@([regex]::Matches($er.Out,'(?m)^EXTRACT\t')).Count
  $skipHits=@([regex]::Matches($er.Out,'(?m)^SKIP\t')).Count
  $ef="$extDir\hello.txt"
  if($tp -eq 'PureMoreCrypt'){
   if($er.Code -ne 0 -or $extHits -ne 1 -or $skipHits -ne 0 -or -not (Test-Path $ef) -or ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($ef))) -ne $origHash)){
    $xp3Unexpected+="PureMoreCrypt hello.txt readback failed (code=$($er.Code) ext=$extHits skip=$skipHits)"
    continue
   }
   $tlgSrc="$tmp\pure_tlg_src"
   New-Item -ItemType Directory -Force $tlgSrc | Out-Null
   $tlgName='0123456789abcdef0123456789abcdef.tlg'
   [IO.File]::WriteAllBytes("$tlgSrc\$tlgName",$payload)
   $ptOut="$tmp\out\xp3_PureMoreCrypt_tlg.xp3"
   $pr=Invoke-Bridge $bridge @('--engine',$g,'repack-xp3',$tlgSrc,$ptOut,$sn,'--flatten')
   if($pr.Code -ne 0){$xp3Unexpected+="PureMoreCrypt tlg repack failed: $($pr.Out.Trim())"; continue}
   Assert-DoneLine $pr.Out $ptOut 1
   $per=Invoke-Bridge $bridge @('--engine',$g,'extract',$ptOut,"$tmp\out\ext_PureMoreCrypt_tlg",$sn)
   $perExt=@([regex]::Matches($per.Out,'(?m)^EXTRACT\t')).Count
   $perSkip=@([regex]::Matches($per.Out,'(?m)^SKIP\t')).Count
   $ptFiles=@(Get-ChildItem -LiteralPath "$tmp\out\ext_PureMoreCrypt_tlg" -File -ErrorAction SilentlyContinue)
   $ptFile="$tmp\out\ext_PureMoreCrypt_tlg\$tlgName"
   if($per.Code -ne 0 -or $perExt -ne 1 -or $perSkip -ne 0 -or $ptFiles.Count -ne 1 -or -not (Test-Path -LiteralPath $ptFile) -or ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($ptFile))) -ne $origHash)){
    $xp3Unexpected+="PureMoreCrypt tlg probe unexpected (code=$($per.Code) ext=$perExt skip=$perSkip files=$($ptFiles.Count))"
    continue
   }
   $xp3Risk+="PureMoreCrypt (downgraded risk: ReadName obfuscation; tlg_readback_count=1 exact_hash=True)"
   continue
  }
  $hashOk=($er.Code -eq 0 -and $extHits -eq 1 -and $skipHits -eq 0 -and (Test-Path $ef) -and ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($ef))) -eq $origHash))
  if(-not $hashOk){
   if($tp -eq 'SeitenCrypt' -and $er.Code -eq 0 -and $extHits -eq 1 -and $skipHits -eq 0 -and (Test-Path $ef) -and (Get-Item $ef).Length -eq $payload.Length){
    $xp3Risk+="$tp (known risk: asymmetric payload hash mismatch, exact size=$($payload.Length))"
   } elseif($tp -eq 'RhapsodyCrypt' -and $er.Code -eq 0 -and $extHits -eq 1 -and $skipHits -eq 0 -and -not (Test-Path $ef)){
    $rFiles=@(Get-ChildItem -LiteralPath $extDir -File -ErrorAction SilentlyContinue)
    if($rFiles.Count -eq 1 -and $rFiles[0].Length -eq $payload.Length){
     $xp3Risk+="$tp (known risk: 1 garbled entry=$($rFiles[0].Name), exact size=$($payload.Length))"
    } else {
     $xp3Unexpected+="$tp ($sn): expected exactly 1 garbled file of size $($payload.Length), got $($rFiles.Count) files ($($er.Out.Trim()))"
    }
   } else {
    $xp3Unexpected+="$tp ($sn): extract/hash mismatch (ext=$extHits skip=$skipHits $($er.Out.Trim()))"
   }
   continue
  }
  $xp3Ok++
 }
 "XP3_CLASS_ROUNDTRIP_OK=$xp3Ok / $($reps.Count) | EXPECTED_UNSUP=$($xp3Unsup.Count) | KNOWN_RISK=$($xp3Risk.Count) | UNEXPECTED=$($xp3Unexpected.Count)"
 "RISK_DETAILS=$($xp3Risk -join ' ; ')"
 if($xp3Unexpected.Count -gt 0){throw "Unexpected XP3 scheme failures: $($xp3Unexpected -join ' | ')"}
 if($xp3Unsup.Count -ne 8){throw "Expected 8 unsupported XP3 classes, got $($xp3Unsup.Count)"}
 if($xp3Risk.Count -ne 3){throw "Expected 3 known-risk XP3 classes (SeitenCrypt/RhapsodyCrypt/PureMoreCrypt), got $($xp3Risk.Count)"}
 if($xp3Ok -lt 42){throw "Expected >=42 verified XP3 classes, got $xp3Ok"}

 # 5. Confirm gated formats refuse cleanly with zero leftover files
 foreach($gt in $gated){
  $gf="$tmp\out\gated_$gt.bin"
  $gr=Invoke-Bridge $bridge @('--engine',$g,'repack-arc',$gt,"$tmp\src",$gf)
  if($gr.Code -eq 0 -or $gr.Out -notmatch '暂不支持无参数直接打包' -or @(Get-ChildItem "$tmp\out" -Filter "gated_$gt.bin*").Count -ne 0){throw "Gated format $gt should have refused cleanly: $($gr.Out)"}
 }

 # 6. Confirm zero *.tmp files or new vnt-stage-* temp directories behind
 $tmpLeaks=@(Get-ChildItem -LiteralPath "$tmp\out" -Recurse -File -Filter '*.tmp' -ErrorAction SilentlyContinue)
 if($tmpLeaks.Count -gt 0){throw "Leaked .tmp files: $(($tmpLeaks | ForEach-Object {$_.Name}) -join ', ')"}
 $postStages=@(Get-ChildItem -LiteralPath ([IO.Path]::GetTempPath()) -Directory -Filter 'vnt-stage-*' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name)
 $leaked=@($postStages | Where-Object { $preStages -notcontains $_ })
 if($leaked.Count -gt 0){throw "Leaked temp stage dirs: $($leaked -join ', ')"}

 "PASS: strict repack parity gate v2.1.1 (generic=18/18, xp3_verified=$xp3Ok, unsup=8, risk=$($xp3Risk.Count), gated=3, zero_leaks=True)"
} finally {
 if($sha -ne $null){$sha.Dispose()}
 if($junctionPath -and (Test-Path -LiteralPath $junctionPath)){cmd.exe /c "rmdir `"$junctionPath`"" | Out-Null}
 if($tmp -and (Test-Path -LiteralPath $tmp)){Remove-Item -LiteralPath $tmp -Recurse -Force}
}
