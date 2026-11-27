// Data/read.js
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const Database = require("better-sqlite3");
const bcrypt = require("bcryptjs");

const DB_PATH     = path.join(__dirname, "tellus.db");
const SCHEMA_PATH = path.join(__dirname, "schema.sql");
const OUT_PATH    = path.join(__dirname, "tellus-reverso.json");

// ---------------------------------------------------------------
// Abre e garante schema
// ---------------------------------------------------------------
function abrirBanco() {
  const db = new Database(DB_PATH);
  db.pragma("journal_mode = WAL");
  db.pragma("foreign_keys = ON");

  if (!fs.existsSync(SCHEMA_PATH))
    throw new Error(`schema.sql não encontrado em: ${SCHEMA_PATH}`);

  db.exec(fs.readFileSync(SCHEMA_PATH, "utf8"));
  return db;
}

// ---------------------------------------------------------------
// Estrutura de colunas (com FKs) para o dump
// ---------------------------------------------------------------
function lerSchemaTabela(db, nomeTabela) {
  const cols = db.prepare(`PRAGMA table_info(${nomeTabela})`).all();
  const fks  = db.prepare(`PRAGMA foreign_key_list(${nomeTabela})`).all();

  const estrutura = {};
  for (const c of cols) {
    estrutura[c.name] = {
      type: c.type || "TEXT",
      nullable: c.notnull === 0 && c.pk === 0,
      default: c.dflt_value,
      autoIncrement: c.pk === 1,
      primaryKey: c.pk === 1,
      unique: false
    };
  }
  for (const fk of fks) {
    if (!estrutura[fk.from]) continue;
    estrutura[fk.from].foreignKeys ??= [];
    estrutura[fk.from].foreignKeys.push({
      table: fk.table,
      column: fk.to,
      constraint: `fk_${nomeTabela}_${fk.from}`
    });
  }
  return estrutura;
}

// ---------------------------------------------------------------
// Modo 1: dump completo
// ---------------------------------------------------------------
function dumpCompleto(db) {
  const tabelas = db.prepare(
    `SELECT name FROM sqlite_master
     WHERE type = 'table' AND name NOT LIKE 'sqlite_%'
     ORDER BY name`
  ).all();

  const resultado = {
    database: path.basename(DB_PATH),
    generatedAt: new Date().toISOString(),
    tables: {}
  };

  for (const t of tabelas) {
    const nome = t.name;
    console.log(`Lendo tabela: ${nome}`);
    const rows = db.prepare(`SELECT * FROM "${nome}"`).all();
    resultado.tables[nome] = {
      columns: lerSchemaTabela(db, nome),
      rowCount: rows.length,
      rows
    };
  }

  fs.writeFileSync(OUT_PATH, JSON.stringify(resultado, null, 2), "utf8");
  console.log("");
  console.log("Extração concluída.");
  console.log("Arquivo: tellus-reverso.json");
}

// ---------------------------------------------------------------
// Modo 2: uma tabela
// ---------------------------------------------------------------
function lerTabela(db, nomeTabela) {
  const existe = db.prepare(
    `SELECT name FROM sqlite_master WHERE type='table' AND name=?`
  ).get(nomeTabela);
  if (!existe) throw new Error(`Tabela '${nomeTabela}' não existe.`);

  const rows = db.prepare(`SELECT * FROM "${nomeTabela}"`).all();
  process.stdout.write(JSON.stringify({ tabela: nomeTabela, rows }));
}

// ---------------------------------------------------------------
// Modo 3: login
// ---------------------------------------------------------------
function login(db, cpfCnpj, pin) {
  const cpfLimpo = String(cpfCnpj).replace(/\D/g, "");
  const user = db.prepare(`SELECT * FROM usuarios WHERE cpf_cnpj = ?`).get(cpfLimpo);

  if (!user) {
    process.stdout.write(JSON.stringify({ ok: false, motivo: "nao_encontrado" }));
    return;
  }

  if (user.status_conta !== "ativo") {
    process.stdout.write(JSON.stringify({
      ok: false,
      motivo: user.status_conta,
      detalhe: user.motivo_status || null
    }));
    return;
  }

  if (!bcrypt.compareSync(String(pin), user.pin_hash)) {
    process.stdout.write(JSON.stringify({ ok: false, motivo: "pin_incorreto" }));
    return;
  }

  // Deriva a chave de log (se configurada)
  let chaveLog = null;
  try {
    if (user.log_salt && user.log_key_enc) {
      const chaveDerivada = crypto.pbkdf2Sync(String(pin),
        Buffer.from(user.log_salt, "hex"), 100000, 32, "sha256");
      const buf = Buffer.from(user.log_key_enc, "base64");
      const iv  = buf.subarray(0, 12);
      const tag = buf.subarray(12, 28);
      const enc = buf.subarray(28);
      const decipher = crypto.createDecipheriv("aes-256-gcm", chaveDerivada, iv);
      decipher.setAuthTag(tag);
      const hex = Buffer.concat([decipher.update(enc), decipher.final()]).toString("utf8");
      chaveLog = Buffer.from(hex, "hex").toString("base64");
    }
  } catch (e) {
    console.error("Aviso: falha ao derivar chave de log:", e.message);
  }

  const { pin_hash, log_salt, log_key_enc, ...usuario } = user;
  process.stdout.write(JSON.stringify({ ok: true, usuario, log_key: chaveLog }));
}

