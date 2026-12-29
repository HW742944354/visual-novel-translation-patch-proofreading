param([Parameter(Mandatory=$true)][string]$Sdk)
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP ('vn-engine-'+[Guid]::NewGuid().ToString('N'))
$python=Join-Path $Sdk 'lib\py3-windows-x86_64\python.exe'
$main=Join-Path $Sdk 'renpy.py'
$game=Join-Path $root 'game'
New-Item $game -ItemType Directory -Force | Out-Null
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$app=$asm.GetType('App')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
[IO.File]::WriteAllText("$game\vntranslate_bridge.rpy",$app.GetProperty('Bridge',$flags).GetValue($null))
@"
define config.name = "VNT sample"
define config.save_directory = None
init python:
    def probe(what, **kwargs):
        import os
        with open(os.path.join(config.gamedir, "actual.txt"), "w", encoding="utf-8") as f:
            f.write(what)
        renpy.quit()
label main_menu:
    return
label start:
    probe "Good morning."
    menu:
        "Hello.":
            return
"@|Set-Content "$game\story.rpy" -Encoding UTF8

function Invoke-VNEngine([string]$task){
 $p=Start-Process $python -ArgumentList ('"'+$main+'" "'+$root+'" '+$task) -WorkingDirectory $Sdk -PassThru -WindowStyle Hidden
 if(!$p.WaitForExit(25000)){$p.Kill();throw "Timeout $root"}
 if($p.ExitCode){throw "RenPy failed $root"}
 $items=Get-Content "$game\vntranslate_lines.vnt" -Raw -Encoding UTF8|ConvertFrom-Json
 if('Good morning.' -notin $items.Text -or 'Hello.' -notin $items.Text){throw "Extraction failed $root"}
}
Invoke-VNEngine 'compile'
Move-Item -LiteralPath "$game\story.rpy" -Destination $root
Move-Item -LiteralPath "$game\vntranslate_lines.vnt" -Destination $root
Invoke-VNEngine 'lint'
$archiver=Join-Path $Sdk 'launcher\game\archiver.rpy'
@"
import sys, textwrap
src=open(sys.argv[1], encoding='utf-8-sig').read().split('init python in archiver:', 1)[1]
_dict=dict
_list=list
exec(textwrap.dedent(src))
a=Archive(sys.argv[2])
a.add('story.rpyc',sys.argv[3])
a.close()
"@ | Set-Content "$root\archive.py" -Encoding UTF8
& $python "$root\archive.py" $archiver "$game\archive.rpa" "$game\story.rpyc"
if($LASTEXITCODE){throw "archive failed $root"}
Move-Item -LiteralPath "$game\story.rpyc" -Destination $root
Move-Item -LiteralPath "$game\vntranslate_lines.vnt" -Destination "$root\compiled.vnt"
Invoke-VNEngine 'lint'
$source=[Extraction]::Scan($root)
$project=[Extraction]::Scan($root)
($project.Rows|Where-Object Text -eq 'Good morning.').Target='早上好。'
$map=$app.GetMethod('MakeMap',$flags).Invoke($null,@($project,$source))
$map|ConvertTo-Json|Set-Content "$game\vntranslate_map.json" -Encoding UTF8
$env:SDL_AUDIODRIVER='dummy'
$env:RENPY_SKIP_MAIN_MENU='1'
Invoke-VNEngine 'run'
if((Get-Content "$game\actual.txt" -Raw -Encoding UTF8) -ne '早上好。'){throw "Replacement failed $root"}
"PASS: source, compiled, archived, in-engine translation $root"
