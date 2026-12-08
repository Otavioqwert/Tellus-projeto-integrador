// Data/sync.js
// Uso:
//   node sync.js registrar-peer <peer_id> <url> [pubkey]
//   node sync.js publicar <canal_url> <publicacao_id>
//   node sync.js buscar <canal_url> [tipo] [cidade]
//   node sync.js baixar <canal_url> <hash>

const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const Database = require("better-sqlite3");

const DB_PATH = path.join(__dirname, "tellus.db");
const SCHEMA_PATH = path.join(__dirname, "schema.sql");

function abrirBanco() {
  const db = new Database(DB_PATH);
  db.pragma("journal_mode = WAL");
  db.pragma("foreign_keys = ON");
  if (fs.existsSync(SCHEMA_PATH))
    db.exec(fs.readFileSync(SCHEMA_PATH, "utf8"));
  return db;
}

function hashPublicacao(pub) {
  const chave = [
    pub.criador_id, pub.tipo, pub.titulo, pub.descricao,
    pub.cidade || "", pub.preco_sugerido ?? "", pub.created_at || ""
  ].join("|");
  return crypto.createHash("sha256").update(chave).digest("hex").slice(0, 32);
}

async function httpJson(url, options = {}) {
  const res = await fetch(url, {
    ...options,
    headers: {
      "Content-Type": "application/json",
      ...(options.headers || {})
    }
  });
  if (!res.ok) {
    const texto = await res.text().catch(() => "");
    throw new Error(`HTTP ${res.status}: ${texto || res.statusText}`);
  }
  return res.json();
}

// ---------------------------------------------------------------
// Operações
// ---------------------------------------------------------------

async function registrarPeer(db, peerId, url, publicKey) {
  // Salva no banco local
  db.prepare(`
    INSERT INTO peers_conhecidos (peer_id, url, public_key, ultima_visto, ativo)
    VALUES (?, ?, ?, datetime('now'), 1)
    ON CONFLICT(peer_id) DO UPDATE SET
      url = excluded.url,
      public_key = excluded.public_key,
      ultima_visto = excluded.ultima_visto,
      ativo = 1
  `).run(peerId, url, publicKey ?? null);

  return { ok: true, peer_id: peerId, url };
}

async function publicar(db, canalUrl, publicacaoId) {
  const pub = db.prepare(`SELECT * FROM publicacoes WHERE id = ?`).get(publicacaoId);
  if (!pub) throw new Error(`Publicação ${publicacaoId} não existe.`);

  const cat = pub.categoria_id
    ? db.prepare(`SELECT slug FROM categorias WHERE id = ?`).get(pub.categoria_id)
    : null;

  const hash = pub.hash_sync ?? hashPublicacao(pub);

  // Salva o hash localmente se ainda não tiver
  if (!pub.hash_sync) {
    db.prepare(`UPDATE publicacoes SET hash_sync = ? WHERE id = ?`)
      .run(hash, publicacaoId);
  }

  const payload = {
    hash,
    autor_id: pub.criador_id,
    autor_pubkey: null,   // TODO: chave pública do autor
    tipo: pub.tipo,
    titulo: pub.titulo,
    cidade: pub.cidade,
    categoria: cat?.slug ?? null,
    assinatura: pub.assinatura ?? null
  };

  const r = await httpJson(`${canalUrl}/publicacoes`, {
    method: "POST",
    body: JSON.stringify(payload)
  });

  // Também registra no cache local
  db.prepare(`
    INSERT INTO cache_publicacoes
      (hash, publicacao_id, autor_id, conteudo_json, canal_origem, origem, expira_em)
    VALUES (?, ?, ?, ?, ?, 'proprio', datetime('now', '+30 days'))
    ON CONFLICT(hash) DO UPDATE SET viu_em = datetime('now')
  `).run(
    hash,
    pub.id,
    pub.criador_id,
    JSON.stringify(pub),
    canalUrl
  );

  return { ok: true, hash, canal: r };
}

async function buscar(canalUrl, tipo, cidade) {
  const qs = new URLSearchParams();
  if (tipo) qs.set("tipo", tipo);
  if (cidade) qs.set("cidade", cidade);
  qs.set("limite", "100");

  const r = await httpJson(`${canalUrl}/publicacoes?${qs}`);
  return r;
}

async function baixar(db, canalUrl, hash) {
  // 1. Pede os peers que têm esse hash
  const info = await httpJson(`${canalUrl}/publicacoes/${hash}/peers`);

  // 2. Se não tem peer, marca como indisponível
  if (!info.peers || info.peers.length === 0) {
    return { ok: false, motivo: "sem_peers", hash };
  }

  // 3. Tenta baixar do primeiro peer disponível
  for (const peer of info.peers) {
    try {
      const res = await fetch(`${peer.url}/publicacoes/${hash}`, {
        signal: AbortSignal.timeout(5000)
      });
      if (!res.ok) continue;

      const conteudo = await res.json();

      // 4. Guarda no cache local
      db.prepare(`
        INSERT INTO cache_publicacoes
          (hash, autor_id, conteudo_json, canal_origem, origem, expira_em)
        VALUES (?, ?, ?, ?, ?, datetime('now', '+7 days'))
        ON CONFLICT(hash) DO UPDATE SET
          conteudo_json = excluded.conteudo_json,
          viu_em = datetime('now')
      `).run(
        hash,
        conteudo.criador_id,
        JSON.stringify(conteudo),
        canalUrl,
        peer.url
      );

      return { ok: true, hash, de: peer.url, conteudo };
    } catch (e) {
      continue;
    }
  }

  return { ok: false, motivo: "todos_falharam", hash };
}

// ---------------------------------------------------------------
async function main() {
  const [cmd, ...args] = process.argv.slice(2);
  const db = abrirBanco();

  try {
    let r;
    switch (cmd) {
      case "registrar-peer": {
        const [peerId, url, pubkey] = args;
        r = await registrarPeer(db, peerId, url, pubkey);
        break;
      }
      case "publicar": {
        const [canalUrl, pubId] = args;
        r = await publicar(db, canalUrl, Number(pubId));
        break;
      }
      case "buscar": {
        const [canalUrl, tipo, cidade] = args;
        r = await buscar(canalUrl, tipo || null, cidade || null);
        break;
      }
      case "baixar": {
        const [canalUrl, hash] = args;
        r = await baixar(db, canalUrl, hash);
        break;
      }
      default:
        throw new Error("Uso: sync.js registrar-peer|publicar|buscar|baixar");
    }
    process.stdout.write(JSON.stringify(r));
  } finally {
    db.close();
  }
}

main().catch(e => {
  console.error("Erro:", e.message);
  process.exit(1);
});