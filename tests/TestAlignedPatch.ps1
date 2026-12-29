param(
    [Parameter(Mandatory=$true)][string]$Project,
    [Parameter(Mandatory=$true)][string]$GameExe,
    [Alias('Max','MaxLines','Count')][ValidateRange(1,100)][int]$Limit=3,
    [switch]$Online
)
$ErrorActionPreference='Stop'

$projectPath=(Resolve-Path -LiteralPath $Project).Path
if(-not [IO.File]::Exists($projectPath)){throw 'Project file not found'}
$gamePath=(Resolve-Path -LiteralPath $GameExe).Path
if(-not [IO.File]::Exists($gamePath)){throw 'Game executable not found'}
$beforeHash=(Get-FileHash -LiteralPath $projectPath -Algorithm SHA256).Hash

$asm=[Reflection.Assembly]::LoadFile((Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\dist\VNTranslate.exe')).Path)
$alignedType=$asm.GetType('AlignedPatch')
if($alignedType -eq $null){throw 'AlignedPatch type missing from dist/VNTranslate.exe'}
$loadProject=$alignedType.GetMethod('LoadProject')
$collect=$alignedType.GetMethod('Collect')
$saveReview=$alignedType.GetMethod('SaveReview')
if($loadProject -eq $null -or $collect -eq $null -or $saveReview -eq $null){throw 'AlignedPatch interface missing'}

$app=$asm.GetType('App')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$request=$null
$config=$null
if($Online){
    if($app -eq $null){throw 'App type missing'}
    $app.GetMethod('Load',$flags).Invoke($null,$null)
    $config=$app.GetField('p',$flags).GetValue($null)
    if($config -eq $null){throw 'Saved profile missing'}
    $endpoint=([string]$config.Url).Trim().TrimEnd('/')
    if($config.Protocol -ne 0 -or $endpoint -ne 'https://api.deepseek.com' -or [string]::IsNullOrWhiteSpace([string]$config.Model)){
        throw 'Saved DeepSeek configuration required'
    }
    $config.BackupModel=''
    $request=$app.GetMethods($flags) | Where-Object { $_.Name -eq 'Request' -and $_.GetParameters().Length -eq 3 } | Select-Object -First 1
    if($request -eq $null){throw 'Existing Request method missing'}
}

$model=$loadProject.Invoke($null,@([string]$projectPath))
$offlineRun=$asm.GetType('Offline').GetMethod('Run')
if($offlineRun -eq $null){throw 'Offline.Run missing'}
$offlineBlock={
    param([string]$text)
    $task=$offlineRun.Invoke($null,@(3,$text,[Threading.CancellationToken]::None))
    return [string]($task.GetAwaiter().GetResult())
}.GetNewClosure()
$offlineDelegate=[Func[string,string]]$offlineBlock

$onlineDelegate=$null
if($Online){
    $onlineBlock={
        param([string]$text)
        $task=$request.Invoke($null,@($config,$text,$false))
        return [string]($task.GetAwaiter().GetResult())
    }.GetNewClosure()
    $onlineDelegate=[Func[string,string]]$onlineBlock
}

$review=$collect.Invoke($null,@($model,[int]$Limit,$offlineDelegate,$onlineDelegate))
$review.GameExe=$gamePath
$savedPath=$saveReview.Invoke($null,@([string]$projectPath,$review))
if([string]::IsNullOrWhiteSpace([string]$savedPath) -or -not [IO.File]::Exists([string]$savedPath)){throw 'Candidate save failed'}

$afterHash=(Get-FileHash -LiteralPath $projectPath -Algorithm SHA256).Hash
if($afterHash -ne $beforeHash){throw 'Project file changed'}

$requests=0
$tokens=0
if($app -ne $null){
    $requestsField=$app.GetField('requests',$flags)
    $tokensField=$app.GetField('tokens',$flags)
    if($requestsField -ne $null){$requests=[long]$requestsField.GetValue($null)}
    if($tokensField -ne $null){$tokens=[long]$tokensField.GetValue($null)}
}

$total=[int]$review.Rows.Count
$offlineOk=0
$onlineOk=0
$failures=0
$pending=0
$hanPattern='[\u4e00-\u9fa5]'
foreach($entry in $review.Rows){
    $offlineValue=[string]$entry.OfflineCandidate
    $offlineError=[string]$entry.OfflineError
    $offlineValid=(-not [string]::IsNullOrWhiteSpace($offlineValue)) -and ($offlineValue -match $hanPattern)
    if($offlineValid){$offlineOk++}
    if(-not $offlineValid -or -not [string]::IsNullOrWhiteSpace($offlineError)){$failures++}
    if($Online){
        $onlineValue=[string]$entry.OnlineCandidate
        $onlineError=[string]$entry.OnlineError
        $onlineValid=(-not [string]::IsNullOrWhiteSpace($onlineValue)) -and ($onlineValue -match $hanPattern)
        if($onlineValid){$onlineOk++}
        if(-not $onlineValid -or -not [string]::IsNullOrWhiteSpace($onlineError)){$failures++}
    }
    if(-not [bool]$entry.ExistingLocked){$pending++}
}

"Total $total Offline $offlineOk Online $onlineOk Failures $failures PendingReview $pending Requests $requests Tokens $tokens"
if($total -eq 0 -or $failures -gt 0){exit 1}
