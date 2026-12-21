@echo off
setlocal
set "ROOT=%~dp0.."
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" set "FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FW%\csc.exe" (
  echo Khong tim thay csc.exe ^(can Windows 10/11 ^)
  exit /b 1
)
"%FW%\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /out:"%ROOT%\ZaloMover.exe" "%~dp0ZaloMover.cs" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:"%FW%\Microsoft.CSharp.dll"
if errorlevel 1 exit /b 1
echo Da build: %ROOT%\ZaloMover.exe
