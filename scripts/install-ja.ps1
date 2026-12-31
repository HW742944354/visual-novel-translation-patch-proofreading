param([string]$Cache)
$ErrorActionPreference='Stop'
$root=Join-Path $env:LOCALAPPDATA 'VNTranslate\ocr-jpn'
$stage=Join-Path $env:TEMP ([guid]::NewGuid().ToString())
New-Item $stage -ItemType Directory | Out-Null
try {
if(!$Cache){
 $Cache=$stage
 Invoke-WebRequest "https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/main/eng.traineddata" -UseBasicParsing -OutFile "$Cache\eng.traineddata"
 Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/tesseract/5.2.0/tesseract.5.2.0.nupkg' -UseBasicParsing -OutFile "$Cache\tess.zip"
 Invoke-WebRequest 'https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/main/jpn.traineddata' -UseBasicParsing -OutFile "$Cache\jpn.traineddata"
}
if((Get-FileHash -LiteralPath "$Cache\tess.zip").Hash -ne '202D82FC7C7D8384DF7DA57206D5E1F456CCDABD648C46E67CDFAA3A911D4795' -or
 (Get-FileHash -LiteralPath "$Cache\jpn.traineddata").Hash -ne '1F5DE9236D2E85F5FDF4B3C500F2D4926F8D9449F28F5394472D9E8D83B91B4D'){throw 'Checksum mismatch'}
if((Get-FileHash -LiteralPath "$Cache\eng.traineddata").Hash -ne "7D4322BD2A7749724879683FC3912CB542F19906C83BCC1A52132556427170B2"){throw "English model checksum mismatch"}
Expand-Archive -LiteralPath "$Cache\tess.zip" "$stage\package"
New-Item "$root\tessdata" -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath "$Cache\eng.traineddata" "$root\tessdata" -Force
Copy-Item -LiteralPath "$Cache\jpn.traineddata" "$root\tessdata" -Force
Copy-Item "$stage\package\x64\*.dll" $root -Force
Get-FileHash "$root\*.dll" | Format-List Hash,Path
} finally { if([IO.Directory]::Exists($stage)){[IO.Directory]::Delete($stage,$true)} }
