# Plano Futuro — Canais Leves na Vercel e Backup Legado

## 1. Estado Atual (Modo WAMP Direto)
- Os canais (`canal.js` na porta `3407`) foram **desabilitados temporariamente** para simplificar o uso local com o WAMP (`tellus_wamp` via `MySqlConnector`):
  - `Services/CanalService.cs`: canal padrão criado com `Ativo = false`.
  - `MainWindow.xaml`: botão **📡 Sincronizar** ocultado (`Visibility="Collapsed"`).
  - `ViewModels/NovaPublicacaoViewModel.cs`: publicação grava direto no WAMP sem exibir alerta de canal offline.

## 2. Backup Legado (`Data/legacy-canal-sqlite/`)
Todos os scripts Node.js e SQLite originais foram preservados intactos em `Data/legacy-canal-sqlite/` para consulta ou reaproveitamento futuro:
- `canal.js`, `canal-config.json`, `canal-init.sql`, `canal.log`, `test-canal.js` (tracker HTTP antigo)
- `read.js`, `write.js`, `cache.js`, `sync.js`, `export.js`, `import.js`, `migrate-v2.js`, `schema.sql`, `package.json`

## 3. Ideia para Próxima Fase: Site + API de Canais na Vercel
Como o projeto vai para o Git, em vez de manter um servidor dedicado pesado para `canal.js`, podemos publicar um **site simples + funções serverless** (ex.: Vercel, conectado direto ao repositório Git):

1. **Painel / Diretório Web (Frontend estático ou Next.js/HTML):**
   - Lista canais públicos/privados disponíveis (`canais.json` dinâmico) e exibe status/publicações indexadas.
2. **Endpoints Serverless (`/api/...`):**
   - `GET /api/health` e `GET /api/info`
   - `GET /api/publicacoes` e `POST /api/publicacoes` (apenas metadados/índice: `hash`, `tipo`, `titulo`, `cidade`, `categoria`, `url_origem`)
   - `GET /api/peers` / `POST /api/peers` (descoberta de nós ou apontamento para instâncias)
3. **Como reativar no Tellus Desktop:**
   - Adicionar a URL da Vercel (`https://seu-projeto.vercel.app`) em `Data/canais.json` com `"ativo": true`.
   - Reexibir o botão **📡 Sincronizar** em `MainWindow.xaml` (remover `Visibility="Collapsed"`).
   - Opcionalmente integrar o `FeedViewModel` com `CanalService.ListarPublicacoesAsync` para puxar índices remotos além do banco local.
