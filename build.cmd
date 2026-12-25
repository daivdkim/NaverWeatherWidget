@echo off
setlocal
set "ROOT=%~dp0"
set "BIN=%ROOT%bin"
if not exist "%BIN%" mkdir "%BIN%"

if not exist "%BIN%\Microsoft.Web.WebView2.Core.dll" goto :fetch_deps
if not exist "%BIN%\Microsoft.Web.WebView2.WinForms.dll" goto :fetch_deps
if not exist "%BIN%\WebView2Loader.dll" goto :fetch_deps
goto :build

:fetch_deps
powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT%scripts\setup-deps.ps1"
if errorlevel 1 exit /b %ERRORLEVEL%

:build
copy /Y "%ROOT%assets\app.ico" "%BIN%\app.ico" >nul
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:"%ROOT%assets\app.ico" /out:"%BIN%\NaverWeatherWidget.exe" ^
  /r:System.Windows.Forms.dll ^
  /r:System.Drawing.dll ^
  /r:System.Web.Extensions.dll ^
  /r:"%BIN%\Microsoft.Web.WebView2.Core.dll" ^
  /r:"%BIN%\Microsoft.Web.WebView2.WinForms.dll" ^
  "%ROOT%src\Program.cs" ^
  "%ROOT%src\SnapWidgetForm.cs" ^
  "%ROOT%src\WeatherForm.cs"
exit /b %ERRORLEVEL%
