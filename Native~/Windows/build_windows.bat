@echo off
REM Builds Plugins\Windows\x64 and x86 DLLs. Needs Visual Studio 2019/2022 (C++ desktop workload) + CMake.
setlocal
cd /d "%~dp0"
set PKG=%~dp0..\..

cmake -S . -B build64 -A x64 || exit /b 1
cmake --build build64 --config Release || exit /b 1
copy /Y build64\Release\OpenNativeShare.dll "%PKG%\Plugins\Windows\x64\OpenNativeShare.dll"
copy /Y ..\Meta\OpenNativeShare.x64.dll.meta "%PKG%\Plugins\Windows\x64\OpenNativeShare.dll.meta"

cmake -S . -B build32 -A Win32 || exit /b 1
cmake --build build32 --config Release || exit /b 1
copy /Y build32\Release\OpenNativeShare.dll "%PKG%\Plugins\Windows\x86\OpenNativeShare.dll"
copy /Y ..\Meta\OpenNativeShare.x86.dll.meta "%PKG%\Plugins\Windows\x86\OpenNativeShare.dll.meta"
echo Done.
