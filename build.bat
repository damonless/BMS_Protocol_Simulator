@echo off
echo ===================================================================
echo   Compiling BMS Protocol Simulator (Standalone Executable)
echo ===================================================================

set CSC="C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist %CSC% (
    set CSC="C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
if not exist %CSC% (
    echo [ERROR] csc.exe not found!
    exit /b 1
)

set ICON_FLAG=
if exist "%~dp0app.ico" (
    set ICON_FLAG=/win32icon:"%~dp0app.ico"
)

%CSC% /target:winexe /platform:anycpu /optimize+ %ICON_FLAG% /out:"%~dp0BMS_Protocol_Simulator.exe" "%~dp0BmsDataModel.cs" "%~dp0ParameterValidator.cs" "%~dp0BmsProtocols.cs" "%~dp0ProtocolRegisterMaps.cs" "%~dp0ProtocolDissector.cs" "%~dp0MasterCaptureModels.cs" "%~dp0MasterPollingEngine.cs" "%~dp0MasterModbusCodecs.cs" "%~dp0MasterPylonJbdCodecs.cs" "%~dp0CaptureReportExporter.cs" "%~dp0DashboardFieldCatalog.cs" "%~dp0MasterDashboardControl.cs" "%~dp0SerialCommManager.cs" "%~dp0MainForm.cs"
set BUILD_ERR=%ERRORLEVEL%

if %BUILD_ERR% equ 0 (
    echo [SUCCESS] Build completed! Output: %~dp0BMS_Protocol_Simulator.exe
) else (
    echo [ERROR] Build failed! ^(exit code: %BUILD_ERR%^)
)
exit /b %BUILD_ERR%