// ---------------------------------------------------------------
// Modo 4: categorias
// ---------------------------------------------------------------
function categorias(db) {
  const rows = db.prepare(
    `SELECT id, nome, slug, icone, ordem
     FROM categorias WHERE ativo = 1
     ORDER BY ordem, nome`
  ).all();

  process.stdout.write(JSON.stringify({ categorias: rows }));
}

// ---------------------------------------------------------------
// Modo 5: feed
//   Uso: node read.js --feed [tipo] [cidade] [usuario_id]
// ---------------------------------------------------------------
function feed(db, tipo, cidade, usuarioId) {
  let sql = `
    SELECT
      p.id, p.tipo, p.titulo, p.descricao,
      p.cidade, p.cep, p.prazo, p.preco_sugerido,
      p.status, p.created_at, p.categoria_id,
      p.hash_sync, p.canal_origem,
      c.nome  AS categoria_nome,
      c.icone AS categoria_icone,
      u.id    AS criador_id,
      u.nome  AS criador_nome,
      u.cidade AS criador_cidade,
      u.media_avaliacao AS criador_media,
      u.total_avaliacoes AS criador_total_aval,
      u.verificado AS criador_verificado,
      (SELECT COUNT(*) FROM acordos a WHERE a.publicacao_id = p.id) AS total_propostas
  `;

  if (usuarioId) {
    sql += `,
      (SELECT COUNT(*) FROM acordos a
        WHERE a.publicacao_id = p.id AND a.proponente_id = ?) AS ja_propos
    `;
  } else {
    sql += `, 0 AS ja_propos`;
  }

  sql += `
    FROM publicacoes p
    LEFT JOIN categorias c ON c.id = p.categoria_id
    INNER JOIN usuarios u ON u.id = p.criador_id
    WHERE p.status = 'aberta'
  `;
  const params = usuarioId ? [usuarioId] : [];

  if (tipo) {
    sql += ` AND p.tipo = ?`;
    params.push(tipo);
  }
  if (cidade) {
    sql += ` AND LOWER(p.cidade) LIKE ?`;
    params.push(`%${cidade.toLowerCase()}%`);
  }

  sql += ` ORDER BY p.created_at DESC LIMIT 100`;

  const rows = db.prepare(sql).all(...params);
  process.stdout.write(JSON.stringify({ publicacoes: rows }));
}

// ---------------------------------------------------------------
// Modo 6: minhas publicações
// ---------------------------------------------------------------
function minhasPublicacoes(db, usuarioId) {
  const rows = db.prepare(`
    SELECT
      p.*,
      c.nome  AS categoria_nome,
      c.icone AS categoria_icone,
      (SELECT COUNT(*) FROM acordos a WHERE a.publicacao_id = p.id) AS total_propostas,
      (SELECT COUNT(*) FROM acordos a
        WHERE a.publicacao_id = p.id
          AND a.status IN ('aceito','em_andamento','concluido')) AS tem_contratacao
    FROM publicacoes p
    LEFT JOIN categorias c ON c.id = p.categoria_id
    WHERE p.criador_id = ?
    ORDER BY p.created_at DESC
  `).all(usuarioId);

  process.stdout.write(JSON.stringify({ publicacoes: rows }));
}

// ---------------------------------------------------------------
// Modo 7: meus acordos
// ---------------------------------------------------------------
function meusAcordos(db, usuarioId) {
  const rows = db.prepare(`
    SELECT
      a.*,
      p.titulo AS publicacao_titulo,
      p.tipo   AS publicacao_tipo,
      p.cidade AS publicacao_cidade,
      dono.id   AS dono_id,
      dono.nome AS dono_nome,
      prop.id   AS proponente_id,
      prop.nome AS proponente_nome,
      CASE WHEN a.proponente_id = ? THEN 'enviado' ELSE 'recebido' END AS direcao,
      (SELECT COUNT(*) FROM avaliacoes av
        WHERE av.acordo_id = a.id AND av.avaliador_id = ?) AS ja_avaliei
    FROM acordos a
    INNER JOIN publicacoes p ON p.id = a.publicacao_id
    INNER JOIN usuarios dono ON dono.id = p.criador_id
    INNER JOIN usuarios prop ON prop.id = a.proponente_id
    WHERE a.proponente_id = ? OR p.criador_id = ?
    ORDER BY a.created_at DESC
  `).all(usuarioId, usuarioId, usuarioId, usuarioId);

  process.stdout.write(JSON.stringify({ acordos: rows }));
}

