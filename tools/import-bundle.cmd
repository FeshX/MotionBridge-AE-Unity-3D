@echo off
setlocal
rem ---------------------------------------------------------------
rem Import a MotionBridge bundle into the dev Unity project.
rem Usage: import-bundle.cmd [path-to-bundle]
rem Set UNITY_EXE to the Unity editor installed on this machine.
rem ---------------------------------------------------------------
set "UNITY_EXE=F:\Unityanzhuang\6000.3.24f1\Editor\Unity.exe"
set "REPO=%~dp0.."
set "PROJECT=%REPO%\work\UnityDev"

if not exist "%UNITY_EXE%" (
  echo [MotionBridge] Unity editor not found: %UNITY_EXE%
  exit /b 2
)

if not exist "%PROJECT%\Assets" (
  echo [MotionBridge] Unity project not found: %PROJECT%
  exit /b 2
)

if "%~1"=="" (
  set "BUNDLE=%REPO%\fixtures\sample-native"
) else (
  set "BUNDLE=%~1"
)

echo [MotionBridge] bundle: %BUNDLE%
"%UNITY_EXE%" -batchmode -quit -projectPath "%PROJECT%" -executeMethod FeshX.MotionBridge.Editor.CLI.ImportCommand.Run -mbBundle "%BUNDLE%" -mbOut "Assets/Generated" -logFile "%REPO%\work\unity-import.log"

set "CODE=%ERRORLEVEL%"
echo [MotionBridge] exit code: %CODE%
echo [MotionBridge] log: %REPO%\work\unity-import.log
exit /b %CODE%
