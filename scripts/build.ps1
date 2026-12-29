$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /out:dist\VNTranslate.exe /resource:src\vntranslate_bridge.rpy,bridge.rpy /resource:src\Shell.xaml,Shell.xaml "/lib:$fx\WPF,$env:windir\System32\WinMetadata" "/r:${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\Facade\Windows.winmd" /r:System.Xml.Linq.dll,System.IO.Compression.dll,System.Drawing.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll,System.Windows.Forms.dll,Windows.Foundation.winmd,Windows.Media.winmd,Windows.Graphics.winmd,Windows.Storage.winmd,Windows.Globalization.winmd /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Net.Http.dll,System.Security.dll,System.Web.Extensions.dll,Microsoft.VisualBasic.dll src\*.cs
if($LASTEXITCODE){throw 'Build failed'}
