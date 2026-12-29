param([Parameter(Mandatory=$true)][string]$Library)
$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$types=@{
 'RenPy'=@('Everlasting Summer','Chasing Tails -A Promise in the Snow-')
 'Unity'=@('Aokana','Aokana - EXTRA2','Aokana Extra1','FoxHimeZero')
 'PCK'=@('CLANNAD','Summer Pockets','Harmonia','planetarian HD')
 'NPK'=@('YOU and ME and HER - A Love Story')
 'ARC'=@('Arcana Alchemia')
}
$rows=foreach($dir in Get-ChildItem -LiteralPath $Library -Directory){
 $type=$null
 foreach($k in $types.Keys){if($types[$k] -contains $dir.Name){$type=$k}}
 $marks=0
 if(Get-ChildItem -LiteralPath $dir.FullName -File -Filter '*.xp3'){
  $type='XP3'
  $stats=py -3.12 -I "$PSScriptRoot\..\scripts\xp3.py" inspect $dir.FullName|ConvertFrom-Json
  if($LASTEXITCODE){throw 'XP3 inventory failed'}
  $marks=if($stats.markers -or $stats.protected){'flags'}elseif($stats.failed){'unknown'}else{'unmarked'}
 }
 if(!$type){continue}
 $model=[Extraction]::Scan($dir.FullName)
 [pscustomobject]@{Format=$type; XP3Status=if($type -eq 'XP3'){$marks}else{'n/a'};DirectRows=$model.Rows.Count;Errors=$model.Errors.Count}
}
$rows |Group-Object Format,XP3Status,DirectRows,Errors|Select-Object Count,Name
