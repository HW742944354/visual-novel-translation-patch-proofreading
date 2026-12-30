$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$offline=$assembly.GetType('Offline')
$run=$offline.GetMethod('Run')
$stop0=$offline.GetMethod('Stop',[Reflection.BindingFlags]'Static,NonPublic',$null,[Type[]]@(),$null)
$preIds=@(Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -match 'mt_worker' } | ForEach-Object { $_.ProcessId })

# 1. Normal EN->ZH & JA->EN->ZH
foreach($mode in 3,4){
 $source=if($mode -eq 3){'Good morning, how are you today?'}else{'今日はいい天気ですね。'}
 $result=$run.Invoke($null,@($mode,$source,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
 if($result -notmatch '[一-龥]' -or $result -match '<unk>'){throw "invalid result mode=$mode"}
 "PASS mode=$mode $result"
}

# 2. Empty input rejected cleanly with ArgumentException
$emptyFailed=$false
try{$run.Invoke($null,@(3,'   ',[Threading.CancellationToken]::None)).GetAwaiter().GetResult() | Out-Null}
catch{
 $ex=$_.Exception
 while($ex){if($ex -is [ArgumentException]){$emptyFailed=$true;break};$ex=$ex.InnerException}
}
if(!$emptyFailed){throw 'empty input did not throw ArgumentException'}
'PASS empty input rejected'

# 3. Invalid mode rejected cleanly with ArgumentOutOfRangeException
$modeFailed=$false
try{$run.Invoke($null,@(99,'Hello',[Threading.CancellationToken]::None)).GetAwaiter().GetResult() | Out-Null}
catch{
 $ex=$_.Exception
 while($ex){if($ex -is [ArgumentOutOfRangeException]){$modeFailed=$true;break};$ex=$ex.InnerException}
}
if(!$modeFailed){throw 'invalid mode did not throw ArgumentOutOfRangeException'}
'PASS invalid mode rejected'

# 4. Oversized input (>400 tokens) rejected cleanly AND worker recovers on next call
$longText=(('hello ')*500).Trim()
$longFailed=$false
try{$run.Invoke($null,@(3,$longText,[Threading.CancellationToken]::None)).GetAwaiter().GetResult() | Out-Null}
catch{if($_.Exception.Message -match '过长|400'){$longFailed=$true}else{throw "unexpected long error: $($_.Exception.Message)"}}
if(!$longFailed){throw 'long input did not throw'}
$rec=$run.Invoke($null,@(3,'Good afternoon.',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if($rec -notmatch '[一-龥]'){throw 'recovery after long input failed'}
"PASS oversized rejected + recovery ($rec)"

# 5. Pre-canceled token aborts cleanly AND worker still recovers
$cts=New-Object Threading.CancellationTokenSource
$cts.Cancel()
$cancelFailed=$false
try{$run.Invoke($null,@(3,'Hello again.',$cts.Token)).GetAwaiter().GetResult() | Out-Null}
catch{
 $ex=$_.Exception
 while($ex){if($ex -is [OperationCanceledException]){$cancelFailed=$true;break};$ex=$ex.InnerException}
}
if(!$cancelFailed){throw 'canceled call did not throw OperationCanceledException'}
$rec2=$run.Invoke($null,@(3,'See you tomorrow.',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if($rec2 -notmatch '[一-龥]'){throw 'recovery after cancel failed'}
"PASS cancel + recovery ($rec2)"

# 6. Concurrent 3-way serialized WITHOUT cross-line mixup
$t1=$run.Invoke($null,@(3,'Thank you.',[Threading.CancellationToken]::None))
$t2=$run.Invoke($null,@(3,'Good morning.',[Threading.CancellationToken]::None))
$t3=$run.Invoke($null,@(3,'See you tomorrow.',[Threading.CancellationToken]::None))
[Threading.Tasks.Task]::WaitAll(@($t1,$t2,$t3))
if($t1.Result -notmatch '谢' -or $t2.Result -notmatch '早' -or $t3.Result -notmatch '明天'){
 throw "concurrent mismatch: t1=$($t1.Result) t2=$($t2.Result) t3=$($t3.Result)"
}
"PASS concurrent 3-way distinct ($($t1.Result) / $($t2.Result) / $($t3.Result))"

# 7. Bidirectional offline routes (zh->en, zh->ja, ja->en, en->ja) + multi-sentence/brackets
$runRoute=$offline.GetMethod('RunRoute')
$zhEn=$runRoute.Invoke($null,@('zh-en','「今天天气真不错。很高兴见到你。」',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if(!$zhEn.StartsWith('「') -or !$zhEn.EndsWith('」') -or $zhEn -notmatch '[A-Za-z]'){throw "zh-en failed: $zhEn"}
$zhJa=$runRoute.Invoke($null,@('zh-ja','早上好。',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if($zhJa -notmatch '[ぁ-んァ-ン一-龥]'){throw "zh-ja failed: $zhJa"}
$jaEn=$runRoute.Invoke($null,@('ja-en','今日はいい天気ですね。',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if($jaEn -notmatch '[A-Za-z]'){throw "ja-en failed: $jaEn"}
$enJa=$runRoute.Invoke($null,@('en-ja','Good morning.',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if($enJa -notmatch '[ぁ-んァ-ン一-龥]'){throw "en-ja failed: $enJa"}
"PASS bidirectional routes (zh-en=$zhEn | zh-ja=$zhJa | ja-en=$jaEn | en-ja=$enJa)"

# 8. Multi-sentence + outer corner-bracket alignment (fixes Argos dropping 「」 and 2nd sentence)
$aligned=$run.Invoke($null,@(3,'「Hello! It is really nice to meet you today.」',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if(!$aligned.StartsWith('「') -or !$aligned.EndsWith('」') -or $aligned.Length -lt 10){
 throw "aligned bracket/multi-sentence failed: $aligned"
}
"PASS aligned multi-sentence + brackets ($aligned)"

# 9. Per-item errors and deduplication through direct and pivot routes
$batch=$offline.GetMethod('RunBatchRoute')
foreach($route in 'zh-ja','zh-en'){
 $sample='「今天天气真不错。很高兴见到你。」'
 $texts=[string[]]@($sample,('你好 '*500),$sample,'早上好。','  ')
 $items=$batch.Invoke($null,@([string]$route,$texts,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
 $pattern=if($route -eq 'zh-ja'){'[ぁ-んァ-ン一-龥]'}else{'[A-Za-z]'}
 if($items.Length -ne $texts.Length -or $items[1].Error -ne 'INPUT_TOO_LONG' -or
    $items[0].Text -notmatch '^「.+」$' -or $items[0].Text -cne $items[2].Text -or
    $items[0].Text -notmatch $pattern -or $items[3].Text -notmatch $pattern -or
    $items[4].Text -ne '  '){throw "batch isolation failed: $route"}
 "PASS batch $route brackets + duplicate + oversized isolation"
}

$large=[string[]](@('早上好。')*128+@('「早上好。」'))
$split=$batch.Invoke($null,@('zh-en',$large,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if($split.Length -ne 129 -or !$split[0].Text -or $split[128].Text -cne ('「'+$split[0].Text+'」')){
 throw 'batch chunk boundary failed'
}
'PASS batch 129 items across chunk boundary'

# 10. Speaker and dialogue wrappers survive direct and pivot translation.
foreach($route in 'zh-ja','zh-en'){
 $sample='【小春】「早上好！」'
 $single=$runRoute.Invoke($null,@($route,$sample,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
 $items=$batch.Invoke($null,@($route,[string[]]@($sample),[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
 foreach($value in @($single,$items[0].Text)){
  if(!$value -or $value -match '[\[\]]' -or $value -notmatch '^【[^】]+】「.+」$'){throw "speaker wrapper failed: $route"}
 }
 "PASS speaker single + batch $route"
}

# 11. Stop() and ReleaseIdle() leave zero leftover mt_worker python processes spawned by this test AND restart succeeds
$release=$offline.GetMethod('ReleaseIdle')
$stop0.Invoke($null,$null)
Start-Sleep -Milliseconds 300
$left=@(Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -match 'mt_worker' -and $preIds -notcontains $_.ProcessId })
if($left.Count -gt 0){throw "leftover mt_worker processes: $($left.Count)"}
$restart=$run.Invoke($null,@(3,'Thank you.',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if($restart -notmatch '谢'){throw "restart failed: $restart"}
$release.Invoke($null,$null)
Start-Sleep -Milliseconds 1200
$left2=@(Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -match 'mt_worker' -and $preIds -notcontains $_.ProcessId })
if($left2.Count -gt 0){throw "leftover mt_worker after ReleaseIdle: $($left2.Count)"}
# Also test concurrent Run() + ReleaseIdle(): Run completes cleanly and deferred cleanup kills worker afterward
$inFlight=$run.Invoke($null,@(3,'Thank you very much for helping me today.',[Threading.CancellationToken]::None))
Start-Sleep -Milliseconds 20
$release.Invoke($null,$null)
$val=$inFlight.GetAwaiter().GetResult()
if($val -notmatch '谢'){throw "concurrent Run+ReleaseIdle failed: $val"}
Start-Sleep -Milliseconds 1200
$left3=@(Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -match 'mt_worker' -and $preIds -notcontains $_.ProcessId })
if($left3.Count -gt 0){throw "leftover mt_worker after concurrent Run+ReleaseIdle: $($left3.Count)"}
$postRestart=$run.Invoke($null,@(3,'Good morning.',[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
if($postRestart -notmatch '早'){throw "post-release restart failed: $postRestart"}
$stop0.Invoke($null,$null)
Start-Sleep -Milliseconds 300
$left4=@(Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -match 'mt_worker' -and $preIds -notcontains $_.ProcessId })
if($left4.Count -gt 0){throw "leftover mt_worker after final stop: $($left4.Count)"}
'PASS zero leftover mt_worker processes + clean ReleaseIdle concurrent/restart'
