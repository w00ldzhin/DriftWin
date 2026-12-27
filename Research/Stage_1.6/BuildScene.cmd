@echo off
setlocal
set "VCVARS=%ProgramFiles%\Microsoft Visual Studio\18\Insiders\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" exit /b 2
call "%VCVARS%" >nul
if errorlevel 1 exit /b 2
pushd "%~dp0..\..\target\stage16\stage15\build\release" || exit /b 3
cl /nologo /std:c++20 /EHsc /W3 /O2 /MD /LD "%~dp0Scene.cpp" /Fe:Scene16.dll /link d3d11.lib dcomp.lib windowsapp.lib user32.lib
if not errorlevel 1 cl /nologo /std:c++20 /EHsc /W3 /O2 /MD "%~dp0Isolate.cpp" /Fe:Isolate.exe /link user32.lib
set "RC=%ERRORLEVEL%"
popd
exit /b %RC%
