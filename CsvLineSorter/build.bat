@echo off
setlocal
title Build CsvLineSorter
cd /d "%~dp0"

echo ============================================
echo  CsvLineSorter - Build
echo ============================================
echo.

rem Use the C# compiler that ships with Windows (.NET Framework 4.x). No Visual Studio or SDK is needed.
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] The .NET Framework 4.x C# compiler csc.exe was not found.
    goto :fail
)

if not exist dist mkdir dist
if exist dist\CsvLineSorter.exe del /q dist\CsvLineSorter.exe
if exist dist\CsvLineSorter.exe (
    echo [ERROR] Cannot replace dist\CsvLineSorter.exe. Close the running program and try again.
    goto :fail
)

"%CSC%" /nologo /target:winexe /optimize+ /warn:4 /warnaserror+ /codepage:65001 ^
    /win32manifest:app.manifest /out:dist\CsvLineSorter.exe ^
    /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ^
    src\*.cs
if errorlevel 1 goto :fail

echo.
echo [OK] Build succeeded.
echo Output: %~dp0dist\CsvLineSorter.exe
echo Copy this single exe to the target PC. It uses the .NET Framework 4.x built into Windows 10/11.
echo.
pause
exit /b 0

:fail
echo.
echo [ERROR] Build failed. Read the message above.
echo.
pause
exit /b 1
