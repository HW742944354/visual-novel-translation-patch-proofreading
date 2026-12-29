$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
try {
 $port=$listener.LocalEndpoint.Port
 $proc=Start-Process .\dist\VNTranslate.exe -ArgumentList "--test http://127.0.0.1:$port/v1" -WindowStyle Hidden -PassThru
 foreach($step in 1..3){
  $pending=$listener.AcceptTcpClientAsync()
  if(!$pending.Wait(10000)){throw "No request at step $step"}
  $socket=$pending.Result
  try {
   $s=$socket.GetStream()
   $s.ReadTimeout=5000
   $header=''
   while(!$header.EndsWith("`r`n`r`n")){
    $b=$s.ReadByte()
    if($b -lt 0){throw 'EOF'}
    $header+=[char]$b
   }
   if($header -notmatch '^POST /v1/chat/completions ' -or $header -notmatch 'Authorization: Bearer demo-key' -or $header -notmatch 'Content-Length: (\d+)'){throw 'Bad headers'}
   $bytes=New-Object byte[] ([int]$Matches[1])
   if($header -match '100-continue'){$s.Write([Text.Encoding]::ASCII.GetBytes("HTTP/1.1 100 Continue`r`n`r`n"),0,25)}
   for($i=0;$i -lt $bytes.Length;$i++){$bytes[$i]=$s.ReadByte()}
   $body=[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json
   if($body.model -ne 'local' -or ($step -eq 1 -and $body.messages[1].content -ne 'ping') -or ($step -eq 2 -and $body.messages[1].content -ne 'こんにちは')){throw 'Bad payload'}
   $status=if($step -eq 3){'401 Unauthorized'}else{'200 OK'}
   $data='{"choices":[{"message":{"content":"你好"}}]}'
   $len=[Text.Encoding]::UTF8.GetByteCount($data)
   $reply=[Text.Encoding]::UTF8.GetBytes("HTTP/1.1 $status`r`nContent-Type: application/json; charset=utf-8`r`nContent-Length: $len`r`nConnection: close`r`n`r`n$data")
   $s.Write($reply,0,$reply.Length)
  } finally {$socket.Dispose()}
 }
 if(!$proc.WaitForExit(10000) -or $proc.ExitCode -ne 0){throw "Test failed $($proc.ExitCode)"}
 'PASS: connection, translation, SQLite, HTTP 401'
} finally {$listener.Stop()}
