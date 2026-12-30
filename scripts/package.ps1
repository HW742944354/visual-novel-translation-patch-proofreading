$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
& .\scripts\build.ps1
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /out:dist\VNTranslate-Setup.exe /resource:dist\VNTranslate.exe,VNTranslate.exe /r:System.Windows.Forms.dll,Microsoft.CSharp.dll scripts\Setup.cs
if($LASTEXITCODE){throw 'Installer build failed'}
$p=Start-Process .\dist\VNTranslate-Setup.exe -ArgumentList '--test' -PassThru -Wait -WindowStyle Hidden
if($p.ExitCode){throw "Installer test failed $($p.ExitCode)"}
Compress-Archive -LiteralPath dist\VNTranslate.exe,docs\START.md,scripts\install-ja.ps1,scripts\install-rapidocr.ps1,scripts\install-hook.ps1,scripts\install-mt.ps1,scripts\install-online-mt.ps1 -DestinationPath dist\VNTranslate-Portable.zip -Force
Get-FileHash dist\*.exe,dist\*.zip | ForEach-Object {"$($_.Hash)  $(Split-Path $_.Path -Leaf)"} | Set-Content dist\SHA256SUMS.txt -Encoding Ascii
'PASS: install, shortcut, hash, uninstall, portable ZIP'
