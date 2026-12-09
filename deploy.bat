@echo off
rem ============================================================
rem  Деплой: свежая сборка -> zip в папке dist\
rem    deploy.bat                  - собрать и упаковать в dist\CardGames_win64_ГГГГММДД_ЧЧММ.zip
rem    deploy.bat D:\Games\Shared  - плюс скопировать архив в указанную папку
rem                                  (сетевая шара, флешка, синхронизируемая папка и т.п.)
rem ============================================================
setlocal
chcp 65001 >nul
cd /d "%~dp0"

call "%~dp0build.bat"
if errorlevel 1 (
    echo [ОШИБКА] Деплой отменён — сборка упала.
    exit /b 1
)

if not exist dist mkdir dist
for /f %%i in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmm"') do set STAMP=%%i
set "ZIP=dist\CardGames_win64_%STAMP%.zip"

rem отладочные символы в архив не кладём
powershell -NoProfile -Command ^
  "$ErrorActionPreference = 'Stop';" ^
  "try {" ^
  "  $src = Get-ChildItem 'Build\Windows' | Where-Object { $_.Name -notlike '*DoNotShip*' -and $_.Name -notlike '*BurstDebugInformation*' };" ^
  "  Compress-Archive -Path $src.FullName -DestinationPath '%ZIP%' -Force" ^
  "} catch { Write-Host $_; if (Test-Path '%ZIP%') { Remove-Item '%ZIP%' }; exit 1 }"
if errorlevel 1 (
    echo [ОШИБКА] Не удалось создать архив
    exit /b 1
)
echo [OK] Архив: %ZIP%

if not "%~1"=="" (
    if not exist "%~1" mkdir "%~1"
    copy /y "%ZIP%" "%~1\" >nul
    if errorlevel 1 (
        echo [ОШИБКА] Не удалось скопировать в %~1
        exit /b 1
    )
    echo [OK] Скопировано в %~1
)
exit /b 0
