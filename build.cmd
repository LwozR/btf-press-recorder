@echo off
rem Builds the press recorder with the compiler that comes with Windows (.NET Framework 4). Nothing to install.
rem   build.cmd         build\BTF Press Recorder.exe
rem   build.cmd test    the tests as well, and runs those that need no window
setlocal
cd /d "%~dp0src"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" echo The .NET Framework 4 compiler was not found: %CSC%& exit /b 1
if not exist ..\build mkdir ..\build
"%CSC%" /nologo /unsafe /optimize+ /target:winexe /win32manifest:app.manifest /win32icon:recorder.ico "/out:..\build\BTF Press Recorder.exe" *.cs || exit /b 1
echo build\BTF Press Recorder.exe
if not "%1"=="test" exit /b 0
set CORE=Dsp.cs Cue.cs Wave.cs Film.cs Recorder.cs
"%CSC%" /nologo /unsafe /optimize+ /target:exe "/r:%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\System.Speech.dll" /out:..\build\Test.exe %CORE% ..\tests\Test.cs || exit /b 1
"%CSC%" /nologo /unsafe /optimize+ /target:exe /out:..\build\Shots.exe %CORE% Skin.cs Stage.cs Window.cs ..\tests\Shots.cs || exit /b 1
set BAD=0
for %%t in (words voice link key sharp) do ..\build\Test.exe ..\build\t-%%t %%t || set BAD=1
exit /b %BAD%
