$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$run=$assembly.GetType('Offline').GetMethod('Run')
foreach($mode in 3,4){
 $source=if($mode -eq 3){'Good morning, how are you today?'}else{'今日はいい天気ですね。'}
 $result=$run.Invoke($null,@($mode,$source,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
 if($result -notmatch '[一-龥]' -or $result -match '<unk>'){throw 'invalid result'}
 "PASS $mode $result"
}
