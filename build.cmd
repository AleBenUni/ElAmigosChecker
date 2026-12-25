@echo off
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%FX%\csc.exe" /nologo /target:winexe /optimize+ /platform:x64 /win32icon:"%~dp0src\app.ico" /win32manifest:"%~dp0src\app.manifest" /out:"%~dp0ElAmigosChecker.exe" /r:"%FX%\System.dll" /r:"%FX%\System.Core.dll" /r:"%FX%\System.Xml.dll" /r:"%FX%\System.Xaml.dll" /r:"%FX%\System.Drawing.dll" /r:"%FX%\System.Net.Http.dll" /r:"%FX%\System.Web.Extensions.dll" /r:"%FX%\System.Windows.Forms.dll" /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" "%~dp0src\*.cs"
exit /b %ERRORLEVEL%
