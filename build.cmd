@echo off
setlocal
cd /d "%~dp0"
set "sdk=%~1"
if not defined sdk set "sdk=%USERPROFILE%\.nuget\packages\microsoft.web.webview2\1.0.3719.77"
if not exist "%sdk%\lib\net462\Microsoft.Web.WebView2.Core.dll" goto missing
if not exist "%sdk%\runtimes\win-x64\native\WebView2Loader.dll" goto missing
copy /y "%sdk%\lib\net462\Microsoft.Web.WebView2.Core.dll" . || exit /b 1
copy /y "%sdk%\runtimes\win-x64\native\WebView2Loader.dll" . || exit /b 1
"%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /reference:Microsoft.Web.WebView2.Core.dll /resource:home.html /resource:route.js /r:System.Web.Extensions.dll /lib:"%windir%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /out:Orbit.exe Orbit.cs
exit /b %errorlevel%
:missing
echo See README.md for the WebView2 SDK. Pass its extracted folder to build.cmd.
exit /b 1
