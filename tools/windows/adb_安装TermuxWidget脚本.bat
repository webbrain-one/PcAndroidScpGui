@echo off
setlocal enabledelayedexpansion

set LOG=%~dp0adb_install_termux_widget.log
echo ============================== > "%LOG%"
echo [%date% %time%] Start >> "%LOG%"

REM ==============================================================
REM Purpose:
REM - Push 2 scripts to Termux:Widget folder: ~/.shortcuts/
REM - If pushing to /data/data/... fails, fallback to /sdcard/Download/
REM Prerequisites:
REM - Termux + Termux:Widget installed
REM - USB debugging enabled and authorized
REM - adb available (either in PATH or in .\platform-tools\adb.exe)
REM ==============================================================

set SCRIPT_DIR=%~dp0
set ANDROID_SRC_DIR=%SCRIPT_DIR%..\..\android\termux

REM -------- locate scripts (avoid non-ascii filename issues in .bat) --------
set SRC_START=
set SRC_STOP=

for /f "delims=" %%f in ('dir /b /a:-d "%ANDROID_SRC_DIR%\SSH-*.sh" 2^>nul') do (
  echo Found script: %%f>> "%LOG%"
  echo %%f | findstr /i "启动" >nul
  if !errorlevel! == 0 set SRC_START=%ANDROID_SRC_DIR%\%%f
  echo %%f | findstr /i "停止" >nul
  if !errorlevel! == 0 set SRC_STOP=%ANDROID_SRC_DIR%\%%f
)

REM If Chinese keywords cannot be matched due to encoding, fallback to 1st/2nd file order.
if "%SRC_START%"=="" (
  for /f "delims=" %%f in ('dir /b /a:-d /o:n "%ANDROID_SRC_DIR%\SSH-*.sh" 2^>nul') do (
    if "!SRC_START!"=="" set SRC_START=%ANDROID_SRC_DIR%\%%f
  )
)
if "%SRC_STOP%"=="" (
  set _COUNT=0
  for /f "delims=" %%f in ('dir /b /a:-d /o:n "%ANDROID_SRC_DIR%\SSH-*.sh" 2^>nul') do (
    set /a _COUNT+=1
    if !_COUNT! == 2 set SRC_STOP=%ANDROID_SRC_DIR%\%%f
  )
)

REM -------- locate adb --------
set ADB=
if exist "%~dp0platform-tools\adb.exe" set ADB=%~dp0platform-tools\adb.exe
if "%ADB%"=="" (
  for /f "delims=" %%i in ('where adb 2^>nul') do (
    set ADB=%%i
    goto :adb_found
  )
)
:adb_found

if "%ADB%"=="" (
  echo [WARN] adb.exe not found. Trying to download platform-tools...
  echo [WARN] adb.exe not found.>> "%LOG%"

  call :download_platform_tools
  if errorlevel 1 (
    echo [ERROR] Failed to download platform-tools.
    echo Please install Android Platform-Tools manually, or put adb into PATH.
    echo Tip: place adb.exe at: %~dp0platform-tools\adb.exe
    echo [ERROR] download failed.>> "%LOG%"
    echo.
    echo Log: %LOG%
    pause
    exit /b 1
  )

  if exist "%~dp0platform-tools\adb.exe" (
    set ADB=%~dp0platform-tools\adb.exe
    echo [INFO] Download OK. Using adb: %ADB%
    echo [INFO] Download OK. Using adb: %ADB%>> "%LOG%"
  ) else (
    echo [ERROR] platform-tools downloaded, but adb.exe not found.
    echo [ERROR] adb.exe not found after download.>> "%LOG%"
    echo.
    echo Log: %LOG%
    pause
    exit /b 1
  )
)

echo Using adb: %ADB%>> "%LOG%"

if not exist "%SRC_START%" (
  echo [ERROR] File not found: %SRC_START%
  echo [ERROR] File not found: %SRC_START%>> "%LOG%"
  echo.
  echo Log: %LOG%
  pause
  exit /b 1
)
if not exist "%SRC_STOP%" (
  echo [ERROR] File not found: %SRC_STOP%
  echo [ERROR] File not found: %SRC_STOP%>> "%LOG%"
  echo.
  echo Log: %LOG%
  pause
  exit /b 1
)

echo [1/5] Checking device...
echo [1/5] Checking device...>> "%LOG%"
"%ADB%" devices > "%TEMP%\adb_devices.txt" 2>> "%LOG%"
type "%TEMP%\adb_devices.txt"
type "%TEMP%\adb_devices.txt" >> "%LOG%"

