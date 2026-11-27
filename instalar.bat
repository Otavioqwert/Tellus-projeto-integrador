@echo off
setlocal EnableDelayedExpansion

REM =====================================================================
REM  Tellus - Instalador de Dependencias (Windows)
REM  Coloque este arquivo na raiz do projeto (mesma pasta do .csproj)
REM =====================================================================

set "ROOT=%~dp0"
set "DATA=%ROOT%Data"
set "DOTNET_OK=0"
set "EXITCODE=0"

echo.
echo ============================================================
echo   Tellus - Instalador de Dependencias
echo ============================================================
echo.

REM ---------- Node.js ----------
where node >nul 2>nul
if errorlevel 1 (
    echo [ERRO] Node.js nao encontrado no PATH.
    echo        Instale em: https://nodejs.org
    set "EXITCODE=1"
    goto :end_fail
)
for /f "delims=" %%v in ('node --version') do echo [OK] Node.js %%v

REM ---------- npm ----------
where npm >nul 2>nul
if errorlevel 1 (
    echo [ERRO] npm nao encontrado no PATH.
    set "EXITCODE=1"
    goto :end_fail
)
echo [OK] npm disponivel.

REM ---------- .NET SDK ----------
where dotnet >nul 2>nul
if errorlevel 1 (
    echo [AVISO] .NET SDK nao encontrado - build sera pulado.
    echo         Instale em: https://dotnet.microsoft.com/download
) else (
    set "DOTNET_OK=1"
    for /f "delims=" %%v in ('dotnet --version') do echo [OK] .NET SDK %%v
)

REM ---------- Pasta Data ----------
if not exist "%DATA%" (
    echo [ERRO] Pasta "Data" nao encontrada em:
    echo        %DATA%
    set "EXITCODE=1"
    goto :end_fail
)

pushd "%DATA%"

REM ---------- npm install ----------
echo.
echo === [1/3] Instalando dependencias Node ===
call npm install
if errorlevel 1 (
    echo [AVISO] npm install falhou - tentando aprovar scripts nativos...
    call npm approve-scripts better-sqlite3 2>nul
    call npm install
    if errorlevel 1 (
        echo [ERRO] Falha ao instalar dependencias Node.
        popd
        set "EXITCODE=1"
        goto :end_fail
    )
)
echo [OK] Dependencias Node instaladas.

REM ---------- Banco ----------
echo.
echo === [2/3] Inicializando banco de dados ===
if exist "tellus.db" (
    echo [OK] tellus.db ja existe - pulando criacao.
) else (
    call node read.js
    if errorlevel 1 (
        echo [ERRO] Falha ao inicializar o banco de dados.
        popd
        set "EXITCODE=1"
        goto :end_fail
    )
    echo [OK] Banco criado.
)

REM ---------- Usuario inicial ----------
echo.
echo === Verificando usuario inicial ===
call node -e "const D=require('better-sqlite3');try{const db=new D('tellus.db');const n=db.prepare('SELECT COUNT(*) c FROM usuarios').get().c;process.exit(n>0?0:3);}catch(e){process.exit(4);}" 2>nul
if errorlevel 1 (
    if errorlevel 4 (
        echo [AVISO] Nao foi possivel verificar usuarios - pulando criacao.
    ) else (
        echo Nenhum usuario encontrado. Criando usuario de teste...
        >"payload.json" echo {"tabela":"usuarios","acao":"insert","dados":{"papel":"ambos","nome":"Teste User","cpf_cnpj":"12345678901","pin":"1234","telefone":"+5519999000001","cidade":"Campinas","cep":"13010000","status_conta":"ativo"}}
        call node write.js
        if errorlevel 1 (
            echo [AVISO] Falha ao criar usuario inicial.
        ) else (
            echo [OK] Usuario criado: CPF 12345678901 / PIN 1234
        )
        del /q "payload.json" 2>nul
    )
) else (
    echo [OK] Ja existem usuarios cadastrados.
)

popd

REM ---------- Build ----------
if "!DOTNET_OK!"=="1" (
    echo.
    echo === [3/3] Compilando aplicacao ===
    pushd "%ROOT%"
    call dotnet build
    if errorlevel 1 (
        echo [ERRO] Falha no dotnet build.
        popd
        set "EXITCODE=1"
        goto :end_fail
    )
    popd
    echo [OK] Build concluido.
) else (
    echo.
    echo [PULADO] Build nao executado - .NET SDK ausente.
)

echo.
echo ============================================================
echo   Instalacao concluida com sucesso!
echo ============================================================
echo.
echo Para executar:
echo   Terminal 1:  cd Data ^&^& node canal.js
echo   Terminal 2:  dotnet run
echo.
echo Login padrao: CPF 12345678901  ^|  PIN 1234
echo.
pause
exit /b 0

:end_fail
echo.
echo Instalacao abortada. Verifique as mensagens acima.
pause
exit /b !EXITCODE!