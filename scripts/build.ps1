$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /out:dist\VNTranslate.exe /resource:src\Shell.xaml,Shell.xaml "/lib:$fx\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Net.Http.dll,System.Security.dll,System.Web.Extensions.dll,Microsoft.VisualBasic.dll src\*.cs
if($LASTEXITCODE){throw 'Build failed'}
