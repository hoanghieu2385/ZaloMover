@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Khong tim thay csc.exe ^(can Windows 10/11 ^)
  exit /b 1
)
"%CSC%" /nologo /target:winexe /codepage:65001 /optimize+ /out:"%~dp0ZaloMover.exe" "%~dp0src\ZaloMover.cs" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll
if errorlevel 1 exit /b 1
echo Da build: %~dp0ZaloMover.exe
