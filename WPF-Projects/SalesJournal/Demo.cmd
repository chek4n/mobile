@echo off
cd /d "%~dp0"
dotnet run --project Sales.Desktop -c Release -- --demo
if errorlevel 1 pause
