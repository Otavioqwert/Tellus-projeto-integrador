// Data/canal.js
// Servidor de canal do Tellus — tracker federado.
// Uso:
//   node canal.js                    (lê canal-config.json)
//   CANAL_PORTA=8080 node canal.js   (sobrescreve porta)

const express = require("express");
const Database = require("better-sqlite3");
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");

const __dir = __dirname;

// =========================================================
// CONFIG
// =========================================================
const CONFIG_PATH = path.join(__dir, "canal-config.json");
const DB_PATH = path.join(__dir, "canal.db");
const INIT_PATH = path.join(__dir, "canal-init.sql");

let config = {
  nome: "Tellus Canal",
  url_publica: "http://localhost:3307",
  porta: 3307,
  descricao: "",
  tipo: "publico",
  regiao: "Brasil",
  ttl_horas: 168,
  max_publicacoes: 10000
};

if (fs.existsSync(CONFIG_PATH)) {
  try {
    Object.assign(config, JSON.parse(fs.readFileSync(CONFIG_PATH, "utf8")));
  } catch (e) {
    console.error("Aviso: canal-config.json inválido, usando defaults");
  }
}

if (process.env.CANAL_PORTA) config.porta = Number(process.env.CANAL_PORTA);
if (process.env.CANAL_URL)   config.url_publica = process.env.CANAL_URL;
if (process.env.CANAL_NOME)  config.nome = process.env.CANAL_NOME;

// =========================================================
// BANCO
// =========================================================
const db = new Database(DB_PATH);
db.pragma("journal_mode = WAL");
db.pragma("foreign_keys = ON");
if (fs.existsSync(INIT_PATH))
  db.exec(fs.readFileSync(INIT_PATH, "utf8"));

// =========================================================
// HELPERS
// =========================================================
function agora() {
  return new Date().toISOString();
}

function expiracaoPadrao() {
  const d = new Date();
  d.setHours(d.getHours() + config.ttl_horas);
  return d.toISOString();
}

function limparExpiradas() {
  const agoraIso = agora();
  const info = db.prepare(`
    UPDATE publicacoes_index SET status = 'expirada'
    WHERE status = 'ativa' AND expira_em IS NOT NULL AND expira_em < ?
  `).run(agoraIso);

  if (info.changes > 0)
    console.log(`[canal] ${info.changes} publicações expiradas`);

  return info.changes;
}

// =========================================================
// APP
// =========================================================
const app = express();
app.use(express.json({ limit: "2mb" }));

// Log simples
app.use((req, _res, next) => {
  console.log(`[canal] ${req.method} ${req.path}`);
  next();
});

// ---------------------------------------------------------
// Health / Info
// ---------------------------------------------------------
app.get("/health", (_req, res) => {
  res.json({ status: "ok", canal: config.nome, agora: agora() });
});

app.get("/info", (_req, res) => {
  const totalPubs = db.prepare(
    `SELECT COUNT(*) AS n FROM publicacoes_index WHERE status = 'ativa'`
  ).get().n;

  const totalPeers = db.prepare(
    `SELECT COUNT(*) AS n FROM peers WHERE ativo = 1`
  ).get().n;

  res.json({
    nome: config.nome,
    url_publica: config.url_publica,
    descricao: config.descricao,
    tipo: config.tipo,
    regiao: config.regiao,
    ttl_horas: config.ttl_horas,
    total_publicacoes: totalPubs,
    total_peers: totalPeers,
    versao: "1.0.0"
  });
});

// ---------------------------------------------------------
// Publicações
// ---------------------------------------------------------

/**
 * Registrar uma publicação no índice.
 * POST /publicacoes
 * body: { hash, autor_id, autor_pubkey, tipo, titulo, cidade, categoria, assinatura, expira_em }
 */
