$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
# Load retry-flash helper functions strictly offline (never calls API or reads secrets)
. .\scripts\retry-flash.ps1 -VnExe 'unused' -PrivateDirectory 'unused' -MaxUnique 1 -LoadHelpersOnly

function Expect-Fail([string]$name,[scriptblock]$block){
 $failed=$false
 try{& $block}catch{$failed=$true}
 if(!$failed){throw "Expected failure: $name"}
 "PASS reject $name"
}

$batch=[string[]]@('lineA','lineB','lineC')
# 1. Key-out-of-order alignment must map strictly by numeric key
$shuffled=@{'12'='tgtC';'10'='tgtA';'11'='tgtB'}
$out=Resolve-RetryBatch $batch 10 $shuffled
if($out.Count -ne 3 -or $out[0].target -cne 'tgtA' -or $out[1].target -cne 'tgtB' -or $out[2].target -cne 'tgtC'){throw 'shuffled alignment wrong'}
'PASS shuffled keys aligned by numeric key'

# 2. Missing key, wrong key, extra key, empty/whitespace/non-string values
Expect-Fail 'missing key' { Resolve-RetryBatch $batch 10 @{'10'='a';'11'='b'} }
Expect-Fail 'wrong key' { Resolve-RetryBatch $batch 10 @{'10'='a';'11'='b';'99'='c'} }
Expect-Fail 'extra key' { Resolve-RetryBatch $batch 10 @{'10'='a';'11'='b';'12'='c';'13'='d'} }
Expect-Fail 'empty target' { Resolve-RetryBatch $batch 10 @{'10'='a';'11'='';'12'='c'} }
Expect-Fail 'whitespace target' { Resolve-RetryBatch $batch 10 @{'10'='a';'11'='   ';'12'='c'} }
Expect-Fail 'non-string target' { Resolve-RetryBatch $batch 10 @{'10'='a';'11'=123;'12'='c'} }
Expect-Fail 'null map' { Resolve-RetryBatch $batch 10 $null }

# 3. Checkpoint resume validation (partial valid, out-of-order, oversize, empty target, missing field)
$cpOk=Test-RetryCheckpoint $batch @(@{source='lineA';target='tgtA'},@{source='lineB';target='tgtB'})
if($cpOk.Count -ne 2 -or $cpOk[1].target -cne 'tgtB'){throw 'valid checkpoint failed'}
'PASS valid partial checkpoint resume'
Expect-Fail 'checkpoint mismatch' { Test-RetryCheckpoint $batch @(@{source='lineB';target='tgtB'}) }
Expect-Fail 'checkpoint oversize' { Test-RetryCheckpoint $batch @(@{source='lineA';target='a'},@{source='lineB';target='b'},@{source='lineC';target='c'},@{source='lineD';target='d'}) }
Expect-Fail 'checkpoint empty target' { Test-RetryCheckpoint $batch @(@{source='lineA';target='  '}) }
Expect-Fail 'checkpoint missing field' { Test-RetryCheckpoint $batch @(@{source='lineA'}) }
'PASS: retry-flash offline alignment & checkpoint audit'
