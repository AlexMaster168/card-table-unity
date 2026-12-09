@echo off
rem ============================================================
rem  Компиляция и сборка Windows-версии (Build\Windows\CardGames.exe)
rem  Путь к Unity можно переопределить переменной UNITY_PATH
rem ============================================================
setlocal
chcp 65001 >nul
cd /d "%~dp0"

if "%UNITY_PATH%"=="" set "UNITY_PATH=C:\Program Files\Unity\Hub\Editor\6000.0.77f1\Editor\Unity.exe"
if not exist "%UNITY_PATH%" (
    echo [ОШИБКА] Не найден Unity: %UNITY_PATH%
    echo Укажи путь: set UNITY_PATH=...\Unity.exe
    exit /b 1
)

tasklist /FI "IMAGENAME eq CardGames.exe" 2>nul | find /I "CardGames.exe" >nul
if not errorlevel 1 (
    echo [ОШИБКА] Игра CardGames.exe запущена — закрой её, иначе файлы сборки заблокированы.
    exit /b 1
)

if not exist Logs mkdir Logs
echo Сборка... (лог: Logs\build.log, закрой редактор Unity с этим проектом, если открыт)

start "" /wait "%UNITY_PATH%" -batchmode -nographics -quit ^
    -projectPath "%~dp0CardGames" ^
    -executeMethod ProjectSetup.BuildWindows ^
    -buildPath "%~dp0Build\Windows\CardGames.exe" ^
    -logFile "%~dp0Logs\build.log"

if not exist "Build\Windows\CardGames.exe" (
    echo [ОШИБКА] Сборка не удалась. Ошибки компиляции:
    findstr /C:"error CS" /C:"Build Failed" /C:"Build failed" "Logs\build.log"
    exit /b 1
)
findstr /C:"[ProjectSetup] Build" "Logs\build.log"
findstr /C:"Build Succeeded" "Logs\build.log" >nul
if errorlevel 1 (
    echo [ОШИБКА] Сборка не удалась, смотри Logs\build.log
    exit /b 1
)
echo [OK] Готово: Build\Windows\CardGames.exe
exit /b 0
