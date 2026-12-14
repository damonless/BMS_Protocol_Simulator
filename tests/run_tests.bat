@echo off
echo ===================================================================
echo   Running BMS Protocol Simulator Self-Tests (.NET 4.0)
echo ===================================================================

set CSC="C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist %CSC% (
    set CSC="C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
if not exist %CSC% (
    echo [ERROR] csc.exe not found!
    exit /b 1
)

set ROOT=%~dp0..\
%CSC% /nologo /warn:4 /warnaserror /target:exe /platform:anycpu /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"%~dp0BmsSelfTests.exe" "%ROOT%BmsDataModel.cs" "%ROOT%ParameterValidator.cs" "%ROOT%ProtocolRegisterMaps.cs" "%ROOT%ProtocolDissector.cs" "%ROOT%BmsProtocols.cs" "%ROOT%MasterCaptureModels.cs" "%ROOT%MasterPollingEngine.cs" "%ROOT%MasterModbusCodecs.cs" "%ROOT%MasterPylonJbdCodecs.cs" "%ROOT%CaptureReportExporter.cs" "%ROOT%DashboardFieldCatalog.cs" "%ROOT%MasterDashboardControl.cs" "%ROOT%SerialCommManager.cs" "%~dp0BmsSelfTests.cs"
set CSC_ERR=%ERRORLEVEL%
if %CSC_ERR% neq 0 (
    echo [ERROR] Test compilation failed! ^(exit code: %CSC_ERR%^)
    exit /b %CSC_ERR%
)

"%~dp0BmsSelfTests.exe"
set TEST_ERR=%ERRORLEVEL%
exit /b %TEST_ERR%
