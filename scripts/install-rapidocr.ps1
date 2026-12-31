param([switch]$SkipJapanese)
$ErrorActionPreference='Stop'
$root=Join-Path $env:LOCALAPPDATA 'VNTranslate\ocr-rapid'
$venv=Join-Path $root 'venv'
$models=Join-Path $root 'models'

# Locate official CPython 3.10-3.13 (avoid MSYS2 / WindowsApps stubs)
$candidates=@(
    (Join-Path $env:LOCALAPPDATA 'Programs\Python\Python312\python.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Python\Python311\python.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Python\Python313\python.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Python\Python310\python.exe')
)
$py=$candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if(!$py){
    $found=Get-Command python -All -ErrorAction SilentlyContinue | Where-Object { $_.Source -notmatch 'WindowsApps|msys|ucrt' } | Select-Object -First 1
    if($found){$py=$found.Source}
}
if(!$py){throw '未找到可用的官方 Python 3.10-3.13（请从 python.org 安装）。'}
"Using Python: $py"

New-Item -ItemType Directory -Force $models | Out-Null
if(!(Test-Path -LiteralPath (Join-Path $venv 'Scripts\python.exe'))){
    & $py -m venv $venv
    if($LASTEXITCODE){throw '创建虚拟环境失败。'}
}
$vpy=Join-Path $venv 'Scripts\python.exe'
& $vpy -m pip install 'rapidocr_onnxruntime==1.4.4' --quiet
if($LASTEXITCODE){throw '安装 rapidocr_onnxruntime 失败。'}

if(!$SkipJapanese){
    $jpUrl='https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv5/rec/ch_PP-OCRv5_rec_mobile.onnx'
    $jpSha='5825FC7EBF84AE7A412BE049820B4D86D77620F204A041697B0494669B1742C5'
    $jpDst=Join-Path $models 'ch_PP-OCRv5_rec_mobile.onnx'
    if(!(Test-Path -LiteralPath $jpDst) -or (Get-FileHash -LiteralPath $jpDst).Hash -ne $jpSha){
        $tmp=$jpDst+'.'+[guid]::NewGuid().ToString('N')
        try {
            Invoke-WebRequest -Uri $jpUrl -UseBasicParsing -OutFile $tmp
            if((Get-FileHash -LiteralPath $tmp).Hash -ne $jpSha){throw 'Model checksum mismatch'}
            if(Test-Path -LiteralPath $jpDst){[IO.File]::Replace($tmp,$jpDst,$jpDst+'.bak')}else{[IO.File]::Move($tmp,$jpDst)}
        } finally { [IO.File]::Delete($tmp) }
    }
    $gotSha=(Get-FileHash -LiteralPath $jpDst).Hash
    if($gotSha -ne $jpSha){throw "日文模型校验失败: $gotSha"}
    "Verified Japanese model: $jpDst"
}

& $vpy -c "import rapidocr_onnxruntime, onnxruntime; print('rapidocr_onnxruntime ok, ort:', onnxruntime.__version__)"
if($LASTEXITCODE){throw 'RapidOCR 自检失败。'}
"PASS: RapidOCR offline runtime installed at $root"
