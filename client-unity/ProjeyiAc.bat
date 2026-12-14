@echo off
rem Unity projesini Hub olmadan acar. Cift tikla.
rem Unity baska bir klasore kurulduysa asagidaki UNITY satirini duzelt.
setlocal
set "VER=6000.3.30f1"
set "UNITY="
for %%P in (
  "%ProgramFiles%\Unity %VER%\Editor\Unity.exe"
  "%ProgramFiles%\Unity\Hub\Editor\%VER%\Editor\Unity.exe"
  "%ProgramFiles%\Unity\%VER%\Editor\Unity.exe"
  "%ProgramFiles%\Unity\Editor\Unity.exe"
) do if exist %%P if not defined UNITY set "UNITY=%%~P"

if not defined UNITY (
  echo Unity.exe araniyor, biraz surebilir...
  for /f "delims=" %%F in ('where /r "%ProgramFiles%" Unity.exe 2^>nul') do if not defined UNITY set "UNITY=%%F"
)
if not defined UNITY (
  echo Unity.exe bulunamadi. Bu dosyayi Not Defteri ile acip UNITY yolunu elle yaz.
  pause
  exit /b 1
)
echo Aciliyor: %UNITY%
start "" "%UNITY%" -projectPath "%~dp0."
