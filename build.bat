@echo off
dotnet build -c Debug
if %errorlevel% neq 0 (
    echo BUILD FAILED
    pause
    exit /b 1
)
copy /Y "bin\Debug\netstandard2.1\YunDebugMenu.dll" "C:\Program Files (x86)\Steam\steamapps\common\Yunyun_Syndrome\Mods\YunDebugMenu.dll"
echo Done. Restart the game.