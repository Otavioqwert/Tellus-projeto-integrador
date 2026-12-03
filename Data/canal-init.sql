CREATE TABLE IF NOT EXISTS publicacoes_index (
  hash TEXT PRIMARY KEY,
  autor_id INTEGER NOT NULL,
  autor_pubkey TEXT,
  tipo TEXT NOT NULL,
  titulo TEXT NOT NULL,
  cidade TEXT,
  categoria TEXT,
  canal TEXT NOT NULL,
  criada_em TEXT NOT NULL,
  expira_em TEXT,
  status TEXT NOT NULL DEFAULT 'ativa'
    CHECK(status IN ('ativa','expirada','removida'))
);

CREATE TABLE IF NOT EXISTS peers (
  peer_id TEXT PRIMARY KEY,
  url TEXT NOT NULL,
  public_key TEXT,
  canal TEXT,
  ultima_visto TEXT NOT NULL DEFAULT (datetime('now')),
  ativo INTEGER DEFAULT 1
);

CREATE TABLE IF NOT EXISTS peers_publicacoes (
  peer_id TEXT NOT NULL REFERENCES peers(peer_id),
  publicacao_hash TEXT NOT NULL REFERENCES publicacoes_index(hash),
  registrado_em TEXT NOT NULL DEFAULT (datetime('now')),
  PRIMARY KEY (peer_id, publicacao_hash)
);

CREATE INDEX IF NOT EXISTS idx_canal_pub_status ON publicacoes_index(status, canal);
CREATE INDEX IF NOT EXISTS idx_canal_pub_cidade ON publicacoes_index(cidade);
CREATE INDEX IF NOT EXISTS idx_peers_pub_hash   ON peers_publicacoes(publicacao_hash);