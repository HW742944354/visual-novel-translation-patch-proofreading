$ErrorActionPreference='Stop'
$root=Join-Path $env:LOCALAPPDATA 'VNTranslate\hook'
$dst=Join-Path $root 'textractor'
$url='https://github.com/Artikash/Textractor/releases/download/v5.2.0/Textractor-5.2.0-Zip-Version-English-Only.zip'
$expected='3EFDCF390261FCFB6A44220113C68B06EBA22A3EF441AC618208238B52EE7974'
New-Item -ItemType Directory -Force $root | Out-Null
$zip=Join-Path $env:TEMP ('Textractor-5.2.0-' + [guid]::NewGuid().ToString('N') + '.zip')
try {
    Invoke-WebRequest -Uri $url -UseBasicParsing -OutFile $zip
    $got=(Get-FileHash -LiteralPath $zip).Hash
    if($got -ne $expected){throw "Textractor 校验失败: $got"}
    if(Test-Path -LiteralPath $dst){Remove-Item -LiteralPath $dst -Recurse -Force}
    Expand-Archive -LiteralPath $zip -DestinationPath $dst -Force
    "PASS: Textractor v5.2.0 installed at $dst"
    "NOTE: 若杀毒软件误报钩子 DLL，请将上述目录加入信任。本组件仅读取运行时渲染文本，不改写游戏文件。"
} finally {
    Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue
}
