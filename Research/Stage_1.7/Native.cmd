@echo off
setlocal
call "%ProgramFiles%\Microsoft Visual Studio\18\Insiders\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 2
pushd "%~dp0..\..\target\stage17\stage15\build\release" || exit /b 3
cl /nologo /std:c++20 /EHsc /W3 /WX /O2 /MD /LD "%~dp0..\Stage_1.5.2\Capture.cpp" /Fe:Capture152.dll /link d3d11.lib windowsapp.lib user32.lib
if not errorlevel 1 cl /nologo /std:c++20 /EHsc /W3 /WX /O2 /MD /LD "%~dp0Scene17.cpp" /Fe:Scene17.dll /link d3d11.lib dcomp.lib windowsapp.lib user32.lib
set "RC=%ERRORLEVEL%"
popd
exit /b %RC%
