# SPDX-License-Identifier: MPL-2.0
# Run on the local Windows build directory. Public releases are source-only.
param([Parameter(Mandatory)][string]$Path)
$ErrorActionPreference='Stop'
foreach ($name in 'FRAME.exe','FrameRender.dll','LICENSE','LICENSING.md','Install-FFmpeg.ps1',
         'LICENSES/FRAME-through-v0.5.0-MIT.txt','LICENSES/SDL2.txt','LICENSES/Whisper-model.txt',
         'MediaTools/Whisper-LICENSE.txt','MediaTools/OpenCV-LICENSE.txt','MediaTools/NAudio-LICENSE.txt',
         'MediaTools/dotnet-LICENSE.txt','MediaTools/dotnet-Notices.txt') {
    if (!(Test-Path -LiteralPath (Join-Path $Path $name) -PathType Leaf)) { throw "Missing release file $name" }
}
$blocked='^(?:(?:ffmpeg|ffprobe|ffplay).*?\.(?:exe|zip|7z)|ff\.zip|(?:lib)?(?:avcodec|avdevice|avfilter|avformat|avutil|postproc|swresample|swscale).*?\.dll)$'
$unexpected=Get-ChildItem -LiteralPath $Path -File -Recurse -Force |
    Where-Object { $_.Name -match $blocked } | Select-Object -First 1
if ($unexpected) {
    throw "External media binary or archive found at $($unexpected.FullName). Use a clean output directory."
}
Write-Host 'FRAME release notices present. No bundled FFmpeg tools detected.'
