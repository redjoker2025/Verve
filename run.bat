@echo off
chcp 65001 >nul 2>&1
title Verve - Posture Monitor
echo ============================================
echo   Verve - Smart Posture Monitor
echo ============================================
echo.
echo Starting Verve...
echo.

cd /d "%~dp0"

:: 检查是否已构建
if not exist "bin\Debug\net8.0-windows10.0.19041.0\Dorso.exe" (
    echo Building project first...
    dotnet build Dorso.csproj --configuration Debug
    if errorlevel 1 (
        echo.
        echo ERROR: Build failed!
        pause
        exit /b 1
    )
    echo Build successful!
    echo.
)

:: 启动应用（独立进程，控制台关闭不影响应用运行）
start "" "bin\Debug\net8.0-windows10.0.19041.0\Dorso.exe"

echo Verve has been started.
echo Check system tray for the Verve icon.
echo.
echo Press any key to close this console window...
pause >nul
