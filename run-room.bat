@echo off
setlocal
cd /d "%~dp0"
set "GODOT=%~dp0Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
if not exist "%GODOT%" set "GODOT=%~dp0..\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
if not exist "%GODOT%" (echo Khong tim thay Godot 4.7.2 Mono & pause & exit /b 1)
dotnet build game\VLKT.csproj -v q || (pause & exit /b 1)
echo Giu cua so nay de duy tri phong. Vao game nhu khach qua 127.0.0.1 hoac Radmin VPN.
set "DOTNET_GCgen0size=0x2000000"
set "DOTNET_GCgen0MaxBudget=0x2000000"
"%GODOT%" --headless --path game -- host-dedicated
if errorlevel 1 pause
