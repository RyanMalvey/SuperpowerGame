@echo off
setlocal
cd /d "%~dp0"
set "DOTNET_ROOT=%~dp0.tools\dotnet"
set "DOTNET_CLI_HOME=%~dp0.tools\dotnet-home"
set "NUGET_PACKAGES=%~dp0.tools\packages"
set "APPDATA=%~dp0.tools\profile"
set "LOCALAPPDATA=%~dp0.tools\local"
set "PATH=%DOTNET_ROOT%;%PATH%"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_GENERATE_ASPNET_CERTIFICATE=false"
set "GODOT_EDITOR=%~dp0.tools\godot\Godot_v4.5-stable_mono_win64\Godot_v4.5-stable_mono_win64.exe"
if not exist "%DOTNET_ROOT%\dotnet.exe" goto missing_tools
if not exist "%GODOT_EDITOR%" goto missing_tools
echo Building Superpower Physics MVP...
"%DOTNET_ROOT%\dotnet.exe" build SuperpowerGame.csproj --nologo
if errorlevel 1 (
    echo Build failed. See the messages above.
    pause
    exit /b 1
)
if /I "%~1"=="--check" exit /b 0
start "" "%GODOT_EDITOR%" --editor --path "%~dp0."
exit /b 0

:missing_tools
echo The local Godot .NET editor or .NET SDK is missing.
echo Install Godot 4.5 .NET and the .NET 8 SDK, then import the root project.godot.
echo See README.md for setup instructions.
pause
exit /b 1
