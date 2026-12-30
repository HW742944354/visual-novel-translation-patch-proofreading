param(
 [Parameter(Mandatory)][string]$VnExe,
 [Parameter(Mandatory)][string[]]$Xp3Paths,
 [ValidateSet('auto','cp932','gbk')][string]$Legacy='auto',
 [Parameter(Mandatory)][ValidateSet('zh-ja','zh-en','en-zh','ja-zh','ja-en','en-ja')][string]$Route,
 [string[]]$IncludePrefix=@(), [string[]]$ExcludeContains=@(),
 [Parameter(Mandatory)][string]$WorkDir, [string]$OutPatch,
 [Parameter(Mandatory)][string]$OutXp3, [Parameter(Mandatory)][string]$OutReport,
 [ValidateRange(1,256)][int]$BatchSize=64, [ValidateRange(0,2147483647)][int]$MaxRows=0,
 [ValidateRange(1,100)][int]$CheckpointEvery=4, [switch]$FlatXp3
)
$ErrorActionPreference='Stop'
$timer=[Diagnostics.Stopwatch]::StartNew()
Add-Type -AssemblyName System.Web.Extensions
$json=New-Object System.Web.Script.Serialization.JavaScriptSerializer
$json.MaxJsonLength=[int]::MaxValue
$utf8=[Text.UTF8Encoding]::new($false)
function Save-JsonFile([string]$path,$value){
 $tmp=$path+'.'+[guid]::NewGuid()+'.tmp'
 [IO.File]::WriteAllText($tmp,$json.Serialize($value),$utf8)
 if([IO.File]::Exists($path)){[IO.File]::Replace($tmp,$path,$path+'.bak')}
 else{[IO.File]::Move($tmp,$path)}
}
function Resolve-LocalPath([string]$path){
 $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($path)
}
$WorkDir=Resolve-LocalPath $WorkDir
$combined=Join-Path $WorkDir 'combined'
$scenario=Join-Path $combined 'scenario'
$checkpoint=Join-Path $WorkDir 'project.vnproj'
$manifest=Join-Path $WorkDir 'inputs.json'
$meta=Join-Path $combined 'scenario-encodings.json'
$xp3=Join-Path $PSScriptRoot 'xp3.py'
$Route=$Route.ToLowerInvariant()
$Legacy=$Legacy.ToLowerInvariant()
$inputs=@(foreach($path in $Xp3Paths){(Resolve-Path -LiteralPath $path).Path})
$hashes=@(foreach($path in $inputs){(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash})
$OutXp3=Resolve-LocalPath $OutXp3
$OutReport=Resolve-LocalPath $OutReport
if($OutPatch){$OutPatch=Resolve-LocalPath $OutPatch}
$outputs=@($OutXp3,$OutReport)
if($OutPatch){$outputs+=$OutPatch}
foreach($path in $outputs){
 if(Test-Path -LiteralPath $path){throw "Output already exists: $path"}
 if($path.StartsWith($combined+'\',[StringComparison]::OrdinalIgnoreCase) -or
    $path -in @($checkpoint,$manifest) -or @($outputs -eq $path).Count -gt 1){throw 'Conflicting output path'}
 [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
}
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $VnExe).Path)
$app=$assembly.GetType('App')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$tokens=$app.GetMethod('Tokens',$flags)
$offline=$assembly.GetType('Offline')
$run=$offline.GetMethod('RunBatchWithStats')
$identity=@{route=$Route;legacy=$Legacy;sha256=$hashes}
$encodings=@{}
if([IO.File]::Exists($checkpoint)){
 $previous=$json.DeserializeObject([IO.File]::ReadAllText($manifest))
 if($previous.route -ne $Route -or $previous.legacy -ne $Legacy -or
    ($previous.sha256 -join ',') -ne ($hashes -join ',')){throw 'Input or route changed. Use a new WorkDir.'}
 $encodings=$json.DeserializeObject([IO.File]::ReadAllText($meta)).encodings
}else{
 if(Test-Path -LiteralPath $combined){throw 'Use a fresh WorkDir or resume with project.vnproj.'}
 [void][IO.Directory]::CreateDirectory($scenario)
 $options=@()
 if($Legacy -ne 'auto'){$options=@('--legacy',$Legacy)}
 for($i=0;$i -lt $inputs.Count;$i++){
  $part=Join-Path $WorkDir "source-$i"
  & py.exe -3.12 -I -B $xp3 extract $inputs[$i] $part @options
  if($LASTEXITCODE){throw "Extraction failed at input $i"}
  $base=Join-Path $part 'scenario'
  foreach($file in [IO.Directory]::EnumerateFiles($base,'*.ks',[IO.SearchOption]::AllDirectories)){
   $dest=Join-Path $scenario $file.Substring($base.Length+1)
   [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
   [IO.File]::Copy($file,$dest,$false)
  }
  $partMeta=Join-Path $part 'scenario-encodings.json'
  if([IO.File]::Exists($partMeta)){
   $map=$json.DeserializeObject([IO.File]::ReadAllText($partMeta))
   if($map.version -ne 1){throw 'Unsupported encoding metadata'}
   foreach($entry in $map.encodings.GetEnumerator()){$encodings.Add($entry.Key,$entry.Value)}
  }
 }
 Save-JsonFile $meta @{version=1;encodings=$encodings}
 Save-JsonFile $manifest $identity
}
if([IO.Directory]::GetFiles($scenario,'*.vn-original',[IO.SearchOption]::AllDirectories).Length){
 throw 'Unfinished installation in combined. Restore before resuming.'
}
$project=$assembly.GetType('Extraction').GetMethod('Scan',[type[]]@([string])).Invoke($null,@([string]$combined))
if($project.Errors.Count){throw "Scan errors: $($project.Errors.Count)"}
if([IO.File]::Exists($checkpoint)){
 $saved=$json.Deserialize([IO.File]::ReadAllText($checkpoint),$project.GetType())
 $byLocation=@{}
 foreach($row in $saved.Rows){$byLocation.Add($row.Location,$row)}
 if($byLocation.Count -ne $project.Rows.Count){throw 'Checkpoint row count mismatch'}
 foreach($row in $project.Rows){
  $old=$byLocation[$row.Location]
  if(!$old -or !$old.Text.Equals($row.Text)){throw 'Checkpoint source mismatch'}
  # A fallback to unchanged source is not proof of successful translation.
  $row.Target=if(!$old.Locked -and $old.Target -ceq $old.Text){$null}else{$old.Target}
  $row.Locked=$old.Locked
  $row.History=$old.History
 }
 $project.Id=$saved.Id
 $project.Terms=$saved.Terms
}
function Test-Selected([string]$location){
 $location=$location.Replace('\','/')
 foreach($exclude in $ExcludeContains){
  if($location.IndexOf($exclude.Replace('\','/'),[StringComparison]::OrdinalIgnoreCase) -ge 0){return $false}
 }
 foreach($prefix in $IncludePrefix){
  $p=$prefix.Replace('\','/')
  if($location.StartsWith($p,[StringComparison]::OrdinalIgnoreCase) -or
     $location.StartsWith('scenario/'+$p,[StringComparison]::OrdinalIgnoreCase)){return $true}
 }
 return !$IncludePrefix.Count
}
function Test-Translation($row,[string]$value){
 if([string]::IsNullOrWhiteSpace($value) -or $value -match '[\r\n\[\]\x00]|^\s*[;*@#]'){return $false}
 if(!$tokens.Invoke($null,@([string]$row.Text)).Equals($tokens.Invoke($null,@([string]$value)))){return $false}
 $name=$row.Location.Split(':')[0].Replace('\','/').Substring('scenario/'.Length)
 $encoding=$encodings[$name]
 if($encoding -in 'gbk','cp932'){
  try{[void][Extraction]::EncodeText($value,$encoding)}catch{return $false}
 }
 return $true
}
$groups=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
$keys=[Collections.Generic.List[string]]::new()
$selected=[Collections.Generic.HashSet[string]]::new()
$errors=@{}
$locked=0
foreach($row in $project.Rows){
 if($MaxRows -and $selected.Count -ge $MaxRows){break}
 if(!(Test-Selected $row.Location)){continue}
 [void]$selected.Add($row.Location)
 if($row.Locked){$locked++;continue}
 if(![string]::IsNullOrWhiteSpace($row.Target)){continue}
 if(!$groups.ContainsKey($row.Text)){
  $groups.Add($row.Text,[Collections.Generic.List[object]]::new())
  $keys.Add($row.Text)
 }
 $groups[$row.Text].Add($row)
}
$sanitized=0
$batches=0
if(![IO.File]::Exists($checkpoint)){Save-JsonFile $checkpoint $project}
try{
 for($i=0;$i -lt $keys.Count;$i+=$BatchSize){
  $chunk=$keys.GetRange($i,[Math]::Min($BatchSize,$keys.Count-$i)).ToArray()
  $items=$run.Invoke($null,@([string]$Route,$chunk,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
  for($j=0;$j -lt $chunk.Length;$j++){
   foreach($row in $groups[$chunk[$j]]){
    $item=$items[$j]
    if($item.Sanitized){$sanitized++}
    $code=$item.Error
    if(!$code -and !(Test-Translation $row $item.Text)){$code='VALIDATION'}
    if($code){$errors[$code]++;$row.Target=$row.Text}
    else{$row.Target=$item.Text}
   }
  }
  $batches++
  if($batches % $CheckpointEvery -eq 0 -and $i+$chunk.Length -lt $keys.Count){
   Save-JsonFile $checkpoint $project
  }
 }
}finally{
 try{Save-JsonFile $checkpoint $project}
 finally{$offline.GetMethod('ReleaseIdle').Invoke($null,$null)}
}
# Preserve pending rows in the checkpoint. Build receives a complete source-aligned project.
$translated=0
foreach($row in $project.Rows){
 if(!$selected.Contains($row.Location) -or [string]::IsNullOrWhiteSpace($row.Target)){$row.Target=$row.Text}
 elseif(!$row.Text.Equals($row.Target)){
  if(Test-Translation $row $row.Target){$translated++}
  else{$errors['VALIDATION']++;$row.Target=$row.Text}
 }
}
$outputHashes=@{}
if($translated){
 $patch=$app.GetMethod('Build',$flags).Invoke($null,@([string]$combined,$project))
 if($OutPatch){
  Save-JsonFile $OutPatch $patch
  $outputHashes.patch=(Get-FileHash -LiteralPath $OutPatch -Algorithm SHA256).Hash
 }
 $install=$app.GetMethod('Install',$flags)
 $install.Invoke($null,@([string]$combined,$patch,$false))
 try{
  $packArgs=@('pack',$combined,$OutXp3)
  if($FlatXp3){$packArgs+='--flat'}
  & py.exe -3.12 -I -B $xp3 @packArgs
  if($LASTEXITCODE){throw 'XP3 pack failed'}
  $outputHashes.xp3=(Get-FileHash -LiteralPath $OutXp3 -Algorithm SHA256).Hash
 }finally{$install.Invoke($null,@([string]$combined,$patch,$true))}
}
$coveragePct=if($selected.Count){[Math]::Round(100.0*$translated/$selected.Count,2)}else{0}
Save-JsonFile $OutReport @{
 sanitized=$sanitized;coveragePct=$coveragePct;checkpointEvery=$CheckpointEvery
 route=$Route;batchSize=$BatchSize;rows=$project.Rows.Count;selected=$selected.Count
 uniqueStrings=$keys.Count;translated=$translated;skipped=($selected.Count-$translated)
 locked=$locked;errors=$errors;elapsedSec=[Math]::Round($timer.Elapsed.TotalSeconds,2)
 inputSha256=$hashes;outputSha256=$outputHashes;flatXp3=[bool]$FlatXp3
}
if(!$translated){Write-Warning 'No changes. Only the report and checkpoint were written.'}
