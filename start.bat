@echo off
setlocal EnableDelayedExpansion

REM =====================================================================
REM  Tellus - Script de Inicializacao (WAMP / .NET 8+)
REM  Uso: start.bat [app | canal | both | saude | stop | help]
REM =====================================================================

set "ROOT=%~dp0"
set "DATA=%ROOT%Data"
set "APP_EXE=Tellus.Desktop.exe"

REM Porta do canal opcional (prioridade: env CANAL_PORTA > 3407)
set "PORT=3407"
if defined CANAL_PORTA set "PORT=%CANAL_PORTA%"

REM ---------- Roteamento de argumentos ----------
set "CMD=%~1"
if "%CMD%"=="" set "CMD=app"

if /i "%CMD%"=="help"  goto :help
if /i "%CMD%"=="-h"    goto :help
if /i "%CMD%"=="/?"    goto :help
if /i "%CMD%"=="stop"  goto :do_stop
if /i "%CMD%"=="canal" goto :do_canal
if /i "%CMD%"=="app"   goto :do_app
if /i "%CMD%"=="both"  goto :do_both
if /i "%CMD%"=="saude" goto :do_saude

echo [ERRO] Argumento desconhecido: %CMD%
echo.
goto :help

REM =====================================================================
:help
echo.
echo ============================================================
echo   Tellus - Script de Inicializacao (WAMP / .NET 8+)
echo ============================================================
echo.
echo Uso: start.bat [opcao]
echo.
echo   (sem arg)   Inicia o aplicativo Tellus ^(WAMP MySQL^)
echo   app         Inicia apenas o aplicativo ^(dotnet run^)
echo   canal       Inicia apenas o servidor de canal ^(node canal.js^)
echo   both        Inicia canal ^(se Node/deps existirem^) + aplicativo
echo   saude       Executa o diagnostico de ambiente ^(saude.bat^)
echo   stop        Encerra aplicativo e canal
echo   help        Mostra esta ajuda
echo.
echo Pre-requisito: WampServer ativo ^(icone verde, porta 3306 ou 3307^).
echo Porta do canal opcional: %PORT%
echo.
exit /b 0

REM =====================================================================
:do_saude
if exist "%ROOT%saude.bat" (
    call "%ROOT%saude.bat"
    exit /b %errorlevel%
)
echo [AVISO] saude.bat nao encontrado em %ROOT%.
exit /b 1

REM =====================================================================
:do_stop
echo.
echo Encerrando processos do Tellus...

taskkill /F /IM "%APP_EXE%" >nul 2>nul
if not errorlevel 1 (
    echo [OK] Aplicativo encerrado.
) else (
    echo [INFO] Aplicativo nao estava rodando.
)

set "FOUND=0"
for /f "tokens=5" %%a in ('netstat -ano ^| findstr /C:":%PORT% " ^| findstr /I "LISTENING"') do (
    taskkill /F /PID %%a >nul 2>nul
    if not errorlevel 1 (
        echo [OK] Canal encerrado ^(PID %%a^).
        set "FOUND=1"
    )
)
if "!FOUND!"=="0" echo [INFO] Nenhum canal escutando na porta %PORT%.
exit /b 0

REM =====================================================================
:do_canal
call :check_canal_deps
if errorlevel 1 exit /b 1

call :canal_alive
if not errorlevel 1 (
    echo [INFO] Canal ja esta rodando em http://127.0.0.1:%PORT%
    exit /b 0
)

call :start_canal
if errorlevel 1 exit /b 1
call :wait_canal
if errorlevel 1 exit /b 1

echo.
echo [OK] Canal iniciado em nova janela.
echo Para encerrar: feche a janela do canal ou use start.bat stop
exit /b 0

REM =====================================================================
:do_app
call :check_wamp_project
if errorlevel 1 exit /b 1
call :app_running
if not errorlevel 1 (
    echo [ERRO] Aplicativo ja esta rodando.
    echo        Encerre antes com: start.bat stop
    exit /b 1
)

call :warn_if_wamp_down

echo Iniciando Tellus (dotnet run)...
pushd "%ROOT%"
call dotnet run
popd
exit /b %errorlevel%

