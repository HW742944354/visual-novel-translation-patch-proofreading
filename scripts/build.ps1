param([switch]$RebuildBridge)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$bridgeCs='dist\runtime\garbro-bridge\garbro_bridge.cs'
$bridgeExe='dist\runtime\garbro-bridge\garbro_bridge.exe'
if((Test-Path -LiteralPath $bridgeCs) -and ($RebuildBridge -or -not (Test-Path -LiteralPath $bridgeExe) -or (Get-Item -LiteralPath $bridgeCs).LastWriteTimeUtc -gt (Get-Item -LiteralPath $bridgeExe).LastWriteTimeUtc)){
 $garSrc=Join-Path (Get-Location) 'dist\runtime\GARbro'
 if(-not (Test-Path -LiteralPath "$garSrc\GameRes.dll")){throw 'Missing dist\runtime\GARbro\GameRes.dll for bridge build'}
 $btmp=Join-Path $env:TEMP ('vnt-bridge-build-'+[guid]::NewGuid().ToString('N'))
 try{
  New-Item -ItemType Directory -Force -Path $btmp | Out-Null
  Copy-Item -LiteralPath $garSrc -Destination "$btmp\GARbro" -Recurse -Force
  Copy-Item -LiteralPath $bridgeCs -Destination "$btmp\garbro_bridge.cs" -Force
  & "$fx\csc.exe" /nologo /codepage:65001 /target:exe /optimize+ "/out:$btmp\garbro_bridge.exe" "/r:$btmp\GARbro\GameRes.dll,$btmp\GARbro\ArcFormats.dll" /r:System.dll,System.Core.dll "$btmp\garbro_bridge.cs"
  if($LASTEXITCODE){throw 'garbro_bridge build failed'}
  Copy-Item -LiteralPath "$btmp\garbro_bridge.exe" -Destination $bridgeExe -Force
 }finally{
  if(Test-Path -LiteralPath $btmp){Remove-Item -LiteralPath $btmp -Recurse -Force -ErrorAction SilentlyContinue}
 }
}
& "$fx\csc.exe" /nologo /optimize+ /win32icon:src\app.ico /resource:src\app-icon.png,app-icon.png /resource:scripts\xp3.py,xp3.py /resource:src\mt_worker.py,mt_worker.py /resource:scripts\install-mt.ps1,install-mt.ps1 /resource:src\online_mt_worker.py,online_mt_worker.py /resource:scripts\install-online-mt.ps1,install-online-mt.ps1 /codepage:65001 /target:winexe /out:dist\VNTranslate.exe /resource:src\vntranslate_bridge.rpy,bridge.rpy /resource:src\ocr_worker.py,ocr_worker.py /resource:src\Shell.xaml,Shell.xaml "/lib:$fx\WPF,$env:windir\System32\WinMetadata" "/r:${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\Facade\Windows.winmd" /r:System.Xml.Linq.dll,System.IO.Compression.dll,System.Drawing.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll,System.Windows.Forms.dll,Windows.Foundation.winmd,Windows.Media.winmd,Windows.Graphics.winmd,Windows.Storage.winmd,Windows.Globalization.winmd /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Net.Http.dll,System.Security.dll,System.Web.Extensions.dll,Microsoft.VisualBasic.dll src\*.cs
if($LASTEXITCODE){throw 'Build failed'}
