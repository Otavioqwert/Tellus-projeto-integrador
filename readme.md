# Tellus

**Plataforma de conexão entre demanda (ordens) e oferta (serviços)**

Tellus é uma aplicação desktop em **WPF (.NET 8+)** conectada a banco **MySQL/MariaDB via WAMP local** (`MySqlConnector`), com autenticação segura (`bcrypt` + `PBKDF2-SHA256`), cadastro com validação de maioridade (18+) e endereço via CEP, além de suporte futuro planejado para canais leves e sincronização diferencial.

## Visão Geral

| Aspecto | Implementação Atual |
| :--- | :--- |
| **Interface Desktop** | C# / WPF (.NET 8.0, `RollForward` para .NET 8/9/10), padrão MVVM |
| **Banco de Dados** | MySQL / MariaDB local via **WampServer** (`tellus_wamp`, `MySqlConnector`) |
| **Segurança** | `BCrypt.Net-Next` (PIN), `PBKDF2-SHA256` com salt (verificação mínima) e `AES-256-GCM` (`log_key`) |
| **Validação de Cadastro** | Dígitos verificadores CPF/CNPJ, checagem 18+, consulta CEP (BrasilAPI/ViaCEP) e CNPJ (BrasilAPI) |
| **Canais / P2P** | Desabilitados temporariamente no cliente (`Ativo = false`); scripts legados preservados em `Data/legacy-canal-sqlite/` |

## Arquitetura Atual

```text
Tellus.Desktop (WPF / MVVM)
 ├── Views & ViewModels   (Login, Cadastro + Endereço, Feed, Nova Publicação, Minhas Publicações, Meus Acordos, Perfil, Configurações)
 └── Services
      ├── DbService.cs             -> MySqlConnector -> WAMP (127.0.0.1:3306 ou fallback 3307) / tellus_wamp
      ├── AuthService.cs           -> Login, Cadastro, Hash + Salt
      ├── GovValidacaoService.cs   -> CPF/CNPJ, idade 18+, BrasilAPI (CEP/CNPJ), ViaCEP, gancho Serpro CPF v3
      ├── CacheService.cs          -> Tabela cache_publicacoes no MySQL
      ├── SyncService.cs           -> Sincronização HTTP (quando canais estiverem ativos)
      ├── CanalService.cs          -> Leitura de Data/canais.json (desativado por padrão)
      └── SettingsService.cs       -> Tema Claro/Escuro e cor de destaque em %LocalAppData%\Tellus\configuracoes.json
```

## Requisitos

| Dependência | Versão / Observação | Verificação |
| :--- | :--- | :--- |
| **Windows** | Windows 10 ou 11 | — |
| **.NET SDK** | 8.0 LTS ou superior (8, 9 ou 10) | `dotnet --version` |
| **WampServer** | Ativo (ícone verde), MySQL ou MariaDB na porta `3306` ou `3307` | `saude.bat` |
| **Node.js** | **Opcional** (necessário apenas se quiser rodar o tracker legado `Data/legacy-canal-sqlite/canal.js`) | `node --version` |

## Instalação e Execução Rápida

### 1. Verificar ambiente e compilar

Com o **WampServer ativo (ícone verde)**, execute na pasta raiz do projeto:

```bat
tellus.bat build
```

Ou utilize o diagnóstico e instalador separados:

```bat
saude.bat
instalar.bat
```

### 2. Abrir o aplicativo

```bat
tellus.bat
```

Na primeira conexão, o `DbService.cs` executa automaticamente:
- Criação do banco `tellus_wamp` (`utf8mb4_unicode_ci`) caso não exista.
- Execução de `Data/wamp-init.sql` (tabelas, índices e 11 categorias padrão).
- Migração automática de colunas novas (`ALTER TABLE usuarios`) se o banco já existir.
- Criação do usuário inicial de teste quando `usuarios` estiver vazio:

| CPF | PIN | Nome | Perfil |
| :--- | :---: | :--- | :--- |
| `12345678901` | `1234` | Teste User | `ambos` |

## Comandos dos Scripts `.bat`

| Comando | O que faz |
| :--- | :--- |
| `tellus.bat` | Verifica o WAMP, compila se o `.exe` ainda não existir e abre o app direto |
| `tellus.bat build` | Roda diagnóstico (`saude`), `dotnet restore` e `dotnet build` |
| `tellus.bat saude` | Verifica `.NET SDK`, portas `3306`/`3307` do WAMP, arquivos e NuGet |
| `tellus.bat stop` | Encerra `Tellus.Desktop.exe` e eventual canal na porta `3407` |
| `start.bat` | Alternativa compatível (`app`, `saude`, `canal`, `both`, `stop`) |

## Estrutura do Projeto

