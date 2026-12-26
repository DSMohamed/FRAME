@rem SPDX-License-Identifier: MPL-2.0
@echo off
setlocal
call "%~1" >nul
if errorlevel 1 exit /b 1
pushd "%~2" || exit /b 1
fxc.exe /nologo /T cs_5_0 /E composite /O3 /WX /Fh composite.h /Vn g_composite "%~dp0composite.hlsl" || exit /b 1
cl.exe /nologo /std:c++17 /permissive- /EHsc /O2 /MT /W4 /LD /I. "%~dp0renderer.cpp" d3d11.lib /link /OUT:FrameRender.dll /IMPLIB:FrameRender.lib || exit /b 1
popd
