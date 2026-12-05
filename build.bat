@echo off
:: AutoDialer.exe nije build korte chaile (Windows e built-in C# compiler use kore, kichu install lagbe na)
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo csc.exe pawa jayni. .NET Framework 4.x installed ache kina check korun.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:src\AutoDialer.ico ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll ^
  /out:AutoDialer.exe src\AutoDialer.cs
if errorlevel 1 ( echo Build FAILED & pause & exit /b 1 )
echo Build OK: AutoDialer.exe
pause
