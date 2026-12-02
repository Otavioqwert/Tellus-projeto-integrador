// Data/migrate-v2.js
// Roda UMA VEZ para adicionar colunas/tabelas novas sem perder dados.
const path = require("path");
const Database = require("better-sqlite3");

const DB_PATH = path.join(__dirname, "tellus.db");
const db = new Database(DB_PATH);
db.pragma("foreign_keys = ON");

function colunaExiste(tabela, coluna) {
  return db.prepare(`PRAGMA table_info(${tabela})`).all().some(c => c.name === coluna);
}

function tabelaExiste(tabela) {
  return !!db.prepare(
    `SELECT name FROM sqlite_master WHERE type='table' AND name=?`
  ).get(tabela);
}

function addCol(tabela, coluna, definicao) {
  if (!colunaExiste(tabela, coluna)) {
    db.exec(`ALTER TABLE ${tabela} ADD COLUMN ${coluna} ${definicao}`);
    console.log(`+ ${tabela}.${coluna}`);
  } else {
    console.log(`= ${tabela}.${coluna} (já existe)`);
  }
}

// ---- usuarios ----
addCol("usuarios", "log_salt", "TEXT");
addCol("usuarios", "log_key_enc", "TEXT");

// ---- publicacoes ----
addCol("publicacoes", "hash_sync", "TEXT");
addCol("publicacoes", "assinatura", "TEXT");
addCol("publicacoes", "canal_origem", "TEXT");

// ---- tabelas novas ----
if (!tabelaExiste("log_entries")) {
  db.exec(`
    CREATE TABLE log_entries (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      usuario_id INTEGER NOT NULL REFERENCES usuarios(id),
      seq INTEGER NOT NULL,
      entidade TEXT NOT NULL,
      entidade_id INTEGER,
      acao TEXT NOT NULL,
      payload_enc TEXT NOT NULL,
      hash_anterior TEXT NOT NULL,
      hash_atual TEXT NOT NULL,
      created_at TEXT NOT NULL DEFAULT (datetime('now')),
      UNIQUE(usuario_id, seq)
    );
    CREATE INDEX idx_log_usuario ON log_entries(usuario_id, seq);
  `);
  console.log("+ tabela log_entries");
} else {
  console.log("= tabela log_entries (já existe)");
}

if (!tabelaExiste("cache_publicacoes")) {
  db.exec(`
    CREATE TABLE cache_publicacoes (
      hash TEXT PRIMARY KEY,
      publicacao_id INTEGER,
      autor_id INTEGER NOT NULL,
      autor_pubkey TEXT,
      conteudo_json TEXT NOT NULL,
      assinatura TEXT,
      canal_origem TEXT,
      origem TEXT,
      viu_em TEXT NOT NULL DEFAULT (datetime('now')),
      expira_em TEXT
    );
    CREATE INDEX idx_cache_expira ON cache_publicacoes(expira_em);
    CREATE INDEX idx_cache_autor  ON cache_publicacoes(autor_id);
  `);
  console.log("+ tabela cache_publicacoes");
} else {
  console.log("= tabela cache_publicacoes (já existe)");
}

if (!tabelaExiste("peers_conhecidos")) {
  db.exec(`
    CREATE TABLE peers_conhecidos (
      peer_id TEXT PRIMARY KEY,
      url TEXT NOT NULL,
      public_key TEXT,
      canal_origem TEXT,
      ultima_visto TEXT NOT NULL DEFAULT (datetime('now')),
      ativo INTEGER DEFAULT 1
    );
  `);
  console.log("+ tabela peers_conhecidos");
} else {
  console.log("= tabela peers_conhecidos (já existe)");
}

// ---- índices novos ----
try {
  db.exec(`CREATE INDEX IF NOT EXISTS idx_publicacoes_hash ON publicacoes(hash_sync);`);
} catch (_) { /* ignora se já existe */ }

console.log("\n✅ Migração v2 concluída.");
db.close();