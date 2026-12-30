$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path "$PSScriptRoot\..\dist\VNTranslate.exe").Path)
$offline=$assembly.GetType('Offline')
$run=$offline.GetMethod('Run')
$stop=$offline.GetMethod('Stop',[Reflection.BindingFlags]'Static,NonPublic')

# 1. Normal EN->ZH & JA->EN->ZH
foreach($mode in 3,4){
 $source=if($mode -eq 3){'Good morning, how are you today?'}else{'今日はいい天気ですね。'}
 $result=$run.Invoke($null,@($mode,$source,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()
 if($result -notmatch '[一-龥]' -or $result -match '<unk>'){throw "invalid result mode=$mode"}
 "PASS mode=$mode $result"
}

# 2. Empty input rejected cleanly
$emptyFailed=$false
try{$run.Invoke($null,@(3,'   ',[Threading.CancellationToken]::None)).GetAwaiter().GetResult() | Out-Null}
catch{if($_.Exception.Message -match '空|Argument'){$emptyFailed=$true}}
if(!$emptyFailed){throw 'empty input did not throw'}
'PASS empty input rejected'

# 3. Invalid mode rejected cleanly
$modeFailed=$false
try{$run.Invoke($null,@(99,'Hello',[Threading.CancellationToken]::None)).GetAwaiter().GetResult() | Out-Null}
catch{$modeFailed=$true}
if(!$modeFailed){throw 'invalid mode did not throw'}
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

# 6. Concurrent calls serialized safely via SemaphoreSlim
$t1=$run.Invoke($null,@(3,'Thank you.',[Threading.CancellationToken]::None))
$t2=$run.Invoke($null,@(3,'Excuse me.',[Threading.CancellationToken]::None))
$t3=$run.Invoke($null,@(3,'No problem.',[Threading.CancellationToken]::None))
[Threading.Tasks.Task]::WaitAll(@($t1,$t2,$t3))
if($t1.Result -notmatch '[一-龥]' -or $t2.Result -notmatch '[一-龥]' -or $t3.Result -notmatch '[一-龥]'){throw 'concurrent offline call failed'}
'PASS concurrent 3-way serialized'

# 7. Stop() leaves zero leftover mt_worker python processes
$stop.Invoke($null,$null)
Start-Sleep -Milliseconds 300
$left=@(Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -match 'mt_worker' })
if($left.Count -gt 0){throw "leftover mt_worker processes: $($left.Count)"}
'PASS zero leftover mt_worker processes'
