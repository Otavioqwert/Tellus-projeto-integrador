@echo off
setlocal EnableExtensions
title Tellus - Instalador (WAMP / .NET 8+)

set "ROOT=%~dp0"

if exist "%ROOT%saude.bat" (
    call "%ROOT%saude.bat"
    if errorlevel 1 (
        echo.
        echo [ERRO] Pre-requisitos ausentes. Veja o diagnostico acima.
        pause
        exit /b 1
    )
)

echo.
echo === [1/2] Restaurando pacotes NuGet (MySqlConnector / BCrypt.Net-Next) ===
pushd "%ROOT%"
call dotnet restore
if errorlevel 1 (
    echo [ERRO] Falha no dotnet restore. Confira internet/NuGet.
    popd
    pause
    exit /b 1
)

echo.
echo === [2/2] Compilando aplicacao ===
call dotnet build --no-restore
if errorlevel 1 (
    echo [ERRO] Falha no dotnet build.
    popd
    pause
    exit /b 1
)
popd

echo.
echo ============================================================
echo   Build concluido com sucesso!
echo ============================================================
echo.
echo 1. Certifique-se de que o WampServer esteja ativo (icone verde).
echo 2. Na 1a execucao o app cria 'tellus_wamp', tabelas e usuario:
echo      CPF: 12345678901   PIN: 1234
echo 3. Para abrir: dotnet run
echo.
pause
exit /b 0
