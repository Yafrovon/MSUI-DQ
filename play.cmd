@echo off
setlocal
cd /d "%~dp0" || exit /b 1
rem ENG-01, PIPE-01/02: use the local Godot .NET runtime and compiled game data.
if not defined GODOT_MONO set "GODOT_MONO=%CD%\..\SuperUI-ARPG\_work\tools\godot-4.6.3\Godot_v4.6.3-stable_mono_win64\Godot_v4.6.3-stable_mono_win64.exe"
if not exist "%GODOT_MONO%" (
    echo Set GODOT_MONO to the full path of your Godot 4.6.3 .NET executable.
    goto failed
)
if not defined FPS_WORLD set "FPS_WORLD=%CD%\_work\world\brd\world.json"
if not exist "%FPS_WORLD%" (
    echo Missing world "%FPS_WORLD%". Run tools\compile-data.ps1 or set FPS_WORLD.
    goto failed
)
if not exist "godot\.godot\mono\temp\bin\Debug\Fps.Client.dll" (
    dotnet build godot\Fps.Client.csproj || goto failed
)
start "" "%GODOT_MONO%" --path "%CD%\godot"
if not errorlevel 1 exit /b 0

:failed
pause
exit /b 1
