# SPDX-License-Identifier: MPL-2.0
# Local dependency setup only. Never copy these files into a FRAME release.
[CmdletBinding()]
param([string]$Archive, [switch]$VerifyOnly)
$ErrorActionPreference='Stop'
$root=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'FRAME\FFmpeg\9.0.2-essentials'
$url='https://github.com/GyanD/codexffmpeg/releases/download/9.0.2/ffmpeg-9.0.2-essentials_build.zip'
$archiveHash='60F467265B1E312373DBCD92200C2618A74850F98D3D078E94296BB3FA2047BA'
$hashes=[ordered]@{
    'ffmpeg.exe'='3256173F3F8BFFD7DF12227C68ADF68025EDB1832273A9530688A7BB1ED8EDEC'
    'ffprobe.exe'='F0D36ECBBDD3BCFAC3EFA078C96C7271C2E68B3810595552AC3B7F17E9A65C52'
    'LICENSE'='8CEB4B9EE5ADEDDE47B31E975C1D90C73AD27B6B165A1DCD80C7C545EB65B903'
    'README.txt'='0342DE6BB39DD421CBEC2C00D89AD274B640D75AD3F2CAB09FFD647CE2D8F949'
}
function Test-FrameToolFile([string]$Name) {
    $path=Join-Path $root $Name
    return (Test-Path -LiteralPath $path -PathType Leaf) -and
        ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $hashes[$Name])
}
function Assert-FrameToolArchive([string]$Path) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $archiveHash) {
        throw 'FFmpeg archive SHA-256 mismatch. No files extracted.'
    }
}
if ($Archive) { Assert-FrameToolArchive $Archive }
$needed=@($hashes.Keys | Where-Object { !(Test-FrameToolFile $_) })
if ($needed.Count -gt 0) {
    if ($VerifyOnly) { throw "Missing or modified FFmpeg files: $($needed -join ', ')" }
    $download=$null
    try {
        if (!$Archive) {
            $download=New-TemporaryFile
            $Archive=$download.FullName
            Write-Host "Fetching Gyan FFmpeg Essentials 9.0.2 (GPL) directly from $url"
            curl.exe -fLsS --proto '=https' --proto-redir '=https' --retry 2 --max-time 900 $url -o $Archive
            if ($LASTEXITCODE) { throw 'FFmpeg download failed.' }
            Assert-FrameToolArchive $Archive
        }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip=[IO.Compression.ZipFile]::OpenRead((Get-Item -LiteralPath $Archive).FullName)
        try {
            New-Item -ItemType Directory -Path $root -Force | Out-Null
            foreach ($name in $needed) {
                $part=if ($name.EndsWith('.exe')) { "bin/$name" } else { $name }
                $entry=$zip.GetEntry("ffmpeg-9.0.2-essentials_build/$part")
                if (!$entry) { throw "Missing archive member $part" }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $root $name),$true)
                if (!(Test-FrameToolFile $name)) { throw "FFmpeg file verification failed for $name" }
            }
        } finally { $zip.Dispose() }
    } finally {
        if ($download) { [IO.File]::Delete($download.FullName) }
    }
}
Write-Host "Verified external FFmpeg and ffprobe 9.0.2 and vendor notices in $root"