app.post("/publicacoes", (req, res) => {
  try {
    const {
      hash, autor_id, autor_pubkey, tipo, titulo,
      cidade, categoria, assinatura, expira_em
    } = req.body;

    if (!hash || !autor_id || !tipo || !titulo) {
      return res.status(400).json({ error: "Campos obrigatórios: hash, autor_id, tipo, titulo." });
    }

    const total = db.prepare(
      `SELECT COUNT(*) AS n FROM publicacoes_index WHERE status = 'ativa'`
    ).get().n;

    if (total >= config.max_publicacoes) {
      limparExpiradas();
      const totalDepois = db.prepare(
        `SELECT COUNT(*) AS n FROM publicacoes_index WHERE status = 'ativa'`
      ).get().n;
      if (totalDepois >= config.max_publicacoes)
        return res.status(429).json({ error: "Canal cheio." });
    }

    db.prepare(`
      INSERT INTO publicacoes_index
        (hash, autor_id, autor_pubkey, tipo, titulo, cidade, categoria,
         canal, criada_em, expira_em, status)
      VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'ativa')
      ON CONFLICT(hash) DO UPDATE SET
        titulo = excluded.titulo,
        cidade = excluded.cidade,
        categoria = excluded.categoria,
        expira_em = excluded.expira_em,
        status = 'ativa'
    `).run(
      hash,
      Number(autor_id),
      autor_pubkey ?? null,
      tipo,
      titulo,
      cidade ?? null,
      categoria ?? null,
      config.nome,
      agora(),
      expira_em ?? expiracaoPadrao()
    );

    res.status(201).json({ ok: true, hash });
  } catch (e) {
    console.error("Erro em /publicacoes:", e);
    res.status(500).json({ error: e.message });
  }
});

/**
 * Listar publicações ativas do índice.
 * GET /publicacoes?tipo=ordem&cidade=campinas&categoria=eletrica&limite=100
 */
app.get("/publicacoes", (req, res) => {
  try {
    limparExpiradas();

    const { tipo, cidade, categoria } = req.query;
    const limite = Math.min(Number(req.query.limite) || 100, 500);

    let sql = `
      SELECT hash, autor_id, autor_pubkey, tipo, titulo, cidade, categoria,
             criada_em, expira_em
      FROM publicacoes_index
      WHERE status = 'ativa'
    `;
    const params = [];

    if (tipo) {
      sql += ` AND tipo = ?`;
      params.push(tipo);
    }
    if (cidade) {
      sql += ` AND LOWER(cidade) LIKE ?`;
      params.push(`%${String(cidade).toLowerCase()}%`);
    }
    if (categoria) {
      sql += ` AND categoria = ?`;
      params.push(categoria);
    }

    sql += ` ORDER BY criada_em DESC LIMIT ?`;
    params.push(limite);

    const rows = db.prepare(sql).all(...params);
    res.json({ publicacoes: rows, total: rows.length });
  } catch (e) {
    res.status(500).json({ error: e.message });
  }
});

/**
 * Buscar peers que têm um hash específico.
 * GET /publicacoes/:hash/peers
 */
app.get("/publicacoes/:hash/peers", (req, res) => {
  const { hash } = req.params;
  const peers = db.prepare(`
    SELECT p.peer_id, p.url, p.public_key, p.ultima_visto
    FROM peers p
    INNER JOIN peers_publicacoes pp ON pp.peer_id = p.peer_id
    WHERE pp.publicacao_hash = ? AND p.ativo = 1
    ORDER BY p.ultima_visto DESC
  `).all(hash);

  // Também devolve o dono (se o pubkey estiver registrado como peer)
  const pub = db.prepare(
    `SELECT autor_id, autor_pubkey FROM publicacoes_index WHERE hash = ?`
  ).get(hash);

  res.json({ hash, peers, autor: pub ?? null });
});

// ---------------------------------------------------------
// Peers
// ---------------------------------------------------------

/**
 * Registrar ou atualizar um peer.
 * POST /peers
 * body: { peer_id, url, public_key }
 */
