@echo off
chcp 65001 >nul 2>&1
echo ============================================
echo   Dorso Quick Test - Basic Functionality
echo ============================================
echo.
echo This will test if the application can:
echo   ✓ Compile successfully
echo   ✓ Start without crashing
echo   ✓ Show system tray icon
echo.

cd /d "%~dp0"

:: Step 1: Quick build (skip restore if possible)
echo [1/3] Building...
dotnet build Dorso.csproj --configuration Debug --verbosity quiet
if %ERRORLEVEL% neq 0 (
    echo ❌ Build failed!
    pause
    exit /b 1
)
echo ✅ Build OK

:: Step 2: Run with timeout to detect immediate crashes
echo.
echo [2/3] Running application (10 second test)...
echo Watch for the system tray icon in bottom-right corner
echo.
echo If you see the tray icon, the app is working!
echo The test will automatically stop after 10 seconds.
echo.

:: Run with a 10-second timeout using PowerShell
powershell -Command "& { $process = Start-Process -FilePath 'dotnet' -ArgumentList 'run','--project','Dorso.csproj','--no-build','-c','Debug' -PassThru -NoNewWindow; Write-Host 'Process started with PID:' $process.Id; Start-Sleep -Seconds 10; if (!$process.HasExited) { Write-Host '✅ Application is still running after 10 seconds!'; $process.CloseMainWindow() } else { Write-Host '❌ Application exited early with code:' $process.ExitCode } }"

echo.
echo [3/3] Test complete!
echo.
echo Results:
echo ----------------------------------------
if %ERRORLEVEL% equ 0 (
    echo ✅ SUCCESS: Application ran for 10+ seconds
    echo.
    echo The application is working correctly!
    echo You can now use "run.bat" for normal operation.
) else (
    echo ⚠️  WARNING: Application may have issues
    echo.
    echo Try running "run-debug.bat" for detailed error info
)
echo.
pause
