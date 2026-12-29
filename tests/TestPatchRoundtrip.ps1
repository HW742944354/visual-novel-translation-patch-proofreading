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