```text
Tellus/
├── Tellus.Desktop.csproj          # net8.0-windows, RollForward LatestMajor, MySqlConnector, BCrypt.Net-Next
├── tellus.bat                     # Launcher único (saúde + build sob demanda + execução rápida)
├── instalar.bat                   # Instalador/compilador WAMP + .NET 8+
├── saude.bat                      # Diagnóstico de saúde e compatibilidade
├── start.bat                      # Inicialização auxiliar
├── PLANO_CANAIS_VERCEL.md         # Plano de canais serverless na Vercel
├── App.xaml / .cs                 # Inicialização e carregamento de tema
├── LoginWindow.xaml / .cs         # Alternância entre Login e Cadastro
├── MainWindow.xaml / .cs          # Shell principal com sidebar e barra superior
│
├── Models/                        # Usuario, Publicacao, Acordo, Avaliacao, Categoria, HistoricoStatus, Canal, CacheEntry
├── Services/                      # DbService, AuthService, GovValidacaoService, CacheService, SyncService, CanalService, SettingsService, Session
├── ViewModels/                    # LoginViewModel, CadastroViewModel, MainViewModel, FeedViewModel, NovaPublicacaoViewModel, MinhasPublicacoesViewModel, MeusAcordosViewModel, PerfilViewModel, ConfiguracoesViewModel
├── Views/                         # XAMLs correspondentes + janela dedicada de Endereço (via CadastroViewModel)
├── Infrastructure/                # ViewModelBase, RelayCommand, BoolToVisibilityConverter, JsonIntBoolConverter
├── Styles/                        # TellusDark.xaml, TellusLight.xaml, AppStyles.xaml (PrimaryButtonStyle, SecondaryButtonStyle, CardStyle)
│
└── Data/
    ├── wamp-init.sql              # DDL completo MySQL/MariaDB (tellus_wamp) + sementes de categorias
    └── legacy-canal-sqlite/       # Backup legado Node.js/SQLite + ARQUITETURA_SYNC_DELTA_HOST.md
```

## Modelo de Dados (`tellus_wamp`)

| Tabela | Finalidade |
| :--- | :--- |
| `usuarios` | Contas com `cpf_cnpj`, `pin_hash` (bcrypt), `verificacao_salt`/`verificacao_hash` (PBKDF2), `log_salt`/`log_key_enc` e endereço detalhado (`cep`, `logradouro`, `numero`, `bairro`, `cidade`, `uf`, `complemento`) |
| `categorias` | 11 categorias pré-carregadas (`Elétrica`, `Hidráulica`, `Pintura`, `Montagem`, `Limpeza`, `Frete`, `Jardinagem`, `Reforma`, `Tecnologia`, `Aulas`, `Outros`) |
| `publicacoes` | Ordens (`ordem`) e serviços (`servico`) com `status`, `preco_sugerido`, `prazo` e `hash_sync` |
| `acordos` | Propostas vinculadas a uma publicação, com índice único `uq_acordo_ativo_publicacao` via coluna gerada `ativo_unico` |
| `historico_status` | Auditoria transacional de mudanças de status (`entidade`, `status_anterior`, `status_novo`, `autor_id`) |
| `avaliacoes` | Avaliações entre partes após conclusão de acordo |
| `denuncias` | Registro de moderação |
| `log_entries` | Estrutura preparada para log encadeado cifrado |
| `cache_publicacoes` | Cache local com expiração (`expira_em`) |
| `peers_conhecidos` | Registro de nós conhecidos para sincronização futura |

## Configuração Local

Arquivos salvos automaticamente em `%LocalAppData%\Tellus\`:

- `configuracoes.json`: tema (`Escuro` / `Claro`) e cor de destaque.
- `db.json`: conexão MySQL do WAMP (padrão `127.0.0.1`, porta `3306` com fallback automático para `3307`, banco `tellus_wamp`, usuário `root`). Também pode ser sobrescrito pela variável de ambiente `TELLUS_MYSQL_CONN`.
- `gov_api.json` *(opcional)*: token OAuth2 para validação cadastral de CPF via Serpro Consulta CPF v3 (também aceita `TELLUS_SERPRO_TOKEN`). Sem token, o cadastro valida CPF matematicamente, checa maioridade (18+), valida CNPJ via BrasilAPI e preenche endereço via BrasilAPI/ViaCEP.

## Solução de Problemas

- **Erro de conexão com MySQL (`3306`/`3307`):** confirme que o **WampServer** está aberto e com ícone **verde**. Rode `saude.bat` para checar qual porta está escutando.
- **Erro `NETSDK1045`:** instale o **.NET 8.0 SDK** (ou superior). O projeto usa `net8.0-windows` com `RollForward=LatestMajor`.
- **Recompilar do zero:** execute `tellus.bat build`.

## Roadmap e Documentação Complementar

- **Canais na Vercel:** veja `PLANO_CANAIS_VERCEL.md` para reativar descoberta de canais via API leve no Git/Vercel.
- **Sync diferencial e armazenamento frio:** veja `Data/legacy-canal-sqlite/ARQUITETURA_SYNC_DELTA_HOST.md` para a especificação de cache diferencial (10–30s), eleição de Host rotativo e congelamento de requisições.
