@echo off
chcp 65001 >nul 2>&1
echo ============================================
echo   Dorso - Posture Monitor (Debug Mode)
echo ============================================
echo.
echo This script will:
echo   1. Build the project
echo   2. Run with detailed error output
echo   3. Keep window open to see errors
echo.

cd /d "%~dp0"

echo [Step 1/3] Building project...
echo ----------------------------------------
dotnet build Dorso.csproj --configuration Debug

if %ERRORLEVEL% neq 0 (
    echo.
    echo ❌ BUILD FAILED!
    echo Please check the errors above.
    goto :error
)

echo.
echo ✅ Build successful!
echo.
echo [Step 2/3] Starting application...
echo ----------------------------------------
echo Watch for these messages:
echo   ✓ "Application starting..."
echo   ✓ "Application started successfully"
echo   ✓ "System tray icon created"
echo.
echo If you see error messages, copy them for troubleshooting.
echo.
echo ============================================
echo   APPLICATION OUTPUT BELOW
echo ============================================
echo.

dotnet run --project Dorso.csproj --no-build --configuration Debug 2>&1

echo.
echo ============================================
echo   APPLICATION EXITED
echo ============================================
echo.
echo Exit code: %ERRORLEVEL%
echo.
echo Possible reasons for exit:
echo   1. Normal exit (user clicked Quit in tray)
echo   2. Unhandled exception (see errors above)
echo   3. Missing dependencies
echo.
echo If the application crashed immediately,
echo please run "run-detailed.bat" for more info.
echo.

:error
echo.
pause
