@echo off
setlocal EnableExtensions EnableDelayedExpansion
title Tellus - Launcher Unico (WAMP / .NET 8+)

set "ROOT=%~dp0"
set "DATA=%ROOT%Data"
set "EXE=%ROOT%bin\Debug\net8.0-windows\Tellus.Desktop.exe"
set "PORT=3407"
if defined CANAL_PORTA set "PORT=%CANAL_PORTA%"

set "CMD=%~1"
if "%CMD%"=="" set "CMD=run"

if /i "%CMD%"=="help"  goto :help
if /i "%CMD%"=="-h"    goto :help
if /i "%CMD%"=="/?"    goto :help
if /i "%CMD%"=="saude" goto :do_saude
if /i "%CMD%"=="build" goto :do_build
if /i "%CMD%"=="canal" goto :do_canal
if /i "%CMD%"=="stop"  goto :do_stop
if /i "%CMD%"=="run"   goto :do_run

echo [ERRO] Comando desconhecido: %CMD%
goto :help

:help
echo.
echo ============================================================
echo   Tellus - Launcher Unico (WAMP / .NET 8+)
echo ============================================================
echo.
echo Uso: tellus.bat [comando]
echo.
echo   (sem arg)   Verifica WAMP, compila se precisar e abre o app
echo   build       Executa diagnostico + restore + build completo
echo   saude       Executa apenas o diagnostico de ambiente
echo   canal       Inicia apenas o servidor de canal ^(opcional^)
echo   stop        Encerra Tellus.Desktop.exe e canal
echo   help        Mostra esta ajuda
echo.
exit /b 0

:do_saude
call :check_env
exit /b %errorlevel%

:do_build
call :check_env
if errorlevel 1 (
    pause
    exit /b 1
)
echo.
echo === Restaurando e compilando Tellus ===
pushd "%ROOT%"
call dotnet restore
if errorlevel 1 (
    echo [ERRO] Falha no dotnet restore.
    popd
    pause
    exit /b 1
)
call dotnet build --no-restore
if errorlevel 1 (
    echo [ERRO] Falha no dotnet build.
    popd
    pause
    exit /b 1
)
popd
echo [OK] Build concluido!
exit /b 0

:do_run
tasklist /FI "IMAGENAME eq Tellus.Desktop.exe" /NH 2>nul | find /I "Tellus.Desktop.exe" >nul
if not errorlevel 1 (
    echo [INFO] Tellus ja esta aberto.
    exit /b 0
)

call :check_wamp
if not exist "%EXE%" (
    echo [INFO] Executavel ainda nao compilado. Iniciando primeiro build...
    call :do_build
    if errorlevel 1 exit /b 1
)

if exist "%EXE%" (
    echo [OK] Abrindo Tellus...
    start "" "%EXE%"
    exit /b 0
)

pushd "%ROOT%"
call dotnet run --no-build
popd
exit /b %errorlevel%

:do_canal
where node >nul 2>nul || (echo [ERRO] Node.js nao encontrado. & exit /b 1)
if not exist "%DATA%\node_modules" (
    echo [ERRO] Rode primeiro: cd Data ^&^& npm install
    exit /b 1
)
pushd "%DATA%"
start "Tellus Canal - porta %PORT%" cmd /k node canal.js
popd
exit /b 0

:do_stop
taskkill /F /IM "Tellus.Desktop.exe" >nul 2>nul && echo [OK] Tellus encerrado. || echo [INFO] Tellus nao estava rodando.
for /f "tokens=5" %%a in ('netstat -ano ^| findstr /C:":%PORT% " ^| findstr /I "LISTENING"') do (
    taskkill /F /PID %%a >nul 2>nul && echo [OK] Canal encerrado ^(PID %%a^).
)
exit /b 0

:check_env
set "ERROS=0"
echo.
echo === Diagnostico Tellus (WAMP / .NET 8+) ===
where dotnet >nul 2>nul
if errorlevel 1 (
    echo [ERRO] .NET SDK nao encontrado. Instale .NET 8.0 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
    set /a ERROS+=1
) else (
    for /f "delims=" %%v in ('dotnet --version') do echo [OK] .NET SDK %%v
    dotnet --list-sdks | findstr /R "^8\. ^9\. ^10\." >nul || (
        echo [ERRO] Necessario .NET SDK 8.0 ou superior.
        set /a ERROS+=1
    )
)
if not exist "%ROOT%Tellus.Desktop.csproj" (
    echo [ERRO] Tellus.Desktop.csproj nao encontrado.
    set /a ERROS+=1
)
if not exist "%ROOT%Data\wamp-init.sql" (
    echo [ERRO] Data\wamp-init.sql ausente.
    set /a ERROS+=1
)
call :check_wamp
if !ERROS! gtr 0 exit /b 1
exit /b 0

:check_wamp
set "WAMP_UP=0"
netstat -ano | findstr /C:":3306 " | findstr /I "LISTENING" >nul && (
    echo [OK] WAMP MySQL/MariaDB ativo na porta 3306.
    set "WAMP_UP=1"
)
netstat -ano | findstr /C:":3307 " | findstr /I "LISTENING" >nul && (
    echo [OK] WAMP MariaDB/MySQL ativo na porta 3307.
    set "WAMP_UP=1"
)
if "!WAMP_UP!"=="0" (
    echo [AVISO] WampServer nao detectado nas portas 3306/3307. Ligue o WAMP ^(icone verde^) antes de logar.
)
exit /b 0
