@echo off
setlocal EnableExtensions EnableDelayedExpansion
title Tellus - Diagnostico de Saude e Compatibilidade

set "ROOT=%~dp0"
set "ERROS=0"
set "AVISOS=0"

echo.
echo ============================================================
echo   Tellus - Diagnostico de Saude e Compatibilidade
echo ============================================================
echo.

REM 1. .NET SDK
echo [1/5] Verificando .NET SDK...
where dotnet >nul 2>nul
if errorlevel 1 (
    echo   [ERRO] .NET SDK nao encontrado.
    echo          INSTALAR: .NET 8.0 SDK ^(LTS^) em https://dotnet.microsoft.com/download/dotnet/8.0
    set /a ERROS+=1
) else (
    for /f "delims=" %%v in ('dotnet --version') do set "DOTNET_VER=%%v"
    echo   [OK] .NET SDK !DOTNET_VER! detectado.
    dotnet --list-sdks | findstr /R "^8\. ^9\. ^10\." >nul
    if errorlevel 1 (
        echo   [ERRO] SDK instalado e inferior ao .NET 8.0.
        echo          INSTALAR: .NET 8.0 SDK ^(LTS^) em https://dotnet.microsoft.com/download/dotnet/8.0
        set /a ERROS+=1
    )
)

REM 2. WAMP / MySQL / MariaDB (portas 3306 e 3307)
echo.
echo [2/5] Verificando servidor WAMP ^(MySQL / MariaDB^)...
set "MYSQL_OK=0"
netstat -ano | findstr /C:":3306 " | findstr /I "LISTENING" >nul && (
    echo   [OK] Banco escutando na porta 3306 ^(MySQL/MariaDB padrao^).
    set "MYSQL_OK=1"
)
netstat -ano | findstr /C:":3307 " | findstr /I "LISTENING" >nul && (
    echo   [OK] Banco escutando na porta 3307 ^(MariaDB/MySQL secundario^).
    set "MYSQL_OK=1"
)
if "!MYSQL_OK!"=="0" (
    echo   [AVISO] Nenhum servico MySQL/MariaDB detectado nas portas 3306 ou 3307.
    echo           ACAO: Inicie o WampServer e aguarde o icone ficar VERDE antes de rodar o app.
    set /a AVISOS+=1
)

REM 3. Arquivo de projeto e schema WAMP
echo.
echo [3/5] Verificando arquivos do projeto...
if exist "%ROOT%Tellus.Desktop.csproj" (
    findstr /C:"net8.0-windows" "%ROOT%Tellus.Desktop.csproj" >nul && (
        echo   [OK] Tellus.Desktop.csproj configurado para net8.0-windows ^(compativel com .NET 8/9/10^).
    ) || (
        echo   [AVISO] TargetFramework diferente de net8.0-windows no .csproj.
        set /a AVISOS+=1
    )
) else (
    echo   [ERRO] Tellus.Desktop.csproj nao encontrado em %ROOT%.
    set /a ERROS+=1
)

if exist "%ROOT%Data\wamp-init.sql" (
    echo   [OK] Data\wamp-init.sql presente ^(auto-cria banco tellus_wamp^).
) else (
    echo   [ERRO] Data\wamp-init.sql ausente.
    set /a ERROS+=1
)

REM 4. Conectividade NuGet
echo.
echo [4/5] Verificando acesso ao NuGet ^(necessario no 1o restore^)...
powershell -NoProfile -Command "try { $r = Invoke-WebRequest -Uri 'https://api.nuget.org/v3/index.json' -TimeoutSec 4 -UseBasicParsing -ErrorAction Stop; exit 0 } catch { exit 1 }" >nul 2>nul
if errorlevel 1 (
    echo   [AVISO] Sem acesso a api.nuget.org ^(se os pacotes ja estiverem em cache local, o build ainda funciona^).
    set /a AVISOS+=1
) else (
    echo   [OK] NuGet acessivel.
)

REM 5. Dependencias opcionais (Node.js)
echo.
echo [5/5] Verificando componentes opcionais...
where node >nul 2>nul
if errorlevel 1 (
    echo   [INFO] Node.js nao encontrado ^(NAO e mais obrigatorio para o app desktop; so necessario se usar Data\legacy-canal-sqlite\canal.js^).
) else (
    for /f "delims=" %%v in ('node --version') do echo   [OK] Node.js %%v ^(opcional, para Data\legacy-canal-sqlite\canal.js^).
)

echo.
echo ============================================================
echo   Resumo: !ERROS! erro(s), !AVISOS! aviso(s)
echo ============================================================
if !ERROS! gtr 0 (
    echo   Corrija os itens [ERRO] acima antes de compilar.
    exit /b 1
)
echo   Ambiente pronto! Execute instalar.bat ou: dotnet restore ^&^& dotnet build
exit /b 0
