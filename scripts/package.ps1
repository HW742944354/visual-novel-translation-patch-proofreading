$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
foreach($n in @('no_proxy','http_proxy','https_proxy')) { try { [Environment]::SetEnvironmentVariable($n,$null,'Process') } catch {} }
& .\scripts\build.ps1
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$runtime=Join-Path (Get-Location) 'dist\runtime'
if(-not (Test-Path "$runtime\GARbro\GameRes.dll") -or -not (Test-Path "$runtime\GARbro\GameData\Formats.dat") -or -not (Test-Path "$runtime\garbro-bridge\garbro_bridge.exe") -or -not (Test-Path "$runtime\krkrxp3\krkrxp3.exe")){throw 'dist\runtime is incomplete (need GARbro, garbro-bridge, krkrxp3)'}
$runtimeZip=Join-Path (Get-Location) 'dist\VNTranslate-Runtime.zip'
if(Test-Path $runtimeZip){Remove-Item -LiteralPath $runtimeZip -Force}
Compress-Archive -Path (Join-Path $runtime '*') -DestinationPath $runtimeZip -CompressionLevel Optimal
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /out:dist\VNTranslate-Setup.exe /resource:dist\VNTranslate.exe,VNTranslate.exe /resource:dist\VNTranslate-Runtime.zip,VNTranslate-Runtime.zip /r:System.Windows.Forms.dll,Microsoft.CSharp.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll scripts\Setup.cs
if($LASTEXITCODE){throw 'Installer build failed'}
 # D: may be treated as a network location; run the installer test from a local TEMP copy.
 $testDir=Join-Path $env:TEMP ('VNTranslate-Setup-test-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory -Path $testDir -Force | Out-Null
 $testExe=Join-Path $testDir 'VNTranslate-Setup.exe'
 Copy-Item -LiteralPath .\dist\VNTranslate-Setup.exe -Destination $testExe -Force
 try{
  $p=Start-Process -FilePath $testExe -ArgumentList '--test' -PassThru -Wait -WindowStyle Hidden
  if($p.ExitCode){throw "Installer test failed $($p.ExitCode)"}
 }finally{
  Remove-Item -LiteralPath $testDir -Recurse -Force -ErrorAction SilentlyContinue
 }
Remove-Item -LiteralPath $runtimeZip -Force
Compress-Archive -LiteralPath dist\VNTranslate.exe,dist\runtime,docs\START.md,scripts\install-ja.ps1,scripts\install-rapidocr.ps1,scripts\install-hook.ps1,scripts\install-mt.ps1,scripts\install-online-mt.ps1 -DestinationPath dist\VNTranslate-Portable.zip -Force
Get-FileHash dist\*.exe,dist\*.zip | ForEach-Object {"$($_.Hash)  $(Split-Path $_.Path -Leaf)"} | Set-Content dist\SHA256SUMS.txt -Encoding Ascii
'PASS: install, shortcut, hash, uninstall, portable ZIP'
