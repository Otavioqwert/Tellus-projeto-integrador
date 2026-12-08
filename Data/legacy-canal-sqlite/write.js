
// Data/write.js
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const Database = require("better-sqlite3");
const bcrypt = require("bcryptjs");

const DB_PATH      = path.join(__dirname, "tellus.db");
const SCHEMA_PATH  = path.join(__dirname, "schema.sql");
const PAYLOAD_PATH = path.join(__dirname, "payload.json");

const TABELAS_PERMITIDAS = [
  "usuarios",
  "categorias",
  "publicacoes",
  "acordos",
  "avaliacoes",
  "historico_status",
  "denuncias",
  "cache_publicacoes",
  "peers_conhecidos"
];

// =========================================================
// LEITURA DE JSON TOLERANTE A BOM
// =========================================================
function lerJsonSemBom(caminho) {
  let texto = fs.readFileSync(caminho, "utf8");

  if (texto.length > 0 && texto.charCodeAt(0) === 0xFEFF) {
    texto = texto.slice(1);
  }

  return JSON.parse(texto);
}

// =========================================================
// CRIPTO — setup de chave de log do usuário
// =========================================================
const PBKDF2_ITERACOES = 100000;

function derivarChave(pin, saltHex) {
  return crypto.pbkdf2Sync(
    String(pin),
    Buffer.from(saltHex, "hex"),
    PBKDF2_ITERACOES,
    32,
    "sha256"
  );
}

function setupChaveLog(db, usuarioId, pin) {
  const salt = crypto.randomBytes(16).toString("hex");
  const chaveLog = crypto.randomBytes(32);
  const chaveDerivada = derivarChave(pin, salt);

  const iv = crypto.randomBytes(12);
  const cipher = crypto.createCipheriv("aes-256-gcm", chaveDerivada, iv);

  const enc = Buffer.concat([
    cipher.update(chaveLog.toString("hex"), "utf8"),
    cipher.final()
  ]);

  const tag = cipher.getAuthTag();
  const chaveEnc = Buffer.concat([iv, tag, enc]).toString("base64");

  db.prepare(`
    UPDATE usuarios
    SET log_salt = ?, log_key_enc = ?
    WHERE id = ?
  `).run(salt, chaveEnc, usuarioId);
}

function hashPublicacao(dados) {
  const chave = [
    dados.criador_id,
    dados.tipo,
    dados.titulo,
    dados.descricao || "",
    dados.cidade || "",
    dados.preco_sugerido ?? "",
    new Date().toISOString()
  ].join("|");

  return crypto.createHash("sha256")
    .update(chave)
    .digest("hex")
    .slice(0, 32);
}

// =========================================================
// BANCO
// =========================================================
function abrirBanco() {
  const db = new Database(DB_PATH);

  db.pragma("journal_mode = WAL");
  db.pragma("foreign_keys = ON");

  if (fs.existsSync(SCHEMA_PATH)) {
    db.exec(fs.readFileSync(SCHEMA_PATH, "utf8"));
  }

  // Migração: adiciona foto_perfil em bancos antigos.
  const colunasUsuarios = db.prepare(
    "PRAGMA table_info(usuarios)"
  ).all();

  const possuiFotoPerfil = colunasUsuarios.some(
    coluna => coluna.name === "foto_perfil"
  );

  if (!possuiFotoPerfil) {
    db.exec("ALTER TABLE usuarios ADD COLUMN foto_perfil TEXT");
  }

  return db;
}

function validarTabela(nome) {
  if (!TABELAS_PERMITIDAS.includes(nome)) {
    throw new Error(`Tabela '${nome}' não permitida.`);
  }
}

function montarSet(dados) {
  const chaves = Object.keys(dados).filter(
    k => !k.startsWith("__")
  );

  if (chaves.length === 0) {
    throw new Error("Payload sem campos em 'dados'.");
  }

  return chaves.map(k => `"${k}" = @${k}`).join(", ");
}

function montarWhere(where) {
  const chaves = Object.keys(where);

  if (chaves.length === 0) {
    throw new Error("Payload sem 'where'.");
  }

  const sql = chaves.map(
    k => `"${k}" = @__w_${k}`
  ).join(" AND ");

  const params = {};

  for (const k of chaves) {
    params[`__w_${k}`] = where[k];
  }

  return { sql, params };
}

