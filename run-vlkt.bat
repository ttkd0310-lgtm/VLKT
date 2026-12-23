@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "GODOT=%~dp0..\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
if exist "%~dp0..\_tools\dotnet\dotnet.exe" (set "DOTNET_ROOT=%~dp0..\_tools\dotnet" & set "PATH=%~dp0..\_tools\dotnet;%PATH%" & set "DOTNET_MULTILEVEL_LOOKUP=0")
where dotnet >nul 2>nul || (echo [LOI] Chua cai .NET SDK. Tai .NET 8 SDK tai https://dotnet.microsoft.com/download & pause & exit /b 1)
dotnet --list-sdks
echo === Build C# ===
dotnet build game\VLKT.csproj -c Debug > run-vlkt.log 2>&1 || (type run-vlkt.log & echo [LOI] Build that bai & pause & exit /b 1)
echo === Import tai nguyen (lan dau hoi lau) ===
"%GODOT%" --headless --path game --import >> run-vlkt.log 2>&1
rem Don bo nho tung phan nho (32 MB) thay vi doi vai tram MB: moi lan don ngan hon nhieu, game khong khung.
set "DOTNET_GCgen0size=0x2000000"
set "DOTNET_GCgen0MaxBudget=0x2000000"
echo === Chay game ===
"%GODOT%" --path game --log-file "%~dp0game-run.log"
echo Game da dong. Ma thoat: %ERRORLEVEL%
pause
