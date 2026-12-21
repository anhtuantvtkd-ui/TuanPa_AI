@echo off
setlocal enabledelayedexpansion

echo ========================================================
echo       BUILD TVXD.MEPS V4 - AUTOMATIC COMPILER
echo ========================================================

set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "ILASM=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\ilasm.exe"
set "ILDASM=C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\ildasm.exe"
set "ACAD_DIR=C:\Program Files\Autodesk\AutoCAD 2021"

set "TOOLS_DIR=%~dp0"
set "SRC_TOADO=%TOOLS_DIR%..\src\Toado\ToadoPart.cs"
set "SRC_VIETCHU=%TOOLS_DIR%..\src\Vietchu\VietchuPart.cs"
set "SRC_TAGSEQ=%TOOLS_DIR%..\src\TagSeq\TagSeqPart.cs"
set "SRC_PALETTE=%TOOLS_DIR%..\src\Palette\ModernThemeEngine.cs"
set "SRC_HTKT_WIRE=%TOOLS_DIR%..\src\Modules\HtktWireFix027.cs"
set "SRC_BDGKL=%TOOLS_DIR%..\src\Modules\BdgklInputTab.cs"
set "BASE_IL=%TOOLS_DIR%base\meps_orig.il"
set "BASE_RES=%TOOLS_DIR%base\meps_orig.res"
set "RELEASE_DLL=%TOOLS_DIR%..\release\TVXD.BG_V4\MEPS060\TVXD.Meps.dll"

echo [1/8] Compiling ToadoPart.cs...
"%CSC%" /target:library /out:"%TOOLS_DIR%ToadoPart.dll" /r:"%ACAD_DIR%\acdbmgd.dll" /r:"%ACAD_DIR%\acmgd.dll" /r:"%ACAD_DIR%\accoremgd.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%SRC_TOADO%"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to compile ToadoPart.cs
    exit /b 1
)

echo [2/8] Compiling VietchuPart.cs...
"%CSC%" /target:library /out:"%TOOLS_DIR%VietchuPart.dll" /r:"%ACAD_DIR%\acdbmgd.dll" /r:"%ACAD_DIR%\acmgd.dll" /r:"%ACAD_DIR%\accoremgd.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%SRC_VIETCHU%"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to compile VietchuPart.cs
    exit /b 1
)

echo [3/8] Compiling TagSeqPart.cs...
"%CSC%" /target:library /out:"%TOOLS_DIR%TagSeqPart.dll" /r:"%ACAD_DIR%\acdbmgd.dll" /r:"%ACAD_DIR%\acmgd.dll" /r:"%ACAD_DIR%\accoremgd.dll" /r:System.Core.dll "%SRC_TAGSEQ%"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to compile TagSeqPart.cs
    exit /b 1
)

echo [4/8] Compiling ModernThemeEngine.cs and HtktWireFix027.cs...
"%CSC%" /target:library /out:"%TOOLS_DIR%ModernThemeEngine.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll "%SRC_PALETTE%"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to compile ModernThemeEngine.cs
    exit /b 1
)
"%CSC%" /target:library /out:"%TOOLS_DIR%HtktWireFix027.dll" /r:"%ACAD_DIR%\acdbmgd.dll" /r:"%ACAD_DIR%\acmgd.dll" /r:"%ACAD_DIR%\accoremgd.dll" "%SRC_HTKT_WIRE%"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to compile HtktWireFix027.cs
    exit /b 1
)

set "SRC_FLOOR_SECTION=%TOOLS_DIR%..\src\Modules\ElevationSection032.cs"
set "SRC_DEVICE_HEIGHTS=%TOOLS_DIR%..\src\Modules\DeviceHeightsDialog033.cs"
set "SRC_PIPE_RULES=%TOOLS_DIR%..\src\Modules\PipeRulesPanel041.cs"
set "SRC_SPLIT_VIEW=%TOOLS_DIR%..\src\Modules\BdgklSplitView050.cs"
set "OPENXML_DIR=%TOOLS_DIR%..\release\TVXD.BG_V4\MEPS060"
"%CSC%" /target:library /nowarn:0436 /out:"%TOOLS_DIR%BdgklInputTab.dll" /r:"%RELEASE_DLL%" /r:"%ACAD_DIR%\acdbmgd.dll" /r:"%ACAD_DIR%\acmgd.dll" /r:"%ACAD_DIR%\accoremgd.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:"%OPENXML_DIR%\DocumentFormat.OpenXml.dll" /r:"%OPENXML_DIR%\DocumentFormat.OpenXml.Framework.dll" "%SRC_BDGKL%" "%SRC_FLOOR_SECTION%" "%SRC_DEVICE_HEIGHTS%" "%SRC_PIPE_RULES%" "%SRC_SPLIT_VIEW%" /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll" /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll" /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" "%TOOLS_DIR%..\src\Modules\BdgklZones042.cs" "%TOOLS_DIR%..\src\Modules\BdgklXrefRegions042.cs" "%TOOLS_DIR%..\src\Modules\BdgklXrefLayers042.cs" "%TOOLS_DIR%..\src\Modules\LightGridPick062.cs"
if errorlevel 1 (
    echo [ERROR] Failed to compile BdgklInputTab.cs
    exit /b 1
)

