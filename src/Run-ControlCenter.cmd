@echo off
setlocal
pushd "%~dp0"
if errorlevel 1 (
    echo Could not open the source folder.
    pause
    exit /b 1
)

set "VIEWER_DOTNET=dotnet.exe"
if exist "%ProgramFiles%\dotnet\x64\dotnet.exe" (
    set "VIEWER_DOTNET=%ProgramFiles%\dotnet\x64\dotnet.exe"
) else (
    where dotnet.exe >nul 2>&1
    if errorlevel 1 goto :missing_sdk
)

"%VIEWER_DOTNET%" build "FovCorrection\FovCorrection.csproj" -c Debug -p:Platform=x64
if errorlevel 1 goto :failed

"%VIEWER_DOTNET%" run --project "ControlCenter\ControlCenter.csproj" -c Debug -p:Platform=x64 --no-build
if errorlevel 1 goto :failed

popd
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
