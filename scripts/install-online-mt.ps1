$ErrorActionPreference='Stop'
$root="$env:LOCALAPPDATA\VNTranslate\mt"
New-Item -ItemType Directory -Force -Path $root | Out-Null
Set-Location -LiteralPath $root

$pyExe=$null
$pyArgs=@()
if(Get-Command py -ErrorAction SilentlyContinue){
 & py -3.12 -c "import struct,sys; assert sys.version_info[:2]==(3,12) and struct.calcsize('P')*8==64" 2>$null
 if($LASTEXITCODE -eq 0){$pyExe='py';$pyArgs=@('-3.12')}
}
if(!$pyExe){
 $fallback=Join-Path $env:LOCALAPPDATA 'Programs\Python\Python312\python.exe'
 if(Test-Path -LiteralPath $fallback){
  & $fallback -c "import struct,sys; assert sys.version_info[:2]==(3,12) and struct.calcsize('P')*8==64" 2>$null
  if($LASTEXITCODE -eq 0){$pyExe=$fallback}
 }
}
if(!$pyExe){throw '未找到 64 位 Python 3.12（请从 python.org 安装 Python 3.12 x64）。'}

$venvDir=Join-Path $root 'online_runtime'
$vpy=Join-Path $venvDir 'Scripts\python.exe'
$venvOk=$false
if(Test-Path -LiteralPath $vpy){
 & $vpy -c "import struct,sys; assert sys.version_info[:2]==(3,12) and struct.calcsize('P')*8==64" 2>$null
 if($LASTEXITCODE -eq 0){
  & $vpy -m pip --version 1>$null 2>$null
  if($LASTEXITCODE -eq 0){$venvOk=$true}
 }
}
if(!$venvOk){
 if(Test-Path -LiteralPath $venvDir){
  Write-Warning '检测到损坏的在线翻译虚拟环境 online_runtime，正在重建…'
  Remove-Item -LiteralPath $venvDir -Recurse -Force
 }
 & $pyExe @pyArgs -m venv online_runtime
 if($LASTEXITCODE){throw '创建 Python 3.12 在线翻译虚拟环境失败。'}
}

& $vpy -m pip install --no-cache-dir deep-translator==1.11.4
if($LASTEXITCODE){throw '安装 deep-translator 失败，请检查网络连接。'}
& $vpy -c "import deep_translator; print('online mt deps ok:', deep_translator.__version__)"
if($LASTEXITCODE){throw '在线翻译扩展自检失败。'}
'在线翻译扩展安装完成，请回到翻译设置选择「在线引擎 · Python 翻译扩展」并保存测试。'
