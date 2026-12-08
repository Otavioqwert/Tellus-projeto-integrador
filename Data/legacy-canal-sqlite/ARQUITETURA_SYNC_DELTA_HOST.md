# Arquitetura Futura — Sync Diferencial, Host Rotativo e Armazenamento Frio

Este documento registra a arquitetura planejada para a próxima fase do **Tellus** (armazenada em `Data/legacy-canal-sqlite/` junto aos scripts originais de referência).

## 1. Visão Geral

Em vez de manter um servidor grande e caro online 24h processando consultas SQL diretas, a sincronização é dividida em duas camadas:

| Camada | Papel | Custo / Tecnologia |
| :--- | :--- | :--- |
| **Servidor / Espaço Frio** | Persistência durável e fonte de verdade (snapshots + histórico consolidado). | Armazenamento barato (~US$ 3 / 200 GB). |
| **Camada Quente (Clientes/Navegadores)** | Cache diferencial em memória/local durante o uso ativo do canal. | Navegador (IndexedDB + WebRTC) / App Desktop + sinalização leve (Vercel). |

## 2. Fluxo Diferencial (Delta Sync — 10s a 30s)

- O cliente **não** baixa nem envia o banco inteiro a cada ciclo.
- O sincronismo ocorre em janela adaptativa de **10 a 30 segundos** (mais rápido com tráfego ativo, mais espaçado em ociosidade).
- Cada operação gera apenas um **delta** contendo:
  - `seq` ou `updated_at` incremental
  - `entidade` (`publicacao`, `acordo`, `avaliacao`)
  - `hash_sync` e `assinatura` do autor
- Ao entrar, o cliente pede apenas os deltas posteriores ao seu último `cursor_seq` (`GET /delta?desde=<seq>`).

## 3. Eleição de Host e Passagem de Bastão (Handoff)

1. **Primeiro usuário no canal:** assume o papel de **Host** ativo da sessão.
2. **Responsabilidade do Host:**
   - Recebe as requisições/deltas dos clientes conectados na janela de 10–30s.
   - Propaga o fluxo diferencial para os demais participantes.
   - Envia o lote consolidado (*flush*) para atualizar o servidor frio.
3. **Saída do Host (Handoff):**
   - Se o Host sair normalmente, transfere o cargo e o cursor atual para o próximo participante ativo do canal.
   - **Prevenção de *split-brain*:** o coordenador leve (Vercel/Redis) mantém um `epoch` (número de turno) e um *lease* com TTL curto (ex.: 20–30s). Se o Host cair sem avisar, o próximo eleito incrementa o `epoch`; o servidor frio rejeita gravações com `epoch` antigo.

## 4. Regra de Congelamento (Freeze)

- Se um cliente enviar uma requisição/delta e **todos os participantes saírem do canal** antes da consolidação no servidor frio:
  1. A requisição é marcada como **congelada (`pendente_envio`)** no armazenamento local do cliente autor (IndexedDB no navegador ou fila local no desktop).
  2. O canal entra em repouso (custo zero de processamento ativo).
  3. Assim que o autor da requisição (ou o próximo ciclo com o autor online) voltar ao canal, o cliente reenvia o delta pendente para o Host ativo ou direto para o servidor frio.

## 5. Garantias Mínimas de Segurança e Transporte

- **Assinatura por autor:** como o Host é um usuário comum, ele pode agregar e distribuir deltas, mas cada registro deve carregar a `assinatura` criptográfica do autor original para impedir adulteração pelo Host.
- **Transporte P2P entre navegadores:** usar **WebRTC DataChannel** (com sinalização leve na Vercel) ou *pub/sub* gerenciado, pois navegadores não aceitam conexões HTTP diretas de entrada.

## 6. Relação com os Arquivos Legados desta Pasta

- `schema.sql` e `canal-init.sql`: já preveem `hash_sync`, `assinatura`, `log_entries.seq` e `peers_publicacoes`.
- `cache.js` e `sync.js`: servem de referência inicial para hash determinístico e cache com expiração (`expira_em`).
