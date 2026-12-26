param([switch]$Restore, [switch]$Publish, [string]$ProjectRoot=$PSScriptRoot)
$ErrorActionPreference='Stop'
Set-Location $ProjectRoot
$PSScriptRootForSources=$PSScriptRoot
$ProjectFile=Join-Path $PSScriptRootForSources 'src\FRAME.csproj'
$env:DOTNET_ROOT="$ProjectRoot\tools\dotnet"
$env:DOTNET_CLI_HOME="$ProjectRoot\work\dotnet-home"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:NUGET_PACKAGES="$ProjectRoot\work\packages"
$env:TEMP=$env:TMP="$ProjectRoot\work\temp"
New-Item -Type Directory -Force $env:TEMP | Out-Null
$dotnet="$env:DOTNET_ROOT\dotnet.exe"
if($Restore) {
  & $dotnet restore $ProjectFile --source 'https://api.nuget.org/v3/index.json'
  if ($LASTEXITCODE) {throw 'Restore failed'}
  return
}
$dest='work\debug04'
if($Publish) {
  $dest='outputs\v0.4'
  & $dotnet publish $ProjectFile -c Release --no-restore -o $dest
} else {
  & $dotnet build $ProjectFile --no-restore -o $dest --self-contained false -p:PublishSingleFile=false
}
if ($LASTEXITCODE) {throw 'Build failed'}
$ff='tools\ffmpeg-9.0.2-essentials_build'
New-Item -ItemType Directory -Force "$dest\MediaTools"|Out-Null
foreach($tool in 'ffmpeg','ffprobe'){
  $path="$dest\MediaTools\$tool.exe"
  if (!(Test-Path $path) -or ((Get-Item $path).Length -ne (Get-Item "$ff\bin\$tool.exe").Length)) {
    Copy-Item "$ff\bin\$tool.exe" -Destination $path
  }
}
Copy-Item "$ff\LICENSE" -Destination "$dest\MediaTools\FFmpeg-LICENSE.txt" -Force
$whisper='tools\whisper'
foreach($file in @('whisper-cli.exe','ggml*.dll','whisper.dll','SDL2.dll')){
  Copy-Item "$whisper\Release\$file" -Destination "$dest\MediaTools" -Force
}
Copy-Item "$whisper\LICENSE.txt" "$dest\MediaTools\Whisper-LICENSE.txt" -Force
if(!(Test-Path "$dest\MediaTools\ggml-base.bin")){
  Copy-Item "$whisper\ggml-base.bin" "$dest\MediaTools\ggml-base.bin"
}
Copy-Item 'tools\dotnet\LICENSE.txt' "$dest\MediaTools\dotnet-LICENSE.txt" -Force
Copy-Item 'tools\dotnet\ThirdPartyNotices.txt' "$dest\MediaTools\dotnet-Notices.txt" -Force
Copy-Item NAudio-LICENSE.txt "$dest\MediaTools\NAudio-LICENSE.txt" -Force
Copy-Item OpenCV-LICENSE.txt "$dest\MediaTools\OpenCV-LICENSE.txt" -Force
Copy-Item "$PSScriptRootForSources\README.md" -Destination "$dest\README.md" -Force
if(Test-Path 'showcase\Afterglow.frame'){
  New-Item -ItemType Directory -Force "$dest\Example" | Out-Null
  Copy-Item "showcase\*" -Destination "$dest\Example" -Force
}
Get-Item "$dest\FRAME.exe" | Select-Object FullName,Length
