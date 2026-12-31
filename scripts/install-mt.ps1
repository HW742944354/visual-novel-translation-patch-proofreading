param([switch]$Japanese,[switch]$Reverse,[switch]$All)
$ErrorActionPreference='Stop'
$root="$env:LOCALAPPDATA\VNTranslate\mt"
New-Item -ItemType Directory -Force -Path $root | Out-Null
Set-Location -LiteralPath $root

# Prefer Windows built-in curl.exe / tar.exe (avoid MSYS2 CA bundle conflicts)
$curlCmd=Join-Path $env:SystemRoot 'System32\curl.exe'
if(!(Test-Path -LiteralPath $curlCmd)){
 $found=Get-Command curl.exe -ErrorAction SilentlyContinue
 if(!$found){throw '缺少系统工具 curl.exe（请确认 Windows 10/11 环境完整）。'}
 $curlCmd=$found.Source
}
$tarCmd=Join-Path $env:SystemRoot 'System32\tar.exe'
if(!(Test-Path -LiteralPath $tarCmd)){
 $found=Get-Command tar.exe -ErrorAction SilentlyContinue
 if(!$found){throw '缺少系统工具 tar.exe（请确认 Windows 10/11 环境完整）。'}
 $tarCmd=$found.Source
}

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

$vpy=Join-Path $root 'runtime\Scripts\python.exe'
$venvOk=$false
if(Test-Path -LiteralPath $vpy){
 & $vpy -c "import struct,sys; assert sys.version_info[:2]==(3,12) and struct.calcsize('P')*8==64" 2>$null
 if($LASTEXITCODE -eq 0){
  & $vpy -m pip --version 1>$null 2>$null
  if($LASTEXITCODE -eq 0){$venvOk=$true}
 }
}
if(!$venvOk){
 if(Test-Path -LiteralPath (Join-Path $root 'runtime')){
  Write-Warning '检测到损坏的离线虚拟环境 runtime，正在重建…'
  $existing=Join-Path $root 'runtime'
  if((Get-Item -LiteralPath $existing -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Linked runtime'}
  $previous=$existing+'.old-'+[guid]::NewGuid().ToString('N')
  [IO.Directory]::Move($existing,$previous)
  Write-Output "Previous runtime saved at $previous"
 }
 & $pyExe @pyArgs -m venv runtime
 if($LASTEXITCODE){throw '创建 Python 3.12 虚拟环境失败。'}
}

& $vpy -m pip install --no-cache-dir --only-binary=:all: setuptools==80.9.0 ctranslate2==4.6.0 sentencepiece==0.2.1
if($LASTEXITCODE){throw '依赖安装失败，请检查网络连接或 Python 3.12 环境。'}
& $vpy -c "import ctranslate2, sentencepiece; print('deps ok:', ctranslate2.__version__, sentencepiece.__version__)"
if($LASTEXITCODE){throw '依赖自检失败。'}

function Install-TranslationModel($id,$folder,$sha){
 $file="$id.zip"
 if(!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file).Hash -ne $sha){
  $part="$file.part"
  & $curlCmd -fL --retry 2 -o $part "https://argos-net.com/v1/translate-$id.argosmodel"
  if($LASTEXITCODE){Remove-Item -LiteralPath $part -Force -ErrorAction SilentlyContinue;throw "下载失败：$id"}
  if((Get-FileHash -LiteralPath $part).Hash -ne $sha){
   Remove-Item -LiteralPath $part -Force -ErrorAction SilentlyContinue
   throw "模型校验失败：$id"
  }
  Move-Item -LiteralPath $part -Destination $file -Force
 }
 if((Get-FileHash -LiteralPath $file).Hash -ne $sha){throw "模型校验失败：$id"}
 $stage=Join-Path $root ('.stage-'+$id)
 $bak=Join-Path $root ('.bak-'+$folder)
 if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Recurse -Force}
 New-Item -ItemType Directory -Force -Path $stage | Out-Null
 try{
  & $tarCmd -xf $file -C $stage "$folder/model" "$folder/sentencepiece.model"
  if($LASTEXITCODE){throw "解包失败：$id"}
  $srcDir=Join-Path $stage $folder
  if(!(Test-Path -LiteralPath (Join-Path $srcDir 'sentencepiece.model')) -or !(Test-Path -LiteralPath (Join-Path $srcDir 'model'))){
   throw "模型目录结构不完整：$id"
  }
  if(Test-Path -LiteralPath $bak){Remove-Item -LiteralPath $bak -Recurse -Force}
  $hadOld=Test-Path -LiteralPath $folder
  if($hadOld){Move-Item -LiteralPath $folder -Destination $bak}
  try{
   Move-Item -LiteralPath $srcDir -Destination $folder
  }catch{
   if($hadOld -and (Test-Path -LiteralPath $bak) -and !(Test-Path -LiteralPath $folder)){
    Move-Item -LiteralPath $bak -Destination $folder
   }
   throw
  }
  if(Test-Path -LiteralPath $bak){Remove-Item -LiteralPath $bak -Recurse -Force}
 }finally{
  Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
 }
}
Install-TranslationModel en_zh-1_9 translate-en_zh-1_9 433E7C4F034D87FBE2353161E05F18646D7999452F801A4E1F0378522B9850AB
if($Japanese -or $All){
 Install-TranslationModel ja_en-1_1 ja_en 623E3477959A815EB0A5EF53E09079AE8F1F9D3BBCD230473BAF28C03FB83335
}
if($Reverse -or $All){
 Install-TranslationModel zh_en-1_9 translate-zh_en-1_9 62E7AF5A3A48B530E47B7B3E5C78C2DE79073ECD815750D2BF3AB35B4A67DA2D
 Install-TranslationModel en_ja-1_1 en_ja 16300CC4EAA85320520CABCF433B63D01BE40EF6966251DE72043A083408F716
}
'安装完成，请保存所选引擎与语言方向并测试。'
