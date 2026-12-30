param(
 [Parameter(Mandatory)][string]$VnExe,
 [Parameter(Mandatory)][string]$OriginalTree,
 [Parameter(Mandatory)][string]$Stage
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Stage).Path
$source=(Resolve-Path -LiteralPath $OriginalTree).Path
if(($root+'\').StartsWith($source.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Use a separate private staging directory'}
if((Get-Item -LiteralPath $source).Attributes -band [IO.FileAttributes]::ReparsePoint -or (Get-ChildItem -LiteralPath $source -Force -Recurse -Attributes ReparsePoint)){throw 'Unexpected link'}
foreach($name in 'combined','patch5.xp3','readback','report.json'){
 if(Test-Path -LiteralPath (Join-Path $root $name)){throw 'Stage already used'}
}
$counts=Get-Content "$root\counts.json" -Raw -Encoding utf8|ConvertFrom-Json
if($counts.counts.pending -ne 0 -or (Get-FileHash "$root\mainline.vnpatch").Hash -ne $counts.patchSHA256){throw 'Input not reviewed or hash mismatch'}
$tree=Join-Path $root 'combined'
Copy-Item -LiteralPath $source -Destination $tree -Recurse
function Get-ScriptTreeHash([string]$path){
 $list=@(Get-ChildItem -LiteralPath $path -File -Recurse -Force|Sort-Object FullName|ForEach-Object {$_.FullName.Substring($path.Length)+' '+(Get-FileHash -LiteralPath $_.FullName).Hash})
 if(!$list.Count){throw 'Empty source'}
 $s=[Security.Cryptography.SHA256]::Create()
 try{return [pscustomobject]@{count=$list.Count;sha256=[BitConverter]::ToString($s.ComputeHash([Text.Encoding]::UTF8.GetBytes(($list -join '|')))).Replace('-','')}}finally{$s.Dispose()}
}
$before=Get-ScriptTreeHash $tree
& "$PSScriptRoot\verify-mainline.ps1" -VnExe $VnExe -Stage $root
$after=Get-ScriptTreeHash $tree
if($before.sha256 -ne $after.sha256 -or $before.count -ne $after.count){throw 'Rollback failed'}
& "$PSScriptRoot\test-patch-fonts.ps1" -Patch "$root\mainline.vnpatch" -Report "$root\fonts.json"
$fonts=Get-Content "$root\fonts.json" -Raw -Encoding utf8|ConvertFrom-Json
@{counts=$counts.counts;patchSHA256=$counts.patchSHA256;xp3SHA256=(Get-FileHash "$root\patch5.xp3").Hash;before=$before;after=$after;runtimeTested=$false;installedFontCoverage=$fonts.fonts|Select-Object family,missing}|ConvertTo-Json -Depth 6|Set-Content "$root\report.json" -Encoding UTF8
