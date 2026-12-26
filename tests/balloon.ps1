# SPDX-License-Identifier: MPL-2.0
# Build an original moving target over the existing example for the tracker demo.
param([string]$Root=(Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference="Stop"
Set-Location $Root
Add-Type -AssemblyName System.Drawing
$bmp=[Drawing.Bitmap]::new(840,1120)
$g=[Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.ScaleTransform(8,8)
function New-Ink([string]$hex){ [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($hex)) }
function Add-Gore([single]$spread,[single]$toe,[string]$color){
  $path=[Drawing.Drawing2D.GraphicsPath]::new()
  $path.StartFigure()
  $path.AddBezier(52.5,2,(52.5-$spread*.78),2,(52.5-$spread),20,(52.5-$spread),45)
  $path.AddBezier((52.5-$spread),45,(52.5-$spread),73,(52.5-$toe),93,(52.5-$toe),108)
  $path.AddLine((52.5-$toe),108,(52.5+$toe),108)
  $path.AddBezier((52.5+$toe),108,(52.5+$toe),93,(52.5+$spread),73,(52.5+$spread),45)
  $path.AddBezier((52.5+$spread),45,(52.5+$spread),20,(52.5+$spread*.78),2,52.5,2)
  $path.CloseFigure()
  $g.FillPath((New-Ink $color),$path)
  if($spread -eq 50){ $script:envelope=$path }
}
$pen=[Drawing.Pen]::new((New-Ink '#301e33'),1.4)
$g.DrawLine($pen,40,104,46,123)
$g.DrawLine($pen,65,104,59,123)
$g.DrawLine($pen,48,104,49,123)
$g.DrawLine($pen,57,104,56,123)
$g.FillRectangle((New-Ink '#362236'),43,122,19,13)
$g.FillRectangle((New-Ink '#a04b2d'),45,125,15,8)
$g.FillRectangle((New-Ink '#f09b47'),45,125,5,8)
Add-Gore 50 13 '#8B2940'
Add-Gore 46 11 '#FCCC76'
Add-Gore 37 8 '#EA5032'
Add-Gore 24 5 '#FFF1BE'
Add-Gore 9 2 '#FF7035'
$g.SetClip($envelope)
$dark=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(2,0,102,116),[Drawing.Color]::FromArgb(55,255,186,94),[Drawing.Color]::FromArgb(145,36,8,39),[single]12)
$g.FillRectangle($dark,2,0,102,116)
$g.FillRectangle((New-Ink '#602338'),30,100,46,10)
$g.FillRectangle((New-Ink '#F9C561'),30,99,46,2)
$g.ResetClip()
$g.DrawPath($pen,$envelope)
$g.FillEllipse((New-Ink '#731E30'),42,1,21,4)
$g.FillEllipse((New-Ink '#FFDC74'),50,108,5,6)
$g.Dispose()
$bmp.Save("$Root\work\airship.png",[Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
New-Item -ItemType Directory -Force "$Root\showcase" | Out-Null
& "$env:LOCALAPPDATA\FRAME\FFmpeg\9.0.2-essentials\ffmpeg.exe" -nostdin -v error -i "$Root\work\debug07\Example\02 · Still water.mp4" -i "$Root\work\airship.png" -filter_complex '[1:v]scale=106:140:flags=lanczos[balloon];[0:v][balloon]overlay=x=684+2.4*n:y=166-0.95*n+9*sin(n*0.07):eval=frame:eof_action=repeat[out]' -map '[out]' -frames:v 120 -pix_fmt yuv420p -c:v libx264 -crf 16 -preset fast -y "$Root\showcase\Aerostat.mp4"
if($LASTEXITCODE){throw 'Unable to prepare demonstration media.'}
