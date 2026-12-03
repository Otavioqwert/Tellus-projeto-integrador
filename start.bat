@echo off
setlocal EnableDelayedExpansion

REM =====================================================================
REM  Tellus - Script de Inicializacao
REM  Uso: start.bat [canal ^| app ^| stop ^| help]
REM =====================================================================

set "ROOT=%~dp0"
set "DATA=%ROOT%Data"
set "APP_EXE=Tellus.Desktop.exe"

REM Porta do canal (prioridade: env CANAL_PORTA > 3407)
set "PORT=3407"
if defined CANAL_PORTA set "PORT=%CANAL_PORTA%"

REM ---------- Roteamento de argumentos ----------
set "CMD=%~1"
if "%CMD%"=="" set "CMD=both"

if /i "%CMD%"=="help"  goto :help
if /i "%CMD%"=="-h"    goto :help
if /i "%CMD%"=="/?"    goto :help
if /i "%CMD%"=="stop"  goto :do_stop
if /i "%CMD%"=="canal" goto :do_canal
if /i "%CMD%"=="app"   goto :do_app
if /i "%CMD%"=="both"  goto :do_both

echo [ERRO] Argumento desconhecido: %CMD%
echo.
goto :help

REM =====================================================================
:help
echo.
echo ============================================================
echo   Tellus - Script de Inicializacao
echo ============================================================
echo.
echo Uso: start.bat [opcao]
echo.
echo   (sem arg)   Inicia canal + aplicativo  ^(uso diario^)
echo   canal       Inicia apenas o servidor de canal ^(node canal.js^)
echo   app         Inicia apenas o aplicativo ^(dotnet run^)
echo   stop        Encerra canal e aplicativo
echo   help        Mostra esta ajuda
echo.
echo Requer que "instalar.bat" tenha sido executado antes.
echo Porta atual do canal: %PORT%
echo.
exit /b 0

REM =====================================================================
:do_stop
echo.
echo Encerrando processos do Tellus...

REM 1) Aplicativo
taskkill /F /IM "%APP_EXE%" >nul 2>nul
if not errorlevel 1 (
    echo [OK] Aplicativo encerrado.
) else (
    echo [INFO] Aplicativo nao estava rodando.
)

REM 2) Canal ^(processo escutando na porta^)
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
call :check_install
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
call :check_install
if errorlevel 1 exit /b 1
call :app_running
if not errorlevel 1 (
    echo [ERRO] Aplicativo ja esta rodando.
    echo        Encerre antes com: start.bat stop
    exit /b 1
)

call :canal_alive
if errorlevel 1 (
    echo [AVISO] Canal nao responde em http://127.0.0.1:%PORT%
    echo         O app vai iniciar, mas Feed/Sync podem falhar sem canal.
    echo.
)

echo Iniciando dotnet run...
pushd "%ROOT%"
call dotnet run
popd
exit /b 0

REM =====================================================================
:do_both
call :check_install
if errorlevel 1 exit /b 1
call :app_running
if not errorlevel 1 (
    echo [ERRO] Aplicativo ja esta rodando.
    echo        Encerre antes com: start.bat stop
    exit /b 1
)

set "STARTED_CANAL=0"
call :canal_alive
if errorlevel 1 (
    echo [INFO] Iniciando servidor de canal...
    call :start_canal
    if errorlevel 1 exit /b 1
    call :wait_canal
    if errorlevel 1 exit /b 1
    set "STARTED_CANAL=1"
) else (
    echo [OK] Canal ja respondendo em http://127.0.0.1:%PORT%
)

echo.
echo Iniciando aplicativo (dotnet run)...
echo Feche esta janela ou use start.bat stop para encerrar tudo.
echo.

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

:check_install
if not exist "%DATA%\node_modules" (
    echo [ERRO] Dependencias Node nao encontradas em:
    echo        %DATA%\node_modules
    echo        Execute primeiro: instalar.bat
    exit /b 1
)
if not exist "%DATA%\tellus.db" (
    echo [ERRO] Banco de dados nao encontrado em:
    echo        %DATA%\tellus.db
    echo        Execute primeiro: instalar.bat
    exit /b 1
)
if not exist "%DATA%\canal.js" (
    echo [ERRO] Servidor de canal nao encontrado em:
    echo        %DATA%\canal.js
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
    echo        Verifique a janela "Tellus Canal" para erros.
    exit /b 1
)
timeout /t 1 /nobreak >nul
goto :wait_loop