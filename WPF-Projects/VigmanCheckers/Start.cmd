@echo off
cd /d "%~dp0"
dotnet run --project Vigman.Desktop -c Release
if errorlevel 1 pause
