param([Parameter(Mandatory)][string]$VnExe,[Parameter(Mandatory)][string]$Stage,[switch]$FlatXp3)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Web.Extensions
$asm=[Reflection.Assembly]::LoadFrom($VnExe)
$app=$asm.GetType('App')
$json=New-Object System.Web.Script.Serialization.JavaScriptSerializer
$json.MaxJsonLength=[int]::MaxValue
$items=$json.Deserialize([IO.File]::ReadAllText("$Stage\mainline.vnpatch"),[Collections.Generic.List[PatchFile]])
$install=$app.GetMethod('Install',[Reflection.BindingFlags]'Static,NonPublic')
$tree="$Stage\combined"
$install.Invoke($null,@($tree,$items,$false))
try{
 $packArgs=@('pack',$tree,"$Stage\patch5.xp3")
 if($FlatXp3){$packArgs+='--flat'}
 & py.exe -3.12 -I -B "$PSScriptRoot\xp3.py" @packArgs
 if($LASTEXITCODE){throw 'Packing failed'}
 & py.exe -3.12 -I -B "$PSScriptRoot\xp3.py" extract "$Stage\patch5.xp3" "$Stage\readback" --legacy cp932
 if($LASTEXITCODE){throw 'Readback failed'}
 $count=@(Get-ChildItem "$Stage\readback\scenario" -Recurse -File -Filter '*.ks').Count
 if($count -ne $items.Count){throw 'Readback count mismatch'}
 $verified=0
 foreach($item in $items){
  $a=(Get-FileHash -LiteralPath (Join-Path $tree $item.Name)).Hash
  $rbRel=if($FlatXp3){Join-Path 'scenario' ([IO.Path]::GetFileName($item.Name))}else{$item.Name}
  $b=(Get-FileHash -LiteralPath (Join-Path "$Stage\readback" $rbRel)).Hash
  if($a -ne $b){throw 'Translated file digest mismatch'}
  $lines=[IO.File]::ReadAllLines((Join-Path "$Stage\readback" $rbRel),[Text.UTF8Encoding]::new($false,$true))
  foreach($pair in $item.Lines.GetEnumerator()){
   $coords=$pair.Key.Substring($item.Name.Length+1).Split('.')
   $i=[int]$coords[0]-1
   $j=[int]$coords[1]
   if($i -lt 0 -or $i -ge $lines.Length -or $j -lt 0){throw 'Bad coordinates'}
   $parts=[Extraction]::SplitKagParts($lines[$i])
   if($j -ge $parts.Length -or !$parts[$j].Trim().Equals($pair.Value.Trim())){throw 'Translation readback mismatch'}
   $verified++
  }
 }
 Write-Output "Verified translated locations: $verified"
}finally{$install.Invoke($null,@($tree,$items,$true))}
