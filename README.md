# Tellus

**Plataforma descentralizada de conexão entre demanda e serviço**

Tellus é uma aplicação desktop que conecta pessoas que precisam de serviços (ordens) com quem os oferece (serviços), através de uma arquitetura federada de canais independentes. Cada instalação funciona como um nó autônomo, sincronizando dados via canais HTTP e mantendo cache local para operação offline.

---

## Sumário

- [Visão Geral](#visão-geral)
- [Arquitetura](#arquitetura)
- [Requisitos](#requisitos)
- [Instalação](#instalação)
  - [Instalação rápida (Windows)](#instalação-rápida-windows)
- [Primeira Execução](#primeira-execução)
- [Uso Diário](#uso-diário)
- [Estrutura do Projeto](#estrutura-do-projeto)
- [Modelo de Dados](#modelo-de-dados)
- [Referência de Comandos](#referência-de-comandos)
- [Configuração](#configuração)
- [Segurança](#segurança)
- [Solução de Problemas](#solução-de-problemas)
- [Roadmap](#roadmap)

---

## Visão Geral

### Propósito

Tellus implementa um modelo **local-first** com sincronização federada para conectar oferta e demanda de serviços. O sistema elimina a dependência de um servidor central único através de **canais** (trackers independentes) que armazenam apenas índices, nunca conteúdo.

### Princípios de Design

| Princípio | Implementação |
|-----------|---------------|
| **Local-first** | Todo dado vive no SQLite local. A rede é opcional. |
| **Federação** | Múltiplos canais independentes. Sem ponto único de falha. |
| **Privacidade por padrão** | Acordos e logs são cifrados. O canal nunca vê conteúdo. |
| **Redundância** | Cache distribuído em peers preserva publicações mesmo com autores offline. |
| **Auditabilidade** | Log encadeado permite verificação de integridade sem revelar conteúdo. |

### Casos de Uso

- Marketplaces locais de serviços (frete, elétrica, jardinagem, aulas)
- Comunidades auto-organizadas (condomínios, bairros, feiras)
- Redes privadas de prestadores e clientes recorrentes

---

## Arquitetura

### Diagrama de Camadas

```
┌─────────────────────────────────────────────────────────┐
│                  Tellus.Desktop (WPF)                    │
│                                                          │
│   ┌──────────────┐         ┌──────────────┐             │
│   │  ViewModels  │ ◄─────► │    Views     │  (XAML)     │
│   └──────┬───────┘         └──────────────┘             │
│          │                                               │
│   ┌──────▼──────────────────────────────┐               │
│   │           Services Layer             │               │
│   │  AuthService    CanalService         │               │
│   │  SyncService    CacheService         │               │
│   │  SettingsService                     │               │
│   │  DbService (bridge to Node.js)       │               │
│   └──────┬───────────────────────────────┘               │
└──────────┼──────────────────────────────────────────────┘
           │ Process.Start("node ...")
           ▼
┌─────────────────────────────────────────────────────────┐
│                    Data Layer (Node.js)                  │
│  read.js  write.js  sync.js  cache.js  log.js           │
│  export.js  import.js  canal.js  migrate-v2.js          │
└──────────┬──────────────────────────────────────────────┘
           │
           ▼
┌──────────────────────┐         HTTP         ┌────────────────────┐
│  tellus.db (SQLite)  │ ◄───────────────────► │    canal.js        │
│  • usuarios          │                       │    (tracker)       │
│  • publicacoes       │                       │    canal.db        │
│  • acordos           │                       │    (índice only)   │
│  • cache_publicacoes │                       └────────────────────┘
│  • log_entries       │
│  • peers_conhecidos  │
└──────────────────────┘
```

### Fluxo de Publicação

```
1. Usuário cria publicação via UI
   └─► write.js grava em tellus.db (local)

2. sync.js registra no canal
   └─► POST /publicacoes { hash, tipo, titulo, cidade }
       └─► canal.db armazena apenas o índice

3. Outros peers consultam o canal
   └─► GET /publicacoes?tipo=ordem&cidade=Campinas
       └─► Recebem lista de índices

4. Peer baixa conteúdo direto do autor
   └─► GET {url_do_autor}/publicacoes/{hash}
       └─► Cache local armazena cópia

5. Publicação persiste mesmo com autor offline
   └─► Quem cacheou continua servindo
```

### Componentes Principais

| Componente | Responsabilidade |
|------------|------------------|
| **Tellus.Desktop** | Aplicação WPF com UI MVVM |
| **DbService** | Ponte entre C# e scripts Node.js |
| **read.js / write.js** | Acesso a dados local (SQLite) |
| **canal.js** | Servidor HTTP de tracker (índice) |
| **sync.js** | Publicação/descoberta via canal |
| **cache.js** | Cache local de publicações |
| **log.js** | Log encadeado cifrado |

---

## Requisitos

| Dependência | Versão Mínima | Verificação |
|-------------|:-------------:|-------------|
| Node.js | 18.0 | `node --version` |
| npm | 9.0 | `npm --version` |
| .NET SDK | 10.0 | `dotnet --version` |
| Sistema Operacional | Windows 10/11 | — |

### Links de Download

- **Node.js LTS**: https://nodejs.org
- **.NET 10 SDK**: https://dotnet.microsoft.com/download

---

## Instalação

### Instalação rápida (Windows)

Na raiz do projeto existem scripts `.bat` que automatizam todo o processo. Dê duplo clique ou execute pelo terminal:

| Script | Quando usar |
|--------|-------------|
| `instalar.bat` | Primeira instalação: instala dependências Node, valida o SQLite, cria o banco, cria o usuário de teste e compila o app |
| `start.bat` | Uso diário: inicia canal + aplicativo (`start.bat help` lista as opções: `canal`, `app`, `stop`) |

> Se o `better-sqlite3` falhar ao compilar ou carregar (comum em Node.js recentes), o `instalar.bat` atualiza o pacote automaticamente para a versão `12.10.0` (testada com Node.js 24.11.1). Nesse caso `Data/package.json` e `Data/package-lock.json` são alterados: lembre de versionar essas mudanças.

Se preferir fazer manualmente, siga os passos abaixo.

### 1. Obter o código

```powershell
cd "C:\caminho\para\projeto em C# - Tellus"
```

### 2. Instalar dependências Node.js

```powershell
cd Data
npm install
cd ..
```

Dependências instaladas:

- `better-sqlite3` — driver SQLite síncrono
- `bcryptjs` — hash de senhas
- `express` — servidor HTTP do canal

> **Nota**: Se o npm reportar `install scripts not yet covered by allowScripts`, execute:
> ```powershell
> npm approve-scripts better-sqlite3
> npm install
> ```

### 3. Inicializar banco de dados

```powershell
cd Data
node read.js
cd ..
```

Este comando:

- Cria o arquivo `Data/tellus.db` (ignorado pelo Git; cada instalação gera o seu)
- Aplica todas as tabelas, triggers e índices via `schema.sql`
- Insere as 11 categorias padrão

### 4. Criar usuário inicial

```powershell
cd Data

$json = '{"tabela":"usuarios","acao":"insert","dados":{"papel":"ambos","nome":"Teste User","cpf_cnpj":"12345678901","pin":"1234","telefone":"+5519999000001","cidade":"Campinas","cep":"13010000","status_conta":"ativo"}}'
[System.IO.File]::WriteAllText("$PWD\payload.json", $json, [System.Text.UTF8Encoding]::new($false))
node write.js

cd ..
```

Resultado esperado: `{"ok":true,"id":1,"changes":1}`

### 5. Compilar a aplicação

```powershell
dotnet build
```

Este passo copia automaticamente:

- `Data/*.js` → `bin/Debug/net10.0-windows/Data/`
- `Data/*.sql` → `bin/Debug/net10.0-windows/Data/`
- `Data/tellus.db` → `bin/Debug/net10.0-windows/Data/`

---

## Primeira Execução

É necessário executar **dois processos** simultaneamente:

### Terminal 1 — Servidor de canal

```powershell
cd Data
node canal.js
```

Saída esperada:

```
🌱 Canal Tellus rodando
   Nome:    Tellus Global
   Porta:   3407
   URL:     http://localhost:3407
   TTL:     168h
```

**Mantenha este terminal aberto.** Encerrar o processo derruba o canal.

### Terminal 2 — Aplicação

```powershell
dotnet run
```

A janela de login será exibida. Utilize as credenciais de teste.

### Credenciais Padrão

| CPF | PIN | Nome | Papel | ID |
|-----|:---:|------|:-----:|:--:|
| `12345678901` | `1234` | Teste User | ambos | 1 |

---

## Uso Diário

Após a instalação, o fluxo diário é:

```powershell
# Terminal 1
cd Data
node canal.js

# Terminal 2 (em outra janela)
dotnet run
```

Ou, de forma mais simples, use o `start.bat` (inicia o canal em outra janela e abre o aplicativo):

```powershell
.\start.bat          # canal + aplicativo
.\start.bat stop     # encerra tudo
```

Nenhuma etapa adicional é necessária. O banco, usuários e configuração persistem entre sessões.

---

## Estrutura do Projeto

```
projeto em C# - Tellus/
│
├── Tellus.Desktop.csproj
├── instalar.bat                     # Instalação automatizada (inclui correção do better-sqlite3)
├── start.bat                        # Inicia canal + aplicativo
├── .gitattributes / .gitignore
├── App.xaml / App.xaml.cs
├── LoginWindow.xaml / .cs
├── MainWindow.xaml / .cs
│
├── Models/                          # Entidades de domínio
│   ├── Usuario.cs
│   ├── Categoria.cs
│   ├── Publicacao.cs
│   ├── Acordo.cs
│   ├── Avaliacao.cs
│   ├── Canal.cs
│   ├── CanalPublicacao.cs
│   └── CacheEntry.cs
│
├── Services/                        # Camada de serviços
│   ├── DbService.cs                 # Ponte C# ↔ Node.js
│   ├── AuthService.cs               # Autenticação
│   ├── CanalService.cs              # Comunicação HTTP com canais
│   ├── SyncService.cs               # Publicação/descoberta
│   ├── CacheService.cs              # Cache local
│   ├── SettingsService.cs           # Preferências visuais locais
│   └── Session.cs                   # Estado de sessão
│
├── ViewModels/                      # MVVM
│   ├── MainViewModel.cs
│   ├── LoginViewModel.cs
│   ├── FeedViewModel.cs
│   ├── NovaPublicacaoViewModel.cs
│   ├── MinhasPublicacoesViewModel.cs
│   ├── MeusAcordosViewModel.cs
│   ├── PerfilViewModel.cs
│   └── ConfiguracoesViewModel.cs
│
├── Views/                           # XAML das telas
│   ├── LoginView.xaml
│   ├── FeedView.xaml
│   ├── NovaPublicacaoView.xaml
│   ├── MinhasPublicacoesView.xaml
│   ├── MeusAcordosView.xaml
│   ├── PerfilView.xaml
│   └── ConfiguracoesView.xaml / .cs
│
├── Infrastructure/                  # Helpers
│   ├── ViewModelBase.cs
│   ├── RelayCommand.cs
│   ├── ThemeManager.cs
│   ├── BoolToVisibilityConverter.cs
│   └── JsonIntBoolConverter.cs
│
├── Styles/                          # Recursos visuais
│   ├── TellusDark.xaml
│   ├── TellusLight.xaml
│   └── AppStyles.xaml
│
└── Data/                            # Camada de dados
    ├── schema.sql                   # DDL do banco local
    ├── canal-init.sql               # DDL do canal
    ├── canal-config.json            # Configuração do canal
    ├── package.json
    ├── read.js                      # Consultas
    ├── write.js                     # Inserções/atualizações
    ├── export.js / import.js        # Exportação/importação
    ├── sync.js                      # Sincronização com canal
    ├── cache.js                     # Cache local
    ├── log.js                       # Log encadeado
    ├── migrate-v2.js                # Migrações incrementais
    ├── canal.js                     # Servidor de tracker
    └── tellus.db                    # Banco SQLite (gerado)
```

---

## Modelo de Dados

### Diagrama de Entidades

```
usuarios ──┬──< publicacoes ──┬──< acordos ──< avaliacoes
           │                  │
           ├──< acordos        └──< historico_status
           ├──< cache_publicacoes
           ├──< log_entries
           └──< peers_conhecidos
```

### Tabelas Principais

#### `usuarios`

Armazena contas com autenticação por CPF/CNPJ e PIN.

| Campo | Tipo | Descrição |
|-------|------|-----------|
| `id` | INTEGER PK | Identificador |
| `papel` | TEXT | `user` \| `vendedor` \| `ambos` |
| `nome` | TEXT | Nome completo ou razão social |
| `cpf_cnpj` | TEXT UNIQUE | Documento (apenas dígitos) |
| `pin_hash` | TEXT | Hash bcrypt do PIN |
| `log_salt` | TEXT | Salt para derivação de chave de log |
| `log_key_enc` | TEXT | Chave de log cifrada |
| `status_conta` | TEXT | `ativo` \| `suspenso` \| `banido` |

#### `publicacoes`

Ordens (demandas) e serviços (ofertas) unificados.

| Campo | Tipo | Descrição |
|-------|------|-----------|
| `id` | INTEGER PK | Identificador |
| `criador_id` | INTEGER FK | Autor |
| `tipo` | TEXT | `ordem` \| `servico` |
| `titulo` | TEXT | Título curto |
| `descricao` | TEXT | Descrição detalhada |
| `categoria_id` | INTEGER FK | Categoria |
| `cidade` | TEXT | Localização |
| `preco_sugerido` | REAL | Valor (opcional) |
| `status` | TEXT | `aberta` \| `em_negociacao` \| `contratada` \| `concluida` \| `cancelada` \| `arquivada` |
| `hash_sync` | TEXT | Hash para sincronização no canal |

#### `acordos`

Propostas em resposta a publicações.

| Campo | Tipo | Descrição |
|-------|------|-----------|
| `id` | INTEGER PK | Identificador |
| `publicacao_id` | INTEGER FK | Publicação alvo |
| `proponente_id` | INTEGER FK | Quem propôs |
| `valor_proposto` | REAL | Valor ofertado |
| `status` | TEXT | `proposto` \| `aceito` \| `recusado` \| `em_andamento` \| `concluido` \| `cancelado` \| `disputado` |

#### `log_entries`

Log encadeado tamper-evidente, cifrado por usuário.

| Campo | Tipo | Descrição |
|-------|------|-----------|
| `usuario_id` | INTEGER FK | Proprietário do log |
| `seq` | INTEGER | Sequência ordinal |
| `entidade` / `acao` | TEXT | Tipo de ação |
| `payload_enc` | TEXT | Conteúdo cifrado (AES-256-GCM) |
| `hash_anterior` / `hash_atual` | TEXT | Cadeia SHA-256 |

#### `cache_publicacoes`

Cópia local de publicações vistas para operação offline e redundância P2P.

### Estados e Transições

**Publicação:**
```
aberta ──► em_negociacao ──► contratada ──► concluida ──► arquivada
   │              │
   └──► cancelada ┘
```

**Acordo:**
```
proposto ──► aceito ──► em_andamento ──► concluido
   │           │             │
   ├─► recusado│             └──► cancelado
   └─► cancelado└──► cancelado
```

---

## Referência de Comandos

Todos os comandos abaixo são executados no diretório `Data/`.

### Consultas

| Comando | Descrição |
|---------|-----------|
| `node read.js` | Dump completo do banco para `tellus-reverso.json` |
| `node read.js --tabela <nome>` | Consulta uma tabela específica |
| `node read.js --login <cpf> <pin>` | Valida credenciais |
| `node read.js --categorias` | Lista categorias disponíveis |
| `node read.js --feed [tipo] [cidade] [uid]` | Feed de publicações abertas |
| `node read.js --minhas-publicacoes <uid>` | Publicações do usuário |
| `node read.js --meus-acordos <uid>` | Acordos do usuário |
| `node read.js --publicacao-detalhe <id>` | Detalhes de uma publicação |
| `node read.js --cache-local [tipo] [cidade]` | Cache local |
| `node read.js --peers` | Peers conhecidos |

### Escrita

O `write.js` consome `payload.json`. Formato:

```json
{
  "tabela": "publicacoes",
  "acao": "insert",
  "dados": { "...": "..." },
  "where": { "id": 1 }
}
```

Ações suportadas: `insert`, `update`, `delete`.

### Canal

| Comando | Descrição |
|---------|-----------|
| `node canal.js` | Inicia servidor de tracker |
| `node sync.js publicar <url> <pub_id>` | Publica no canal |
| `node sync.js buscar <url> [tipo] [cidade]` | Consulta o canal |
| `node sync.js baixar <url> <hash>` | Baixa conteúdo pelo hash |
| `node sync.js registrar-peer <id> <url>` | Registra peer |

### Cache

| Comando | Descrição |
|---------|-----------|
| `node cache.js gravar` | Grava entrada (via `cache-payload.json`) |
| `node cache.js listar [tipo] [cidade]` | Lista entradas ativas |
| `node cache.js hashes` | Lista apenas hashes |
| `node cache.js expirar` | Remove entradas vencidas |
| `node cache.js limpar` | Remove todas as entradas |

### Endpoints do Canal

| Método | Rota | Descrição |
|--------|------|-----------|
| GET | `/health` | Status do canal |
| GET | `/info` | Informações e contadores |
| POST | `/publicacoes` | Registra publicação no índice |
| GET | `/publicacoes` | Lista publicações ativas |
| GET | `/publicacoes/:hash/peers` | Peers que possuem o hash |
| POST | `/peers` | Registra peer |
| POST | `/peers/:id/publicacoes` | Registra hashes de um peer |
| POST | `/manutencao/limpar` | Remove expiradas e peers inativos |

---

## Configuração

### `canal-config.json`

Configuração do servidor de canal.

```json
{
  "nome": "Tellus Global",
  "url_publica": "http://localhost:3407",
  "porta": 3407,
  "descricao": "Canal público principal",
  "tipo": "publico",
  "regiao": "Brasil",
  "ttl_horas": 168,
  "max_publicacoes": 10000
}
```

| Campo | Descrição |
|-------|-----------|
| `porta` | Porta TCP do servidor |
| `url_publica` | URL usada em logs e respostas |
| `ttl_horas` | Tempo de vida das publicações no índice |
| `tipo` | `publico` ou `privado` |

### `canais.json` (client)

Lista de canais configurados no aplicativo, localizado em `bin/Debug/net10.0-windows/Data/`.

```json
{
  "canais": [
    {
      "id": "local",
      "nome": "Tellus Local",
      "url": "http://127.0.0.1:3407",
      "tipo": "publico",
      "ativo": true
    }
  ]
}
```

### Preferências visuais do aplicativo

O Tellus permite personalizar a aparência da interface pela tela de configurações:

- **Tema claro e escuro:** alternância entre os dois modos de aparência.
- **Cores de destaque:** seleção entre 10 opções de cores, aplicadas aos elementos de destaque da interface.
- **Indicação da cor selecionada:** contorno visual que acompanha a opção de cor atualmente escolhida.
- **Pré-visualização:** visualização da personalização antes de continuar usando o aplicativo.
- **Transição de tema:** animação suave durante a troca entre os temas, para tornar a mudança visual menos brusca.
- **Restaurar padrão:** opção para retornar às configurações visuais originais do aplicativo.

As preferências são salvas localmente pelo `SettingsService`, no arquivo:

```text
%LocalAppData%\Tellus\configuracoes.json
```

Dessa forma, as escolhas de tema e cor permanecem salvas entre as execuções do aplicativo. Esse arquivo é específico do computador e não deve ser compartilhado pelo Git.

### Variáveis de Ambiente

| Variável | Padrão | Descrição |
|----------|--------|-----------|
| `CANAL_PORTA` | valor de `canal-config.json` | Sobrescreve a porta |
| `CANAL_URL` | valor de `canal-config.json` | Sobrescreve a URL pública |
| `CANAL_NOME` | valor de `canal-config.json` | Sobrescreve o nome |
| `TELLUS_LOG_KEY` | — | Chave de log em base64 (uso interno) |

---

## Segurança

### Autenticação

| Aspecto | Implementação |
|---------|---------------|
| Hash de PIN | bcrypt, 10 rounds |
| Comparação | Constant-time (`bcrypt.compareSync`) |
| Sessão | Objeto em memória, sem persistência de token |

### Criptografia

| Dado | Algoritmo |
|------|-----------|
| Chave de log | AES-256-GCM |
| Derivação de chave | PBKDF2-SHA256, 100.000 iterações |
| Encadeamento de log | SHA-256 |
| Transporte HTTP | (não cifrado em localhost; produção deve usar HTTPS) |

### Modelo de Confiança

- **Canal**: recebe apenas metadados (hash, tipo, título, cidade). Nunca vê conteúdo de acordos ou logs.
- **Peers**: confiam no canal para descoberta, mas verificam assinaturas (futuro) antes de aceitar conteúdo.
- **Usuário**: detém a chave privada do log. Perda da chave implica perda do histórico cifrado.

### Estado Atual

- Autenticação: implementada
- Log encadeado: backend pronto, integração com UI pendente
- Assinatura digital de publicações: **não implementada** (roadmap)
- Transporte HTTPS: **não implementado** (roadmap)

---

## Solução de Problemas

### `npm install` falha ao compilar `better-sqlite3` (node-gyp / Python / Visual Studio)

O módulo nativo da versão antiga pode não ter binário pré-compilado para o seu Node.js. O `instalar.bat` já detecta o problema e atualiza o `better-sqlite3` para a `12.10.0` (testada com Node.js 24.11.1). Basta rodá-lo na raiz do projeto.

### `EADDRINUSE: address already in use 0.0.0.0:3407`

Outro processo ocupa a porta.

```powershell
netstat -ano | findstr :3407
taskkill /F /PID <PID>
```

Confirme que o processo é `node.exe` antes de matar (`tasklist /FI "PID eq <PID>"`).

### `Connection reset` ou `HTTP/0.9` no curl

Geralmente indica que a porta é servida pelo MySQL (3307) em vez do Tellus (3407), ou múltiplos processos Node simultâneos.

```powershell
Get-Process node -ErrorAction SilentlyContinue | Stop-Process -Force
```

### `no such column: hash_sync`

Banco criado antes da migração v2.

```powershell
node migrate-v2.js
```

### `FOREIGN KEY constraint failed`

O `criador_id` informado não existe.

```powershell
node -e "const D=require('better-sqlite3');const db=new D('tellus.db');console.log(db.prepare('SELECT id,nome FROM usuarios').all());"
```

### `Cannot find module 'better-sqlite3'`

Dependências não instaladas no diretório atual.

```powershell
npm install
```

### `Arquivo payload.json não encontrado`

`write.js` remove o arquivo após cada execução. Recrie o payload antes de cada chamada.

### Feed vazio com publicações no banco

Comportamento esperado: o Feed oculta publicações do próprio usuário. Faça login com outra conta ou crie publicações com `criador_id` distinto.

### App lê banco vazio mesmo com dados criados via terminal

Existem dois bancos independentes:

- `Data/tellus.db` — usado por comandos no terminal
- `bin/Debug/net10.0-windows/Data/tellus.db` — usado pela aplicação

Sincronize com `dotnet build` ou copie manualmente.

---

## Roadmap

| Fase | Descrição | Status |
|------|-----------|:------:|
| 1 | Shell WPF (login + janela principal + temas) | ✅ |
| 2 | Scripts Node base (`read.js`, `write.js`, schema) | ✅ |
| 3 | Canal HTTP + `sync.js` + `cache.js` | ✅ |
| 3d | Publicação automática no canal + botão Sincronizar | ✅ |
| 3b | Interface de gerenciamento de canais | ⏳ |
| 3c | Feed consumindo canal diretamente + fallback de cache | ⏳ |
| 3e | Log encadeado integrado à interface | ⏳ |
| 3f | Peer server (redundância P2P) | ⏳ |
| 4 | Assinatura digital (Ed25519) de publicações | ⏳ |
| 5 | WebRTC para NAT traversal | ⏳ |
| 6 | Interface de cadastro de usuário | ⏳ |

---

## Suporte

Ao reportar problemas, forneça:

1. Saída de `node read.js` no diretório `Data/`
2. Verificação do canal: `curl.exe -4 http://127.0.0.1:3407/health`
3. Conteúdo do terminal onde `canal.js` está sendo executado
4. Confirmação de qual banco está sendo utilizado (dev ou output)

---

## Licença

Projeto privado. Todos os direitos reservados.