echo [5/8] Disassembling DLLs to IL...
"%ILDASM%" /out:"%TOOLS_DIR%ToadoPart.il" "%TOOLS_DIR%ToadoPart.dll"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to disassemble ToadoPart.dll
    exit /b 1
)
"%ILDASM%" /out:"%TOOLS_DIR%VietchuPart.il" "%TOOLS_DIR%VietchuPart.dll"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to disassemble VietchuPart.dll
    exit /b 1
)
"%ILDASM%" /out:"%TOOLS_DIR%TagSeqPart.il" "%TOOLS_DIR%TagSeqPart.dll"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to disassemble TagSeqPart.dll
    exit /b 1
)
"%ILDASM%" /out:"%TOOLS_DIR%ModernThemeEngine.il" "%TOOLS_DIR%ModernThemeEngine.dll"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to disassemble ModernThemeEngine.dll
    exit /b 1
)
"%ILDASM%" /out:"%TOOLS_DIR%HtktWireFix027.il" "%TOOLS_DIR%HtktWireFix027.dll"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to disassemble HtktWireFix027.dll
    exit /b 1
)

"%ILDASM%" /out:"%TOOLS_DIR%BdgklInputTab.il" "%TOOLS_DIR%BdgklInputTab.dll"
if errorlevel 1 (
    echo [ERROR] Failed to disassemble BdgklInputTab.dll
    exit /b 1
)

echo [6/8] Merging into Base IL...
"%CSC%" /out:"%TOOLS_DIR%merge_toado.exe" "%TOOLS_DIR%merge_toado.cs" "%TOOLS_DIR%..\src\Modules\HtktStandards042.cs"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to compile merge_toado.cs
    exit /b 1
)
"%TOOLS_DIR%merge_toado.exe"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to merge IL
    exit /b 1
)

echo [7/8] Assembling final TVXD.Meps.dll...
"%ILASM%" /dll /quiet /res:"%BASE_RES%" /out:"%TOOLS_DIR%TVXD.Meps.Merged.dll" "%TOOLS_DIR%meps_final.il"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to assemble TVXD.Meps.Merged.dll
    exit /b 1
)

copy /y "%TOOLS_DIR%TVXD.Meps.Merged.dll" "%RELEASE_DLL%" >nul
if %errorlevel% neq 0 (
    echo [ERROR] Failed to copy TVXD.Meps.Merged.dll to release
    exit /b 1
)

echo [8/8] Updating release SHA256 checksums...
"%CSC%" /out:"%TOOLS_DIR%update_v4.exe" "%TOOLS_DIR%update_v4.cs"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to compile update_v4.cs
    exit /b 1
)
"%TOOLS_DIR%update_v4.exe"
if %errorlevel% neq 0 (
    echo [ERROR] Failed to run update_v4.exe
    exit /b 1
)

REM Cleanup temporary files
del /q "%TOOLS_DIR%BdgklInputTab.dll" "%TOOLS_DIR%BdgklInputTab.il" 2>nul
del /q "%TOOLS_DIR%ToadoPart.dll" "%TOOLS_DIR%ToadoPart.il" "%TOOLS_DIR%ToadoPart.res" 2>nul
del /q "%TOOLS_DIR%VietchuPart.dll" "%TOOLS_DIR%VietchuPart.il" "%TOOLS_DIR%VietchuPart.res" 2>nul
del /q "%TOOLS_DIR%TagSeqPart.dll" "%TOOLS_DIR%TagSeqPart.il" "%TOOLS_DIR%TagSeqPart.res" 2>nul
del /q "%TOOLS_DIR%ModernThemeEngine.dll" "%TOOLS_DIR%ModernThemeEngine.il" "%TOOLS_DIR%ModernThemeEngine.res" 2>nul
del /q "%TOOLS_DIR%merge_toado.exe" "%TOOLS_DIR%update_v4.exe" 2>nul
del /q "%TOOLS_DIR%TVXD.Meps.Merged.dll" "%TOOLS_DIR%meps_final.il" 2>nul

echo ========================================================
echo       BUILD V4 COMPLETED SUCCESSFULLY!
echo  Release payload: %RELEASE_DLL%
echo ========================================================
