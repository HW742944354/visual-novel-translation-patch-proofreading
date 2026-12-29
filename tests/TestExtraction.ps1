$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
[void][Reflection.Assembly]::LoadFrom((Resolve-Path dist\VNTranslate.exe).Path)
$root=Join-Path ([IO.Path]::GetTempPath()) ("VN samples "+[Guid]::NewGuid())
function Write-Sample([string]$name,[string]$data){
 $path=Join-Path $root $name
 [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))|Out-Null
 [IO.File]::WriteAllText($path,$data)
}
Write-Sample 'novel/game/story/start.rpy' "label start:`n    e happy ""こんにちは""`n    ""旁白""`n    menu:`n        ""出発"" if ok:`n    play music ""skip.ogg"""
Write-Sample 'novel/game/tl/en/start.rpy' '"ignore"'
Write-Sample 'novel/game/saves/test.rpy' '"ignore"'
$r=[Extraction]::Scan("$root\novel")
if($r.Engine -ne "Ren'Py" -or $r.Rows.Count -ne 3 -or $r.Rows[2].Role -ne '选项' -or $r.Rows[0].Text -ne 'こんにちは'){throw ($r | ConvertTo-Json -Depth 6)}
foreach($version in 'MV','MZ'){
 $base=if($version -eq 'MV'){'MV/www'}else{'MZ'}
 $js=if($version -eq 'MV'){'rpg_core'}else{'rmmz_core'}
 Write-Sample "$base/js/$js.js" ''
 Write-Sample "$base/data/Map001.json" '{"events":[null,{"pages":[{"list":[{"code":101,"parameters":["",0,0,2,"澪"]},{"code":401,"parameters":["\\C[2]雨"]},{"code":102,"parameters":[["はい","いいえ"],0]},{"code":355,"parameters":["ignore"]}]}]}]}'
 Write-Sample "$base/data/Troops.json" '[{"list":[{"code":405,"parameters":["scroll"]}]}]'
 Write-Sample "$base/data/CommonEvents.json" '[{"list":[{"code":401,"parameters":["hello"]}]}]'
 Write-Sample "$base/data/Map002.json" '{"bad":'
 Write-Sample "$base/data/Actors.json" '{"key":"ignore"}'
 $r=[Extraction]::Scan("$root\$version")
 if($r.Engine -ne "RPG Maker $version" -or $r.Rows.Count -ne 5 -or $r.Errors.Count -ne 1 -or ($r.Rows|Where-Object Role -eq '澪').Text -ne '\C[2]雨'){throw ($r|ConvertTo-Json -Depth 6)}
}
Write-Sample 'ks/data/scenario/intro.ks' "#樱`n你好[p]`n[iscript]`nignore`n[endscript]"
$ks=[Extraction]::Scan("$root\ks")
if($ks.Rows.Count -ne 1 -or $ks.Rows[0].Text -ne '你好'){throw 'KS failed'}
Write-Sample 'dialog.csv' '"one,two","a""b"'
Write-Sample 'dialog.json' '{"a":[1,"二"],"b":false}'
Write-Sample 'dialog.txt' "雨`n`n駅"
$r=New-Object Extraction
foreach($ext in 'csv','json','txt'){$r.Read("$root\dialog.$ext",$ext,$false)}
if($r.Rows.Count -ne 5 -or $r.Rows[0].Text -ne 'one,two' -or $r.Rows[2].Location -ne 'json#/a/1'){throw ($r|ConvertTo-Json -Depth 6)}
Write-Sample 'rules/project.json' '{"Name":"Custom","Marker":"dialog.txt","Files":["dialog.txt"]}'
$adapted=[AdapterCatalog]::Scan($root,"$root\rules")
if($adapted.Rows.Count -ne 2){throw 'Custom adapter failed'}
Write-Sample 'invalid/project.json' '{"Name":"Custom","Marker":"dialog.txt","Files":["../dialog.txt"]}'
$invalid=[AdapterCatalog]::Scan($root,"$root\invalid")
if($invalid.Errors.Count -ne 1 -or $invalid.Rows.Count -ne 0){throw 'Unexpected file access'}
Write-Sample 'xp/data.xp3' ''
Write-Sample 'xp/plugin/KAGParserEx.dll' ''
if([Extraction]::Scan("$root\xp").Engine -notlike '*XP3*'){throw 'XP3 detection'}
'PASS: XP3, adapters, RenPy, MV, MZ, TXT, CSV, JSON, malformed file isolation'
