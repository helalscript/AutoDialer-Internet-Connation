@echo off
:: Run as Administrator - AutoDialup task remove kore
schtasks /End /TN "AutoDialup"
schtasks /Delete /F /TN "AutoDialup"
echo AutoDialup task removed.
pause
