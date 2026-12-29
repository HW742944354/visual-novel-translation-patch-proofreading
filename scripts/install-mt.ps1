param([switch]$Japanese)
$ErrorActionPreference='Stop'
$root="$env:LOCALAPPDATA\VNTranslate\mt"
New-Item -ItemType Directory -Force -Path $root | Out-Null
Set-Location -LiteralPath $root
if(!(Test-Path runtime\Scripts\python.exe)){
 py -3.12 -m venv runtime
 if($LASTEXITCODE){throw '需要 Python 3.12 x64 和 py 启动器'}
}
.\runtime\Scripts\python.exe -m pip install --no-cache-dir --only-binary=:all: setuptools==80.9.0 ctranslate2==4.6.0 sentencepiece==0.2.1
if($LASTEXITCODE){throw '依赖安装失败'}
function Install-TranslationModel($id,$folder,$sha){
 $file="$id.zip"
 if(!(Test-Path $file) -or (Get-FileHash $file).Hash -ne $sha){
  curl.exe -fL --retry 2 -o $file "https://argos-net.com/v1/translate-$id.argosmodel"
  if($LASTEXITCODE){throw '下载失败'}
 }
 if((Get-FileHash $file).Hash -ne $sha){throw '模型校验失败'}
 tar.exe -xf $file "$folder/model" "$folder/sentencepiece.model"
 if($LASTEXITCODE){throw '解包失败'}
}
Install-TranslationModel en_zh-1_9 translate-en_zh-1_9 433E7C4F034D87FBE2353161E05F18646D7999452F801A4E1F0378522B9850AB
if($Japanese){Install-TranslationModel ja_en-1_1 ja_en 623E3477959A815EB0A5EF53E09079AE8F1F9D3BBCD230473BAF28C03FB83335}
'安装完成，请保存所选协议并测试。'
