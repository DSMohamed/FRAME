# Dev environments only. The built app needs no setup script or system-wide installs.
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force tools,work,tools/dotnet,tools/whisper | Out-Null
function Get-VerifiedPackage([string]$Url,[string]$File,[string]$Digest) {
  $algo=if ($Digest.Length -eq 128) {"SHA512"} else {"SHA256"}
  if(!(Test-Path -LiteralPath $File)) {
    curl.exe -fLsS --retry 2 --max-time 900 $Url -o $File
    if($LASTEXITCODE){throw "Download failed for $File"}
  }
  if((Get-FileHash -LiteralPath $File -Algorithm $algo).Hash -ne $Digest){
    throw "Invalid hash for $File. Check for incomplete downloads."
  }
}
Get-VerifiedPackage 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip' work/sdk.zip '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282'
Get-VerifiedPackage 'https://github.com/GyanD/codexffmpeg/releases/download/9.0.2/ffmpeg-9.0.2-essentials_build.zip' work/ff.zip '60F467265B1E312373DBCD92200C2618A74850F98D3D078E94296BB3FA2047BA'
Get-VerifiedPackage 'https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip' work/whisper.zip 'ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b'
Get-VerifiedPackage 'https://raw.githubusercontent.com/ggml-org/whisper.cpp/b5907/LICENSE' tools/whisper/LICENSE.txt '94F29BBED6A22C35B992C5C6EBF0E7C92F13B836B90F36F461C9CF2F0F1D010D'
Get-VerifiedPackage 'https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin?download=true' work/ggml-base.bin '60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe'
if(!(Test-Path tools/dotnet/dotnet.exe)){tar.exe -xf work/sdk.zip -C tools/dotnet}
if(!(Test-Path tools/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe)){tar.exe -xf work/ff.zip -C tools}
if(!(Test-Path tools/whisper/Release/whisper-cli.exe)){tar.exe -xf work/whisper.zip -C tools/whisper}
Copy-Item work/ggml-base.bin tools/whisper/ggml-base.bin -Force
./build.ps1 -Restore
./build.ps1
if(!(Test-Path showcase/Afterglow.frame)){
    tools/dotnet/dotnet.exe work/debug03/FRAME.dll --make-example
    if($LASTEXITCODE){throw "Could not generate example"}
    New-Item -ItemType Directory -Force showcase | Out-Null
    Copy-Item "work/debug03/Example/*" -Destination showcase -Force
}
./build.ps1 -Publish

