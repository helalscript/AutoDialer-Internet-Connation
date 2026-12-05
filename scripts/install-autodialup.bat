@echo off
:: Run this file as Administrator (Right click > Run as administrator)
:: auto-dialup.ps1 ke C:\Scripts e copy kore, PC startup e run hobar jonno Task Scheduler e add kore

if not exist "C:\Scripts" mkdir "C:\Scripts"
copy /Y "%~dp0auto-dialup.ps1" "C:\Scripts\auto-dialup.ps1"

schtasks /Create /F /TN "AutoDialup" /SC ONSTART /RU SYSTEM /RL HIGHEST ^
 /TR "powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File C:\Scripts\auto-dialup.ps1"

schtasks /Run /TN "AutoDialup"

echo.
echo Done! Task "AutoDialup" created and started.
echo Log file: C:\ProgramData\AutoDialup\autodialup.log
pause
