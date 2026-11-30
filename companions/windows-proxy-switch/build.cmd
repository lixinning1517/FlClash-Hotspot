@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%compiler%" (
    echo Windows .NET Framework 4.x compiler is required.
    exit /b 1
)
"%compiler%" /nologo /warnaserror+ /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32manifest:src\app.manifest /win32icon:src\ProxySwitch.ico /out:ProxySwitch.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll src\*.cs
if errorlevel 1 exit /b 1
"%compiler%" /nologo /warnaserror+ /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32manifest:src\app.manifest /win32icon:src\ProxySwitch.ico /out:Uninstall.exe /reference:System.Windows.Forms.dll installer\Uninstall.cs src\LoginStartup.cs
if errorlevel 1 exit /b 1
if /i not "%~1"=="test" exit /b 0
set "testexe=%TEMP%\ProxySwitch.Tests-%RANDOM%-%RANDOM%.exe"
"%compiler%" /nologo /warnaserror+ /codepage:65001 /optimize+ /main:ProxySwitch.ProxyTests /out:"%testexe%" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll src\*.cs installer\Uninstall.cs tests\*.cs
if errorlevel 1 exit /b 1
"%testexe%"
set "result=%errorlevel%"
del "%testexe%"
exit /b %result%
