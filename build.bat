@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /out:ram-clear.exe /win32icon:app.ico /win32manifest:app.manifest /resource:docs\icon.png,logo.png /r:System.Windows.Forms.dll /r:System.Drawing.dll *.cs
