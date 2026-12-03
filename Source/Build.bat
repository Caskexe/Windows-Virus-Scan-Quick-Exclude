@echo off
rem Builds Quick Exclude.exe with the compiler included in Windows 10 (.NET Framework 4)
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /out:"..\Quick Exclude.exe" /win32icon:app.ico /resource:app.ico,app.ico /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll "Quick Exclude.cs"
if errorlevel 1 (echo Build failed) else (echo Built "Quick Exclude.exe")
pause
