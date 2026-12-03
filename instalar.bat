@echo off
setlocal EnableExtensions EnableDelayedExpansion
title Tellus - Instalador

REM =====================================================================
REM  Tellus - Instalador de Dependencias (Windows)
REM  Coloque este arquivo na raiz do projeto (mesma pasta do .csproj).
REM  Nao precisa executar como administrador.
REM
REM  Se o better-sqlite3 falhar (ou nao carregar) com a versao atual do
REM  Node.js, o script atualiza automaticamente para a versao 12.10.0
REM  (testada com Node.js 24.11.1). Nesse caso, Data\package.json e
REM  Data\package-lock.json serao alterados: lembre de comitar.
REM =====================================================================

set "ROOT=%~dp0"
set "DATA=%ROOT%Data"
set "SQLITE_FIX=12.10.0"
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
REM Usa npm.cmd para evitar bloqueio do npm.ps1 no PowerShell.
where npm.cmd >nul 2>nul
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
if not exist "%DATA%\package.json" (
    echo [ERRO] Nao encontrei Data\package.json em:
    echo        %DATA%
    echo        Coloque este arquivo na pasta raiz do Tellus.
    set "EXITCODE=1"
    goto :end_fail
)

pushd "%DATA%"

REM ---------- npm install ----------
echo.
echo === [1/4] Instalando dependencias Node ===
call npm.cmd install
if errorlevel 1 goto :fix_sqlite

echo.
echo Verificando se o SQLite carrega...
call :test_sqlite
if errorlevel 1 goto :fix_sqlite
goto :sqlite_ok

:fix_sqlite
echo.
echo [AVISO] Problema com o better-sqlite3. Atualizando para %SQLITE_FIX%...
echo         Nao use --ignore-scripts: o pacote precisa instalar o modulo nativo.
call npm.cmd install better-sqlite3@%SQLITE_FIX%
if errorlevel 1 goto :dependency_error
call npm.cmd install
if errorlevel 1 goto :dependency_error
call :test_sqlite
if errorlevel 1 goto :sqlite_error

:sqlite_ok
echo [OK] Dependencias Node instaladas e SQLite funcionando.

REM ---------- Banco ----------
echo.
echo === [2/4] Inicializando banco de dados ===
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
echo === [3/4] Verificando usuario inicial ===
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
    echo === [4/4] Compilando aplicacao ===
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
echo Para executar:  start.bat
echo   ou manualmente:
echo   Terminal 1:  cd Data ^&^& node canal.js
echo   Terminal 2:  dotnet run
echo.
echo Login padrao: CPF 12345678901  ^|  PIN 1234
echo.
pause
exit /b 0

:test_sqlite
call node -e "const Database=require('better-sqlite3');const db=new Database(':memory:');db.close();" >nul 2>nul
exit /b %errorlevel%

:dependency_error
echo.
echo [ERRO] O npm nao conseguiu instalar as dependencias.
echo        Feche programas que possam estar usando a pasta Data e tente novamente.
echo        Nao apague node_modules enquanto algum processo Node estiver aberto.
popd
set "EXITCODE=1"
goto :end_fail

:sqlite_error
echo.
echo [ERRO] O pacote foi instalado, mas o teste do SQLite falhou.
echo        Confira a conexao com a internet e a versao do Node.js.
popd
set "EXITCODE=1"
goto :end_fail

:end_fail
echo.
echo ============================================================
echo   Instalacao abortada. Verifique as mensagens acima.
echo ============================================================
echo.
pause
exit /b !EXITCODE!