REM =====================================================================
:do_both
call :check_wamp_project
if errorlevel 1 exit /b 1
call :app_running
if not errorlevel 1 (
    echo [ERRO] Aplicativo ja esta rodando.
    echo        Encerre antes com: start.bat stop
    exit /b 1
)

call :warn_if_wamp_down

set "STARTED_CANAL=0"
call :canal_alive
if errorlevel 1 (
    if exist "%DATA%\node_modules" (
        echo [INFO] Iniciando servidor de canal opcional...
        call :start_canal
        if not errorlevel 1 (
            call :wait_canal
            if not errorlevel 1 set "STARTED_CANAL=1"
        )
    ) else (
        echo [INFO] Canal Node ignorado ^(Data\node_modules nao instalado - modo WAMP direto^).
    )
) else (
    echo [OK] Canal ja respondendo em http://127.0.0.1:%PORT%
)

echo.
echo Iniciando aplicativo (dotnet run)...
pushd "%ROOT%"
call dotnet run
popd

if "!STARTED_CANAL!"=="1" (
    echo.
    echo Aplicativo encerrado. O canal continua em outra janela.
    echo Para encerrar tudo:  start.bat stop
)
exit /b 0

REM =====================================================================
REM Funcoes auxiliares
REM =====================================================================

:check_wamp_project
if not exist "%ROOT%Tellus.Desktop.csproj" (
    echo [ERRO] Tellus.Desktop.csproj nao encontrado em:
    echo        %ROOT%
    exit /b 1
)
where dotnet >nul 2>nul
if errorlevel 1 (
    echo [ERRO] .NET SDK nao encontrado no PATH.
    echo        Instale o .NET 8.0 SDK e execute instalar.bat
    exit /b 1
)
exit /b 0

:warn_if_wamp_down
set "WAMP_UP=0"
netstat -ano | findstr /C:":3306 " | findstr /I "LISTENING" >nul && set "WAMP_UP=1"
netstat -ano | findstr /C:":3307 " | findstr /I "LISTENING" >nul && set "WAMP_UP=1"
if "!WAMP_UP!"=="0" (
    echo [AVISO] Nenhuma porta MySQL/MariaDB ^(3306 ou 3307^) esta escutando.
    echo         Ligue o WampServer ^(icone verde^) antes de fazer login.
    echo.
) else (
    echo [OK] MySQL/MariaDB do WAMP detectado.
)
exit /b 0

:check_canal_deps
where node >nul 2>nul
if errorlevel 1 (
    echo [ERRO] Node.js nao encontrado no PATH ^(necessario apenas para canal.js^).
    exit /b 1
)
if not exist "%DATA%\canal.js" (
    echo [ERRO] Data\canal.js nao encontrado.
    exit /b 1
)
if not exist "%DATA%\node_modules" (
    echo [AVISO] Data\node_modules nao encontrado. Para usar o canal, rode:
    echo         cd Data ^&^& npm install
    exit /b 1
)
exit /b 0

:app_running
tasklist /FI "IMAGENAME eq %APP_EXE%" /NH 2>nul | find /I "%APP_EXE%" >nul
exit /b %errorlevel%

:start_canal
where node >nul 2>nul
if errorlevel 1 (
    echo [ERRO] Node.js nao encontrado no PATH.
    exit /b 1
)
pushd "%DATA%"
start "Tellus Canal - porta %PORT%" cmd /k node canal.js
popd
exit /b 0

:canal_alive
powershell -NoProfile -Command "try { $r = Invoke-WebRequest -Uri 'http://127.0.0.1:%PORT%/health' -TimeoutSec 2 -UseBasicParsing -ErrorAction Stop; if ($r.StatusCode -eq 200) { exit 0 } else { exit 1 } } catch { exit 1 }" >nul 2>nul
exit /b %errorlevel%

:wait_canal
set /a "ATTEMPTS=0"
:wait_loop
call :canal_alive
if not errorlevel 1 (
    echo [OK] Canal respondendo em http://127.0.0.1:%PORT%
    exit /b 0
)
set /a "ATTEMPTS+=1"
if !ATTEMPTS! geq 15 (
    echo [ERRO] Canal nao respondeu apos 15 tentativas.
    exit /b 1
)
timeout /t 1 /nobreak >nul
goto :wait_loop
