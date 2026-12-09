@echo off
rem ============================================================
rem  Запуск игры. Если сборки нет (или передан ключ /rebuild) — сначала собирает.
rem    run.bat            - запустить (собрать при необходимости)
rem    run.bat /rebuild   - пересобрать и запустить
rem    run.bat /editor    - открыть проект в редакторе Unity
rem ============================================================
setlocal
chcp 65001 >nul
cd /d "%~dp0"

if "%UNITY_PATH%"=="" set "UNITY_PATH=C:\Program Files\Unity\Hub\Editor\6000.0.77f1\Editor\Unity.exe"
if /i "%~1"=="/editor" (
    start "" "%UNITY_PATH%" -projectPath "%~dp0CardGames"
    exit /b 0
)

if /i "%~1"=="/rebuild" goto build
if not exist "Build\Windows\CardGames.exe" goto build
goto run

:build
call "%~dp0build.bat"
if errorlevel 1 (
    pause
    exit /b 1
)

:run
start "" "Build\Windows\CardGames.exe"
exit /b 0