// ---------------------------------------------------------------
// Modo 8: acordos de uma publicação
// ---------------------------------------------------------------
function acordosPublicacao(db, publicacaoId) {
  const rows = db.prepare(`
    SELECT
      a.*,
      u.nome AS proponente_nome,
      u.cidade AS proponente_cidade,
      u.media_avaliacao AS proponente_media,
      u.total_avaliacoes AS proponente_total_aval,
      u.verificado AS proponente_verificado,
      u.telefone AS proponente_telefone
    FROM acordos a
    INNER JOIN usuarios u ON u.id = a.proponente_id
    WHERE a.publicacao_id = ?
    ORDER BY a.created_at DESC
  `).all(publicacaoId);

  process.stdout.write(JSON.stringify({ acordos: rows }));
}

// ---------------------------------------------------------------
// Modo 9: detalhe de publicação (pro publicar no canal)
// ---------------------------------------------------------------
function publicacaoDetalhe(db, id) {
  const row = db.prepare(`
    SELECT p.*, c.slug AS categoria_slug, c.icone AS categoria_icone
    FROM publicacoes p
    LEFT JOIN categorias c ON c.id = p.categoria_id
    WHERE p.id = ?
  `).get(id);
  if (!row) throw new Error(`Publicação ${id} não existe.`);
  process.stdout.write(JSON.stringify(row));
}

// ---------------------------------------------------------------
// Modo 10: cache local (fallback offline)
// ---------------------------------------------------------------
function cacheLocal(db, tipo, cidade) {
  let sql = `
    SELECT hash, autor_id, conteudo_json, canal_origem, origem, viu_em, expira_em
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

  const rows = db.prepare(sql).all(...params).map(r => ({
    hash: r.hash,
    autor_id: r.autor_id,
    conteudo: JSON.parse(r.conteudo_json),
    canal_origem: r.canal_origem,
    origem: r.origem,
    viu_em: r.viu_em,
    expira_em: r.expira_em
  }));

  process.stdout.write(JSON.stringify({ publicacoes: rows }));
}

// ---------------------------------------------------------------
// Modo 11: peers conhecidos
// ---------------------------------------------------------------
function peersConhecidos(db) {
  const rows = db.prepare(`
    SELECT peer_id, url, public_key, canal_origem, ultima_visto, ativo
    FROM peers_conhecidos
    WHERE ativo = 1
    ORDER BY ultima_visto DESC
    LIMIT 100
  `).all();
  process.stdout.write(JSON.stringify({ peers: rows }));
}

// ---------------------------------------------------------------
// Entry
// ---------------------------------------------------------------
function main() {
  const args = process.argv.slice(2);
  const db = abrirBanco();

  try {
    if (args[0] === "--tabela") {
      if (!args[1]) throw new Error("Uso: node read.js --tabela <nome>");
      lerTabela(db, args[1]);
    } else if (args[0] === "--login") {
      if (!args[1] || !args[2]) throw new Error("Uso: node read.js --login <cpf> <pin>");
      login(db, args[1], args[2]);
    } else if (args[0] === "--categorias") {
      categorias(db);
    } else if (args[0] === "--feed") {
  const tipo   = (!args[1] || args[1] === "-") ? null : args[1];
  const cidade = (!args[2] || args[2] === "-") ? null : args[2];
  const uid    = args[3] && !isNaN(Number(args[3])) ? Number(args[3]) : null;
  feed(db, tipo, cidade, uid);
    } else if (args[0] === "--minhas-publicacoes") {
      if (!args[1]) throw new Error("Uso: node read.js --minhas-publicacoes <usuario_id>");
      minhasPublicacoes(db, Number(args[1]));
    } else if (args[0] === "--meus-acordos") {
      if (!args[1]) throw new Error("Uso: node read.js --meus-acordos <usuario_id>");
      meusAcordos(db, Number(args[1]));
    } else if (args[0] === "--acordos-publicacao") {
      if (!args[1]) throw new Error("Uso: node read.js --acordos-publicacao <publicacao_id>");
      acordosPublicacao(db, Number(args[1]));
    } else if (args[0] === "--publicacao-detalhe") {
      if (!args[1]) throw new Error("Uso: node read.js --publicacao-detalhe <id>");
      publicacaoDetalhe(db, Number(args[1]));
    } else if (args[0] === "--cache-local") {
      cacheLocal(db, args[1] || null, args[2] || null);
    } else if (args[0] === "--peers") {
      peersConhecidos(db);
    } else {
      dumpCompleto(db);
    }
  } finally {
    db.close();
  }
}

try {
  main();
} catch (e) {
  console.error("Erro:", e.message);
  process.exit(1);
}