@echo off
setlocal
rem ---------------------------------------------------------------
rem Export the MotionBridge demo comp from After Effects.
rem Set AE_EXE if After Effects lives somewhere else.
rem The exporter writes to F:\ae-motionbridge\bundle (ASCII path,
rem because ExtendScript file IO is happiest without CJK paths).
rem Status: F:\ae-motionbridge\status\run-<timestamp>.txt
rem ---------------------------------------------------------------
set "AE_EXE=D:\adobe after effects 2024\Adobe After Effects 2024\Support Files\AfterFX.exe"
set "STAGE=F:\ae-motionbridge"
set "SCRIPT=%~dp0..\ae\export_bundle.jsx"

if not exist "%AE_EXE%" (
  echo [MotionBridge] After Effects not found: %AE_EXE%
  exit /b 2
)

if not exist "%SCRIPT%" (
  echo [MotionBridge] exporter script not found: %SCRIPT%
  exit /b 2
)

if not exist "%STAGE%" mkdir "%STAGE%"
if not exist "%STAGE%\status" mkdir "%STAGE%\status"
copy /Y "%SCRIPT%" "%STAGE%\export_bundle.jsx" >nul

echo [MotionBridge] launching After Effects...
start "" "%AE_EXE%" -r "%STAGE%\export_bundle.jsx"

echo [MotionBridge] waiting for the exporter to finish...
:wait
set "FOUND="
for %%f in ("%STAGE%\status\run-*.txt") do (
  findstr /C:"DONE" "%%f" >nul 2>&1 && set "FOUND=%%f"
  findstr /C:"ERROR" "%%f" >nul 2>&1 && set "FOUND=%%f"
  findstr /C:"EXCEPTION" "%%f" >nul 2>&1 && set "FOUND=%%f"
)
if defined FOUND goto done
timeout /t 2 >nul
goto wait

:done
echo.
type "%FOUND%"
echo.
echo [MotionBridge] bundle: %STAGE%\bundle
exit /b 0
