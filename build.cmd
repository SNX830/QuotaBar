@echo off
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /win32manifest:app.manifest /lib:"%fx%\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Drawing.dll,System.Windows.Forms.dll /out:QuotaBar.exe App.cs Panel.cs Usage.cs Tests.cs Setup.cs Previews.cs
exit /b %errorlevel%

