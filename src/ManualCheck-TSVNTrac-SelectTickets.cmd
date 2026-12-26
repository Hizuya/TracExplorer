@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\build\Run-TracExplorerTask.ps1" -Task TSVNTrac -TSVNMode SelectTickets
set "TaskExitCode=%ERRORLEVEL%"
if not "%TaskExitCode%"=="0" pause
exit /b %TaskExitCode%
