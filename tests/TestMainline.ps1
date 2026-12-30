$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$root=Join-Path $env:TEMP ('vn-chapters-'+[guid]::NewGuid())
$game=New-Item -ItemType Directory -Path "$root\game"
@"
import scripts.xp3 as x,sys
d=x.Path(sys.argv[1])
s='\u4eca\u5929\u5929\u6c14\u771f\u597d\u3002[p]'.encode('utf-8')
names=['prologue','chapter1','chapter2','chapter3','chapter4','chapter5m','chapter5w','chapter5w_en','chapter1_en']
x.pack([('scenario/'+n+'/sample.ks',s) for n in names],d/'data.xp3')
x.pack([('scenario/side_chapter_winter.ks',s)],d/'append_animate.xp3')
"@ |py.exe -3.12 -B - $game.FullName
if($LASTEXITCODE){throw 'Fixture failed'}
$prev="$root\previous"
& .\scripts\build-offline-patch.ps1 -VnExe "$PWD\dist\VNTranslate.exe" -Xp3Paths @("$game\data.xp3","$game\append_animate.xp3") -Legacy cp932 -Route zh-ja -IncludePrefix 'scenario/prologue/' -WorkDir "$prev\work" -OutPatch "$prev\tricolour-prologue-ja.vnpatch" -OutXp3 "$prev\patch5.xp3" -OutReport "$prev\report.json"
& .\scripts\build-mainline.ps1 -GameDir $game.FullName -PrologueDir $prev -OutputDir "$root\result" -Workers 4 -Threads 1
$r=Get-Content "$root\result\release\report.json" -Raw|ConvertFrom-Json
if($r.totals.selected -ne 8 -or $r.totals.translated -ne 8 -or !$r.rollback.verified -or $r.files -ne 8 -or $r.rollback.before -ne $r.rollback.after){throw 'Invalid merge or rollback'}
'PASS mainline: 8 scopes, 2 English folders excluded, 4 workers, readback and rollback'
