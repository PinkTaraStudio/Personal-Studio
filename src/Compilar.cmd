@echo off
chcp 65001 >nul
title Personal Studio - Compilar / Build
cd /d "%~dp0"
echo.
echo  Personal Studio - PinkTara Studio
echo  =================================
echo.
where dotnet >nul 2>&1
if errorlevel 1 goto nosdk
dotnet --list-sdks | findstr /b "10." >nul
if errorlevel 1 goto nosdk
tasklist /fi "imagename eq PersonalStudio.exe" | find /i "PersonalStudio.exe" >nul
if not errorlevel 1 goto abierto

echo  Compilando... / Building...
echo.
dotnet publish PersonalStudio.csproj -c Release -r win-x64 --self-contained false -p:DebugType=none -o "..\Programa" -nologo
if errorlevel 1 goto error
echo.
echo  LISTO / DONE:
echo  %~dp0..\Programa\PersonalStudio.exe
echo.
pause
exit /b 0

:nosdk
echo  Falta el SDK de .NET 10 (Windows x64). / The .NET 10 SDK (Windows x64) is missing.
echo  https://dotnet.microsoft.com/download/dotnet/10.0
echo.
pause
exit /b 1

:abierto
echo  Cierra Personal Studio y sus widgets y vuelve a probar.
echo  Close Personal Studio and its widgets, then try again.
echo.
pause
exit /b 1

:error
echo.
echo  Algo ha fallado; el motivo esta mas arriba. / Something failed; see the reason above.
echo.
pause
exit /b 1