// =========================================================
// AÇÕES
// =========================================================
function insert(db, tabela, dados) {
  let pinOriginal = null;

  if (tabela === "usuarios" && dados.pin && !dados.pin_hash) {
    pinOriginal = String(dados.pin);
    dados.pin_hash = bcrypt.hashSync(pinOriginal, 10);
    delete dados.pin;
  }

  if (tabela === "publicacoes" && !dados.hash_sync) {
    if (dados.criador_id && dados.titulo && dados.tipo) {
      dados.hash_sync = hashPublicacao(dados);
    }
  }

  const chaves = Object.keys(dados).filter(
    k => !k.startsWith("__")
  );

  if (chaves.length === 0) {
    throw new Error("Payload sem campos para inserir.");
  }

  const cols = chaves.map(k => `"${k}"`).join(", ");
  const vals = chaves.map(k => `@${k}`).join(", ");

  const sql = `INSERT INTO "${tabela}" (${cols}) VALUES (${vals})`;

  const info = db.prepare(sql).run(dados);

  if (tabela === "usuarios" && pinOriginal && info.lastInsertRowid) {
    setupChaveLog(db, info.lastInsertRowid, pinOriginal);
  }

  return {
    ok: true,
    id: info.lastInsertRowid,
    changes: info.changes
  };
}

function update(db, tabela, dados, where) {
  let pinNovo = null;

  if (tabela === "usuarios" && dados.pin && !dados.pin_hash) {
    pinNovo = String(dados.pin);
    dados.pin_hash = bcrypt.hashSync(pinNovo, 10);
    delete dados.pin;
  }

  const set = montarSet(dados);
  const w = montarWhere(where);

  if ((tabela === "publicacoes" || tabela === "acordos") && dados.status) {
    const atual = db.prepare(
      `SELECT status FROM "${tabela}" WHERE ${w.sql}`
    ).get(w.params);

    if (atual && atual.status !== dados.status) {
      const autorId = dados.__autor_id ?? null;

      db.prepare(`
        INSERT INTO historico_status
          (entidade, entidade_id, status_anterior, status_novo, autor_id)
        VALUES (?, ?, ?, ?, ?)
      `).run(
        tabela === "publicacoes" ? "publicacao" : "acordo",
        where.id,
        atual.status,
        dados.status,
        autorId
      );
    }
  }

  const info = db.prepare(
    `UPDATE "${tabela}" SET ${set} WHERE ${w.sql}`
  ).run({ ...dados, ...w.params });

  if (tabela === "usuarios" && pinNovo && where.id) {
    setupChaveLog(db, Number(where.id), pinNovo);
  }

  return {
    ok: true,
    changes: info.changes
  };
}

function remove(db, tabela, where) {
  const w = montarWhere(where);

  const info = db.prepare(
    `DELETE FROM "${tabela}" WHERE ${w.sql}`
  ).run(w.params);

  return {
    ok: true,
    changes: info.changes
  };
}

// =========================================================
// ENTRY
// =========================================================
function main() {
  if (!fs.existsSync(PAYLOAD_PATH)) {
    throw new Error("Arquivo payload.json não encontrado.");
  }

  const payload = lerJsonSemBom(PAYLOAD_PATH);
  const { tabela, acao, dados = {}, where = {} } = payload;

  validarTabela(tabela);

  const db = abrirBanco();

  try {
    let resultado;

    if (acao === "insert") {
      resultado = insert(db, tabela, dados);
    } else if (acao === "update") {
      resultado = update(db, tabela, dados, where);
    } else if (acao === "delete") {
      resultado = remove(db, tabela, where);
    } else {
      throw new Error(`Ação '${acao}' não suportada.`);
    }

    process.stdout.write(JSON.stringify(resultado));
  } finally {
    db.close();

    if (fs.existsSync(PAYLOAD_PATH)) {
      fs.unlinkSync(PAYLOAD_PATH);
    }
  }
}

try {
  main();
} catch (e) {
  console.error("Erro:", e.message);
  process.exit(1);
}
