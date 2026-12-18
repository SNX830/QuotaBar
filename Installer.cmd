@echo off
setlocal
cd /d "%~dp0"
if not exist QuotaBar.exe call build.cmd
if not exist QuotaBar.exe goto fail
set "dest=%LOCALAPPDATA%\QuotaBar"
if not exist "%dest%" mkdir "%dest%"
copy /y "QuotaBar.exe" "%dest%\QuotaBar.exe" >nul || goto fail
echo Activer la collecte via la ligne de statut de Claude Code ?
choice /c ON /m "O = Oui, N = Non"
if errorlevel 2 goto run
start "" /wait "%dest%\QuotaBar.exe" --connect
if errorlevel 1 pause
:run
start "" "%dest%\QuotaBar.exe"
exit /b 0
:fail
echo Ferme QuotaBar avant de relancer l'installation.
pause
exit /b 1

