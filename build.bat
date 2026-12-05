@echo off
:: Builds AutoDialer.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
:: Nothing to install. Needs Windows 10 or later (for the WinRT metadata in System32\WinMetadata).
:: Usage: build.bat [nopause]
setlocal
cd /d "%~dp0"

set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
if not exist "%FW%\csc.exe" (
  echo csc.exe not found. Make sure .NET Framework 4.x is installed.
  goto :fail
)

set WM=%WINDIR%\System32\WinMetadata
if not exist "%WM%\Windows.ApplicationModel.winmd" (
  echo %WM% not found. Building needs Windows 10 or later.
  goto :fail
)

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /win32icon:src\AutoDialer.ico ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll ^
  /r:"%FW%\System.Runtime.dll" ^
  /r:"%WM%\Windows.Foundation.winmd" /r:"%WM%\Windows.ApplicationModel.winmd" /r:"%WM%\Windows.Storage.winmd" ^
  /out:AutoDialer.exe src\AutoDialer.cs
if errorlevel 1 (
  echo Build FAILED
  goto :fail
)
echo Build OK: AutoDialer.exe
if /i not "%~1"=="nopause" pause
exit /b 0

:fail
if /i not "%~1"=="nopause" pause
exit /b 1
