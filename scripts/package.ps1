$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
& .\scripts\build.ps1
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$runtime=Join-Path (Get-Location) 'dist\runtime'
if(-not (Test-Path -LiteralPath "$runtime\garbro-bridge\garbro_cx_repack.exe") -or -not (Test-Path "$runtime\GARbro\GameRes.dll") -or -not (Test-Path "$runtime\GARbro\GameData\Formats.dat") -or -not (Test-Path "$runtime\garbro-bridge\garbro_bridge.exe") -or -not (Test-Path "$runtime\krkrxp3\krkrxp3.exe")){throw 'dist\runtime is incomplete (need GARbro, garbro-bridge, krkrxp3)'}
$runtimeZip=Join-Path $env:TEMP ('VNTranslate-Runtime-'+[guid]::NewGuid().ToString('N')+'.zip')
Add-Type -AssemblyName System.IO.Compression.FileSystem
try {
[IO.Compression.ZipFile]::CreateFromDirectory($runtime,$runtimeZip)
& "$fx\csc.exe" /nologo /codepage:65001 /win32icon:src\app.ico /target:winexe /out:dist\VNTranslate-Setup.exe /resource:dist\VNTranslate.exe,VNTranslate.exe "/resource:$runtimeZip,VNTranslate-Runtime.zip" /r:System.Windows.Forms.dll,Microsoft.CSharp.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll scripts\Setup.cs
if($LASTEXITCODE){throw 'Installer build failed'}
 # D: may be treated as a network location; run the installer test from a local TEMP copy.
 $testDir=Join-Path $env:TEMP ('VNTranslate-Setup-test-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory -Path $testDir -Force | Out-Null
 $testExe=Join-Path $testDir 'VNTranslate-Setup.exe'
 try{
  Copy-Item -LiteralPath .\dist\VNTranslate-Setup.exe -Destination $testExe -Force
  $p=Start-Process -FilePath $testExe -ArgumentList '--test' -PassThru -WindowStyle Hidden
  if(!$p.WaitForExit(120000)){$p.Kill();throw 'Setup self-test timeout'}
  if($p.ExitCode){throw "Installer test failed $($p.ExitCode)"}
 }finally{
  Remove-Item -LiteralPath $testDir -Recurse -Force -ErrorAction SilentlyContinue
 }
} finally { [IO.File]::Delete($runtimeZip) }
Compress-Archive -LiteralPath dist\VNTranslate.exe,dist\runtime,docs\START.md,scripts\install-ja.ps1,scripts\install-rapidocr.ps1,scripts\install-hook.ps1,scripts\install-mt.ps1,scripts\install-online-mt.ps1 -DestinationPath dist\VNTranslate-Portable.zip -Force
Get-FileHash dist\*.exe,dist\*.zip | ForEach-Object {"$($_.Hash)  $(Split-Path $_.Path -Leaf)"} | Set-Content dist\SHA256SUMS.txt -Encoding Ascii
'PASS: install, shortcut, hash, uninstall, portable ZIP'
