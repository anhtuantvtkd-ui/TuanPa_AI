@echo off
setlocal
echo [TVXD] TVXD.BG V38 - VUNG THIET KE
tasklist /FI "IMAGENAME eq acad.exe" 2>NUL | find /I "acad.exe" >NUL
if not errorlevel 1 goto open
tasklist /FI "IMAGENAME eq accoreconsole.exe" 2>NUL | find /I "accoreconsole.exe" >NUL
if not errorlevel 1 goto open
"%~dp0CAI_DAT.exe" %*
exit /b %ERRORLEVEL%
:open
echo Hay luu ban ve va dong AutoCAD truoc khi cai.
pause
exit /b 1
