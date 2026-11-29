@echo off
setlocal
pushd "%~dp0"
if errorlevel 1 (
    echo Could not open the source folder.
    pause
    exit /b 1
)

set "VIEWER_DOTNET="
set "VIEWER_TOOLS=%LOCALAPPDATA%\3dviewr"
call :find_sdk "%VIEWER_TOOLS%\dotnet\dotnet.exe"
call :find_sdk "%ProgramFiles%\dotnet\x64\dotnet.exe"
call :find_sdk "%ProgramFiles%\dotnet\dotnet.exe"
call :find_sdk "%USERPROFILE%\.dotnet\dotnet.exe"
if not defined VIEWER_DOTNET for /f "delims=" %%D in ('where dotnet.exe 2^>nul') do call :find_sdk "%%D"
if not defined VIEWER_DOTNET goto :missing_sdk

if not defined FOV_ESTIMATOR_CXX if exist "%VIEWER_TOOLS%\w64devkit\bin\g++.exe" set "FOV_ESTIMATOR_CXX=%VIEWER_TOOLS%\w64devkit\bin\g++.exe"

"%VIEWER_DOTNET%" run --project "ControlCenter\ControlCenter.csproj" -c Release -p:Platform=x64
if errorlevel 1 goto :failed

popd
exit /b 0

:find_sdk
if defined VIEWER_DOTNET exit /b 0
if not exist "%~1" exit /b 0
"%~1" --list-sdks 2>nul | findstr /b /c:"8." >nul
if not errorlevel 1 set "VIEWER_DOTNET=%~1"
exit /b 0

:missing_sdk
echo Install the .NET 8 SDK for Windows x64 and try again.
goto :finish_error

:failed
echo Control Center could not start. See the error above.

:finish_error
popd
pause
exit /b 1