app.post("/peers", (req, res) => {
  try {
    const { peer_id, url, public_key } = req.body;

    if (!peer_id || !url)
      return res.status(400).json({ error: "peer_id e url obrigatórios." });

    db.prepare(`
      INSERT INTO peers (peer_id, url, public_key, canal, ultima_visto, ativo)
      VALUES (?, ?, ?, ?, ?, 1)
      ON CONFLICT(peer_id) DO UPDATE SET
        url = excluded.url,
        public_key = excluded.public_key,
        ultima_visto = excluded.ultima_visto,
        ativo = 1
    `).run(peer_id, url, public_key ?? null, config.nome, agora());

    res.status(201).json({ ok: true, peer_id });
  } catch (e) {
    res.status(500).json({ error: e.message });
  }
});

/**
 * Registrar quais publicações um peer tem.
 * POST /peers/:peerId/publicacoes
 * body: { hashes: ["abc", "def"] }
 */
app.post("/peers/:peerId/publicacoes", (req, res) => {
  try {
    const { peerId } = req.params;
    const { hashes } = req.body;

    if (!Array.isArray(hashes))
      return res.status(400).json({ error: "Campo 'hashes' deve ser array." });

    // Confirma que o peer existe
    const peer = db.prepare(`SELECT peer_id FROM peers WHERE peer_id = ?`).get(peerId);
    if (!peer)
      return res.status(404).json({ error: "Peer não registrado." });

    const stmt = db.prepare(`
      INSERT OR IGNORE INTO peers_publicacoes (peer_id, publicacao_hash)
      VALUES (?, ?)
    `);

    const tx = db.transaction(() => {
      for (const h of hashes) stmt.run(peerId, h);
    });
    tx();

    db.prepare(`UPDATE peers SET ultima_visto = ? WHERE peer_id = ?`)
      .run(agora(), peerId);

    res.json({ ok: true, registrados: hashes.length });
  } catch (e) {
    // Se um hash não existir, o FK quebra — captura e devolve amigável
    if (e.message.includes("FOREIGN KEY"))
      return res.status(400).json({ error: "Um ou mais hashes não existem no índice." });
    res.status(500).json({ error: e.message });
  }
});

/**
 * Ping — só atualiza última vez visto.
 */
app.post("/peers/:peerId/ping", (req, res) => {
  const { peerId } = req.params;
  db.prepare(`UPDATE peers SET ultima_visto = ? WHERE peer_id = ?`)
    .run(agora(), peerId);
  res.json({ ok: true });
});

/**
 * Listar peers ativos.
 */
app.get("/peers", (_req, res) => {
  const rows = db.prepare(`
    SELECT peer_id, url, public_key, ultima_visto
    FROM peers WHERE ativo = 1
    ORDER BY ultima_visto DESC LIMIT 200
  `).all();
  res.json({ peers: rows, total: rows.length });
});

// ---------------------------------------------------------
// Manutenção
// ---------------------------------------------------------
app.post("/manutencao/limpar", (_req, res) => {
  const expiradas = limparExpiradas();
  const peersMortos = db.prepare(`
    UPDATE peers SET ativo = 0
    WHERE ultima_visto < datetime('now', '-7 days')
  `).run().changes;

  res.json({ ok: true, expiradas, peers_mortos: peersMortos });
});

// =========================================================
// START
// =========================================================
app.listen(config.porta, "0.0.0.0", () => {
  console.log("");
  console.log(`🌱 Canal Tellus rodando`);
  console.log(`   Nome:    ${config.nome}`);
  console.log(`   Porta:   ${config.porta}`);
  console.log(`   URL:     ${config.url_publica}`);
  console.log(`   TTL:     ${config.ttl_horas}h`);
  console.log(`   Health:  ${config.url_publica}/health`);
  console.log(`   Info:    ${config.url_publica}/info`);
  console.log("");
});

// Encerra limpo
process.on("SIGINT", () => {
  console.log("\nEncerrando canal...");
  db.close();
  process.exit(0);
});