@echo off
setlocal
pushd "%~dp0" || exit /b 1
if "%~1"=="" (
    echo Usage: build-installer.cmd PATH_TO_WIX_3_BIN
    exit /b 1
)
set "wixbin=%~f1"
if not exist "%wixbin%\light.exe" (
    echo WiX Toolset 3 command-line tools are required.
    exit /b 1
)
call build.cmd test
if errorlevel 1 exit /b 1
if not exist dist mkdir dist
set "work=%TEMP%\ProxySwitch.Wix-%RANDOM%-%RANDOM%"
"%wixbin%\candle.exe" -nologo -arch x86 -out "%work%.wixobj" installer\ProxySwitch.wxs
if errorlevel 1 exit /b 1
rem ICE91 expects a shared install folder. This package is intentionally per-user.
"%wixbin%\light.exe" -nologo -ext WixUIExtension -cultures:zh-cn -sice:ICE91 -pdbout "%work%.wixpdb" -out dist\ProxySwitch-1.0.2.msi "%work%.wixobj"
set "result=%errorlevel%"
if exist "%work%.wixobj" del "%work%.wixobj"
if exist "%work%.wixpdb" del "%work%.wixpdb"
exit /b %result%
