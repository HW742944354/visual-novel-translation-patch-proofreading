param(
 [Parameter(Mandatory=$true)][string]$GameExe,
 [Parameter(Mandatory=$true)][string]$OutputDirectory,
 [ValidateRange(1,500)][int]$MinLines=3,
 [ValidateRange(10,1800)][int]$DurationSec=120,
 [string]$Scene='default'
)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$dir=Join-Path $env:TEMP ("vn-real-"+[guid]::NewGuid())
New-Item -ItemType Directory -Path $dir|Out-Null
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /main:CaptureVerify /resource:scripts\xp3.py,xp3.py /resource:src\mt_worker.py,mt_worker.py /resource:scripts\install-mt.ps1,install-mt.ps1 /resource:src\online_mt_worker.py,online_mt_worker.py /resource:scripts\install-online-mt.ps1,install-online-mt.ps1 /target:exe "/out:$dir\Verify.exe" /resource:src\vntranslate_bridge.rpy,bridge.rpy /resource:src\ocr_worker.py,ocr_worker.py /resource:src\Shell.xaml,Shell.xaml "/lib:$fx\WPF,$env:windir\System32\WinMetadata" "/r:${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\Facade\Windows.winmd" /r:System.Xml.Linq.dll,System.IO.Compression.dll,System.Drawing.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll,System.Windows.Forms.dll,Windows.Foundation.winmd,Windows.Media.winmd,Windows.Graphics.winmd,Windows.Storage.winmd,Windows.Globalization.winmd /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Net.Http.dll,System.Security.dll,System.Web.Extensions.dll,Microsoft.VisualBasic.dll src\*.cs tests\RealHook.cs
if($LASTEXITCODE){throw 'compile failed'}
if(Test-Path -LiteralPath $OutputDirectory){throw 'Use a new private directory'}
& "$dir\Verify.exe" $GameExe $OutputDirectory $MinLines $DurationSec $Scene
if($LASTEXITCODE){throw "Capture incomplete $LASTEXITCODE"}
