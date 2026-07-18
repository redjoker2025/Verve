@echo off
chcp 65001 >nul 2>&1
echo ============================================
echo   Dorso - Posture Monitor for Windows
echo ============================================
echo.
echo Starting application...
echo Current directory: %cd%
echo.

cd /d "%~dp0"

:: 显示详细的错误信息
dotnet run --project Dorso.csproj 2>&1

echo.
echo ============================================
echo   Application exited with code: %ERRORLEVEL%
echo.
echo If you see errors above, please copy them
echo and send for troubleshooting.
echo ============================================
echo.
pause
