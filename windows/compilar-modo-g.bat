@echo off
rem Compila o programa da tecla G com o compilador C# que ja vem no Windows.
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Compilador do .NET Framework nao encontrado: %CSC%
  exit /b 1
)
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /warnaserror+ /win32manifest:G15-ModoG.manifest /reference:System.Management.dll /out:G15-ModoG.exe G15-ModoG.cs