findstr /R /C:"[0-9A-Fa-f][0-9A-Fa-f]*[ ][ ]*device" "%TEMP%\adb_devices.txt" >nul
if errorlevel 1 (
  echo [ERROR] No authorized device found.
  echo If you see 'unauthorized', please unlock phone and accept USB debugging authorization.
  echo [ERROR] No authorized device found.>> "%LOG%"
  echo.
  echo Log: %LOG%
  pause
  exit /b 1
)

echo [2/5] Try pushing to Termux private dir (~/.shortcuts) ...
echo [2/5] Try pushing to Termux private dir ...>> "%LOG%"
"%ADB%" shell "mkdir -p /data/data/com.termux/files/home/.shortcuts" 1>nul 2>>"%LOG%"

"%ADB%" push "%SRC_START%" "/data/data/com.termux/files/home/.shortcuts/SSH-start.sh" 1>nul 2>>"%LOG%"
set PUSH1_ERR=%errorlevel%
"%ADB%" push "%SRC_STOP%" "/data/data/com.termux/files/home/.shortcuts/SSH-stop.sh" 1>nul 2>>"%LOG%"
set PUSH2_ERR=%errorlevel%

if %PUSH1_ERR%==0 if %PUSH2_ERR%==0 (
  echo [3/5] Push OK. Setting chmod +x ...
  echo [3/5] Push OK. chmod +x ...>> "%LOG%"
  "%ADB%" shell "chmod +x /data/data/com.termux/files/home/.shortcuts/SSH-start.sh /data/data/com.termux/files/home/.shortcuts/SSH-stop.sh" 1>nul 2>>"%LOG%"
  echo [DONE] Installed to Termux:Widget dir.
  echo Add Termux:Widget on home screen, you should see 2 shortcuts.
  echo [DONE] Installed to Termux:Widget dir.>> "%LOG%"
  echo.
  echo Log: %LOG%
  pause
  exit /b 0
)

echo [WARN] Push to /data/data/com.termux failed. Fallback to /sdcard/Download ...
echo [WARN] Push to /data/data/com.termux failed.>> "%LOG%"

echo [4/5] Push to /sdcard/Download/ ...
echo [4/5] Push to /sdcard/Download/ ...>> "%LOG%"
"%ADB%" push "%SRC_START%" "/sdcard/Download/SSH-start.sh" 1>nul 2>>"%LOG%"
if errorlevel 1 (
  echo [ERROR] push to /sdcard/Download failed.
  echo [ERROR] push to /sdcard/Download failed.>> "%LOG%"
  echo.
  echo Log: %LOG%
  pause
  exit /b 1
)
"%ADB%" push "%SRC_STOP%" "/sdcard/Download/SSH-stop.sh" 1>nul 2>>"%LOG%"
if errorlevel 1 (
  echo [ERROR] push to /sdcard/Download failed.
  echo [ERROR] push to /sdcard/Download failed.>> "%LOG%"
  echo.
  echo Log: %LOG%
  pause
  exit /b 1
)

echo [5/5] Fallback done.
echo [5/5] Fallback done.>> "%LOG%"
echo.
echo Next, run these commands in Termux:
echo   termux-setup-storage
echo   mkdir -p ^~/.shortcuts
echo   cp ^~/storage/shared/Download/SSH-start.sh ^~/.shortcuts/
echo   cp ^~/storage/shared/Download/SSH-stop.sh ^~/.shortcuts/
echo   chmod +x ^~/.shortcuts/SSH-start.sh ^~/.shortcuts/SSH-stop.sh
echo.
echo Then add Termux:Widget on home screen.
echo.
echo Log: %LOG%
pause
exit /b 0

REM ==============================================================
REM Functions
REM ==============================================================
:download_platform_tools
set PT_DIR=%~dp0platform-tools
set PT_ZIP=%~dp0platform-tools.zip

if exist "%PT_DIR%\adb.exe" (
  echo [INFO] platform-tools already exists.>> "%LOG%"
  exit /b 0
)

echo [INFO] Downloading platform-tools...>> "%LOG%"

REM Use PowerShell to download and unzip
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; $u='https://dl.google.com/android/repository/platform-tools-latest-windows.zip'; $zip='%PT_ZIP%'; $dir='%PT_DIR%'; if(Test-Path $zip){Remove-Item $zip -Force}; Invoke-WebRequest -Uri $u -OutFile $zip; if(Test-Path $dir){Remove-Item $dir -Recurse -Force}; Expand-Archive -Path $zip -DestinationPath '%~dp0' -Force; if(Test-Path (Join-Path '%~dp0' 'platform-tools')){} else { throw 'platform-tools folder missing after unzip' }" >> "%LOG%" 2>&1
if errorlevel 1 exit /b 1

REM Cleanup zip to save space
if exist "%PT_ZIP%" del /f /q "%PT_ZIP%" >nul 2>nul

exit /b 0
