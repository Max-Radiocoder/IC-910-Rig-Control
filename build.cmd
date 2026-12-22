@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo .NET Framework compiler not found. & exit /b 1)
if not exist Portable mkdir Portable
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /out:Portable\IC910RigControl.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Source\Rig.cs Source\Civ.cs Source\MainForm.cs
if errorlevel 1 exit /b 1
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /out:IC910RigControl-Setup.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /resource:Portable\IC910RigControl.exe,AppPayload /resource:README.txt,ReadmePayload Source\Setup.cs
if errorlevel 1 exit /b 1
"%CSC%" /nologo /target:exe /main:IC910.Test /out:Tests\Tests.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Source\Rig.cs Source\Civ.cs Source\MainForm.cs Tests\Tests.cs
if errorlevel 1 exit /b 1
Tests\Tests.exe
exit /b %errorlevel%
