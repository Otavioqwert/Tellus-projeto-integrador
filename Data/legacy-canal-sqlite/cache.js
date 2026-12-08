// Data/cache.js
// Uso:
//   node cache.js gravar '{"hash":"...","conteudo":{...}}'  (via arquivo)
//   node cache.js listar [tipo] [cidade]
//   node cache.js expirar
//   node cache.js limpar

const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const Database = require("better-sqlite3");

const DB_PATH = path.join(__dirname, "tellus.db");
const SCHEMA_PATH = path.join(__dirname, "schema.sql");
const PAYLOAD_PATH = path.join(__dirname, "cache-payload.json");

function abrirBanco() {
  const db = new Database(DB_PATH);
  db.pragma("journal_mode = WAL");
  db.pragma("foreign_keys = ON");
  if (fs.existsSync(SCHEMA_PATH))
    db.exec(fs.readFileSync(SCHEMA_PATH, "utf8"));
  return db;
}

// hash determinístico do conteúdo (sem assinatura)
function hashPublicacao(pub) {
  const chave = [
    pub.criador_id, pub.tipo, pub.titulo, pub.descricao,
    pub.cidade || "", pub.preco_sugerido ?? "", pub.created_at || ""
  ].join("|");
  return crypto.createHash("sha256").update(chave).digest("hex").slice(0, 32);
}

// ---------------------------------------------------------------
function gravar(db, entrada) {
  const {
    publicacao_id, autor_id, autor_pubkey, conteudo,
    assinatura, canal_origem, origem, ttl_horas
  } = entrada;

  const hash = entrada.hash ?? hashPublicacao(conteudo);

  let expira = null;
  if (ttl_horas && ttl_horas > 0) {
    const d = new Date();
    d.setHours(d.getHours() + Number(ttl_horas));
    expira = d.toISOString();
  }

  db.prepare(`
    INSERT INTO cache_publicacoes
      (hash, publicacao_id, autor_id, autor_pubkey, conteudo_json,
       assinatura, canal_origem, origem, expira_em)
    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(hash) DO UPDATE SET
      conteudo_json = excluded.conteudo_json,
      assinatura = excluded.assinatura,
      canal_origem = excluded.canal_origem,
      origem = excluded.origem,
      expira_em = excluded.expira_em
  `).run(
    hash,
    publicacao_id ?? null,
    autor_id,
    autor_pubkey ?? null,
    JSON.stringify(conteudo),
    assinatura ?? null,
    canal_origem ?? null,
    origem ?? "direto",
    expira
  );

  return { hash, expira_em: expira };
}

function listar(db, tipo, cidade) {
  let sql = `
    SELECT hash, publicacao_id, autor_id, autor_pubkey,
           conteudo_json, assinatura, canal_origem, origem,
           viu_em, expira_em
    FROM cache_publicacoes
    WHERE (expira_em IS NULL OR expira_em > datetime('now'))
  `;
  const params = [];

  if (tipo) {
    sql += ` AND json_extract(conteudo_json, '$.tipo') = ?`;
    params.push(tipo);
  }
  if (cidade) {
    sql += ` AND LOWER(json_extract(conteudo_json, '$.cidade')) LIKE ?`;
    params.push(`%${cidade.toLowerCase()}%`);
  }

  sql += ` ORDER BY viu_em DESC LIMIT 200`;

  return db.prepare(sql).all(...params).map(r => ({
    hash: r.hash,
    publicacao_id: r.publicacao_id,
    autor_id: r.autor_id,
    autor_pubkey: r.autor_pubkey,
    conteudo: JSON.parse(r.conteudo_json),
    assinatura: r.assinatura,
    canal_origem: r.canal_origem,
    origem: r.origem,
    viu_em: r.viu_em,
    expira_em: r.expira_em
  }));
}

function expirar(db) {
  const info = db.prepare(`
    DELETE FROM cache_publicacoes
    WHERE expira_em IS NOT NULL AND expira_em < datetime('now')
  `).run();
  return info.changes;
}

function limpar(db) {
  const info = db.prepare(`DELETE FROM cache_publicacoes`).run();
  return info.changes;
}

function hashes(db) {
  return db.prepare(`
    SELECT hash FROM cache_publicacoes
    WHERE expira_em IS NULL OR expira_em > datetime('now')
  `).all().map(r => r.hash);
}

// ---------------------------------------------------------------
function main() {
  const [cmd, ...args] = process.argv.slice(2);
  const db = abrirBanco();

  try {
    switch (cmd) {
      case "gravar": {
        if (!fs.existsSync(PAYLOAD_PATH))
          throw new Error("cache-payload.json não encontrado");
        const entrada = JSON.parse(fs.readFileSync(PAYLOAD_PATH, "utf8"));
        fs.unlinkSync(PAYLOAD_PATH);
        const r = gravar(db, entrada);
        process.stdout.write(JSON.stringify({ ok: true, ...r }));
        break;
      }

      case "listar": {
        const [tipo, cidade] = args;
        const pubs = listar(db, tipo || null, cidade || null);
        process.stdout.write(JSON.stringify({ publicacoes: pubs }));
        break;
      }

      case "expirar": {
        const n = expirar(db);
        process.stdout.write(JSON.stringify({ ok: true, removidos: n }));
        break;
      }

      case "limpar": {
        const n = limpar(db);
        process.stdout.write(JSON.stringify({ ok: true, removidos: n }));
        break;
      }

      case "hashes": {
        process.stdout.write(JSON.stringify({ hashes: hashes(db) }));
        break;
      }

      default:
        throw new Error("Uso: cache.js gravar|listar|expirar|limpar|hashes");
    }
  } finally {
    db.close();
  }
}

main();